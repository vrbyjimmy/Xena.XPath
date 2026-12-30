// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Collation;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Collation;

/// <summary>
/// Property based tests for the collations of CollationRegistry
/// (F&amp;O 3.1 section 5.3): every collation must be a total preorder
/// (<c>fn:compare</c> reflexive, antisymmetric and transitive), agree
/// with the equality of <c>fn:collation-key</c> (section 5.3.6), with
/// <c>fn:sort</c> and <c>fn:distinct-values</c>; the HTML ASCII
/// case-insensitive collation is compared with its definition (section
/// 5.3.5).
/// </summary>
[TestClass]
public sealed class CollationPropertyTest
{
    private static readonly string[] VarNames = { "a", "b", "c", "coll" };

    private static readonly string[] Collations = { CollationRegistry.CodepointUri,
        CollationRegistry.HtmlAsciiCaseInsensitiveUri,
        "http://www.w3.org/2013/collation/UCA",
        "http://www.w3.org/2013/collation/UCA?lang=en",
        "http://www.w3.org/2013/collation/UCA?lang=de",
        "http://www.w3.org/2013/collation/UCA?lang=sv",
        "http://www.w3.org/2013/collation/UCA?strength=primary",
        "http://www.w3.org/2013/collation/UCA?strength=secondary",
        "http://www.w3.org/2013/collation/UCA?strength=identical",
        "http://www.w3.org/2013/collation/UCA?caseFirst=upper",
        "http://www.w3.org/2013/collation/UCA?caseFirst=lower",
        "http://www.w3.org/2013/collation/UCA?caseLevel=yes;strength=primary",
        "http://www.w3.org/2013/collation/UCA?backwards=yes",
        "http://www.w3.org/2013/collation/UCA?numeric=yes",
        "http://www.w3.org/2013/collation/UCA?alternate=shifted",
        "http://www.w3.org/2013/collation/UCA?alternate=shifted;strength=quaternary",
        "http://www.w3.org/2013/collation/UCA?alternate=blanked;maxVariable=symbol",
        "http://www.w3.org/2013/collation/UCA?normalization=yes",
        "http://www.w3.org/2013/collation/UCA?numeric=yes;caseFirst=upper;alternate=shifted;strength=quaternary" };

    private static readonly string[] Pieces = { "a",
        "A",
        "b",
        "B",
        "z",
        "1",
        "9",
        "10",
        "01",
        " ",
        "-",
        "$",
        "\u00e9",
        "e\u0301",
        "E",
        "\u00df",
        "ss",
        "\u00e4",
        "\u00c4",
        "\u00a0",
        "\u0131",
        "\ud83d\ude00",
        "\ufffd" };

    private static readonly Generator<string> Strings = Generators.Lists(Generators.Of(Pieces), 0, 4).Map(x => string.Join("", x));

    private Dictionary<string, CompiledXPath> cache = new();
    private readonly StaticContext staticCtx = new StaticContext();

    public CollationPropertyTest()
    {
        foreach (var name in VarNames)
            this.staticCtx.DeclareVariable(new XdmQName(name));
    }

    /// <summary>Evaluate with the strings bound to <c>$a</c>, <c>$b</c>, <c>$c</c> and <c>$coll</c>.</summary>
    private XdmSequence Eval(string expr, params string[] values)
    {
        var xPath = this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
        var ctx = xPath.CreateDynamicContext();
        for (var i = 0; i < VarNames.Length; ++i)
            ctx = ctx.WithVariable(new XdmQName(VarNames[i]), i < values.Length ? XdmSequence.Of(XdmAtomic.String(values[i])) : XdmSequence.Empty);
        return xPath.Evaluate(ctx);
    }

    private int CompareImpl(string a, string b, string collation)
    {
        return ((XdmAtomic)Eval("compare($a, $b, $coll)", a, b, "", collation)[0]).BigIntegerValue.IntValue();
    }


    private string? Key(string s, string collation)
    {
        try
        {
            return ((XdmAtomic)Eval("string(xs:hexBinary(collation-key($a, $coll)))", s, "", "", collation)[0]).StringValue;
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FOCH0004", ex.Code, collation);
            return null;
        }
    }

    /// <summary>
    /// <c>fn:compare</c> is reflexive, antisymmetric and transitive for
    /// every collation, and two strings compare equal exactly if their collation
    /// keys are equal (F&amp;O 3.1 section 5.3.6). The keys also order the
    /// strings as <c>fn:compare</c> does (the contract of
    /// ICollation.getCollationKeyBytes(String)).
    /// </summary>
    [TestMethod]
    public void TestTotalOrder()
    {
        new PropertyChecker().SetTries(1500).ForAll(Strings, Strings, Strings, Generators.Of(Collations), (a, b, c, coll) => {
            var msg = "'" + a + "' '" + b + "' '" + c + "' " + coll;
            Assert.AreEqual(0, CompareImpl(a, a, coll), msg);
            var ab = CompareImpl(a, b, coll);
            var ba = CompareImpl(b, a, coll);
            var bc = CompareImpl(b, c, coll);
            var ac = CompareImpl(a, c, coll);
            Assert.AreEqual(ab, -ba, msg + ": antisymmetry");
            if (ab <= 0 && bc <= 0)
                Assert.IsTrue(ac <= 0 && (ac < 0 || (ab == 0 && bc == 0)), msg + ": transitivity " + ab + " " + bc + " " + ac);
            if (ab >= 0 && bc >= 0)
                Assert.IsTrue(ac >= 0 && (ac > 0 || (ab == 0 && bc == 0)), msg + ": transitivity " + ab + " " + bc + " " + ac);
            var keyA = Key(a, coll);
            if (keyA != null)
            {
                var keyB = Key(b, coll);
                Assert.AreEqual((ab == 0), (keyA.Equals(keyB)), msg + ": key equality " + keyA + " " + keyB);
                // Upper-case hex digits compare like the unsigned bytes they encode
                Assert.AreEqual(ab, Math.Sign(string.CompareOrdinal(keyA, keyB)), msg + ": key order " + keyA + " " + keyB);
            }
        });
    }

    /// <summary>
    /// <c>fn:sort</c>, <c>fn:min</c> and <c>fn:distinct-values</c>
    /// with a collation agree with <c>fn:compare</c> under it, and the
    /// value comparisons with a default collation do too.
    /// </summary>
    [TestMethod]
    public void TestSortAndDistinct()
    {
        new PropertyChecker().SetTries(1000).ForAll(Strings, Strings, Strings, Generators.Of(Collations), (a, b, c, coll) => {
            var msg = "'" + a + "' '" + b + "' '" + c + "' " + coll;
            var sorted = Eval("sort(($a, $b, $c), $coll)", a, b, c, coll);
            for (var i = 0; i + 1 < sorted.Count; ++i)
                Assert.IsTrue(CompareImpl(((XdmAtomic)sorted[i]).StringValue, ((XdmAtomic)sorted[i + 1]).StringValue, coll) <= 0, msg + ": sorted");
            var classes = 1;
            if (CompareImpl(b, a, coll) != 0)
                classes++;
            if (CompareImpl(c, a, coll) != 0 && CompareImpl(c, b, coll) != 0)
                classes++;
            Assert.AreEqual(classes, Eval("distinct-values(($a, $b, $c), $coll)", a, b, c, coll).Count, msg + ": distinct");
            var min = ((XdmAtomic)Eval("min(($a, $b, $c), $coll)", a, b, c, coll)[0]).StringValue;
            foreach (var s in new[] { a, b, c })
                Assert.IsTrue(CompareImpl(min, s, coll) <= 0, msg + ": min " + min);
            var equal = ((XdmAtomic)Eval("deep-equal($a, $b, $coll)", a, b, "", coll)[0]).BooleanValue;
            Assert.AreEqual((CompareImpl(a, b, coll) == 0), (equal), msg + ": deep-equal");
        });
    }

    private static string AsciiLower(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; ++i)
        {
            var c = s[i];
            sb.Append(c >= 'A' && c <= 'Z' ? (char)(c + 32) : c);
        }
        return sb.ToString();
    }

    private static int CompareCodepoints(string s1, string s2)
    {
        var a1 = Arith.GetCodePoints(s1);
        var a2 = Arith.GetCodePoints(s2);
        var len = Math.Min(a1.Length, a2.Length);
        for (var i = 0; i < len; ++i)
            if (a1[i] != a2[i])
                return a1[i].CompareTo(a2[i]);
        return a1.Length.CompareTo(a2.Length);
    }

    /// <summary>
    /// The HTML ASCII case-insensitive collation compares the strings after
    /// mapping A-Z to a-z by code point (F&amp;O 3.1 section 5.3.5), also for
    /// <c>contains</c>, <c>starts-with</c>, <c>ends-with</c>,
    /// <c>substring-before</c> and <c>substring-after</c>.
    /// </summary>
    [TestMethod]
    public void TestHtmlAsciiCaseInsensitive()
    {
        var coll = CollationRegistry.HtmlAsciiCaseInsensitiveUri;
        new PropertyChecker().SetTries(1500).ForAll(Strings, Strings, (a, b) => {
            var msg = "'" + a + "' '" + b + "'";
            var lowerA = AsciiLower(a);
            var lowerB = AsciiLower(b);
            Assert.AreEqual(Math.Sign(CompareCodepoints(lowerA, lowerB)), CompareImpl(a, b, coll), msg);
            Assert.AreEqual((lowerA.Contains(lowerB)), (((XdmAtomic)Eval("contains($a, $b, $coll)", a, b, "", coll)[0]).BooleanValue), msg);
            Assert.AreEqual((lowerA.StartsWith(lowerB, StringComparison.Ordinal)), (((XdmAtomic)Eval("starts-with($a, $b, $coll)", a, b, "", coll)[0]).BooleanValue), msg);
            Assert.AreEqual((lowerA.EndsWith(lowerB, StringComparison.Ordinal)), (((XdmAtomic)Eval("ends-with($a, $b, $coll)", a, b, "", coll)[0]).BooleanValue), msg);
            var index = lowerA.IndexOf(lowerB, StringComparison.Ordinal);
            Assert.AreEqual(index < 0 ? "" : a[0..index], ((XdmAtomic)Eval("substring-before($a, $b, $coll)", a, b, "", coll)[0]).StringValue, msg);
            Assert.AreEqual(index < 0 ? "" : a[(index + b.Length)..], ((XdmAtomic)Eval("substring-after($a, $b, $coll)", a, b, "", coll)[0]).StringValue, msg);
        });
    }
}
