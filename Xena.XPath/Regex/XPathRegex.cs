// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Xena.XPath.Context;
using NetRegex = System.Text.RegularExpressions.Regex;

namespace Xena.XPath.Regex;

/// <summary>
/// A compiled XPath 3.1 regular expression (F&amp;O 3.1 section 5.6) with its flags. Instances are immutable and may be shared between
/// threads; compiled expressions are kept in a bounded cache. The expression is translated by <see cref="RegexTranslator"/> into one of
/// .NET whose every class is written out as its code points, so the categories are those of the Unicode version of .NET.
/// </summary>
public sealed class XPathRegex
{
    /// <summary>Maximum number of compiled expressions kept.</summary>
    public const int CacheSize = 1_000;

    private static readonly ConcurrentDictionary<string, XPathRegex> Cache = new(StringComparer.Ordinal);

    private readonly NetRegex regex;

    // With the m flag: the expression with the anchors of .NET's multi-line mode, without backtracking (null if it needs it), used
    // for an input that does not end with a newline - the anchors differ only at the end of one that does
    private readonly NetRegex? multiLineRegex;
    private readonly bool matchesEmptyString;
    private readonly int groupCount;
    private readonly int[] groupParents;
    private readonly int[] netGroups;
    private readonly bool literal;

    private XPathRegex(NetRegex regex, NetRegex? multiLineRegex, int groupCount, int[] groupParents, int[] netGroups, bool literal)
    {
        this.regex = regex;
        this.multiLineRegex = multiLineRegex;
        this.groupCount = groupCount;
        this.groupParents = groupParents;
        this.netGroups = netGroups;
        this.literal = literal;

        // Asked by tokenize, replace and analyze-string on every call
        this.matchesEmptyString = WithStackFallback(() => this.RegexFor(string.Empty).IsMatch(string.Empty));
    }

    /// <summary>Gets or sets how long one match may run before it fails with XPDY0130 (the expression is too complex for its input).</summary>
    public static TimeSpan MatchTimeout { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Gets the expression of .NET.</summary>
    public NetRegex Pattern => this.regex;

    /// <summary>Gets the number of capturing groups of the XPath expression.</summary>
    public int GroupCount => this.groupCount;

    /// <summary>Gets whether the expression is matched literally (the <c>q</c> flag).</summary>
    public bool IsLiteral => this.literal;

    /// <summary>Compiles an expression with the XSD 1.1 classes.</summary>
    /// <param name="pattern">The expression.</param>
    /// <param name="flags">The flags, <c>null</c> for none.</param>
    /// <returns>The compiled expression.</returns>
    public static XPathRegex Compile(string pattern, string? flags) => Compile(pattern, flags, true);

    /// <summary>Compiles an expression.</summary>
    /// <param name="pattern">The expression.</param>
    /// <param name="flags">The flags, <c>null</c> for none.</param>
    /// <param name="xsd11Classes">Whether a '-' after a range is read as XSD 1.1 reads it.</param>
    /// <returns>The compiled expression.</returns>
    public static XPathRegex Compile(string pattern, string? flags, bool xsd11Classes)
    {
        var realFlags = flags ?? string.Empty;
        var key = (xsd11Classes ? "1" : "0") + realFlags + '\u0000' + pattern;

        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        // A failed compilation throws and is not cached
        var ret = CompileImpl(pattern, realFlags, xsd11Classes);

        if (Cache.Count >= CacheSize)
        {
            Cache.Clear();
        }

        Cache[key] = ret;
        return ret;
    }

    /// <summary>Runs a match, turning a match that runs too long into XPDY0130.</summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="action">The match.</param>
    /// <returns>Its result.</returns>
    public static T WithStackFallback<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (RegexMatchTimeoutException)
        {
            throw XPathException.Of("XPDY0130", "The regular expression is too complex for the input string");
        }
    }

    /// <summary>
    /// Makes the expression of .NET: one that takes no back reference or lookaround (that of the anchors of the m flag) runs
    /// without backtracking, in time linear in the input (it finds the matches and groups the backtracking engine finds), so that a
    /// nested quantifier such as <c>((a|a)a)*b</c> fails no match by <see cref="MatchTimeout"/>; any other backtracks.
    /// </summary>
    private static NetRegex NewNetRegex(string pattern)
    {
        try
        {
            return new NetRegex(pattern, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, MatchTimeout);
        }
        catch (NotSupportedException)
        {
            return new NetRegex(pattern, RegexOptions.CultureInvariant, MatchTimeout);
        }
    }

    /// <summary>Gets the capturing group that directly encloses a group, 0 for none.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The enclosing group.</returns>
    public int GetParentGroup(int group) => group > 0 && group < this.groupParents.Length ? this.groupParents[group] : 0;

    /// <summary>Gets the number of the group of .NET of an XPath group.</summary>
    /// <param name="group">The XPath group.</param>
    /// <returns>The group of .NET.</returns>
    public int GetNetGroup(int group) => group > 0 && group < this.netGroups.Length ? this.netGroups[group] : 0;

    /// <summary>Starts matching an input.</summary>
    /// <param name="ctx">The dynamic context (unused: a match is limited by <see cref="MatchTimeout"/>).</param>
    /// <param name="input">The input.</param>
    /// <returns>The matcher.</returns>
    public Matcher Matcher(DynamicContext ctx, string input)
    {
        var regex = this.RegexFor(input);
        var forLong = ForLongInput(regex, input);
        return forLong == null ? new(regex, input) : new(forLong.Backtracking, input, regex, forLong);
    }

    /// <summary>Gets whether the expression matches anywhere in an input.</summary>
    /// <param name="ctx">The dynamic context.</param>
    /// <param name="input">The input.</param>
    /// <returns>Whether it does.</returns>
    public bool Matches(DynamicContext ctx, string input) => WithStackFallback(() =>
    {
        var regex = this.RegexFor(input);
        var forLong = ForLongInput(regex, input);
        if (forLong != null)
        {
            try
            {
                return forLong.Backtracking.IsMatch(input);
            }
            catch (RegexMatchTimeoutException)
            {
                // too complex for the backtracking engine: the one without backtracking decides, from now on
                forLong.GaveUp = true;
            }
        }

        return regex.IsMatch(input);
    });

    /// <summary>
    /// The input length from which an expression without backtracking is run by the backtracking engine first (and without
    /// backtracking only when that runs longer than <see cref="MatchTimeout"/>): the engine without backtracking of .NET loses
    /// matches on long inputs once its automaton has grown large (a run of 65,534 supplementary code points of one class came out
    /// as two matches; on all 1.1 million code points <c>\P{IsBasicLatin}+</c> found none).
    /// </summary>
    internal const int LongInput = 16_384;

    /// <summary>
    /// The longest the backtracking engine runs on a long input before the engine without backtracking takes over (less if
    /// <see cref="MatchTimeout"/> is less): an expression that backtracks badly costs this once, then never again (see
    /// <see cref="LongInputRegex.GaveUp"/>).
    /// </summary>
    internal static readonly TimeSpan LongInputBacktrackingTimeout = TimeSpan.FromSeconds(1);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NetRegex, LongInputRegex> Backtracking = [];

    /// <summary>
    /// The backtracking form of an expression without backtracking for a long input, <c>null</c> to run the expression itself (a
    /// short input, an expression that backtracks anyway, or one the backtracking engine already gave up on).
    /// </summary>
    private static LongInputRegex? ForLongInput(NetRegex regex, string input)
    {
        if (input.Length < LongInput || (regex.Options & RegexOptions.NonBacktracking) == 0)
        {
            return null;
        }

        var ret = Backtracking.GetValue(regex, x =>
        {
            var timeout = x.MatchTimeout == System.Text.RegularExpressions.Regex.InfiniteMatchTimeout || x.MatchTimeout > LongInputBacktrackingTimeout
                ? LongInputBacktrackingTimeout
                : x.MatchTimeout;
            return new LongInputRegex(new NetRegex(x.ToString(), x.Options & ~RegexOptions.NonBacktracking, timeout));
        });
        return ret.GaveUp ? null : ret;
    }

    /// <summary>Gets the expression to match an input with: the one without backtracking where it is exact.</summary>
    /// <param name="input">The input.</param>
    /// <returns>The expression.</returns>
    internal NetRegex RegexFor(string input) => this.multiLineRegex != null && !input.EndsWith('\n') ? this.multiLineRegex : this.regex;

    /// <summary>Gets whether the expression matches the empty string.</summary>
    /// <returns>Whether it does.</returns>
    public bool MatchesEmptyString() => this.matchesEmptyString;

    private static XPathRegex CompileImpl(string pattern, string flags, bool xsd11Classes)
    {
        var caseInsensitive = false;
        var dotAll = false;
        var multiLine = false;
        var ignoreWhitespace = false;
        var literal = false;

        foreach (var c in flags)
        {
            switch (c)
            {
                case 'i':
                    caseInsensitive = true;
                    break;
                case 's':
                    dotAll = true;
                    break;
                case 'm':
                    multiLine = true;
                    break;
                case 'x':
                    ignoreWhitespace = true;
                    break;
                case 'q':
                    literal = true;
                    break;
                default:
                    throw XPathException.Of("FORX0001", "Invalid regular expression flags '" + flags + "'");
            }
        }

        var result = literal
            ? RegexTranslator.TranslateLiteral(pattern, caseInsensitive)
            : RegexTranslator.Translate(ignoreWhitespace ? RegexTranslator.StripWhitespace(pattern) : pattern, caseInsensitive, dotAll, multiLine, xsd11Classes);

        NetRegex regex;

        try
        {
            regex = NewNetRegex(result.Pattern);
        }
        catch (ArgumentException ex)
        {
            // Should not happen after validation
            throw XPathException.Of("FORX0002", "Invalid regular expression '" + pattern + "': " + ex.Message);
        }
        catch (InsufficientExecutionStackException)
        {
            throw XPathException.Of("XPDY0130", "The regular expression '" + pattern + "' is too complex");
        }

        // The lookarounds of the anchors of the m flag make .NET backtrack; on an input not ending with a newline those of its
        // multi-line mode are the same, and run in linear time
        NetRegex? multiLineRegex = null;
        if (multiLine && !literal && (regex.Options & RegexOptions.NonBacktracking) == 0)
        {
            try
            {
                var net = RegexTranslator.Translate(ignoreWhitespace ? RegexTranslator.StripWhitespace(pattern) : pattern, caseInsensitive, dotAll, multiLine, xsd11Classes, true);
                multiLineRegex = new NetRegex(net.Pattern, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, MatchTimeout);
            }
            catch (NotSupportedException)
            {
                // A back reference: it backtracks anyway
            }
        }

        return new XPathRegex(regex, multiLineRegex, result.GroupCount, result.GroupParents, result.NetGroups, literal);
    }
}
