// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text.RegularExpressions;
using NetRegex = System.Text.RegularExpressions.Regex;

namespace Xena.XPath.Regex;

/// <summary>The matches of an expression in an input, one after another (the part of <c>java.util.regex.Matcher</c> phoxtrot uses).</summary>
public sealed class Matcher
{
    private readonly string input;
    private NetRegex regex;
    private NetRegex? fallback;
    private LongInputRegex? longInput;
    private Match? match;

    internal Matcher(NetRegex regex, string input, NetRegex? fallback = null, LongInputRegex? longInput = null)
    {
        this.regex = regex;
        this.input = input;
        this.fallback = fallback;
        this.longInput = longInput;
    }

    /// <summary>Finds the next match.</summary>
    /// <returns>Whether there is one.</returns>
    public bool Find()
    {
        var previous = this.match;
        try
        {
            this.match = previous == null ? this.regex.Match(this.input) : previous.NextMatch();
        }
        catch (RegexMatchTimeoutException) when (this.fallback != null)
        {
            // the search after an empty match starts one further, as NextMatch does
            this.SwitchToFallback();
            var start = previous == null ? 0 : Math.Min(this.input.Length, previous.Index + Math.Max(1, previous.Length));
            this.match = this.regex.Match(this.input, start);
        }

        return this.match.Success;
    }

    /// <summary>Goes on with the expression without backtracking, after the backtracking one ran too long.</summary>
    private void SwitchToFallback()
    {
        this.regex = this.fallback!;
        this.fallback = null;
        this.longInput?.GaveUp = true;
        this.longInput = null;
    }

    /// <summary>Finds the next match that starts at or after an index (the matcher is reset first, as <c>find(int)</c> of Java).</summary>
    /// <param name="start">The index of the input to search from.</param>
    /// <returns>Whether there is one.</returns>
    public bool Find(int start)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, this.input.Length);
        try
        {
            this.match = this.regex.Match(this.input, start);
        }
        catch (RegexMatchTimeoutException) when (this.fallback != null)
        {
            this.SwitchToFallback();
            this.match = this.regex.Match(this.input, start);
        }

        return this.match.Success;
    }

    /// <summary>Gets where a group of the current match starts, -1 if it took no part.</summary>
    /// <param name="group">The group of .NET, 0 for the whole match.</param>
    /// <returns>The index.</returns>
    public int Start(int group = 0)
    {
        var g = this.Current.Groups[group];
        return g.Success ? g.Index : -1;
    }

    /// <summary>Gets where a group of the current match ends, -1 if it took no part.</summary>
    /// <param name="group">The group of .NET, 0 for the whole match.</param>
    /// <returns>The index after its end.</returns>
    public int End(int group = 0)
    {
        var g = this.Current.Groups[group];
        return g.Success ? g.Index + g.Length : -1;
    }

    /// <summary>Gets the text of a group of the current match, <c>null</c> if it took no part.</summary>
    /// <param name="group">The group of .NET, 0 for the whole match.</param>
    /// <returns>The text.</returns>
    public string? Group(int group = 0)
    {
        var g = this.Current.Groups[group];
        return g.Success ? g.Value : null;
    }

    private Match Current => this.match is { Success: true } m ? m : throw new InvalidOperationException("No match");
}
