// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Xdm;

using Xena.XPath.Value;
using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Value;

/// <summary>
/// Property based tests for <c>xs:hexBinary</c> and
/// <c>xs:base64Binary</c>: the casts between strings and both types and
/// between the two types agree with HexFormat and Base64, give
/// the canonical forms (upper-case hex digits, base64 without spaces, XSD 1.1
/// sections 3.3.15 and 3.3.16), and the value comparisons order the octets as
/// unsigned bytes (F&amp;O 3.1 section 12.1).
/// </summary>
[TestClass]
public sealed class BinaryCastPropertyTest
{
    private static readonly string[] VarNames = { "a", "b" };

    private Dictionary<string, CompiledXPath> cache = new();
    private readonly StaticContext staticCtx = new StaticContext();

    public BinaryCastPropertyTest()
    {
        foreach (var name in VarNames)
            this.staticCtx.DeclareVariable(new XdmQName(name));
    }

    private XdmAtomic Eval(string expr, params string[] values)
    {
        var xPath = this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
        var ctx = xPath.CreateDynamicContext();
        for (var i = 0; i < VarNames.Length; ++i)
            ctx = ctx.WithVariable(new XdmQName(VarNames[i]), i < values.Length ? XdmSequence.Of(XdmAtomic.String(values[i])) : XdmSequence.Empty);
        var result = xPath.Evaluate(ctx);
        Assert.AreEqual(1, result.Count, expr);
        return (XdmAtomic)result[0];
    }


    private static string WithSpaces(string base64, int seed)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < base64.Length; ++i)
        {
            sb.Append(base64[i]);
            if (i + 1 < base64.Length && ((seed >>>(i % 31)) & 1) != 0)
                sb.Append(' ');
        }
        return sb.ToString();
    }

    /// <summary>
    /// Casting a hex string of either case gives the canonical upper-case form,
    /// and the casts to and from <c>xs:base64Binary</c> give the base64
    /// encoding of the same octets.
    /// </summary>
    [TestMethod]
    public void TestCastRoundTrip()
    {
        new PropertyChecker().SetTries(2000).ForAll(Generators.ByteArrays(0, 40), Generators.Booleans(), Generators.Ints(), (bytes, upper, seed) => {
            var hexUpper = Convert.ToHexString(bytes);
            var hex = upper ? hexUpper : hexUpper.ToLowerInvariant();
            var base64 = Convert.ToBase64String(bytes);
            Assert.AreEqual(hexUpper, Eval("string(xs:hexBinary($a))", hex).StringValue, hex);
            Assert.AreEqual(base64, Eval("string(xs:base64Binary(xs:hexBinary($a)))", hex).StringValue, hex);
            Assert.AreEqual(hexUpper, Eval("string(xs:hexBinary(xs:base64Binary($a)))", base64).StringValue, base64);
            Assert.AreEqual(base64, Eval("string(xs:base64Binary($a))", base64).StringValue, base64);
            var spaced = WithSpaces(base64, seed);
            Assert.AreEqual(base64, Eval("string(xs:base64Binary($a))", spaced).StringValue, spaced);
            Assert.AreEqual(true, (Eval("xs:hexBinary($a) eq xs:hexBinary(upper-case($a))", hex).BooleanValue), hex);
            if (hex.Length != 0)
                Assert.AreEqual(false, (Eval("$a castable as xs:hexBinary", hex[1..]).BooleanValue), hex);
        });
    }

    /// <summary>
    /// <c>eq</c> and <c>lt</c> on binary values compare the octets
    /// as unsigned bytes, a proper prefix being less (F&amp;O 3.1 sections
    /// 12.1.1 and 12.1.2), as byte[]).
    /// </summary>
    [TestMethod]
    public void TestComparison()
    {
        new PropertyChecker().SetTries(2000).ForAll(Generators.ByteArrays(0, 6), Generators.ByteArrays(0, 6), (bytes1, bytes2) => {
            var s1 = Convert.ToHexString(bytes1);
            var s2 = Convert.ToHexString(bytes2);
            var cmp = Math.Sign(((ReadOnlySpan<byte>)bytes1).SequenceCompareTo(bytes2));
            var msg = s1 + " vs. " + s2;
            Assert.AreEqual((cmp == 0), (Eval("xs:hexBinary($a) eq xs:hexBinary($b)", s1, s2).BooleanValue), msg);
            Assert.AreEqual((cmp < 0), (Eval("xs:hexBinary($a) lt xs:hexBinary($b)", s1, s2).BooleanValue), msg);
            Assert.AreEqual((cmp > 0), (Eval("xs:base64Binary(xs:hexBinary($a)) gt xs:base64Binary(xs:hexBinary($b))", s1, s2).BooleanValue), msg);
        });
    }
}
