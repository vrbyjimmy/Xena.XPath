// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Ops.OpsTestHelper;
using Xena.XPath.Ops;

namespace Xena.XPath.Tests.Ops;

/// <summary>Test class for class Atomizer.</summary>
[TestClass]
public sealed class AtomizerTest
{
    private static XdmSequence Seq(params IXdmItem[] items)
    {
        return XdmSequence.Of(items);
    }

    private static XdmArray Array(params XdmSequence[] members)
    {
        return XdmArray.Of(members);
    }

    private static IXdmNode Doc()
    {
        var doc = IXdmNode.CreateDocument();
        var root = IXdmNode.CreateElement(new XdmQName("a"));
        root.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("att"), "v"));
        root.AppendChild(IXdmNode.CreateText("hello "));
        var b = IXdmNode.CreateElement(new XdmQName("b"));
        b.AppendChild(IXdmNode.CreateText("world"));
        root.AppendChild(b);
        root.AppendChild(IXdmNode.CreateComment("c"));
        root.AppendChild(IXdmNode.CreateProcessingInstruction("pi", "data"));
        doc.AppendChild(root);
        return doc;
    }

    private static void AssertAtomic(AtomicType type, string lexical, IXdmItem item)
    {
        var a = (XdmAtomic)item;
        Assert.AreEqual(type, a.Type);
        Assert.AreEqual(lexical, a.Lexical);
    }

    [TestMethod]
    public void TestAtomizeAtomic()
    {
        var seq = Seq(I(1), Str("a"));
        Assert.AreSame(seq, Atomizer.Atomize(seq));
        Assert.AreSame(XdmSequence.Empty, Atomizer.Atomize(XdmSequence.Empty));
    }

    [TestMethod]
    public void TestAtomizeNodes()
    {
        var doc = Doc();
        var root = doc.GetChildAtIndex(0);
        var res = Atomizer.Atomize(Seq(I(7), doc, root, root.GetAttributeAtIndex(0), root.GetChildAtIndex(0), root.GetChildAtIndex(2), root.GetChildAtIndex(3)));
        Assert.AreEqual(7, res.Count);
        AssertAtomic(AtomicType.Integer, "7", res[0]);
        AssertAtomic(AtomicType.UntypedAtomic, "hello world", res[1]);
        AssertAtomic(AtomicType.UntypedAtomic, "hello world", res[2]);
        AssertAtomic(AtomicType.UntypedAtomic, "v", res[3]);
        AssertAtomic(AtomicType.UntypedAtomic, "hello ", res[4]);
        // comments and processing instructions give xs:string
        AssertAtomic(AtomicType.String, "c", res[5]);
        AssertAtomic(AtomicType.String, "data", res[6]);
    }

    [TestMethod]
    public void TestAtomizeArrays()
    {
        var inner = Array(Seq(I(2)), XdmSequence.Empty);
        var outer = Array(Seq(I(1), inner), Seq(Array(Seq(I(3), I(4)))));
        var res = Atomizer.Atomize(Seq(outer, I(5)));
        Assert.AreEqual(5, res.Count);
        for (var n = 0; n < 5; ++n)
            AssertAtomic(AtomicType.Integer, Convert.ToString(n + 1, CultureInfo.InvariantCulture), res[n]);
        Assert.AreSame(XdmSequence.Empty, Atomizer.Atomize(Seq(XdmArray.Empty)));
    }

    [TestMethod]
    public void TestAtomizeDeepArray()
    {
        var array = Array(Seq(I(42)));
        for (var n = 0; n < 100_000; ++n)
            array = Array(Seq(array));
        var res = Atomizer.Atomize(Seq(array));
        Assert.AreEqual(1, res.Count);
        AssertAtomic(AtomicType.Integer, "42", res[0]);
    }

    [TestMethod]
    public void TestAtomizeErrors()
    {
        AssertError("FOTY0013", () => Atomizer.Atomize(Seq(XdmMap.Empty)));
        AssertError("FOTY0013", () => Atomizer.Atomize(Seq(I(1), Function)));
        AssertError("FOTY0013", () => Atomizer.Atomize(Seq(Array(Seq(Function)))));
    }

    [TestMethod]
    public void TestTypedValue()
    {
        AssertAtomic(AtomicType.UntypedAtomic, "t", Atomizer.GetTypedValue(IXdmNode.CreateText("t")));
        AssertAtomic(AtomicType.String, "c", Atomizer.GetTypedValue(IXdmNode.CreateComment("c")));
        AssertAtomic(AtomicType.UntypedAtomic, "", Atomizer.GetTypedValue(IXdmNode.CreateElement(new XdmQName("e"))));
    }

    [TestMethod]
    public void TestEffectiveBooleanValue()
    {
        var elem = IXdmNode.CreateElement(new XdmQName("e"));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(XdmSequence.Empty));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(elem)));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(elem, elem)));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(elem, I(0))));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(XdmAtomic.True)));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(XdmAtomic.False)));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(Str(""))));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(Str("false"))));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(Untyped(""))));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(XdmAtomic.AnyUri("x"))));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(XdmAtomic.AnyUri(""))));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(I(0))));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(I(-1))));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(Dec("0.000"))));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(Dec("0.001"))));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(Dbl(double.NaN))));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(Dbl(-0.0))));
        Assert.IsFalse(Atomizer.GetEffectiveBooleanValue(Seq(Flt(float.NaN))));
        Assert.IsTrue(Atomizer.GetEffectiveBooleanValue(Seq(Flt(1e-30f))));

        AssertError("FORG0006", () => Atomizer.GetEffectiveBooleanValue(Seq(I(1), I(2))));
        AssertError("FORG0006", () => Atomizer.GetEffectiveBooleanValue(Seq(I(1), elem)));
        AssertError("FORG0006", () => Atomizer.GetEffectiveBooleanValue(Seq(XdmAtomic.QName(new XdmQName("q")))));
        AssertError("FORG0006", () => Atomizer.GetEffectiveBooleanValue(Seq(AtomicCaster.Cast(Str("01"), AtomicType.HexBinary, null))));
        AssertError("FORG0006", () => Atomizer.GetEffectiveBooleanValue(Seq(XdmMap.Empty)));
        AssertError("FORG0006", () => Atomizer.GetEffectiveBooleanValue(Seq(XdmArray.Empty)));
        AssertError("FORG0006", () => Atomizer.GetEffectiveBooleanValue(Seq(Function)));
    }

    [TestMethod]
    public void TestStringValue()
    {
        Assert.AreEqual("1.0E6", Atomizer.GetStringValue(Dbl(1e6)));
        Assert.AreEqual("hello world", Atomizer.GetStringValue(Doc()));
        Assert.AreEqual("c", Atomizer.GetStringValue(IXdmNode.CreateComment("c")));
        AssertError("FOTY0014", () => Atomizer.GetStringValue(XdmMap.Empty));
        AssertError("FOTY0014", () => Atomizer.GetStringValue(XdmArray.Empty));
        AssertError("FOTY0014", () => Atomizer.GetStringValue(Function));
    }
}
