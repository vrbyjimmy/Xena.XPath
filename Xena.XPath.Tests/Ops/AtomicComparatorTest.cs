// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Ops.OpsTestHelper;
using Xena.XPath.Ops;

namespace Xena.XPath.Tests.Ops;

/// <summary>Test class for class AtomicComparator.</summary>
[TestClass]
public sealed class AtomicComparatorTest
{
    private static readonly DynamicContext Ctx = Ctx();

    /// <summary>A simple case-insensitive collation for tests.</summary>
    private static readonly ICollation CaseInsensitive = new CaseInsensitiveImpl();

    private static bool V(ComparisonOp op, XdmAtomic a, XdmAtomic b)
    {
        return AtomicComparator.ValueCompare(op, a, b, null, Ctx);
    }

    private static XdmSequence Seq(params IXdmItem[] items)
    {
        return XdmSequence.Of(items);
    }

    private static bool G(ComparisonOp op, XdmSequence a, XdmSequence b)
    {
        return AtomicComparator.GeneralCompare(op, a, b, null, Ctx);
    }

    private static XdmAtomic Qn(string ns, string local, string prefix)
    {
        return XdmAtomic.QName(new XdmQName(ns, local, prefix));
    }

    private static XdmAtomic Hex(string s)
    {
        return AtomicCaster.Cast(Str(s), AtomicType.HexBinary, null);
    }

    [TestMethod]
    public void TestNumericValueComparison()
    {
        Assert.IsTrue(V(ComparisonOp.ValueEq, I(1), Dec("1.0")));
        Assert.IsTrue(V(ComparisonOp.ValueEq, I(1), Dbl(1)));
        Assert.IsTrue(V(ComparisonOp.ValueEq, Dbl(0), Dbl(-0.0)));
        Assert.IsFalse(V(ComparisonOp.ValueLt, Dbl(-0.0), Dbl(0)));
        Assert.IsTrue(V(ComparisonOp.ValueLt, I(1), Dec("1.5")));
        Assert.IsTrue(V(ComparisonOp.ValueGe, Dbl(2), Flt(2f)));
        // a decimal facing a float is promoted to float
        Assert.IsTrue(V(ComparisonOp.ValueEq, Flt(1.01f), Dec("1.01")));
        Assert.IsFalse(V(ComparisonOp.ValueEq, Flt(1.01f), Dbl(1.01)));
        Assert.IsTrue(V(ComparisonOp.ValueEq, Dec("0.1"), Dbl(0.1)));
        // integer/decimal comparison is exact
        var big1 = XdmAtomic.Integer(BigInteger.Parse("9007199254740993", CultureInfo.InvariantCulture));
        var big2 = XdmAtomic.Integer(BigInteger.Parse("9007199254740992", CultureInfo.InvariantCulture));
        Assert.IsFalse(V(ComparisonOp.ValueEq, big1, big2));
        Assert.IsTrue(V(ComparisonOp.ValueGt, big1, Dec("9007199254740992.5")));
        // ... but a double operand promotes the integer to double
        Assert.IsTrue(V(ComparisonOp.ValueEq, big1, Dbl(9007199254740992d)));
        Assert.IsTrue(V(ComparisonOp.ValueEq, XdmAtomic.Of(AtomicType.Byte, BigInteger.One), I(1)));
    }

    [TestMethod]
    public void TestNaN()
    {
        var naN = Dbl(double.NaN);
        Assert.IsFalse(V(ComparisonOp.ValueEq, naN, naN));
        Assert.IsTrue(V(ComparisonOp.ValueNe, naN, naN));
        Assert.IsFalse(V(ComparisonOp.ValueLt, naN, I(1)));
        Assert.IsFalse(V(ComparisonOp.ValueGe, naN, I(1)));
        Assert.IsTrue(V(ComparisonOp.ValueNe, naN, I(1)));
        Assert.IsFalse(G(ComparisonOp.GeneralEq, Seq(naN), Seq(I(1))));
        Assert.IsFalse(G(ComparisonOp.GeneralEq, Seq(I(1)), Seq(naN)));
        Assert.IsTrue(G(ComparisonOp.GeneralNe, Seq(naN), Seq(I(1))));
        Assert.IsFalse(G(ComparisonOp.GeneralLt, Seq(naN), Seq(I(1))));
        Assert.IsFalse(G(ComparisonOp.GeneralGe, Seq(naN), Seq(I(1))));
        Assert.IsFalse(V(ComparisonOp.ValueEq, Flt(float.NaN), Flt(float.NaN)));
    }

    [TestMethod]
    public void TestStringValueComparison()
    {
        Assert.IsTrue(V(ComparisonOp.ValueEq, Str("a"), Untyped("a")));
        Assert.IsTrue(V(ComparisonOp.ValueEq, Str("a"), XdmAtomic.AnyUri("a")));
        Assert.IsTrue(V(ComparisonOp.ValueEq, XdmAtomic.Of(AtomicType.NCName, "a"), Str("a")));
        Assert.IsTrue(V(ComparisonOp.ValueLt, Str("a"), Str("b")));
        Assert.IsTrue(V(ComparisonOp.ValueLt, Str("ab"), Str("abc")));
        // codepoint order, not UTF-16 order
        Assert.IsTrue(V(ComparisonOp.ValueLt, Str("�"), Str("𐀀")));
        Assert.IsFalse(V(ComparisonOp.ValueEq, Str("A"), Str("a")));
        Assert.IsTrue(AtomicComparator.ValueCompare(ComparisonOp.ValueEq, Str("A"), Str("a"), CaseInsensitive, Ctx));
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Str("A")), Seq(Untyped("a")), CaseInsensitive, Ctx));
    }

    /// <summary>Equality and inequality of strings give what the order under the collation gives.</summary>
    [TestMethod]
    public void TestStringEquality()
    {
        var compat = new DynamicContext(new StaticContext().SetXPath10Compatibility(true));
        XdmAtomic[] values = { Str("a"),
            Str("A"),
            Str("ab"),
            Str(""),
            Untyped("a"),
            XdmAtomic.AnyUri("a"),
            XdmAtomic.Of(AtomicType.NCName, "a"),
            Str("\uD800\uDC00"),
            Str("\uFFFD") };
        foreach (var collation in new ICollation[] { null!, CaseInsensitive })
            foreach (var left in values)
                foreach (var right in values)
                {
                    var cmp = (collation == null ? CollationRegistry.Codepoint : collation).Compare(left.StringValue, right.StringValue);
                    var @case = left + " vs " + right + " with " + collation;
                    var equal = cmp == 0;
                    if (left.Type != AtomicType.UntypedAtomic && right.Type != AtomicType.UntypedAtomic)
                    {
                        Assert.AreEqual(equal, AtomicComparator.ValueCompare(ComparisonOp.ValueEq, left, right, collation, Ctx), @case);
                        Assert.AreEqual((!equal), (AtomicComparator.ValueCompare(ComparisonOp.ValueNe, left, right, collation, Ctx)), @case);
                    }
                    foreach (var ctx in new DynamicContext[] { Ctx, compat })
                    {
                        Assert.AreEqual((equal), (AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(left), Seq(right), collation, ctx)), @case);
                        Assert.AreEqual((!equal), (AtomicComparator.GeneralCompare(ComparisonOp.GeneralNe, Seq(left), Seq(right), collation, ctx)), @case);
                    }
                }
    }

    [TestMethod]
    public void TestOtherValueComparisons()
    {
        Assert.IsTrue(V(ComparisonOp.ValueLt, XdmAtomic.False, XdmAtomic.True));
        Assert.IsTrue(V(ComparisonOp.ValueEq, XdmAtomic.True, XdmAtomic.True));
        // QName: namespace and local name only, eq/ne only
        Assert.IsTrue(V(ComparisonOp.ValueEq, Qn("urn:x", "a", "p"), Qn("urn:x", "a", "q")));
        Assert.IsTrue(V(ComparisonOp.ValueNe, Qn("urn:x", "a", "p"), Qn("urn:y", "a", "p")));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueLt, Qn("", "a", ""), Qn("", "b", "")));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueEq, Qn("", "a", ""), XdmAtomic.Of(AtomicType.Notation, new XdmQName("a"))));
        // binary values are ordered since XPath 3.1
        Assert.IsTrue(V(ComparisonOp.ValueEq, Hex("0fa0"), Hex("0FA0")));
        Assert.IsTrue(V(ComparisonOp.ValueLt, Hex("01"), Hex("FF")));
        Assert.IsTrue(V(ComparisonOp.ValueLt, Hex("01"), Hex("0100")));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueEq, Hex("01"), AtomicCaster.Cast(Str("AQ=="), AtomicType.Base64Binary, null)));
    }

    [TestMethod]
    public void TestIncomparable()
    {
        AssertError("XPTY0004", () => V(ComparisonOp.ValueEq, I(1), Str("1")));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueEq, XdmAtomic.True, I(1)));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueEq, XdmAtomic.True, Str("true")));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueEq, Hex("01"), Str("01")));
        AssertError("XPTY0004", () => G(ComparisonOp.GeneralEq, Seq(Str("1")), Seq(I(1))));
    }

    [TestMethod]
    public void TestGeneralComparison()
    {
        Assert.IsTrue(G(ComparisonOp.GeneralEq, Seq(I(1), I(2)), Seq(I(2), I(3))));
        Assert.IsFalse(G(ComparisonOp.GeneralEq, Seq(I(1), I(2)), Seq(I(3), I(4))));
        Assert.IsFalse(G(ComparisonOp.GeneralEq, XdmSequence.Empty, Seq(I(1))));
        Assert.IsFalse(G(ComparisonOp.GeneralNe, XdmSequence.Empty, XdmSequence.Empty));
        Assert.IsTrue(G(ComparisonOp.GeneralNe, Seq(I(1), I(2)), Seq(I(1))));
        Assert.IsFalse(G(ComparisonOp.GeneralNe, Seq(I(1)), Seq(I(1))));
        Assert.IsTrue(G(ComparisonOp.GeneralLt, Seq(I(5), I(1)), Seq(I(2))));
        Assert.IsTrue(G(ComparisonOp.GeneralGe, Seq(I(2)), Seq(I(2))));
    }

    [TestMethod]
    public void TestGeneralComparisonUntyped()
    {
        // untypedAtomic against a number is cast to xs:double
        Assert.IsTrue(G(ComparisonOp.GeneralEq, Seq(Untyped("1")), Seq(I(1))));
        Assert.IsTrue(G(ComparisonOp.GeneralEq, Seq(I(1)), Seq(Untyped(" 1.0 "))));
        Assert.IsTrue(G(ComparisonOp.GeneralLt, Seq(Untyped("10")), Seq(I(11))));
        AssertError("FORG0001", () => G(ComparisonOp.GeneralEq, Seq(Untyped("x")), Seq(I(1))));
        // two untyped values compare as strings
        Assert.IsFalse(G(ComparisonOp.GeneralEq, Seq(Untyped("1")), Seq(Untyped("1.0"))));
        Assert.IsTrue(G(ComparisonOp.GeneralLt, Seq(Untyped("10")), Seq(Untyped("9"))));
        // against a string-derived type: as string
        Assert.IsFalse(G(ComparisonOp.GeneralEq, Seq(Untyped("1")), Seq(XdmAtomic.Of(AtomicType.NCName, "string"))));
        // against a boolean: cast to xs:boolean
        Assert.IsTrue(G(ComparisonOp.GeneralEq, Seq(Untyped("true")), Seq(XdmAtomic.True)));
        Assert.IsTrue(G(ComparisonOp.GeneralEq, Seq(Untyped("0")), Seq(XdmAtomic.False)));
        AssertError("FORG0001", () => G(ComparisonOp.GeneralEq, Seq(Untyped("yes")), Seq(XdmAtomic.True)));
        // against a QName: resolved with the static namespaces
        var sc = new StaticContext();
        sc.DeclareNamespace("p", "urn:p");
        var ctx = new DynamicContext(sc);
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Untyped("p:a")), Seq(Qn("urn:p", "a", "other")), null, ctx));
        // An unbound prefix is FONS0004, as for any cast to xs:QName
        AssertError("FONS0004", () => AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Untyped("zz:a")), Seq(Qn("urn:p", "a", "p")), null, ctx));
        // against anyURI: cast to anyURI
        Assert.IsTrue(G(ComparisonOp.GeneralEq, Seq(Untyped(" http://x ")), Seq(XdmAtomic.AnyUri("http://x"))));
    }

    [TestMethod]
    public void TestGeneralComparisonCompatibilityMode()
    {
        var ctx = new DynamicContext(new StaticContext().SetXPath10Compatibility(true));
        // relational operators are numeric
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralGt, Seq(Str("10")), Seq(Str("2")), null, ctx));
        Assert.IsFalse(AtomicComparator.GeneralCompare(ComparisonOp.GeneralLt, Seq(Str("abc")), Seq(I(1)), null, ctx));
        Assert.IsFalse(AtomicComparator.GeneralCompare(ComparisonOp.GeneralGe, Seq(Str("abc")), Seq(I(1)), null, ctx));
        // = with a number: both via fn:number
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(I(1)), Seq(Str("1")), null, ctx));
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Untyped("1.0")), Seq(I(1)), null, ctx));
        Assert.IsFalse(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Str("x")), Seq(I(1)), null, ctx));
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralNe, Seq(Str("x")), Seq(I(1)), null, ctx));
        // strings compare as strings
        Assert.IsFalse(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Str("1")), Seq(Untyped("1.0")), null, ctx));
        // a boolean operand turns the other one into a boolean
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(XdmAtomic.True), Seq(Str("x")), null, ctx));
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Str("")), Seq(XdmAtomic.False), null, ctx));
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, XdmSequence.Empty, Seq(XdmAtomic.False), null, ctx));
        Assert.IsTrue(AtomicComparator.GeneralCompare(ComparisonOp.GeneralEq, Seq(Untyped("a"), Untyped("b")), Seq(XdmAtomic.True), null, ctx));
    }

    [TestMethod]
    public void TestCompareForOrder()
    {
        var naN = Dbl(double.NaN);
        Assert.AreEqual(-1, AtomicComparator.CompareForOrder(naN, I(1), null, Ctx));
        Assert.AreEqual(1, AtomicComparator.CompareForOrder(I(1), naN, null, Ctx));
        Assert.AreEqual(0, AtomicComparator.CompareForOrder(naN, Flt(float.NaN), null, Ctx));
        Assert.AreEqual(-1, AtomicComparator.CompareForOrder(I(1), Dec("1.5"), null, Ctx));
        Assert.AreEqual(0, AtomicComparator.CompareForOrder(I(1), Dbl(1), null, Ctx));
        Assert.AreEqual(1, AtomicComparator.CompareForOrder(Str("b"), Untyped("a"), null, Ctx));
        Assert.AreEqual(0, AtomicComparator.CompareForOrder(Str("B"), Str("b"), CaseInsensitive, Ctx));
        AssertError("XPTY0004", () => AtomicComparator.CompareForOrder(I(1), Str("1"), null, Ctx));
        AssertError("XPTY0004", () => AtomicComparator.CompareForOrder(Qn("", "a", ""), Qn("", "b", ""), null, Ctx));
    }

    [TestMethod]
    public void TestIsEqualForDistinct()
    {
        var naN = Dbl(double.NaN);
        Assert.IsTrue(AtomicComparator.IsEqualForDistinct(naN, naN, null, Ctx));
        Assert.IsTrue(AtomicComparator.IsEqualForDistinct(naN, Flt(float.NaN), null, Ctx));
        Assert.IsFalse(AtomicComparator.IsEqualForDistinct(naN, I(1), null, Ctx));
        Assert.IsTrue(AtomicComparator.IsEqualForDistinct(I(1), Dec("1.0"), null, Ctx));
        Assert.IsFalse(AtomicComparator.IsEqualForDistinct(I(1), Str("1"), null, Ctx));
        Assert.IsTrue(AtomicComparator.IsEqualForDistinct(Str("a"), Untyped("a"), null, Ctx));
        Assert.IsFalse(AtomicComparator.IsEqualForDistinct(XdmAtomic.True, I(1), null, Ctx));
        Assert.IsTrue(AtomicComparator.IsEqualForDistinct(Qn("u", "a", "p"), Qn("u", "a", "q"), null, Ctx));
    }

    [TestMethod]
    public void TestMapKey()
    {
        var one = AtomicComparator.GetMapKey(I(1));
        foreach (var a in new XdmAtomic[] { Dec("1.0"), Dbl(1), Flt(1f), XdmAtomic.Of(AtomicType.UnsignedByte, BigInteger.One) })
        {
            Assert.AreEqual(one, AtomicComparator.GetMapKey(a));
            Assert.AreEqual(one.GetHashCode(), AtomicComparator.GetMapKey(a).GetHashCode());
        }
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Dbl(1.1)), AtomicComparator.GetMapKey(Dec("1.1")));
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Flt(1.1f)), AtomicComparator.GetMapKey(Dbl(1.1)));
        Assert.AreEqual(AtomicComparator.GetMapKey(Dbl(0.5)), AtomicComparator.GetMapKey(Dec("0.50")));
        Assert.AreEqual(AtomicComparator.GetMapKey(I(10)), AtomicComparator.GetMapKey(Dec("1E+1")));
        Assert.AreEqual(AtomicComparator.GetMapKey(Dbl(0)), AtomicComparator.GetMapKey(Dbl(-0.0)));
        Assert.AreEqual(AtomicComparator.GetMapKey(Dbl(double.NaN)), AtomicComparator.GetMapKey(Flt(float.NaN)));
        Assert.AreEqual(AtomicComparator.GetMapKey(Dbl(double.PositiveInfinity)), AtomicComparator.GetMapKey(Flt(float.PositiveInfinity)));
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Dbl(double.PositiveInfinity)), AtomicComparator.GetMapKey(Dbl(double.NegativeInfinity)));
        Assert.AreEqual(AtomicComparator.GetMapKey(Dbl(1e20)), AtomicComparator.GetMapKey(XdmAtomic.Integer(BigInteger.Parse("100000000000000000000", CultureInfo.InvariantCulture))));

        Assert.AreEqual(AtomicComparator.GetMapKey(Str("a")), AtomicComparator.GetMapKey(Untyped("a")));
        Assert.AreEqual(AtomicComparator.GetMapKey(Str("a")), AtomicComparator.GetMapKey(XdmAtomic.AnyUri("a")));
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Str("1")), AtomicComparator.GetMapKey(I(1)));
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Str("true")), AtomicComparator.GetMapKey(XdmAtomic.True));
        Assert.AreEqual(AtomicComparator.GetMapKey(XdmAtomic.True), AtomicComparator.GetMapKey(XdmAtomic.Bool(true)));
        Assert.AreNotEqual(AtomicComparator.GetMapKey(XdmAtomic.True), AtomicComparator.GetMapKey(I(1)));

        Assert.AreEqual(AtomicComparator.GetMapKey(Qn("u", "a", "p")), AtomicComparator.GetMapKey(Qn("u", "a", "q")));
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Qn("u", "a", "p")), AtomicComparator.GetMapKey(XdmAtomic.Of(AtomicType.Notation, new XdmQName("u", "a"))));
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Qn("", "a", "")), AtomicComparator.GetMapKey(Str("a")));

        Assert.AreEqual(AtomicComparator.GetMapKey(Hex("0fa0")), AtomicComparator.GetMapKey(Hex("0FA0")));
        Assert.AreEqual(AtomicComparator.GetMapKey(Hex("0fa0")).GetHashCode(), AtomicComparator.GetMapKey(Hex("0FA0")).GetHashCode());
        Assert.AreNotEqual(AtomicComparator.GetMapKey(Hex("01")), AtomicComparator.GetMapKey(AtomicCaster.Cast(Str("AQ=="), AtomicType.Base64Binary, null)));
    }

    [TestMethod]
    public void TestDateTimeAndDuration()
    {
        var t1 = AtomicCaster.Cast(Str("17:00:00Z"), AtomicType.Time, null);
        var t2 = AtomicCaster.Cast(Str("12:00:00-05:00"), AtomicType.Time, null);
        Assert.IsTrue(V(ComparisonOp.ValueEq, t1, t2));
        Assert.AreEqual(AtomicComparator.GetMapKey(t1), AtomicComparator.GetMapKey(t2));
        var d = AtomicCaster.Cast(Str("2004-01-15"), AtomicType.Date, null);
        var dt = AtomicCaster.Cast(Str("2004-01-15T00:00:00"), AtomicType.DateTime, null);
        AssertError("XPTY0004", () => V(ComparisonOp.ValueEq, d, dt));
        var gy = AtomicCaster.Cast(Str("2004"), AtomicType.GYear, null);
        Assert.IsTrue(V(ComparisonOp.ValueEq, gy, gy));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueLt, gy, gy));
        var ym = AtomicCaster.Cast(Str("P1Y"), AtomicType.YearMonthDuration, null);
        var dur = AtomicCaster.Cast(Str("P12M"), AtomicType.Duration, null);
        var dtd = AtomicCaster.Cast(Str("PT1H"), AtomicType.DayTimeDuration, null);
        Assert.IsTrue(V(ComparisonOp.ValueEq, ym, dur));
        Assert.IsFalse(V(ComparisonOp.ValueEq, ym, dtd));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueLt, ym, dur));
        AssertError("XPTY0004", () => V(ComparisonOp.ValueLt, ym, dtd));
        Assert.AreEqual(AtomicComparator.GetMapKey(ym), AtomicComparator.GetMapKey(dur));
        // untyped against a dayTimeDuration is cast to xs:dayTimeDuration
        Assert.IsTrue(G(ComparisonOp.GeneralEq, Seq(Untyped("PT60M")), Seq(dtd)));
    }

    private static IXdmNode Elem(string name, params object[] content)
    {
        var ret = IXdmNode.CreateElement(new XdmQName(name));
        foreach (var o in content)
            if (o is string s)
                ret.AppendChild(IXdmNode.CreateText(s));
            else
                ret.AppendChild((IXdmNode)o);
        return ret;
    }

    private static bool Deq(XdmSequence a, XdmSequence b)
    {
        return AtomicComparator.DeepEqual(a, b, null, Ctx);
    }

    [TestMethod]
    public void TestDeepEqualAtomics()
    {
        Assert.IsTrue(Deq(XdmSequence.Empty, XdmSequence.Empty));
        Assert.IsTrue(Deq(Seq(I(1), I(2)), Seq(Dec("1.0"), Dbl(2))));
        Assert.IsFalse(Deq(Seq(I(1), I(2)), Seq(I(1))));
        Assert.IsFalse(Deq(Seq(I(1), I(2)), Seq(I(2), I(1))));
        // NaN is deep-equal to NaN
        Assert.IsTrue(Deq(Seq(Dbl(double.NaN)), Seq(Flt(float.NaN))));
        // incomparable is just false
        Assert.IsFalse(Deq(Seq(I(1)), Seq(Str("1"))));
        Assert.IsTrue(Deq(Seq(Str("a")), Seq(Untyped("a"))));
        Assert.IsFalse(Deq(Seq(Str("A")), Seq(Str("a"))));
        Assert.IsTrue(AtomicComparator.DeepEqual(Seq(Str("A")), Seq(Str("a")), CaseInsensitive, Ctx));
        Assert.IsFalse(Deq(Seq(I(1)), Seq(Elem("a", "1"))));
    }

    [TestMethod]
    public void TestDeepEqualMapsAndArrays()
    {
        var m1 = XdmMap.Empty.Put(I(1), Seq(Str("a"))).Put(Str("k"), Seq(I(1), I(2)));
        var m2 = XdmMap.Empty.Put(Str("k"), Seq(Dbl(1), Dbl(2))).Put(Dec("1.0"), Seq(Str("a")));
        Assert.IsTrue(Deq(Seq(m1), Seq(m2)));
        Assert.IsFalse(Deq(Seq(m1), Seq(m2.Put(Str("k"), Seq(I(1))))));
        Assert.IsFalse(Deq(Seq(m1), Seq(m2.Put(Str("x"), XdmSequence.Empty))));
        Assert.IsFalse(Deq(Seq(m1), Seq(XdmArray.Empty)));

        var a1 = XdmArray.Of(Seq(I(1)), Seq(XdmArray.Empty.Append(Seq(I(2)))));
        var a2 = XdmArray.Of(Seq(I(1)), Seq(XdmArray.Empty.Append(Seq(I(2)))));
        var a3 = XdmArray.Of(Seq(I(1)), Seq(XdmArray.Empty.Append(Seq(I(3)))));
        Assert.IsTrue(Deq(Seq(a1), Seq(a2)));
        Assert.IsFalse(Deq(Seq(a1), Seq(a3)));
        Assert.IsFalse(Deq(Seq(a1), Seq(I(1), I(2))));

        AssertError("FOTY0015", () => Deq(Seq(Function), Seq(Function)));
        AssertError("FOTY0015", () => Deq(Seq(I(1)), Seq(XdmArray.Empty.Append(Seq(Function)))));
        AssertError("FOTY0015", () => Deq(Seq(XdmMap.Empty.Put(I(1), Seq(Function))), Seq(I(1))));
    }

    [TestMethod]
    public void TestDeepEqualDeepArrays()
    {
        var a = XdmArray.Empty;
        var b = XdmArray.Empty;
        for (var n = 0; n < 50_000; ++n)
        {
            a = XdmArray.Empty.Append(Seq(a));
            b = XdmArray.Empty.Append(Seq(b));
        }
        Assert.IsTrue(Deq(Seq(a), Seq(b)));
    }

    [TestMethod]
    public void TestDeepEqualNodes()
    {
        var a1 = Elem("a", "x", Elem("b", "y"));
        a1.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("p"), "1"));
        a1.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("urn:x", "q", "x"), "2"));
        var a2 = Elem("a", "x", IXdmNode.CreateComment("ignored"), Elem("b", "y"));
        // attribute order and prefixes do not matter
        a2.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("urn:x", "q", "other"), "2"));
        a2.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("p"), "1"));
        a2.AppendChild(IXdmNode.CreateProcessingInstruction("pi", "ignored"));
        Assert.IsTrue(Deq(Seq(a1), Seq(a2)));

        var a3 = Elem("a", "x", Elem("b", "z"));
        a3.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("p"), "1"));
        a3.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("urn:x", "q"), "2"));
        Assert.IsFalse(Deq(Seq(a1), Seq(a3)));

        var a4 = Elem("a", "x", Elem("b", "y"));
        a4.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("p"), "1"));
        Assert.IsFalse(Deq(Seq(a1), Seq(a4)));

        var a5 = Elem("a", "x", Elem("b", "y"));
        a5.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("p"), "1"));
        a5.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("urn:x", "q"), "3"));
        Assert.IsFalse(Deq(Seq(a1), Seq(a5)));

        // name differences
        Assert.IsFalse(Deq(Seq(Elem("a")), Seq(Elem("b"))));
        Assert.IsFalse(Deq(Seq(IXdmNode.CreateElement(new XdmQName("urn:1", "a"))), Seq(IXdmNode.CreateElement(new XdmQName("urn:2", "a")))));
        // whitespace text matters for untyped elements
        Assert.IsFalse(Deq(Seq(Elem("a", " ")), Seq(Elem("a"))));

        // documents
        var d1 = IXdmNode.CreateDocument();
        d1.AppendChild(IXdmNode.CreateComment("c"));
        d1.AppendChild(Elem("r", "t"));
        var d2 = IXdmNode.CreateDocument();
        d2.AppendChild(Elem("r", "t"));
        Assert.IsTrue(Deq(Seq(d1), Seq(d2)));
        Assert.IsFalse(Deq(Seq(d1), Seq(Elem("r", "t"))));

        // other kinds
        Assert.IsTrue(Deq(Seq(IXdmNode.CreateText("t")), Seq(IXdmNode.CreateText("t"))));
        Assert.IsFalse(Deq(Seq(IXdmNode.CreateText("t")), Seq(IXdmNode.CreateComment("t"))));
        Assert.IsTrue(Deq(Seq(IXdmNode.CreateComment("c")), Seq(IXdmNode.CreateComment("c"))));
        Assert.IsTrue(Deq(Seq(IXdmNode.CreateProcessingInstruction("a", "d")), Seq(IXdmNode.CreateProcessingInstruction("a", "d"))));
        Assert.IsFalse(Deq(Seq(IXdmNode.CreateProcessingInstruction("a", "d")), Seq(IXdmNode.CreateProcessingInstruction("b", "d"))));
        Assert.IsTrue(Deq(Seq(IXdmNode.CreateAttribute(new XdmQName("a"), "v")), Seq(IXdmNode.CreateAttribute(new XdmQName("a"), "v"))));
        Assert.IsFalse(Deq(Seq(IXdmNode.CreateAttribute(new XdmQName("a"), "v")), Seq(IXdmNode.CreateAttribute(new XdmQName("b"), "v"))));
        Assert.IsTrue(AtomicComparator.DeepEqual(Seq(Elem("a", "X")), Seq(Elem("a", "x")), CaseInsensitive, Ctx));
    }

    [TestMethod]
    public void TestDeepEqualDeepTree()
    {
        var root1 = Elem("a");
        var root2 = Elem("a");
        var cur1 = root1;
        var cur2 = root2;
        for (var n = 0; n < 100_000; ++n)
        {
            var new1 = Elem("a");
            var new2 = Elem("a");
            cur1.AppendChild(new1);
            cur2.AppendChild(new2);
            cur1 = new1;
            cur2 = new2;
        }
        cur1.AppendChild(IXdmNode.CreateText("x"));
        cur2.AppendChild(IXdmNode.CreateText("x"));
        Assert.IsTrue(Deq(Seq(root1), Seq(root2)));
        cur2.AppendChild(IXdmNode.CreateText("y"));
        Assert.IsFalse(Deq(Seq(root1), Seq(root2)));
    }

    [TestMethod]
    public void TestIntegerOrderAcrossRepresentations()
    {
        // The int and long fast paths and BigInteger.compareTo must agree at their limits, with
        // either sign and with one operand on each side of a limit
        BigInteger[] values = { BigInteger.Zero,
            BigInteger.One,
            BigInteger.One.Negate(),
            new BigInteger(int.MaxValue),
            new BigInteger(int.MaxValue).Add(BigInteger.One),
            new BigInteger(int.MinValue),
            new BigInteger(int.MinValue).Subtract(BigInteger.One),
            new BigInteger(long.MaxValue),
            new BigInteger(long.MaxValue).Add(BigInteger.One),
            new BigInteger(long.MinValue),
            new BigInteger(long.MinValue).Subtract(BigInteger.One),
            new BigInteger(10).Pow(40),
            new BigInteger(10).Pow(40).Negate() };
        foreach (var left in values)
            foreach (var right in values)
            {
                var expected = Math.Sign(left.CompareTo(right));
                var actual = AtomicComparator.CompareForOrder(XdmAtomic.Integer(left), XdmAtomic.Integer(right), null, Ctx);
                Assert.AreEqual(expected, actual, left + " vs " + right);
                Assert.IsTrue((expected < 0) == AtomicComparator.ValueCompare(ComparisonOp.ValueLt, XdmAtomic.Integer(left), XdmAtomic.Integer(right), null, Ctx));
            }
    }

    private sealed class CaseInsensitiveImpl : ICollation
    {
        public string Uri => "urn:test:ci";

        public int Compare(string left, string right)
        {
            return string.CompareOrdinal(left.ToLowerInvariant(), right.ToLowerInvariant());
        }

        public object GetCollationKey(string value)
        {
            return value.ToLowerInvariant();
        }
    }
}
