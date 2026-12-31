// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for the string functions of FnString (F&amp;O
/// 3.1 section 5) on strings with supplementary characters: every position and
/// length counts code points, never UTF-16 units. Java models of the
/// specification serve as reference.
/// </summary>
[TestClass]
public sealed class FnStringPropertyTest
{
    private static readonly string[] VarNames = { "a", "b", "c" };

    /// <summary>Characters that are special for the string functions, each a complete code point</summary>
    private static readonly string[] SpecialChars = { " ",
        "\t",
        "\n",
        "\r",
        "a",
        "b",
        "A",
        "B",
        "-",
        "_",
        ".",
        "~",
        "%",
        "\u00e9",
        "\u00df",
        "\ufb01",
        "\u0130",
        "\ufffd",
        "\ud83d\ude00",
        "\ud800\udc00",
        "\udbff\udfff" };

    private static Generator<string> SpecialStrings(int maxLength)
    {
        return Generators.Lists(Generators.Of(SpecialChars), 0, maxLength).Map(x => string.Join("", x));
    }

    private static bool IsXmlChar(int codePoint)
    {
        return codePoint == 0x9 ||
            codePoint == 0xa ||
            codePoint == 0xd ||
            (codePoint >= 0x20 && codePoint <= 0xd7ff) ||
            (codePoint >= 0xe000 && codePoint <= 0xfffd) ||
            (codePoint >= 0x10000 && codePoint <= 0x10ffff);
    }

    private static bool IsXmlString(string s)
    {
        // An unpaired surrogate is reported as a code point in the surrogate range
        return Arith.GetCodePoints(s).All(IsXmlChar);
    }

    /// <summary>Strings of XML characters, including supplementary ones</summary>
    private static readonly Generator<string> Strings = Generators.OneOf(SpecialStrings(12), Generators.UnicodeStrings(0, 12))
                                                                                                                              .Filter(FnStringPropertyTest.IsXmlString);

    /// <summary>Positions and lengths for substring, including fractions and special values</summary>
    private static readonly Generator<double> Positions = Generators.OneOf(Generators.Ints(-6, 30)
                                                                                                                                                                      .Map(x =>(x / 2.0)), Generators.Of((double.NaN), (double.PositiveInfinity), (double.NegativeInfinity), (-0.0)));

    private Dictionary<string, CompiledXPath> cache = new();
    private readonly StaticContext staticCtx = new StaticContext();

    public FnStringPropertyTest()
    {
        foreach (var name in VarNames)
            this.staticCtx.DeclareVariable(new XdmQName(name));
    }

    /// <summary>Evaluate with the values bound to <c>$a</c>, <c>$b</c> and <c>$c</c>.</summary>
    private XdmSequence Eval(string expr, params XdmAtomic[] values)
    {
        var xPath = this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
        var ctx = xPath.CreateDynamicContext();
        for (var i = 0; i < VarNames.Length; ++i)
            ctx = ctx.WithVariable(new XdmQName(VarNames[i]), i < values.Length ? XdmSequence.Of(values[i]) : XdmSequence.Empty);
        return xPath.Evaluate(ctx);
    }

    private string EvalString(string expr, params string[] values)
    {
        var atomics = new XdmAtomic[values.Length];
        for (var i = 0; i < values.Length; ++i)
            atomics[i] = XdmAtomic.String(values[i]);
        var result = Eval(expr, atomics);
        Assert.AreEqual(1, result.Count, expr);
        return ((XdmAtomic)result[0]).Lexical;
    }

    private static double Round(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d))
            return d;
        return Math.Floor(d + 0.5);
    }

    /// <summary>
    /// The model of <c>fn:substring</c> (F&amp;O 3.1 section 5.4.3): the
    /// code points at the positions <c>p</c> with
    /// <c>round($start) &lt;= p &lt; round($start) + round($length)</c>.
    /// </summary>
    private static string SubstringImpl(string s, double start, double length, bool withLength)
    {
        var first = Round(start);
        var end = withLength ? first + Round(length) : double.PositiveInfinity;
        var sb = new StringBuilder();
        var cPs = Arith.GetCodePoints(s);
        for (var i = 0; i < cPs.Length; ++i)
        {
            double pos = i + 1;
            if (pos >= first && pos < end)
                sb.AppendCodePoint(cPs[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// <c>fn:substring</c> with two and three arguments selects code points
    /// by the rounded positions of F&amp;O 3.1 section 5.4.3, also for NaN,
    /// infinite and negative arguments; and the two halves of a split give the
    /// string again.
    /// </summary>
    [TestMethod]
    public void TestSubstring()
    {
        new PropertyChecker().SetTries(3000).ForAll(Strings, Positions, Positions, (s, start, length) => {
            var startDouble = start.ToDouble();
            var lengthDouble = length.ToDouble();
            var atomicS = XdmAtomic.String(s);
            var msg = "'" + s + "' " + startDouble + " " + lengthDouble;
            Assert.AreEqual(SubstringImpl(s, startDouble, lengthDouble, true), ((XdmAtomic)Eval("substring($a, $b, $c)", atomicS, XdmAtomic.Double(startDouble), XdmAtomic.Double(lengthDouble))[0]).StringValue, msg);
            Assert.AreEqual(SubstringImpl(s, startDouble, 0, false), ((XdmAtomic)Eval("substring($a, $b)", atomicS, XdmAtomic.Double(startDouble))[0]).StringValue, msg);
            if (!double.IsNaN(startDouble) && !double.IsInfinity(startDouble))
            {
                var n = XdmAtomic.Integer((long)Math.Floor(startDouble));
                Assert.AreEqual(s, ((XdmAtomic)Eval("substring($a, 1, $b - 1) || substring($a, $b)", atomicS, n)[0]).StringValue, msg);
            }
        });
    }

    /// <summary>
    /// <c>string-length</c> and <c>string-to-codepoints</c> count
    /// code points, and <c>codepoints-to-string</c> inverts
    /// <c>string-to-codepoints</c>, also character by character.
    /// </summary>
    [TestMethod]
    public void TestCodepoints()
    {
        new PropertyChecker().SetTries(2000).ForAll(Strings, s => {
            var atomicS = XdmAtomic.String(s);
            Assert.AreEqual(Convert.ToString(Arith.CodePointCount(s), CultureInfo.InvariantCulture), EvalString("string(string-length($a))", s));
            var cPs = Eval("string-to-codepoints($a)", atomicS);
            var expected = Arith.GetCodePoints(s);
            Assert.AreEqual(expected.Length, cPs.Count);
            for (var i = 0; i < expected.Length; ++i)
                Assert.AreEqual(expected[i], ((XdmAtomic)cPs[i]).BigIntegerValue.IntValue());
            Assert.AreEqual(s, EvalString("codepoints-to-string(string-to-codepoints($a))", s));
            Assert.AreEqual(s, EvalString("string-join(for $c in string-to-codepoints($a) return codepoints-to-string($c))", s));
        });
    }

    private static string Translate(string s, string mapText, string transText)
    {
        var mapCodePoints = Arith.GetCodePoints(mapText);
        var transCodePoints = Arith.GetCodePoints(transText);
        var sb = new StringBuilder();
        foreach (var cp in Arith.GetCodePoints(s))
        {
            var index = -1;
            for (var i = 0; i < mapCodePoints.Length; ++i)
                if (mapCodePoints[i] == cp)
                {
                    index = i;
                    break;
                }
            if (index < 0)
                sb.AppendCodePoint(cp);
            else
                if (index < transCodePoints.Length)
                    sb.AppendCodePoint(transCodePoints[index]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// <c>translate</c> replaces each code point of the map string by the
    /// one at the same position in the translation string (the first occurrence
    /// counts) and drops it if there is none (F&amp;O 3.1 section 5.4.9).
    /// </summary>
    [TestMethod]
    public void TestTranslate()
    {
        var @short = SpecialStrings(5);
        new PropertyChecker().SetTries(3000).ForAll(Strings, @short, @short, (s, map, trans) => {
            Assert.AreEqual(Translate(s, map, trans), EvalString("translate($a, $b, $c)", s, map, trans), "'" + s + "' '" + map + "' '" + trans + "'");
        });
    }

    /// <summary>
    /// The char translation of <c>translate</c> (map and translation strings without
    /// surrogates) gives the same as the code point translation, also for strings with surrogate
    /// pairs and for strings without a char of the map string (returned as they are).
    /// </summary>
    [TestMethod]
    public void TestTranslateCharsMatchesCodePoints()
    {
        var @short = SpecialStrings(6).Filter(x => !x.Any(char.IsSurrogate));
        new PropertyChecker().SetTries(3000).ForAll(Strings, @short, @short, (s, map, trans) => {
            var msg = "'" + s + "' '" + map + "' '" + trans + "'";
            Assert.AreEqual(global::Xena.XPath.Fn.FnString.TranslateCodePoints(s, map, trans), global::Xena.XPath.Fn.FnString.TranslateChars(s, map, trans), msg);
            Assert.AreEqual(Translate(s, map, trans), global::Xena.XPath.Fn.FnString.TranslateChars(s, map, trans), msg);
        });
    }

    /// <summary>
    /// A map string longer than <c>FnString.MaxLinearTranslateMap</c> is looked up instead of
    /// searched; both translations still give what the definition does: the first occurrence of
    /// a repeated code point counts, and a code point past the translation string is dropped.
    /// </summary>
    [TestMethod]
    public void TestTranslateLongMap()
    {
        var random = new Random(4711);
        string RandomText(int length, bool surrogates)
        {
            var sb = new StringBuilder(length * 2);
            for (var i = 0; i < length; ++i)
                if (surrogates && random.Next(4) == 0)
                    sb.AppendCodePoint(0x1F600 + random.Next(8));
                else
                    sb.Append((char)('a' + random.Next(60)));
            return sb.ToString();
        }
        for (var run = 0; run < 500; ++run)
        {
            var surrogates = run % 2 == 1;
            var map = RandomText(global::Xena.XPath.Fn.FnString.MaxLinearTranslateMap + 1 + random.Next(80), surrogates);
            var trans = RandomText(random.Next(map.Length + 10), surrogates);
            var s = RandomText(random.Next(200), surrogates);
            var msg = "'" + s + "' '" + map + "' '" + trans + "'";
            var expected = Translate(s, map, trans);
            Assert.AreEqual(expected, global::Xena.XPath.Fn.FnString.TranslateCodePoints(s, map, trans), msg);
            Assert.AreEqual(expected, EvalString("translate($a, $b, $c)", s, map, trans), msg);
            if (!surrogates)
                Assert.AreEqual(expected, global::Xena.XPath.Fn.FnString.TranslateChars(s, map, trans), msg);
        }
    }

    /// <summary>
    /// A string of a million code points (no surrogates) translated with a map of 30,000 of them takes the sum of
    /// the lengths, not their product (it took minutes when the map was searched per code point).
    /// </summary>
    [TestMethod]
    public void TestTranslateLongStringWithLongMapIsLinear()
    {
        var sb = new StringBuilder();
        var tb = new StringBuilder();
        for (var cp = 0x4E00; cp < 0x4E00 + 30000; ++cp)
        {
            sb.Append((char)cp);
            tb.Append((char)(cp + 1));
        }
        var map = sb.ToString();
        var trans = tb.ToString();
        var s = string.Concat(Enumerable.Repeat(map, 34));
        var expected = string.Concat(Enumerable.Repeat(trans, 34));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.AreEqual(expected, global::Xena.XPath.Fn.FnString.TranslateChars(s, map, trans));
        Assert.AreEqual(expected, global::Xena.XPath.Fn.FnString.TranslateCodePoints(s, map, trans));
        // About 0.1 s with the lookup, about 30 s with the map searched per code point
        Assert.IsLessThan(5000L, watch.ElapsedMilliseconds, "translate of a long string with a long map is not linear");
    }

    private static string NormalizeSpace(string s)
    {
        var parts = new List<string>();
        foreach (var part in System.Text.RegularExpressions.Regex.Split(s, "[ \t\n\r]+"))
            if (part.Length != 0)
                parts.Add(part);
        return string.Join(" ", parts);
    }

    /// <summary>
    /// <c>normalize-space</c> removes leading and trailing XML whitespace
    /// and collapses inner runs to one space, and the one-argument
    /// <c>tokenize</c> returns the parts between the runs.
    /// </summary>
    [TestMethod]
    public void TestNormalizeSpace()
    {
        new PropertyChecker().SetTries(2000).ForAll(Strings, s => {
            var expected = NormalizeSpace(s);
            Assert.AreEqual(expected, EvalString("normalize-space($a)", s), "'" + s + "'");
            var tokens = new List<string>();
            foreach (var item in Eval("tokenize($a)", XdmAtomic.String(s)))
                tokens.Add(((XdmAtomic)item).StringValue);
            CollectionAssert.AreEqual(expected.Length == 0 ? Array.Empty<string>() : expected.Split(" "), tokens, "'" + s + "'");
        });
    }

    private static int CompareCodepoints(string s1, string s2)
    {
        var a1 = Arith.GetCodePoints(s1);
        var a2 = Arith.GetCodePoints(s2);
        var len = Math.Min(a1.Length, a2.Length);
        for (var i = 0; i < len; ++i)
            if (a1[i] != a2[i])
                return a1[i] < a2[i] ? -1 : 1;
        return a1.Length.CompareTo(a2.Length);
    }

    /// <summary>
    /// Under the Unicode codepoint collation, <c>compare</c>, the value
    /// comparisons, <c>contains</c>, <c>starts-with</c>,
    /// <c>ends-with</c>, <c>substring-before</c> and
    /// <c>substring-after</c> agree with the code point sequences (a
    /// supplementary character sorts after U+FFFD, unlike in UTF-16 order).
    /// </summary>
    [TestMethod]
    public void TestCodepointComparison()
    {
        var @short = SpecialStrings(3);
        new PropertyChecker().SetTries(3000).ForAll(Strings, Generators.OneOf(@short, Strings), (s1, s2) => {
            var msg = "'" + s1 + "' vs. '" + s2 + "'";
            var expected = CompareCodepoints(s1, s2);
            Assert.AreEqual(Convert.ToString(expected, CultureInfo.InvariantCulture), EvalString("string(compare($a, $b))", s1, s2), msg);
            Assert.AreEqual((expected < 0 ? "true" : "false"), EvalString("string($a lt $b)", s1, s2), msg);
            Assert.AreEqual((expected == 0 ? "true" : "false"), EvalString("string($a eq $b)", s1, s2), msg);
            Assert.AreEqual((expected > 0 ? "true" : "false"), EvalString("string(max(($a, $b)) eq $a and $a ne $b)", s1, s2), msg);
            Assert.AreEqual((s1.Contains(s2) ? "true" : "false"), EvalString("string(contains($a, $b))", s1, s2), msg);
            Assert.AreEqual((s1.StartsWith(s2, StringComparison.Ordinal) ? "true" : "false"), EvalString("string(starts-with($a, $b))", s1, s2), msg);
            Assert.AreEqual((s1.EndsWith(s2, StringComparison.Ordinal) ? "true" : "false"), EvalString("string(ends-with($a, $b))", s1, s2), msg);
            var index = s1.IndexOf(s2, StringComparison.Ordinal);
            Assert.AreEqual(index < 0 ? "" : s1[0..index], EvalString("substring-before($a, $b)", s1, s2), msg);
            Assert.AreEqual(index < 0 ? "" : s1[(index + s2.Length)..], EvalString("substring-after($a, $b)", s1, s2), msg);
            if (index >= 0)
                Assert.AreEqual(s1, EvalString("substring-before($a, $b) || $b || substring-after($a, $b)", s1, s2), msg);
        });
    }

    /// <summary>
    /// <c>encode-for-uri</c> percent-encodes the UTF-8 bytes of every
    /// character except the unreserved ones <c>A-Z a-z 0-9 - _ . ~</c>
    /// with upper-case hex digits (F&amp;O 3.1 section 6.2), and
    /// <c>normalize-unicode</c> is idempotent.
    /// </summary>
    [TestMethod]
    public void TestEncodeForUri()
    {
        new PropertyChecker().SetTries(2000).ForAll(Strings, s => {
            var sb = new StringBuilder();
            foreach (var b in Encoding.UTF8.GetBytes(s))
            {
                var c = (char)(b & 0xff);
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || "-_.~".IndexOf(c, StringComparison.Ordinal) >= 0)
                    sb.Append(c);
                else
                    sb.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
            Assert.AreEqual(sb.ToString(), EvalString("encode-for-uri($a)", s), "'" + s + "'");
            foreach (var form in new string[] { "NFC", "NFD", "NFKC", "NFKD" })
                Assert.IsTrue(bool.Parse(EvalString("string(normalize-unicode(normalize-unicode($a, $b), $b) eq normalize-unicode($a, $b))", s, form)), s);
        });
    }
}
