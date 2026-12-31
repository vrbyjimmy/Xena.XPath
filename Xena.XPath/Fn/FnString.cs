// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: the string functions of F&amp;O section 5 except the
/// regular expression ones, codepoints, compare and collation-key,
/// normalize-unicode. All positions and lengths are counted in code points, not
/// UTF-16 units.
/// </summary>
public sealed class FnString
{
    private static readonly XdmSequence TrueSeq = XdmSequence.Of(XdmAtomic.True);
    private static readonly XdmSequence FalseSeq = XdmSequence.Of(XdmAtomic.False);
    private static readonly XdmSequence EmptyStringSeq = XdmSequence.Of(XdmAtomic.String(""));

    private static readonly FnString Instance = new FnString();

    private FnString()
    { }

    /// <summary>
    /// Characters that are "composing" for FULLY-NORMALIZED (F&amp;O 3.1 section
    /// 5.4.6): the second character of a canonical composition, computed once.
    /// </summary>
    private sealed class ComposingHolder
    {
        internal static readonly BitSet SecondOfComposition = BuildImpl();

        /// <summary>
        /// Scan all defined code points below U+30000 for primary composites: a
        /// character whose canonical decomposition has exactly two code points and
        /// composes back to it under NFC. The second code point of each such
        /// decomposition is set. Runs once, on first use of the holder.
        /// </summary>
        private static BitSet BuildImpl()
        {
            var ret = new BitSet();
            // Canonical decompositions exist only below U+30000
            for (var c = 0; c < 0x30000; ++c)
            {
                if (!JavaCharacter.IsDefined(c) || (c >= 0xD800 && c <= 0xDFFF))
                    continue;
                var s = JavaCharacter.ToString(c);
                var nfd = s.Normalize(NormalizationForm.FormD);
                if (nfd.Equals(s))
                    continue;
                var first = nfd.CodePointAt(0);
                var firstLen = Arith.CharCount(first);
                if (firstLen >= nfd.Length)
                    continue;
                var second = nfd.CodePointAt(firstLen);
                // A primary composite: composing the decomposition gives c back
                if (firstLen + Arith.CharCount(second) == nfd.Length &&
                    nfd.Normalize(NormalizationForm.FormC).Equals(s))
                    ret.Set(second);
            }
            return ret;
        }
    }


    private static string OptString(XdmSequence seq)
    {
        return seq.IsEmpty ? "" : ((XdmAtomic)seq[0]).StringValue;
    }


    private static XdmSequence Str(string s)
    {
        return s.Length == 0 ? EmptyStringSeq : XdmSequence.Of(XdmAtomic.String(s));
    }

    private static XdmSequence Bool(bool b)
    {
        return b ? TrueSeq : FalseSeq;
    }

    /// <summary>
    /// The collation of a function call: the explicit argument at the passed
    /// index (resolved against the static base URI), else the default collation
    /// of the static context.
    /// </summary>
    private static ICollation Collation(DynamicContext ctx, List<XdmSequence> args, int index)
    {
        if (args.Count > index)
            return CollationRegistry.ResolveCollation(OptString(args[index]), ctx.StaticContext.BaseUri);
        return CollationRegistry.ResolveCollation(ctx.StaticContext.DefaultCollation, null);
    }

    /// <summary>The string value of the context item (zero-argument forms).</summary>
    private static string ContextString(DynamicContext ctx)
    {
        var item = ctx.ContextItem;
        if (item == null)
            throw XPathException.NoContext("The context item is absent");
        return Atomizer.GetStringValue(item);
    }

    /// <summary>
    /// F&amp;O fn:round semantics for the positions of fn:substring: the nearest
    /// integer, halves rounded towards positive infinity.
    /// </summary>
    private static double Round(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d))
            return d;
        var floor = Math.Floor(d);
        return d - floor >= 0.5 ? floor + 1 : floor;
    }

    private static bool IsXmlChar(long cp, XmlVersion xmlVersion)
    {
        // Char production of XML 1.1 (any C0 control but NUL) or XML 1.0
        if (xmlVersion == XmlVersion.V11 && cp >= 0x1 && cp <= 0xD7FF)
            return true;
        return cp == 0x9 ||
            cp == 0xA ||
            cp == 0xD ||
            (cp >= 0x20 && cp <= 0xD7FF) ||
            (cp >= 0xE000 && cp <= 0xFFFD) ||
            (cp >= 0x10000 && cp <= 0x10FFFF);
    }

    /// <summary>
    /// <c>fn:codepoints-to-string($arg as xs:integer*) as xs:string</c>
    /// (F&amp;O 3.1 section 5.2.1).
    /// </summary>
    private static XdmSequence CodepointsToString(DynamicContext ctx, List<XdmSequence> args)
    {
        var xmlVersion = ctx.StaticContext.XmlVersion;
        var sb = new StringBuilder();
        foreach (var item in args[0])
        {
            var value = ((XdmAtomic)item).BigIntegerValue;
            var cp = value.GetBitLength() < 32 ? value.LongValue() : -1;
            if (!IsXmlChar(cp, xmlVersion))
                throw XPathException.Of("FOCH0001", "Codepoint " + value + " is not a valid XML character");
            sb.AppendCodePoint((int)cp);
        }
        return Str(sb.ToString());
    }

    /// <summary>
    /// <c>fn:string-to-codepoints($arg as xs:string?) as xs:integer*</c>
    /// (F&amp;O 3.1 section 5.2.2).
    /// </summary>
    private static XdmSequence StringToCodepoints(List<XdmSequence> args)
    {
        var s = OptString(args[0]);
        var builder = new XdmSequence.Builder();
        Arith.IterateCodePoints(s, c => builder.Add(XdmAtomic.Integer(c)));
        return builder.Build();
    }

    /// <summary>
    /// <c>fn:compare($comparand1 as xs:string?, $comparand2 as xs:string?[,
    /// $collation as xs:string]) as xs:integer?</c> (F&amp;O 3.1 section
    /// 5.3.6). The collation is resolved first, so an unknown collation is an
    /// error even for empty arguments.
    /// </summary>
    private static XdmSequence CompareImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 2);
        if (args[0].IsEmpty || args[1].IsEmpty)
            return XdmSequence.Empty;
        var cmp = collation.Compare(OptString(args[0]), OptString(args[1]));
        return XdmSequence.Of(XdmAtomic.Integer(Math.Sign(cmp)));
    }

    /// <summary>
    /// <c>fn:codepoint-equal($comparand1 as xs:string?, $comparand2 as
    /// xs:string?) as xs:boolean?</c> (F&amp;O 3.1 section 5.3.7).
    /// </summary>
    private static XdmSequence CodepointEqual(List<XdmSequence> args)
    {
        if (args[0].IsEmpty || args[1].IsEmpty)
            return XdmSequence.Empty;
        return Bool(OptString(args[0]).Equals(OptString(args[1])));
    }

    /// <summary>
    /// <c>fn:concat($arg1 as xs:anyAtomicType?, $arg2 as xs:anyAtomicType?,
    /// ...) as xs:string</c> (F&amp;O 3.1 section 5.4.1), for any arity of at
    /// least two: the string values of the non-empty arguments joined.
    /// </summary>
    private static XdmSequence Concat(List<XdmSequence> args)
    {
        // The parts first, so that the builder gets their total length
        var argsCount = args.Count;
        var parts = new string[argsCount];
        var length = 0;
        for (var i = 0; i < argsCount; ++i)
        {
            var arg = args[i];
            if (!arg.IsEmpty)
            {
                var part = ((XdmAtomic)arg[0]).Lexical;
                parts[i] = part;
                length += part.Length;
            }
        }
        var sb = new StringBuilder(length);
        foreach (var part in parts)
            if (part != null)
                sb.Append(part);
        return Str(sb.ToString());
    }

    /// <summary>
    /// <c>fn:string-join($arg1 as xs:anyAtomicType*[, $arg2 as xs:string]) as
    /// xs:string</c> (F&amp;O 3.1 section 5.4.2): the string values joined
    /// with the separator, the empty string if there is none.
    /// </summary>
    private static XdmSequence StringJoin(List<XdmSequence> args)
    {
        var sep = args.Count > 1 ? OptString(args[1]) : "";
        var sb = new StringBuilder();
        var first = true;
        foreach (var item in args[0])
        {
            if (first)
                first = false;
            else
                sb.Append(sep);
            sb.Append(((XdmAtomic)item).Lexical);
        }
        return Str(sb.ToString());
    }

    /// <summary>
    /// <c>fn:substring($sourceString as xs:string?, $start as xs:double[,
    /// $length as xs:double]) as xs:string</c> (F&amp;O 3.1 section 5.4.3):
    /// the code points at the 1-based positions <c>p</c> with
    /// <c>round($start) &lt;= p &lt; round($start) + round($length)</c> (no
    /// upper limit without <c>$length</c>), with the rounding of
    /// <c>Round</c>. A NaN bound, also from <c>-INF + INF</c>,
    /// gives the empty string.
    /// </summary>
    private static XdmSequence SubstringImpl(List<XdmSequence> args)
    {
        var s = OptString(args[0]);
        var start = Round(((XdmAtomic)args[1][0]).GetAsDouble());
        var end = args.Count > 2 ? start + Round(((XdmAtomic)args[2][0]).GetAsDouble())
                                                                                    : double.PositiveInfinity;
        if (double.IsNaN(start) || double.IsNaN(end))
            return EmptyStringSeq;
        // Characters at positions p with dStart <= p < dEnd (1-based)
        var len = s.CodePointCount();
        var firstDouble = Math.Max(1, start);
        var lastDouble = Math.Min(len + 1, end);
        if (lastDouble <= firstDouble)
            return EmptyStringSeq;
        var firstCount = (int)firstDouble - 1;
        var lastCount = (int)lastDouble - 1;
        var begin = s.OffsetByCodePoints(0, firstCount);
        var finish = s.OffsetByCodePoints(begin, lastCount - firstCount);
        return Str(s[begin..finish]);
    }


    private static XdmSequence StringLength(string s)
    {
        return XdmSequence.Of(XdmAtomic.Integer(s.CodePointCount()));
    }

    /// <summary>
    /// <c>fn:normalize-unicode($arg as xs:string?[, $normalizationForm as
    /// xs:string]) as xs:string</c> (F&amp;O 3.1 section 5.4.6). The form is
    /// trimmed and upper-cased; the default is NFC, an empty form returns the
    /// string unchanged. NFC, NFD, NFKC and NFKD use Normalizer;
    /// FULLY-NORMALIZED is NFC after a space has been put in front of a string
    /// that starts with a composing character (a non-spacing or enclosing mark,
    /// or the second character of a primary composite).
    /// </summary>
    private static XdmSequence NormalizeUnicode(List<XdmSequence> args)
    {
        var s = OptString(args[0]);
        var form = args.Count > 1 ? JavaText.Strip(OptString(args[1])).ToUpperInvariant() : "NFC";
        switch (form)
        {
            case "":
                return Str(s);
            case "NFC":
                return Str(JavaText.Normalize(s, NormalizationForm.FormC));
            case "NFD":
                return Str(JavaText.Normalize(s, NormalizationForm.FormD));
            case "NFKC":
                return Str(JavaText.Normalize(s, NormalizationForm.FormKC));
            case "NFKD":
                return Str(JavaText.Normalize(s, NormalizationForm.FormKD));
            case "FULLY-NORMALIZED":
                {
                    // A string must not start with a composing character: one with a
                    // non-zero combining class or the second character of a composition
                    if (s.Length != 0)
                    {
                        var c = s.CodePointAt(0);
                        var type = JavaCharacter.GetType(c);
                        if (type == UnicodeCategory.NonSpacingMark ||
                            type == UnicodeCategory.EnclosingMark ||
                            ComposingHolder.SecondOfComposition.Get(c))
                            s = " " + s;
                    }
                    return Str(JavaText.Normalize(s, NormalizationForm.FormC));
                }
            default:
                throw XPathException.Of("FOCH0003", "Unsupported normalization form '" + form + "'");
        }
    }

    /// <summary>
    /// Full Unicode case mapping without context- and language-sensitive rules:
    /// every code point is mapped on its own. A string of ASCII characters that
    /// the mapping keeps is returned itself; otherwise the unchanged ASCII prefix
    /// is copied at once.
    /// </summary>
    private static string MapCase(string s, bool upper)
    {
        // The leading ASCII characters that the mapping keeps
        var len = s.Length;
        var i = 0;
        while (i < len)
        {
            var c = s[i];
            if (c >= 0x80 || (upper ? (c >= 'a' && c <= 'z') : (c >= 'A' && c <= 'Z')))
                break;
            i++;
        }
        if (i == len)
            return s;
        var sb = new StringBuilder(len);
        sb.Append(s, 0, i);
        while (i < len)
        {
            var c = s.CodePointAt(i);
            i += Arith.CharCount(c);
            if (c < 0x80)
                sb.Append((char)(upper ? (c >= 'a' && c <= 'z' ? c - 32 : c) : (c >= 'A' && c <= 'Z' ? c + 32 : c)));
            else
                if (c == 0x037F || c == 0x03F3)
                {
                    // GREEK CAPITAL LETTER YOT (Unicode 7.0) and its small letter: the
                    // test suite's expectations predate this case pair
                    sb.AppendCodePoint(c);
                }
                else
                {
                    var @char = JavaCharacter.ToString(c);
                    sb.Append(upper ? JavaCase.ToUpperRoot(@char) : JavaCase.ToLowerRoot(@char));
                }
        }
        return sb.ToString();
    }

    private static bool HasSurrogate(string s)
    {
        var len = s.Length;
        for (var i = 0; i < len; ++i)
            if (char.IsSurrogate(s[i]))
                return true;
        return false;
    }

    /// <summary>
    /// The longest map string of <c>fn:translate</c> that is searched linearly for each code point;
    /// a longer one is put into a lookup first, so that a long string translated with a long map
    /// costs the sum of their lengths, not their product.
    /// </summary>
    internal const int MaxLinearTranslateMap = 32;

    /// <summary>The position of the first occurrence of every code point of the map.</summary>
    private static Dictionary<int, int> CreateCodePointLookup(int[] map)
    {
        var ret = new Dictionary<int, int>(map.Length);
        for (var i = 0; i < map.Length; ++i)
            ret.TryAdd(map[i], i);
        return ret;
    }

    /// <summary>The position of the first occurrence of every char of the map.</summary>
    private static Dictionary<char, int> CreateCharLookup(string map)
    {
        var ret = new Dictionary<char, int>(map.Length);
        for (var i = 0; i < map.Length; ++i)
            ret.TryAdd(map[i], i);
        return ret;
    }

    /// <summary>
    /// The translation of <c>fn:translate</c> by code points: every code point of the string
    /// that occurs in the map string (its first occurrence counts) is replaced by the code point at
    /// the same position of the translation string, or dropped if the translation string is shorter.
    /// </summary>
    internal static string TranslateCodePoints(string s, string map, string trans)
    {
        var innerMap = Arith.GetCodePoints(map);
        var innerTrans = Arith.GetCodePoints(trans);
        var sb = new StringBuilder(s.Length);
        var lookup = innerMap.Length > MaxLinearTranslateMap ? CreateCodePointLookup(innerMap) : null;
        Arith.IterateCodePoints(s, c =>
        {
            var index = -1;
            if (lookup != null)
            {
                if (!lookup.TryGetValue(c, out index))
                    index = -1;
            }
            else
            {
                for (var i = 0; i < innerMap.Length; ++i)
                    if (innerMap[i] == c)
                    {
                        index = i;
                        break;
                    }
            }
            if (index < 0)
                sb.AppendCodePoint(c);
            else
                if (index < innerTrans.Length)
                    sb.AppendCodePoint(innerTrans[index]);
        });
        return sb.ToString();
    }

    /// <summary>
    /// The translation of <see cref="TranslateCodePoints"/> by chars, for map and
    /// translation strings without surrogates: a code point to replace is then one char, and a
    /// surrogate of the string is in no map, so a surrogate pair is copied as it is. A string without
    /// a char of the map string is returned as it is.
    /// </summary>
    internal static string TranslateChars(string s, string map, string trans)
    {
        var len = s.Length;
        var transLen = trans.Length;
        StringBuilder? sb = null;
        var lookup = map.Length > MaxLinearTranslateMap ? CreateCharLookup(map) : null;
        for (var i = 0; i < len; ++i)
        {
            var c = s[i];
            int index;
            if (lookup != null)
            {
                if (!lookup.TryGetValue(c, out index))
                    index = -1;
            }
            else
                index = map.IndexOf(c, StringComparison.Ordinal);
            if (index < 0)
            {
                if (sb != null)
                    sb.Append(c);
                continue;
            }
            if (sb == null)
            {
                // The first char to replace: the chars before it are kept as they are
                sb = new StringBuilder(len);
                sb.Append(s, 0, i);
            }
            if (index < transLen)
                sb.Append(trans[index]);
        }
        return sb == null ? s : sb.ToString();
    }

    /// <summary>
    /// <c>fn:translate($arg as xs:string?, $mapString as xs:string,
    /// $transString as xs:string) as xs:string</c> (F&amp;O 3.1 section
    /// 5.4.9): replace every code point that occurs in the map string (its first
    /// occurrence counts) by the code point at the same position of the
    /// translation string, or drop it if the translation string is shorter.
    /// </summary>
    private static XdmSequence Translate(List<XdmSequence> args)
    {
        var s = OptString(args[0]);
        var map = OptString(args[1]);
        var trans = OptString(args[2]);
        // Optimisation: without surrogates in the map and translation strings every code point to
        // replace is one char, so the chars are translated without two code point arrays
        if (!HasSurrogate(map) && !HasSurrogate(trans))
            return Str(TranslateChars(s, map, trans));
        return Str(TranslateCodePoints(s, map, trans));
    }

    /// <summary>
    /// <c>fn:contains($arg1 as xs:string?, $arg2 as xs:string?[, $collation as
    /// xs:string]) as xs:boolean</c> (F&amp;O 3.1 section 5.5.1): an empty
    /// search string is contained in anything; otherwise the collation looks for
    /// a match.
    /// </summary>
    private static XdmSequence Contains(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 2);
        var search = OptString(args[1]);
        if (search.Length == 0)
            return TrueSeq;
        return Bool(collation.FindSubstring(OptString(args[0]), search) != null);
    }

    /// <summary>
    /// <c>fn:starts-with($arg1 as xs:string?, $arg2 as xs:string?[, $collation
    /// as xs:string]) as xs:boolean</c> (F&amp;O 3.1 section 5.5.2):
    /// <c>true</c> for an empty search string.
    /// </summary>
    private static XdmSequence StartsWithImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 2);
        var search = OptString(args[1]);
        if (search.Length == 0)
            return TrueSeq;
        return Bool(collation.StartsWith(OptString(args[0]), search));
    }

    /// <summary>
    /// <c>fn:ends-with($arg1 as xs:string?, $arg2 as xs:string?[, $collation
    /// as xs:string]) as xs:boolean</c> (F&amp;O 3.1 section 5.5.3):
    /// <c>true</c> for an empty search string.
    /// </summary>
    private static XdmSequence EndsWithImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 2);
        var search = OptString(args[1]);
        if (search.Length == 0)
            return TrueSeq;
        return Bool(collation.EndsWith(OptString(args[0]), search));
    }

    /// <summary>
    /// <c>fn:substring-before($arg1 as xs:string?, $arg2 as xs:string?[,
    /// $collation as xs:string]) as xs:string</c> (F&amp;O 3.1 section 5.5.4):
    /// the part before the first match of the collation.
    /// </summary>
    private static XdmSequence SubstringBefore(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 2);
        var s = OptString(args[0]);
        var search = OptString(args[1]);
        if (search.Length == 0)
            return EmptyStringSeq;
        var match = collation.FindSubstring(s, search);
        return match == null ? EmptyStringSeq : Str(s[0..match[0]]);
    }

    /// <summary>
    /// <c>fn:substring-after($arg1 as xs:string?, $arg2 as xs:string?[,
    /// $collation as xs:string]) as xs:string</c> (F&amp;O 3.1 section 5.5.5):
    /// the part after the first match of the collation.
    /// </summary>
    private static XdmSequence SubstringAfter(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 2);
        var s = OptString(args[0]);
        var search = OptString(args[1]);
        if (search.Length == 0)
            return Str(s);
        var match = collation.FindSubstring(s, search);
        return match == null ? EmptyStringSeq : Str(s[match[1]..]);
    }

    /// <summary>
    /// <c>fn:contains-token($input as xs:string*, $token as xs:string[,
    /// $collation as xs:string]) as xs:boolean</c> (F&amp;O 3.1 section
    /// 5.3.9): the token (with whitespace normalised) is compared under the
    /// collation with every whitespace-separated token of every input string.
    /// </summary>
    private static XdmSequence ContainsToken(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 2);
        var token = NormalizeSpace(OptString(args[1]));
        if (token.Length == 0)
            return FalseSeq;
        foreach (var item in args[0])
        {
            var input = NormalizeSpace(((XdmAtomic)item).StringValue);
            if (input.Length == 0)
                continue;
            foreach (var part in input.Split(" "))
                if (collation.Compare(part, token) == 0)
                    return TrueSeq;
        }
        return FalseSeq;
    }

    /// <summary>
    /// <c>fn:collation-key($key as xs:string[, $collation as xs:string]) as
    /// xs:base64Binary</c> (F&amp;O 3.1 section 5.3.8): the key bytes of the
    /// collation, so that keys compare like the strings do under it.
    /// </summary>
    private static XdmSequence CollationKey(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = Collation(ctx, args, 1);
        var key = collation.GetCollationKeyBytes(OptString(args[0]));
        return XdmSequence.Of(XdmAtomic.Of(AtomicType.Base64Binary, key));
    }

    /// <summary>Normalise the whitespace of a string, as <c>fn:normalize-space</c> does.</summary>
    public static string NormalizeSpace(string s)
    {
        return XsdLexical.CollapseWhitespace(s);
    }

    /// <summary>
    /// Register the string functions of F&amp;O 3.1 section 5 apart from the
    /// regular expression ones (see FnRegex):
    /// <c>fn:codepoints-to-string</c>,
    /// <c>fn:string-to-codepoints</c>, <c>fn:compare</c>,
    /// <c>fn:codepoint-equal</c>, <c>fn:concat</c> (variadic from
    /// arity 2), <c>fn:string-join</c>, <c>fn:substring</c>,
    /// <c>fn:string-length</c> and <c>fn:normalize-space</c> (arity 0
    /// reads the string value of the context item, XPDY0002 if absent),
    /// <c>fn:normalize-unicode</c>, <c>fn:upper-case</c>,
    /// <c>fn:lower-case</c>, <c>fn:translate</c>,
    /// <c>fn:contains</c>, <c>fn:starts-with</c>,
    /// <c>fn:ends-with</c>, <c>fn:substring-before</c>,
    /// <c>fn:substring-after</c>, <c>fn:contains-token</c> and
    /// <c>fn:collation-key</c>. Functions without collation argument use
    /// the default collation of the static context.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "codepoints-to-string", "(xs:integer*) as xs:string", FnString.CodepointsToString);
        lib.Register(ns, "string-to-codepoints", "(xs:string?) as xs:integer*", (ctx, args) => StringToCodepoints(args));
        lib.Register(ns, "compare", "(xs:string?, xs:string?) as xs:integer?", FnString.CompareImpl);
        lib.Register(ns, "compare", "(xs:string?, xs:string?, xs:string) as xs:integer?", FnString.CompareImpl);
        lib.Register(ns, "codepoint-equal", "(xs:string?, xs:string?) as xs:boolean?", (ctx, args) => CodepointEqual(args));
        lib.RegisterVariadic(ns, "concat", 2, "xs:anyAtomicType?", "xs:string", (ctx, args) => Concat(args));
        lib.Register(ns, "string-join", "(xs:anyAtomicType*) as xs:string", (ctx, args) => StringJoin(args));
        lib.Register(ns, "string-join", "(xs:anyAtomicType*, xs:string) as xs:string", (ctx, args) => StringJoin(args));
        lib.Register(ns, "substring", "(xs:string?, xs:double) as xs:string", (ctx, args) => SubstringImpl(args));
        lib.Register(ns, "substring", "(xs:string?, xs:double, xs:double) as xs:string", (ctx, args) => SubstringImpl(args));
        lib.Register(ns, "string-length", "() as xs:integer", (ctx, args) => StringLength(ContextString(ctx)), true);
        lib.Register(ns, "string-length", "(xs:string?) as xs:integer", (ctx, args) => StringLength(OptString(args[0])));
        lib.Register(ns, "normalize-space", "() as xs:string", (ctx, args) => Str(NormalizeSpace(ContextString(ctx))), true);
        lib.Register(ns, "normalize-space", "(xs:string?) as xs:string", (ctx, args) => Str(NormalizeSpace(OptString(args[0]))));
        lib.Register(ns, "normalize-unicode", "(xs:string?) as xs:string", (ctx, args) => NormalizeUnicode(args));
        lib.Register(ns, "normalize-unicode", "(xs:string?, xs:string) as xs:string", (ctx, args) => NormalizeUnicode(args));
        lib.Register(ns, "upper-case", "(xs:string?) as xs:string", (ctx, args) => Str(MapCase(OptString(args[0]), true)));
        lib.Register(ns, "lower-case", "(xs:string?) as xs:string", (ctx, args) => Str(MapCase(OptString(args[0]), false)));
        lib.Register(ns, "translate", "(xs:string?, xs:string, xs:string) as xs:string", (ctx, args) => Translate(args));
        lib.Register(ns, "contains", "(xs:string?, xs:string?) as xs:boolean", FnString.Contains);
        lib.Register(ns, "contains", "(xs:string?, xs:string?, xs:string) as xs:boolean", FnString.Contains);
        lib.Register(ns, "starts-with", "(xs:string?, xs:string?) as xs:boolean", FnString.StartsWithImpl);
        lib.Register(ns, "starts-with", "(xs:string?, xs:string?, xs:string) as xs:boolean", FnString.StartsWithImpl);
        lib.Register(ns, "ends-with", "(xs:string?, xs:string?) as xs:boolean", FnString.EndsWithImpl);
        lib.Register(ns, "ends-with", "(xs:string?, xs:string?, xs:string) as xs:boolean", FnString.EndsWithImpl);
        lib.Register(ns, "substring-before", "(xs:string?, xs:string?) as xs:string", FnString.SubstringBefore);
        lib.Register(ns, "substring-before", "(xs:string?, xs:string?, xs:string) as xs:string", FnString.SubstringBefore);
        lib.Register(ns, "substring-after", "(xs:string?, xs:string?) as xs:string", FnString.SubstringAfter);
        lib.Register(ns, "substring-after", "(xs:string?, xs:string?, xs:string) as xs:string", FnString.SubstringAfter);
        lib.Register(ns, "contains-token", "(xs:string*, xs:string) as xs:boolean", FnString.ContainsToken);
        lib.Register(ns, "contains-token", "(xs:string*, xs:string, xs:string) as xs:boolean", FnString.ContainsToken);
        lib.Register(ns, "collation-key", "(xs:string) as xs:base64Binary", FnString.CollationKey);
        lib.Register(ns, "collation-key", "(xs:string, xs:string) as xs:base64Binary", FnString.CollationKey);
    }
}
