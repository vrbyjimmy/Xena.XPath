// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Regex;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>Function family: fn:matches, fn:replace, fn:tokenize, fn:analyze-string.</summary>
public sealed class FnRegex
{
    private const string FnPrefix = "fn";
    /// <summary>The characters with a meaning of their own in a regular expression outside a character class.</summary>
    private const string RegexMetacharacters = "\\^$.|?*+()[]{}";
    private static readonly XdmQName AnyType = new XdmQName(XdmConstants.NsXs, "anyType", "xs");
    private static readonly XdmQName PositiveInteger = new XdmQName(XdmConstants.NsXs, "positiveInteger", "xs");

    private static readonly FnRegex Instance = new FnRegex();

    private FnRegex()
    { }


    private static string OptString(XdmSequence seq)
    {
        return seq.IsEmpty ? "" : ((XdmAtomic)seq[0]).StringValue;
    }


    private static string Flags(List<XdmSequence> args, int index)
    {
        return args.Count > index ? OptString(args[index]) : "";
    }

    /// <summary>
    /// Compile a regular expression (through the cache of XPathRegex)
    /// with the XSD 1.1 character class grammar, unless the static context
    /// explicitly declares XSD 1.0.
    /// </summary>
    private static XPathRegex CompileImpl(DynamicContext ctx, string pattern, string? flags)
    {
        // The XSD 1.1 character class grammar, unless XSD 1.0 was declared
        var staticCtx = ctx.StaticContext;
        return XPathRegex.Compile(pattern, flags, !staticCtx.IsXsdVersionSet || staticCtx.XsdVersion == XsdVersion.V11);
    }

    /// <summary>
    /// Check whether a regular expression matches exactly its own characters and
    /// nothing else (go-xslt ddbdb15), so that a search for the pattern string
    /// gives the same matches as the regular expression: a non-empty pattern
    /// without flags and without a metacharacter (<c>\ ^ $ . | ? * + ( ) [ ]
    /// { }</c>), or any non-empty pattern with exactly the <c>q</c> flag.
    /// Such a pattern is always valid and never matches the empty string. A
    /// pattern with a surrogate is excluded, as a regular expression never matches
    /// half of a surrogate pair.
    /// </summary>
    private static bool IsPlainPattern(string pattern, string flags)
    {
        if (pattern.Length == 0)
            return false;
        var quoted = "q".Equals(flags);
        if (!quoted && flags.Length != 0)
            return false;
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (char.IsSurrogate(c))
                return false;
            if (!quoted && RegexMetacharacters.IndexOf(c, StringComparison.Ordinal) >= 0)
                return false;
        }
        return true;
    }

    /// <summary>
    /// <c>fn:matches($input as xs:string?, $pattern as xs:string[, $flags as
    /// xs:string]) as xs:boolean</c> (F&amp;O 3.1 section 5.6.3):
    /// <c>true</c> if some substring of the input (the empty string for an
    /// empty sequence) matches.
    /// </summary>
    private static XdmSequence MatchesImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var input = OptString(args[0]);
        var pattern = OptString(args[1]);
        var flags = Flags(args, 2);
        // Fast path: a plain pattern matches where its string occurs
        if (IsPlainPattern(pattern, flags))
            return XdmSequence.Of(XdmAtomic.Bool(input.Contains(pattern)));
        var regex = CompileImpl(ctx, pattern, flags);
        return XdmSequence.Of(XdmAtomic.Bool(regex.Matches(ctx, input)));
    }

    /// <summary>
    /// Check a replacement string (FORX0004): a '\' must be followed by '\' or
    /// '$', a '$' by a digit.
    /// </summary>
    private static void CheckReplacement(string replacement)
    {
        var len = replacement.Length;
        for (var i = 0; i < len; ++i)
        {
            var c = replacement[i];
            if (c == '\\')
            {
                if (i + 1 >= len || (replacement[i + 1] != '\\' && replacement[i + 1] != '$'))
                    throw XPathException.Of("FORX0004", "Invalid replacement string '" + replacement + "'");
                i++;
            }
            else
                if (c == '$')
                {
                    if (i + 1 >= len || replacement[i + 1] < '0' || replacement[i + 1] > '9')
                        throw XPathException.Of("FORX0004", "Invalid replacement string '" + replacement + "'");
                }
        }
    }

    /// <summary>
    /// Append the expansion of a replacement string for one match. "$N" takes
    /// the longest digit sequence that names an existing group; a single digit
    /// beyond the group count is replaced by the empty string.
    /// </summary>
    private static void AppendReplacement(StringBuilder sb, string replacement, Matcher matcher, XPathRegex regex)
    {
        var groupCount = regex.GroupCount;
        var len = replacement.Length;
        for (var i = 0; i < len; ++i)
        {
            var c = replacement[i];
            if (c == '\\')
            {
                sb.Append(replacement[i + 1]);
                i++;
            }
            else
                if (c == '$')
                {
                    var end = i + 1;
                    while (end < len && replacement[end] >= '0' && replacement[end] <= '9')
                        end++;
                    var digits = end - i - 1;
                    var group = -1;
                    while (digits > 0)
                    {
                        var digitsText = replacement[(i + 1)..(i + 1 + digits)];
                        if (digitsText.Length <= 9 && int.Parse(digitsText, CultureInfo.InvariantCulture) <= groupCount)
                        {
                            group = int.Parse(digitsText, CultureInfo.InvariantCulture);
                            break;
                        }
                        if (digits == 1)
                            break;
                        digits--;
                    }
                    if (group >= 0)
                    {
                        var groupText = matcher.Group(regex.GetNetGroup(group));
                        if (groupText != null)
                            sb.Append(groupText);
                    }
                    i += digits;
                }
                else
                    sb.Append(c);
        }
    }

    /// <summary>
    /// <c>fn:replace($input as xs:string?, $pattern as xs:string, $replacement
    /// as xs:string[, $flags as xs:string]) as xs:string</c> (F&amp;O 3.1
    /// section 5.6.4): replace every non-overlapping match, from left to right,
    /// by the replacement. With the <c>q</c> flag the replacement is
    /// inserted literally; otherwise it is first checked with
    /// <c>CheckReplacement</c> and then expanded per match with
    /// XPathRegex).
    /// Matching runs under XPathRegex.withStackFallback.
    /// </summary>
    private static XdmSequence ReplaceImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var input = OptString(args[0]);
        var pattern = OptString(args[1]);
        var replacement = OptString(args[2]);
        var flags = Flags(args, 3);
        // Fast path: a plain pattern with a replacement without '$' and '\' (or
        // with the q flag) replaces every occurrence of its string literally
        if (IsPlainPattern(pattern, flags) &&
            ("q".Equals(flags) || (replacement.IndexOf('$') < 0 && replacement.IndexOf('\\') < 0)))
            return XdmSequence.Of(XdmAtomic.String(input.Replace(pattern, replacement)));
        var regex = CompileImpl(ctx, pattern, flags);
        if (!regex.IsLiteral)
            CheckReplacement(replacement);
        if (regex.MatchesEmptyString())
            throw XPathException.Of("FORX0003", "The regular expression '" + pattern + "' matches a zero-length string");
        var result = XPathRegex.WithStackFallback(() =>
        {
            var sb = new StringBuilder(input.Length);
            var matcher = regex.Matcher(ctx, input);
            var pos = 0;
            while (matcher.Find())
            {
                sb.Append(input, pos, matcher.Start() - pos);
                if (regex.IsLiteral)
                    sb.Append(replacement);
                else
                    AppendReplacement(sb, replacement, matcher, regex);
                pos = matcher.End();
            }
            sb.Append(input, pos, input.Length - pos);
            return sb.ToString();
        });
        return XdmSequence.Of(XdmAtomic.String(result));
    }

    /// <summary>
    /// <c>fn:tokenize($input as xs:string?, $pattern as xs:string[, $flags as
    /// xs:string]) as xs:string*</c> (F&amp;O 3.1 section 5.6.5): the
    /// substrings between the matches, in order, including a leading or trailing
    /// empty string where the input starts or ends with a match. An empty input
    /// gives the empty sequence, but only after the expression has been checked.
    /// Matching runs under XPathRegex.withStackFallback.
    /// </summary>
    private static XdmSequence Tokenize(DynamicContext ctx, string input, string pattern, string flags)
    {
        // Fast path: a plain pattern splits at the occurrences of its string
        if (IsPlainPattern(pattern, flags))
        {
            if (input.Length == 0)
                return XdmSequence.Empty;
            var builder = new XdmSequence.Builder();
            var pos = 0;
            int hit;
            while ((hit = input.IndexOf(pattern, pos, StringComparison.Ordinal)) >= 0)
            {
                builder.Add(XdmAtomic.String(input[pos..hit]));
                pos = hit + pattern.Length;
            }
            builder.Add(XdmAtomic.String(input[pos..]));
            return builder.Build();
        }
        var regex = CompileImpl(ctx, pattern, flags);
        if (regex.MatchesEmptyString())
            throw XPathException.Of("FORX0003", "The regular expression '" + pattern + "' matches a zero-length string");
        if (input.Length == 0)
            return XdmSequence.Empty;
        return XPathRegex.WithStackFallback(() =>
        {
            var builder = new XdmSequence.Builder();
            var matcher = regex.Matcher(ctx, input);
            var pos = 0;
            while (matcher.Find())
            {
                builder.Add(XdmAtomic.String(input[pos..matcher.Start()]));
                pos = matcher.End();
            }
            builder.Add(XdmAtomic.String(input[pos..]));
            return builder.Build();
        });
    }

    /// <summary>
    /// The single-argument <c>fn:tokenize($input as xs:string?) as
    /// xs:string*</c>: normalise the whitespace of the input (as
    /// <c>fn:normalize-space</c>) and split it at the single spaces that
    /// remain.
    /// </summary>
    private static XdmSequence Tokenize1(List<XdmSequence> args)
    {
        var input = FnString.NormalizeSpace(OptString(args[0]));
        if (input.Length == 0)
            return XdmSequence.Empty;
        var builder = new XdmSequence.Builder();
        foreach (var token in input.Split(' '))
            builder.Add(XdmAtomic.String(token));
        return builder.Build();
    }


    private static IXdmNode CreateElementImpl(string localName)
    {
        var ret = IXdmNode.CreateElement(new XdmQName(XdmConstants.NsFn, localName, FnPrefix));
        // The result elements are typed by the schema of F&O 3.1 section 5.6.5;
        // their complex types are approximated by xs:anyType
        ret.TypeAnnotation = AnyType;
        return ret;
    }

    /// <summary>
    /// Whether capturing group <c>nGroup</c> is (transitively) nested in
    /// group <c>nCur</c> (0: the whole match).
    /// </summary>
    private static bool IsWithin(XPathRegex regex, int group, int cur)
    {
        if (cur == 0)
            return true;
        var check = group;
        while (check > 0)
        {
            if (check == cur)
                return true;
            check = regex.GetParentGroup(check);
        }
        return false;
    }

    /// <summary>
    /// Fill <c>aParent</c> (capturing group <c>nCur</c>, 0 for the
    /// match) with the input between <c>nFrom</c> and <c>nTo</c>,
    /// wrapping every participating capturing group nested in it into an
    /// fn:group element. Groups are numbered by opening parenthesis, so the groups
    /// nested in <c>nCur</c> follow it directly. Nesting comes from the
    /// pattern, not from the positions. The nesting depth is bounded by the
    /// group nesting limit of the regex translator.
    /// </summary>
    private static int FillGroups(IXdmNode parent, string input, Matcher matcher, XPathRegex regex, int first, int cur, int from, int to)
    {
        var pos = from;
        var next = first;
        var groupCount = regex.GroupCount;
        while (next <= groupCount && IsWithin(regex, next, cur))
        {
            var group = next;
            var start = matcher.Start(regex.GetNetGroup(group));
            var end = matcher.End(regex.GetNetGroup(group));
            if (start < 0 || start < pos || end > to)
            {
                next++;
                continue;
            }
            if (start > pos)
                parent.AppendChild(IXdmNode.CreateText(input[pos..start]));
            var groupNode = CreateElementImpl("group");
            var nr = IXdmNode.CreateAttribute(new XdmQName("", "nr"), group.ToString(CultureInfo.InvariantCulture));
            nr.TypeAnnotation = PositiveInteger;
            groupNode.AddAttribute(nr);
            next = FillGroups(groupNode, input, matcher, regex, next + 1, group, start, end);
            parent.AppendChild(groupNode);
            pos = end;
        }
        if (to > pos)
            parent.AppendChild(IXdmNode.CreateText(input[pos..to]));
        return next;
    }

    /// <summary>
    /// Build the result tree of <c>fn:analyze-string</c>: a document node
    /// whose <c>fn:analyze-string-result</c> element (with the
    /// <c>fn</c> namespace declared) holds, in input order, a
    /// <c>fn:non-match</c> element for each non-empty stretch between
    /// matches and a <c>fn:match</c> element for each match, with the
    /// participating capturing groups as nested <c>fn:group</c> elements
    /// (see
    /// int)).
    /// Document order is assigned once the tree is complete.
    /// </summary>
    private static IXdmNode BuildAnalyzeResult(DynamicContext ctx, string input, XPathRegex regex)
    {
        var doc = IXdmNode.CreateDocument();
        var root = CreateElementImpl("analyze-string-result");
        root.DeclareNamespace(FnPrefix, XdmConstants.NsFn);
        doc.AppendChild(root);
        var matcher = regex.Matcher(ctx, input);
        var pos = 0;
        while (matcher.Find())
        {
            if (matcher.Start() > pos)
            {
                var nonMatch = CreateElementImpl("non-match");
                nonMatch.AppendChild(IXdmNode.CreateText(input[pos..matcher.Start()]));
                root.AppendChild(nonMatch);
            }
            var match = CreateElementImpl("match");
            FillGroups(match, input, matcher, regex, 1, 0, matcher.Start(), matcher.End());
            root.AppendChild(match);
            pos = matcher.End();
        }
        if (pos < input.Length)
        {
            var nonMatch = CreateElementImpl("non-match");
            nonMatch.AppendChild(IXdmNode.CreateText(input[pos..]));
            root.AppendChild(nonMatch);
        }
        doc.AssignDocumentOrder();
        return root;
    }

    /// <summary>
    /// <c>fn:analyze-string($input as xs:string?, $pattern as xs:string[,
    /// $flags as xs:string]) as element(fn:analyze-string-result)</c> (F&amp;O
    /// 3.1 section 5.6.6). An empty input gives a result element without
    /// children. Building runs under XPathRegex.withStackFallback.
    /// </summary>
    private static XdmSequence AnalyzeString(DynamicContext ctx, List<XdmSequence> args)
    {
        var input = OptString(args[0]);
        var pattern = OptString(args[1]);
        var regex = CompileImpl(ctx, pattern, Flags(args, 2));
        if (regex.MatchesEmptyString())
            throw XPathException.Of("FORX0003", "The regular expression '" + pattern + "' matches a zero-length string");

        var root = XPathRegex.WithStackFallback(() => BuildAnalyzeResult(ctx, input, regex));
        return XdmSequence.Of(root);
    }

    /// <summary>
    /// Register <c>fn:matches</c> and <c>fn:replace</c> (with and
    /// without flags), <c>fn:tokenize</c> (arity 1 to 3) and
    /// <c>fn:analyze-string</c> (with and without flags), F&amp;O 3.1
    /// section 5.6.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "matches", "(xs:string?, xs:string) as xs:boolean", FnRegex.MatchesImpl);
        lib.Register(ns, "matches", "(xs:string?, xs:string, xs:string) as xs:boolean", FnRegex.MatchesImpl);
        lib.Register(ns, "replace", "(xs:string?, xs:string, xs:string) as xs:string", FnRegex.ReplaceImpl);
        lib.Register(ns, "replace", "(xs:string?, xs:string, xs:string, xs:string) as xs:string", FnRegex.ReplaceImpl);
        lib.Register(ns, "tokenize", "(xs:string?) as xs:string*", (ctx, args) => Tokenize1(args));
        lib.Register(ns, "tokenize", "(xs:string?, xs:string) as xs:string*", (ctx, args) => Tokenize(ctx, OptString(args[0]), OptString(args[1]), ""));
        lib.Register(ns, "tokenize", "(xs:string?, xs:string, xs:string) as xs:string*", (ctx, args) => Tokenize(ctx, OptString(args[0]), OptString(args[1]), OptString(args[2])));
        lib.Register(ns, "analyze-string", "(xs:string?, xs:string) as element(fn:analyze-string-result)", FnRegex.AnalyzeString);
        lib.Register(ns, "analyze-string", "(xs:string?, xs:string, xs:string) as element(fn:analyze-string-result)", FnRegex.AnalyzeString);
    }
}
