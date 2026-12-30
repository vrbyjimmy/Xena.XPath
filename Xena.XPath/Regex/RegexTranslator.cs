// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Xdm;

namespace Xena.XPath.Regex;

/// <summary>
/// Validates an XPath 3.1 regular expression (F&amp;O 3.1 section 5.6.1, based on
/// XML Schema Part 2 Appendix F) and translates it into the syntax of
/// java.util.regex.Pattern. Everything the XSD grammar forbids but Java
/// would accept is rejected with FORX0002. The translation never relies on Java
/// flags: character classes are emitted with explicit code point ranges and
/// Unicode general categories, the 'i' flag is applied by expanding literal
/// characters and ranges to their case variants, and the anchors are emitted
/// with the exact F&amp;O meaning (also under the 'm' flag).
/// </summary>
sealed class RegexTranslator
{
    /// <summary>Maximum nesting of parenthesised groups and character classes</summary>
    internal const int MaxNesting = 1_000;

    /// <summary>XML 1.0 (5th edition) NameStartChar as ranges, including the colon</summary>
    private static readonly int[] NameStart = GetNameStartRanges();
    /// <summary>The characters a NameChar may have beyond a NameStartChar</summary>
    private static readonly int[] NameExtra = XmlNames.NameCharExtraRanges;

    /// <summary>The whitespace of <c>\\s</c>.</summary>
    private static readonly CodePointSet XmlSpace = CodePointSet.Of(0x20, 0x20, 0x9, 0x9, 0xA, 0xA, 0xD, 0xD);

    /// <summary>The result of a translation.</summary>
    internal sealed record Result(string Pattern, int GroupCount, int[] GroupParents, int[] NetGroups)
    { }

    /// <summary>A parsed character class expression.</summary>
    private sealed class CharClass
    {
        internal bool negated;
        // Literal characters and ranges as pairs - affected by the 'i' flag
        internal readonly List<int[]> ranges = new();
        // The code points of the escapes - not affected by the 'i' flag
        internal CodePointSet escapes = CodePointSet.Empty;
        internal CharClass? subtraction;
    }

    private readonly string pattern;
    private readonly int[] cp;
    private readonly bool caseInsensitive;
    private readonly bool dotAll;
    private readonly bool multiLine;

    // The anchors of the m flag as those of .NET's multi-line mode (no lookaround): exact on an input that does not end with a newline
    private bool netMultiLineAnchors;
    private readonly bool xsd11Classes;
    private readonly StringBuilder sb = new StringBuilder();
    private int pos;
    private readonly int totalGroups;
    private int groups;
    private readonly List<int> parents = new List<int>();
    private readonly BitSet closed = new BitSet();
    // The groups a back-reference refers to
    private readonly BitSet referenced = new BitSet();
    // Groups that get an empty marker group after them (see _parseBackReference)
    private readonly BitSet withMarker;
    private int netGroupsCount;
    private readonly List<int> netGroups = new List<int>();
    private readonly List<int> markerGroups = new List<int>();

    /// <summary>
    /// Prepare one translation pass: the pattern is split into code points and
    /// its capturing groups are counted up front (needed to decide how many
    /// digits a back-reference takes). The lists indexed by XPath group number
    /// get their entry 0 for the whole match.
    /// </summary>
    private RegexTranslator(string pattern, bool caseInsensitive, bool dotAll, bool multiLine, bool xsd11Classes, BitSet withMarker)
    {
        this.pattern = pattern;
        this.cp = Arith.GetCodePoints(pattern);
        this.caseInsensitive = caseInsensitive;
        this.dotAll = dotAll;
        this.multiLine = multiLine;
        this.xsd11Classes = xsd11Classes;
        this.totalGroups = CountGroups(this.cp);
        this.withMarker = withMarker;
        this.parents.Add(0);
        this.netGroups.Add(0);
        this.markerGroups.Add(0);
    }


    private static int[] GetNameStartRanges()
    {
        var nCNameStart = XmlNames.NCNameStartRanges;
        var ret = new int[nCNameStart.Length + 2];
        ret[0] = ':';
        ret[1] = ':';
        Array.Copy(nCNameStart, 0, ret, 2, nCNameStart.Length);
        return ret;
    }

    /// <summary>
    /// Count the capturing groups: every '(' that is not escaped, not inside a
    /// character class and not followed by '?'.
    /// </summary>
    private static int CountGroups(int[] cp)
    {
        var ret = 0;
        var classDepth = 0;
        for (var i = 0; i < cp.Length; ++i)
        {
            var c = cp[i];
            if (c == '\\')
                i++;
            else
                if (c == '[')
                    classDepth++;
                else
                    if (c == ']')
                    {
                        if (classDepth > 0)
                            classDepth--;
                    }
                    else
                        if (c == '(' && classDepth == 0 && !(i + 1 < cp.Length && cp[i + 1] == '?'))
                            ret++;
        }
        return ret;
    }


    private XPathException Error(string message)
    {
        return XPathException.Of("FORX0002", "Invalid regular expression '" + this.pattern + "': " + message);
    }

    /// <summary>Add the case variants of all characters of the passed ranges ('i' flag).</summary>
    private static List<int[]> AddCaseVariants(List<int[]> ranges)
    {
        var ret = new List<int[]>(ranges);
        foreach (var range in ranges)
            for (var c = range[0]; c <= range[1]; ++c)
                foreach (var v in CaseVariants.GetVariants(c))
                    if (v < range[0] || v > range[1])
                        ret.Add(new int[] { v, v });
        return ret;
    }

    /// <summary>Gets the code points of a general category or of its complement.</summary>
    private static CodePointSet GetCategory(string name, bool negated)
    {
        var set = CodePointSet.GetCategory(name) ?? CodePointSet.Empty;
        return negated ? set.Complement() : set;
    }

    /// <summary>Gets the code points of a character class: its characters and escapes, negated, less the subtraction.</summary>
    private CodePointSet ToSet(CharClass @class)
    {
        var ret = CodePointSet.Of(this.caseInsensitive ? AddCaseVariants(@class.ranges) : @class.ranges).Union(@class.escapes);
        if (@class.negated)
            ret = ret.Complement();
        if (@class.subtraction != null)
            ret = ret.Subtract(this.ToSet(@class.subtraction));
        return ret;
    }

    /// <summary>
    /// Parse the name of a <c>\p{...}</c> escape at the current position
    /// (just after the 'p' or 'P') and append its Java class syntax.
    /// </summary>
    private CodePointSet ParseProperty(bool negated)
    {
        if (this.pos >= this.cp.Length || this.cp[this.pos] != '{')
            throw Error("\\" + (negated ? 'P' : 'p') + " requires a {...} property");
        var start = this.pos + 1;
        var end = start;
        while (end < this.cp.Length && this.cp[end] != '}')
            end++;
        if (end >= this.cp.Length)
            throw Error("unclosed \\p{...}");
        var name = Arith.FromCodePoints(this.cp, start, end - start);
        this.pos = end + 1;
        if (name.StartsWith("Is", StringComparison.Ordinal))
        {
            var block = name[2..];
            if (block.Length == 0)
                throw Error("\\p{Is}: missing block name");
            for (var i = 0; i < block.Length; ++i)
            {
                var c = block[i];
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-'))
                    throw Error("\\p{" + name + "}: invalid block name");
            }
            var ranges = UnicodeBlocks.GetBlockRanges(block);
            if (ranges == null)
                throw Error("\\p{" + name + "}: unknown Unicode block");
            // A surrogate block contains no character
            var set = CodePointSet.Of(ranges);
            return negated ? set.Complement() : set;
        }
        if (!UnicodeCategories.IsCategory(name))
            throw Error("\\p{" + name + "}: unknown category");
        return GetCategory(name, negated);
    }

    private static int GetSingleCharEscape(int c)
    {
        switch (c)
        {
            case 'n':
                return '\n';
            case 'r':
                return '\r';
            case 't':
                return '\t';
            case '\\':
            case '|':
            case '.':
            case '?':
            case '*':
            case '+':
            case '(':
            case ')':
            case '{':
            case '}':
            case '-':
            case '[':
            case ']':
            case '^':
            case '$':
                return c;
            default:
                return -1;
        }
    }

    /// <summary>
    /// Gets the code points of a multi-character escape (\s, \d, \w, \i, \c and their complements), <c>null</c> if the character
    /// names none.
    /// </summary>
    private static CodePointSet? GetMultiCharEscape(int c)
    {
        switch (c)
        {
            case 's':
                return XmlSpace;
            case 'S':
                return XmlSpace.Complement();
            case 'd':
                return GetCategory("Nd", false);
            case 'D':
                return GetCategory("Nd", true);
            case 'w':
                return GetCategory("P", false).Union(GetCategory("Z", false)).Union(GetCategory("C", false)).Complement();
            case 'W':
                return GetCategory("P", false).Union(GetCategory("Z", false)).Union(GetCategory("C", false));
            case 'i':
                return CodePointSet.Of(NameStart);
            case 'I':
                return CodePointSet.Of(NameStart).Complement();
            case 'c':
                return CodePointSet.Of(NameStart).Union(CodePointSet.Of(NameExtra));
            case 'C':
                return CodePointSet.Of(NameStart).Union(CodePointSet.Of(NameExtra)).Complement();
            default:
                return null;
        }
    }

    /// <summary>
    /// Parse one atom of a character class at the current position: a character
    /// or an escape.
    /// </summary>
    private int ParseClassAtom(CharClass @class)
    {
        var c = this.cp[this.pos];
        if (c != '\\')
        {
            this.pos++;
            return c;
        }
        if (this.pos + 1 >= this.cp.Length)
            throw Error("trailing backslash");
        var n = this.cp[this.pos + 1];
        this.pos += 2;
        var single = GetSingleCharEscape(n);
        if (single >= 0)
            return single;
        if (n == 'p' || n == 'P')
        {
            @class.escapes = @class.escapes.Union(ParseProperty(n == 'P'));
            return -1;
        }
        var multi = GetMultiCharEscape(n);
        if (multi != null)
        {
            @class.escapes = @class.escapes.Union(multi);
            return -1;
        }
        if (n >= '0' && n <= '9')
            throw Error("back-references are not allowed in a character class");
        throw Error("\\" + JavaCharacter.ToString(n) + " is not a valid escape");
    }

    /// <summary>
    /// Parse a character class expression; the current position is at its '['.
    /// By default the XSD 1.0 character group grammar applies, which F&amp;O 3.1
    /// references: a '-' directly after a range is only allowed as the last
    /// character of the class or before a subtraction ("[a-c-1-4]" and "[0-9-.]"
    /// are invalid). The XSD 1.1 grammar reads such a '-' as a literal.
    /// </summary>
    private CharClass ParseClass(int depth)
    {
        if (depth > MaxNesting)
            throw XPathException.Of("XPDY0130", "Character class subtraction is nested too deeply");
        var ret = new CharClass();
        this.pos++;
        if (this.pos < this.cp.Length && this.cp[this.pos] == '^')
        {
            ret.negated = true;
            this.pos++;
        }
        var first = true;
        var prevRange = false;
        while (true)
        {
            if (this.pos >= this.cp.Length)
                throw Error("unclosed character class");
            var c = this.cp[this.pos];
            if (c == ']')
            {
                if (first)
                    throw Error("empty character class");
                this.pos++;
                return ret;
            }
            if (c == '[')
                throw Error("unescaped '[' in a character class");
            if (c == '-')
            {
                if (this.pos + 1 < this.cp.Length && this.cp[this.pos + 1] == '[')
                {
                    // Class subtraction - must be the last part
                    if (first)
                        throw Error("class subtraction requires a non-empty base");
                    this.pos++;
                    ret.subtraction = ParseClass(depth + 1);
                    if (this.pos >= this.cp.Length || this.cp[this.pos] != ']')
                        throw Error("class subtraction must be the last part of a character class");
                    this.pos++;
                    return ret;
                }
                // A literal '-'
                if (!this.xsd11Classes && prevRange)
                {
                    var trailing = this.pos + 1 < this.cp.Length && this.cp[this.pos + 1] == ']';
                    var beforeSubtraction = this.pos + 2 < this.cp.Length &&
                        this.cp[this.pos + 1] == '-' &&
                        this.cp[this.pos + 2] == '[';
                    if (!trailing && !beforeSubtraction)
                        throw Error("'-' directly after a range");
                }
                // It may not be the left endpoint of a range
                if (this.pos + 2 < this.cp.Length &&
                    this.cp[this.pos + 1] == '-' &&
                    this.cp[this.pos + 2] != '[' &&
                    this.cp[this.pos + 2] != ']')
                    throw Error("unescaped '-' as range endpoint");
                ret.ranges.Add(new int[] { '-', '-' });
                this.pos++;
                first = false;
                prevRange = false;
                continue;
            }
            var low = ParseClassAtom(ret);
            first = false;
            if (this.pos < this.cp.Length &&
                this.cp[this.pos] == '-' &&
                !(this.pos + 1 < this.cp.Length && (this.cp[this.pos + 1] == '[' || this.cp[this.pos + 1] == ']')))
            {
                // A range
                if (this.pos + 1 >= this.cp.Length)
                    throw Error("unclosed character class");
                if (this.cp[this.pos + 1] == '-')
                    throw Error("unescaped '-' as range endpoint");
                this.pos++;
                var high = ParseClassAtom(ret);
                if (low < 0 || high < 0)
                    throw Error("a multi-character escape cannot be a range endpoint");
                if (low > high)
                    throw Error("reversed character range");
                ret.ranges.Add(new int[] { low, high });
                prevRange = true;
                continue;
            }
            prevRange = false;
            if (low >= 0)
                ret.ranges.Add(new int[] { low, low });
        }
    }

    /// <summary>Emit a literal character outside a class.</summary>
    private void EmitLiteral(int c)
    {
        if (this.caseInsensitive)
        {
            var variants = CaseVariants.GetVariants(c);
            if (variants.Length > 1)
            {
                var pairs = new int[variants.Length * 2];
                for (var i = 0; i < variants.Length; i++)
                {
                    pairs[i * 2] = variants[i];
                    pairs[(i * 2) + 1] = variants[i];
                }

                this.sb.Append(CodePointSet.Of(pairs).ToPattern());
                return;
            }
        }
        if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
            this.sb.Append((char)c);
        else
            CodePointSet.AppendLiteral(this.sb, c);
    }

    private static bool IsDigits(string s)
    {
        if (s.Length == 0)
            return false;
        for (var i = 0; i < s.Length; ++i)
            if (s[i] < '0' || s[i] > '9')
                return false;
        return true;
    }


    private static string StripZeros(string s)
    {
        var i = 0;
        while (i < s.Length - 1 && s[i] == '0')
            i++;
        return s[i..];
    }

    /// <summary>
    /// Java counts repetitions in an int; a count that does not fit can never be
    /// reached by a Java string anyway.
    /// </summary>
    private static string Clamp(string digits)
    {
        var max = Convert.ToString(int.MaxValue - 1, CultureInfo.InvariantCulture);
        if (digits.Length > max.Length ||
            (digits.Length == max.Length && string.CompareOrdinal(digits, max) > 0))
            return max;
        return digits;
    }

    /// <summary>Parse a quantifier body after '{' up to and including '}'.</summary>
    private void ParseBraces()
    {
        var start = this.pos + 1;
        var end = start;
        while (end < this.cp.Length && this.cp[end] != '}')
            end++;
        if (end >= this.cp.Length)
            throw Error("unescaped '{'");
        var body = Arith.FromCodePoints(this.cp, start, end - start);
        var comma = body.IndexOf(',');
        var min = comma < 0 ? body : body[0..comma];
        var max = comma < 0 ? null : body[(comma + 1)..];
        if (!IsDigits(min) || (max != null && max.Length != 0 && !IsDigits(max)))
            throw Error("malformed quantifier {" + body + "}");
        var minNorm = StripZeros(min);
        if (max != null && max.Length != 0)
        {
            var maxNorm = StripZeros(max);
            if (minNorm.Length > maxNorm.Length ||
                (minNorm.Length == maxNorm.Length && string.CompareOrdinal(minNorm, maxNorm) > 0))
                throw Error("quantifier minimum exceeds maximum");
        }
        this.sb.Append('{').Append(Clamp(minNorm));
        if (max != null)
        {
            this.sb.Append(',');
            if (max.Length != 0)
                this.sb.Append(Clamp(StripZeros(max)));
        }
        this.sb.Append('}');
        this.pos = end + 1;
    }

    /// <summary>Parse a back-reference; the current position is at the first digit.</summary>
    private void ParseBackReference()
    {
        var end = this.pos;
        while (end < this.cp.Length && this.cp[end] >= '0' && this.cp[end] <= '9')
            end++;
        // The longest digit sequence that names an existing group
        var len = end - this.pos;
        var group = -1;
        while (len > 0)
        {
            var digits = Arith.FromCodePoints(this.cp, this.pos, len);
            if (digits.Length <= 9)
            {
                var n = int.Parse(digits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                // A further digit joins the reference only if the group's opening
                // parenthesis precedes it (F&O 3.1 section 5.6.1.4)
                if (n <= this.totalGroups && (len == 1 || n <= this.groups))
                {
                    group = n;
                    break;
                }
            }
            if (len == 1)
                break;
            len--;
        }
        if (group < 1)
            throw Error("back-reference to a non-existing group");
        if (!this.closed.Get(group))
            throw Error("back-reference \\" + group + " to a group that is not closed before it");
        this.pos += len;
        this.referenced.Set(group);
        var netGroup = this.netGroups[group];
        var marker = this.markerGroups[group];
        if (marker > 0)
        {
            // A back-reference to a group that did not take part in the match
            // matches the empty string (F&O 3.1 section 5.6.1), whereas.NET fails.
            // The empty marker group after the group is set exactly when the group
            // is, so "(?!\marker)" tests for a group that is not set.
            this.sb.Append("(?:")
                      .Append(this.caseInsensitive ? "(?i:\\" : "(?:\\")
                      .Append(netGroup)
                      .Append(")|(?!\\")
                      .Append(marker)
                      .Append("))");
        }
        else
            this.sb.Append(this.caseInsensitive ? "(?i:\\" : "(?:\\").Append(netGroup).Append(')');
    }

    /// <summary>
    /// One pass over the whole pattern: validate it against the XPath regular
    /// expression grammar and append the.NET translation to <c>m_aSB</c>.
    /// <ul>
    /// <li>Escapes: <c>\1</c>-<c>\9</c> start a back-reference;
    /// a single character escape is a literal; <c>\p</c>/<c>\P</c>
    /// and the multi-character escapes become a bracketed Java class (an empty
    /// block class matches nothing); <c>\0</c> and every other escape are
    /// rejected.</li>
    /// <li>Quantifiers <c>*</c>, <c>+</c>, <c>?</c> and
    /// <c>{...}</c> need a preceding atom and may not follow another
    /// quantifier, except one <c>?</c> that makes it reluctant.</li>
    /// <li>Groups: only <c>(...)</c> and <c>(?:...)</c> are allowed.
    /// Every capturing group records the enclosing capturing group and its Java
    /// group number; a group of <c>m_aWithMarker</c> is emitted as
    /// <c>(?:(...)())</c>, and the empty group is recorded as its
    /// marker.</li>
    /// <li><c>.</c> matches any character except #xA and #xD (all with
    /// the 's' flag); <c>^</c> and <c>$</c> get the F&amp;O meaning
    /// at the string start and end, with the 'm' flag also around newlines.</li>
    /// <li>Every other character is a literal, expanded to its case variants
    /// with the 'i' flag.</li>
    /// </ul>
    /// Nesting deeper than <c>MaxNesting</c> groups is XPDY0130.
    /// </summary>
    private Result TranslateImpl()
    {
        // Stack of open groups: the capturing group number, or 0 for (?:...)
        var open = new List<int>();
        var prevAtom = false;
        var prevQuant = false;
        while (this.pos < this.cp.Length)
        {
            var c = this.cp[this.pos];
            switch (c)
            {
                case '\\':
                    {
                        if (this.pos + 1 >= this.cp.Length)
                            throw Error("trailing backslash");
                        var n = this.cp[this.pos + 1];
                        if (n >= '1' && n <= '9')
                        {
                            this.pos++;
                            ParseBackReference();
                        }
                        else
                        {
                            this.pos += 2;
                            var single = GetSingleCharEscape(n);
                            if (single >= 0)
                                EmitLiteral(single);
                            else
                                if (n == 'p' || n == 'P')
                                    this.sb.Append(ParseProperty(n == 'P').ToPattern());
                                else
                                {
                                    var multi = GetMultiCharEscape(n);
                                    if (multi == null)
                                    {
                                        if (n == '0')
                                            throw Error("\\0 is not a valid escape");
                                        throw Error("\\" + JavaCharacter.ToString(n) + " is not a valid escape");
                                    }
                                    this.sb.Append(multi.ToPattern());
                                }
                        }
                        prevAtom = true;
                        prevQuant = false;
                        break;
                    }
                case '[':
                    this.sb.Append(this.ToSet(ParseClass(0)).ToPattern());
                    prevAtom = true;
                    prevQuant = false;
                    break;
                case ']':
                    throw Error("unescaped ']' outside a character class");
                case '}':
                    throw Error("unescaped '}'");
                case '*':
                case '+':
                    if (prevQuant)
                        throw Error("double quantifier");
                    if (!prevAtom)
                        throw Error("quantifier with no preceding atom");
                    this.sb.AppendCodePoint(c);
                    this.pos++;
                    prevQuant = true;
                    break;
                case '?':
                    if (prevQuant)
                    {
                        // Reluctant quantifier; the piece is complete
                        this.sb.Append('?');
                        this.pos++;
                        prevQuant = false;
                        prevAtom = false;
                        break;
                    }
                    if (!prevAtom)
                        throw Error("quantifier with no preceding atom");
                    this.sb.Append('?');
                    this.pos++;
                    prevQuant = true;
                    break;
                case '{':
                    if (prevQuant)
                        throw Error("double quantifier");
                    if (!prevAtom)
                        throw Error("quantifier with no preceding atom");
                    ParseBraces();
                    prevQuant = true;
                    break;
                case '(':
                    {
                        if (open.Count >= MaxNesting)
                            throw XPathException.Of("XPDY0130", "Regular expression groups are nested too deeply");
                        if (this.pos + 1 < this.cp.Length && this.cp[this.pos + 1] == '?')
                        {
                            if (this.pos + 2 < this.cp.Length && this.cp[this.pos + 2] == ':')
                            {
                                open.Add(0);
                                this.sb.Append("(?:");
                                this.pos += 3;
                            }
                            else
                                throw Error("(?...) group syntax other than (?:...) is not allowed");
                        }
                        else
                        {
                            var enclosing = 0;
                            for (var i = open.Count - 1; i >= 0; --i)
                                if (open[i] != 0)
                                {
                                    enclosing = open[i];
                                    break;
                                }
                            this.groups++;
                            this.parents.Add(enclosing);
                            open.Add(this.groups);
                            if (this.withMarker.Get(this.groups))
                                this.sb.Append("(?:");
                            this.sb.Append('(');
                            this.netGroupsCount++;
                            this.netGroups.Add(this.netGroupsCount);
                            this.markerGroups.Add(0);
                            this.pos++;
                        }
                        prevAtom = false;
                        prevQuant = false;
                        break;
                    }
                case ')':
                    {
                        if (open.Count == 0)
                            throw Error("unbalanced ')'");
                        var group = open.RemoveLast();
                        if (group > 0)
                            this.closed.Set(group);
                        this.sb.Append(')');
                        if (group > 0 && this.withMarker.Get(group))
                        {
                            this.sb.Append("())");
                            this.netGroupsCount++;
                            this.markerGroups[group] = this.netGroupsCount;
                        }
                        this.pos++;
                        prevAtom = true;
                        prevQuant = false;
                        break;
                    }
                case '|':
                    this.sb.Append('|');
                    this.pos++;
                    prevAtom = false;
                    prevQuant = false;
                    break;
                case '.':
                    this.sb.Append((this.dotAll ? CodePointSet.All : CodePointSet.Of('\n', '\n', '\r', '\r').Complement()).ToPattern());
                    this.pos++;
                    prevAtom = true;
                    prevQuant = false;
                    break;
                case '^':
                    // F&O: with 'm', also after a newline that is not the last character
                    this.sb.Append(!this.multiLine ? "(?:\\A)" : this.netMultiLineAnchors ? "(?m:^)" : "(?:\\A|(?<=\\n)(?!\\z))");
                    this.pos++;
                    prevAtom = true;
                    prevQuant = false;
                    break;
                case '$':
                    // F&O: with 'm', before every newline, and at the end only if the
                    // string does not end with a newline
                    this.sb.Append(!this.multiLine ? "(?:\\z)" : this.netMultiLineAnchors ? "(?m:$)" : "(?:(?=\\n)|\\z(?<!\\n))");
                    this.pos++;
                    prevAtom = true;
                    prevQuant = false;
                    break;
                default:
                    EmitLiteral(c);
                    this.pos++;
                    prevAtom = true;
                    prevQuant = false;
                    break;
            }
        }
        if (open.Count != 0)
            throw Error("unterminated group");
        return new Result(this.sb.ToString(), this.groups, this.parents.ToArray(), this.netGroups.ToArray());
    }

    /// <summary>
    /// Remove the whitespace the 'x' flag ignores: #x9, #xA, #xD and #x20 outside
    /// character classes. This is a textual pass: F&amp;O's own example turns
    /// <c>hello\ sworld</c> into <c>hello\sworld</c>, so a backslash
    /// does not protect a following whitespace character.
    /// </summary>
    internal static string StripWhitespace(string pattern)
    {
        var sb = new StringBuilder(pattern.Length);
        var inClass = false;
        var escaped = false;
        for (var i = 0; i < pattern.Length; ++i)
        {
            var c = pattern[i];
            var ws = c == ' ' || c == '\t' || c == '\n' || c == '\r';
            if (escaped)
            {
                escaped = false;
                if (!inClass && ws)
                    continue;
                sb.Append(c);
                continue;
            }
            if (c == '\\')
            {
                escaped = true;
                sb.Append(c);
                continue;
            }
            if (c == '[')
                inClass = true;
            else
                if (c == ']')
                    inClass = false;
            if (!inClass && ws)
                continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Validate and translate an XPath regular expression. If the pattern
    /// contains back-references, it is translated a second time with an empty
    /// marker group after each referenced group, so that a back-reference to a
    /// group that did not take part in the match matches the empty string
    /// (F&amp;O 3.1 section 5.6.1) instead of failing as in .NET. If a category
    /// class needed a correction to Unicode 15.0, the last pass is repeated with
    /// the built-in classes for Result.builtInJavaPattern().
    /// </summary>
    internal static Result Translate(string pattern, bool caseInsensitive, bool dotAll, bool multiLine, bool xsd11Classes, bool netMultiLineAnchors = false)
    {
        var last = new RegexTranslator(pattern, caseInsensitive, dotAll, multiLine, xsd11Classes, new BitSet()) { netMultiLineAnchors = netMultiLineAnchors };
        var ret = last.TranslateImpl();
        if (!last.referenced.IsEmpty())
        {
            // Again, with marker groups after the groups that are referenced
            last = new RegexTranslator(pattern, caseInsensitive, dotAll, multiLine, xsd11Classes, last.referenced) { netMultiLineAnchors = netMultiLineAnchors };
            ret = last.TranslateImpl();
        }
        return ret;
    }

    /// <summary>Translate a string to be matched literally ('q' flag).</summary>
    internal static Result TranslateLiteral(string literal, bool caseInsensitive)
    {
        var translator = new RegexTranslator("", caseInsensitive, false, false, false, new BitSet());
        Arith.IterateCodePoints(literal, translator.EmitLiteral);
        return new Result(translator.sb.ToString(), 0, new int[] { 0 }, new int[] { 0 });
    }
}
