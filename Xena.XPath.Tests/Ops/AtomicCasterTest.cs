// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Ops.OpsTestHelper;
using Xena.XPath.Ops;

namespace Xena.XPath.Tests.Ops;

/// <summary>Test class for class AtomicCaster.</summary>
[TestClass]
public sealed class AtomicCasterTest
{
    private static XdmAtomic CastImpl(XdmAtomic value, AtomicType target)
    {
        return AtomicCaster.Cast(value, target, null);
    }

    private static void AssertCast(XdmAtomic value, AtomicType target, string expectedLexical)
    {
        var res = CastImpl(value, target);
        Assert.AreEqual(target, res.Type);
        Assert.AreEqual(expectedLexical, res.Lexical);
    }

    private static void AssertCastError(string code, XdmAtomic value, AtomicType target)
    {
        AssertError(code, () => CastImpl(value, target));
        if (!"XPST0080".Equals(code))
            Assert.IsFalse(AtomicCaster.IsCastable(value, target, null));
    }

    [TestMethod]
    public void TestGoReferenceCases()
    {
        AssertCast(Str("5"), AtomicType.Integer, "5");
        AssertCastError("FORG0001", Str("5.5"), AtomicType.Integer);
        AssertCast(I(5), AtomicType.Double, "5");
        AssertCast(Dbl(3.9), AtomicType.Integer, "3");
        AssertCast(Str("3.14"), AtomicType.Decimal, "3.14");
        AssertCast(Str("true"), AtomicType.Boolean, "true");
        AssertCast(Str("0"), AtomicType.Boolean, "false");
        AssertCast(I(1), AtomicType.Boolean, "true");
        AssertCast(I(255), AtomicType.String, "255");
        AssertCastError("FORG0001", Str("notanumber"), AtomicType.Integer);
        AssertCastError("FORG0001", Str("xyz"), AtomicType.Boolean);
        Assert.IsTrue(AtomicCaster.IsCastable(Str("5"), AtomicType.Integer, null));
        Assert.IsFalse(AtomicCaster.IsCastable(Str("five"), AtomicType.Integer, null));
    }

    [TestMethod]
    public void TestIdentityAndUniversalTargets()
    {
        var a = I(5);
        Assert.AreSame(a, CastImpl(a, AtomicType.Integer));
        AssertCast(Dbl(1e6), AtomicType.String, "1.0E6");
        AssertCast(Dbl(1e6), AtomicType.UntypedAtomic, "1.0E6");
        AssertCast(XdmAtomic.True, AtomicType.UntypedAtomic, "true");
        AssertCast(XdmAtomic.QName(new XdmQName("urn:x", "l", "p")), AtomicType.String, "p:l");
        AssertCast(Untyped(" a "), AtomicType.String, " a ");
    }

    [TestMethod]
    public void TestStringToInteger()
    {
        AssertCast(Str(" 5\n"), AtomicType.Integer, "5");
        AssertCast(Str("+5"), AtomicType.Integer, "5");
        AssertCast(Str("-007"), AtomicType.Integer, "-7");
        AssertCast(Str("123456789012345678901234567890"), AtomicType.Integer, "123456789012345678901234567890");
        AssertCast(Untyped("42"), AtomicType.Integer, "42");
        AssertCastError("FORG0001", Str(""), AtomicType.Integer);
        AssertCastError("FORG0001", Str("1e2"), AtomicType.Integer);
        AssertCastError("FORG0001", Str("3.0"), AtomicType.Long);
        AssertCastError("FORG0001", Str("1 2"), AtomicType.Integer);
    }

    [TestMethod]
    public void TestDerivedIntegerRanges()
    {
        AssertCast(Str("127"), AtomicType.Byte, "127");
        AssertCast(Str("-128"), AtomicType.Byte, "-128");
        AssertCastError("FORG0001", Str("128"), AtomicType.Byte);
        AssertCastError("FORG0001", I(-129), AtomicType.Byte);
        AssertCast(Str("18446744073709551615"), AtomicType.UnsignedLong, "18446744073709551615");
        AssertCastError("FORG0001", Str("18446744073709551616"), AtomicType.UnsignedLong);
        AssertCastError("FORG0001", I(-1), AtomicType.UnsignedByte);
        AssertCast(Str("9223372036854775807"), AtomicType.Long, "9223372036854775807");
        AssertCastError("FORG0001", Str("9223372036854775808"), AtomicType.Long);
        AssertCastError("FORG0001", I(0), AtomicType.PositiveInteger);
        AssertCast(I(0), AtomicType.NonNegativeInteger, "0");
        AssertCast(I(-1), AtomicType.NegativeInteger, "-1");
        AssertCastError("FORG0001", I(0), AtomicType.NegativeInteger);
        AssertCast(I(0), AtomicType.NonPositiveInteger, "0");
        AssertCast(Dbl(300.7), AtomicType.Short, "300");
        AssertCast(XdmAtomic.True, AtomicType.UnsignedByte, "1");
        // derived to base keeps the value with the new type
        AssertCast(XdmAtomic.Of(AtomicType.Byte, new BigInteger(10)), AtomicType.Integer, "10");
        AssertCast(XdmAtomic.Of(AtomicType.Byte, new BigInteger(10)), AtomicType.Decimal, "10");
    }

    [TestMethod]
    public void TestNumericToInteger()
    {
        AssertCast(Dbl(-3.9), AtomicType.Integer, "-3");
        AssertCast(Dec("3.7"), AtomicType.Integer, "3");
        AssertCast(Dec("-3.7"), AtomicType.Integer, "-3");
        AssertCast(Flt(2.5f), AtomicType.Integer, "2");
        AssertCast(Dbl(1e20), AtomicType.Integer, "100000000000000000000");
        AssertCast(Dbl(-0.0), AtomicType.Integer, "0");
        AssertCastError("FOCA0002", Dbl(double.NaN), AtomicType.Integer);
        AssertCastError("FOCA0002", Dbl(double.PositiveInfinity), AtomicType.Integer);
        AssertCastError("FOCA0002", Flt(float.NegativeInfinity), AtomicType.Int);
        Assert.AreEqual(BigDecimal.FromDouble(1e300).ToBigInteger(), CastImpl(Dbl(1e300), AtomicType.Integer).BigIntegerValue);
    }

    [TestMethod]
    public void TestDecimal()
    {
        AssertCast(Str(" .5 "), AtomicType.Decimal, "0.5");
        AssertCast(Str("5."), AtomicType.Decimal, "5");
        AssertCast(Str("-1.50"), AtomicType.Decimal, "-1.5");
        AssertCastError("FORG0001", Str("1e5"), AtomicType.Decimal);
        AssertCastError("FORG0001", Str("INF"), AtomicType.Decimal);
        AssertCastError("FORG0001", Str("."), AtomicType.Decimal);
        AssertCast(I(12), AtomicType.Decimal, "12");
        AssertCast(XdmAtomic.True, AtomicType.Decimal, "1");
        AssertCast(Dbl(-0.0), AtomicType.Decimal, "0");
        AssertCast(Dbl(1e5), AtomicType.Decimal, "100000");
        // The exact value of the double
        AssertCast(Dbl(0.1), AtomicType.Decimal, "0.1000000000000000055511151231257827021181583404541015625");
        AssertCast(Flt(0.5f), AtomicType.Decimal, "0.5");
        AssertCastError("FOCA0002", Dbl(double.NaN), AtomicType.Decimal);
        AssertCastError("FOCA0002", Flt(float.PositiveInfinity), AtomicType.Decimal);
    }

    [TestMethod]
    public void TestDoubleAndFloat()
    {
        AssertCast(Str("1e5"), AtomicType.Double, "100000");
        AssertCast(Str(" -1.5E-3 "), AtomicType.Double, "-0.0015");
        AssertCast(Str("INF"), AtomicType.Double, "INF");
        AssertCast(Str("+INF"), AtomicType.Double, "INF");
        AssertCast(Str("-INF"), AtomicType.Double, "-INF");
        AssertCast(Str("NaN"), AtomicType.Double, "NaN");
        AssertCast(Str("-0"), AtomicType.Double, "-0");
        AssertCast(Str("1e400"), AtomicType.Double, "INF");
        AssertCastError("FORG0001", Str("Infinity"), AtomicType.Double);
        AssertCastError("FORG0001", Str("inf"), AtomicType.Double);
        AssertCastError("FORG0001", Str("0x10"), AtomicType.Double);
        AssertCastError("FORG0001", Str("1d"), AtomicType.Double);
        AssertCastError("FORG0001", Str("1.5f"), AtomicType.Float);
        AssertCastError("FORG0001", Str(""), AtomicType.Float);

        AssertCast(Str("1.01"), AtomicType.Float, "1.01");
        Assert.AreEqual(1.01f, CastImpl(Str("1.01"), AtomicType.Float).Value);
        // float to double widens the binary32 value
        AssertCast(Flt(1.01f), AtomicType.Double, "1.0099999904632568");
        AssertCast(Dec("1.01"), AtomicType.Float, "1.01");
        AssertCast(I(16777217), AtomicType.Float, "1.6777216E7");
        AssertCast(Dbl(1e40), AtomicType.Float, "INF");
        AssertCast(XdmAtomic.False, AtomicType.Float, "0");
        AssertCast(XdmAtomic.True, AtomicType.Double, "1");
        AssertCast(Dec("123456789012345678901234567890"), AtomicType.Double, "1.2345678901234568E29");
    }

    [TestMethod]
    public void TestBoolean()
    {
        AssertCast(Str(" true\t"), AtomicType.Boolean, "true");
        AssertCast(Str("1"), AtomicType.Boolean, "true");
        AssertCast(Untyped("false"), AtomicType.Boolean, "false");
        AssertCastError("FORG0001", Str("TRUE"), AtomicType.Boolean);
        AssertCastError("FORG0001", Str("yes"), AtomicType.Boolean);
        AssertCast(I(0), AtomicType.Boolean, "false");
        AssertCast(I(-2), AtomicType.Boolean, "true");
        AssertCast(Dec("0.0"), AtomicType.Boolean, "false");
        AssertCast(Dbl(double.NaN), AtomicType.Boolean, "false");
        AssertCast(Dbl(-0.0), AtomicType.Boolean, "false");
        AssertCast(Flt(0.1f), AtomicType.Boolean, "true");
    }

    [TestMethod]
    public void TestDerivedStrings()
    {
        AssertCast(Str("a\tb\nc "), AtomicType.NormalizedString, "a b c ");
        AssertCast(Str("  a   b  "), AtomicType.Token, "a b");
        AssertCast(Str(" a"), AtomicType.Token, " a");
        AssertCast(Str(" en-US "), AtomicType.Language, "en-US");
        AssertCastError("FORG0001", Str("toolongtag1"), AtomicType.Language);
        AssertCastError("FORG0001", Str("en_US"), AtomicType.Language);
        AssertCast(XdmAtomic.True, AtomicType.Language, "true");
        AssertCastError("FORG0001", Str("a:b"), AtomicType.NCName);
        AssertCast(Str("a:b"), AtomicType.Name, "a:b");
        AssertCast(Str("123"), AtomicType.NmToken, "123");
        AssertCastError("FORG0001", Str("a b"), AtomicType.NmToken);
        AssertCast(Str(" id1 "), AtomicType.Id, "id1");
        AssertCast(Str("r"), AtomicType.IdRef, "r");
        AssertCast(Str("e"), AtomicType.Entity, "e");
        AssertCastError("FORG0001", I(1), AtomicType.NCName);
        AssertCastError("FORG0001", Str(""), AtomicType.Name);
        AssertCast(Dbl(1e6), AtomicType.Token, "1.0E6");
        AssertCast(XdmAtomic.AnyUri("http://x"), AtomicType.Token, "http://x");
        // NCName to Name: stays valid
        AssertCast(XdmAtomic.Of(AtomicType.NCName, "abc"), AtomicType.Name, "abc");
    }

    [TestMethod]
    public void TestAnyUri()
    {
        AssertCast(Str(" http://x/ a "), AtomicType.AnyUri, "http://x/ a");
        AssertCast(Untyped("rel/path"), AtomicType.AnyUri, "rel/path");
        AssertCastError("FORG0001", Str("%zz"), AtomicType.AnyUri);
        AssertCastError("FORG0001", Str(":a"), AtomicType.AnyUri);
        AssertCastError("XPTY0004", I(1), AtomicType.AnyUri);
        AssertCastError("XPTY0004", XdmAtomic.AnyUri("x"), AtomicType.Integer);
        AssertCastError("XPTY0004", XdmAtomic.True, AtomicType.AnyUri);
    }

    [TestMethod]
    public void TestBinary()
    {
        AssertCast(Str("0fa0"), AtomicType.HexBinary, "0FA0");
        AssertCast(Str(" "), AtomicType.HexBinary, "");
        AssertCastError("FORG0001", Str("0fa"), AtomicType.HexBinary);
        AssertCastError("FORG0001", Str("zz"), AtomicType.HexBinary);
        AssertCast(Str("AQID"), AtomicType.Base64Binary, "AQID");
        AssertCast(Str("A Q\nI D"), AtomicType.Base64Binary, "AQID");
        AssertCastError("FORG0001", Str("AQJ="), AtomicType.Base64Binary);
        AssertCastError("FORG0001", Str("AQI"), AtomicType.Base64Binary);
        AssertCast(CastImpl(Str("AQID"), AtomicType.Base64Binary), AtomicType.HexBinary, "010203");
        AssertCast(CastImpl(Str("0102"), AtomicType.HexBinary), AtomicType.Base64Binary, "AQI=");
        AssertCastError("XPTY0004", I(1), AtomicType.HexBinary);
        AssertCastError("XPTY0004", CastImpl(Str("01"), AtomicType.HexBinary), AtomicType.Integer);
    }

    [TestMethod]
    public void TestQName()
    {
        var sc = new StaticContext();
        sc.DeclareNamespace("p", "urn:p");
        sc.SetDefaultElementNamespace("urn:default");

        var res = AtomicCaster.Cast(Str(" p:l "), AtomicType.QName, sc);
        Assert.AreEqual(new XdmQName("urn:p", "l"), res.Value);
        Assert.AreEqual("p:l", res.Lexical);

        res = AtomicCaster.Cast(Str("l"), AtomicType.QName, sc);
        Assert.AreEqual(new XdmQName("urn:default", "l"), res.Value);

        // untypedAtomic is allowed since XPath 3.0
        res = AtomicCaster.Cast(Untyped("ncname"), AtomicType.QName, sc);
        Assert.AreEqual(new XdmQName("urn:default", "ncname"), res.Value);
        res = AtomicCaster.CastFromString("p:x", AtomicType.QName, sc);
        Assert.AreEqual(new XdmQName("urn:p", "x"), res.Value);

        AssertError("FONS0004", () => AtomicCaster.Cast(Str("q:l"), AtomicType.QName, sc));
        AssertError("FONS0004", () => AtomicCaster.Cast(Str("p:l"), AtomicType.QName, null));
        AssertError("FORG0001", () => AtomicCaster.Cast(Str("1a"), AtomicType.QName, sc));
        AssertError("FORG0001", () => AtomicCaster.Cast(Str(""), AtomicType.QName, sc));
        AssertError("FORG0001", () => AtomicCaster.Cast(Untyped("an arbitrary string"), AtomicType.QName, sc));
        Assert.AreEqual(new XdmQName(XdmConstants.NsXml, "lang"), AtomicCaster.Cast(Str("xml:lang"), AtomicType.QName, null).Value);
        Assert.AreEqual(new XdmQName("", "l"), AtomicCaster.Cast(Str("l"), AtomicType.QName, null).Value);

        AssertCastError("XPTY0004", I(1), AtomicType.QName);
        AssertCastError("XPTY0004", XdmAtomic.AnyUri("x"), AtomicType.QName);
        AssertCastError("XPTY0004", XdmAtomic.QName(new XdmQName("l")), AtomicType.Integer);
        // NOTATION shares the value space
        res = CastImpl(XdmAtomic.Of(AtomicType.Notation, new XdmQName("urn:n", "n", "p")), AtomicType.QName);
        Assert.AreEqual(AtomicType.QName, res.Type);
        Assert.AreEqual("p:n", res.Lexical);
    }

    [TestMethod]
    public void TestSpecialTargets()
    {
        AssertCastError("XPST0080", Str("a"), AtomicType.Notation);
        AssertCastError("XPST0080", Str("a"), AtomicType.AnyAtomicType);
        AssertError("XPST0080", () => AtomicCaster.IsCastable(Str("a"), AtomicType.Notation, null));
        AssertCastError("FORG0001", I(1), AtomicType.Error);
        AssertCastError("FORG0001", Str("boo"), AtomicType.Error);
        var a = I(17);
        Assert.AreSame(a, CastImpl(a, AtomicType.Numeric));
        var res = CastImpl(Str("12"), AtomicType.Numeric);
        Assert.AreEqual(AtomicType.Double, res.Type);
    }

    [TestMethod]
    public void TestDisallowedCasts()
    {
        AssertCastError("XPTY0004", XdmAtomic.True, AtomicType.HexBinary);
        AssertCastError("XPTY0004", I(1), AtomicType.Date);
        AssertCastError("XPTY0004", I(1), AtomicType.Duration);
        AssertCastError("XPTY0004", Dbl(1), AtomicType.QName);
    }

    [TestMethod]
    public void TestDateTimeDelegation()
    {
        AssertCast(Str("2004-01-15"), AtomicType.Date, "2004-01-15");
        AssertCast(Str("2004-01-15T12:30:00"), AtomicType.DateTime, "2004-01-15T12:30:00");
        AssertCast(Str("P1Y2M"), AtomicType.YearMonthDuration, "P1Y2M");
        AssertCast(Str("PT1H30M"), AtomicType.DayTimeDuration, "PT1H30M");
        AssertCast(CastImpl(Str("2004-01-15T12:30:00"), AtomicType.DateTime), AtomicType.Date, "2004-01-15");
        AssertCast(CastImpl(Str("2004-01-15"), AtomicType.Date), AtomicType.GYear, "2004");
        AssertCast(CastImpl(Str("P1Y2M3D"), AtomicType.Duration), AtomicType.YearMonthDuration, "P1Y2M");
        AssertCastError("FORG0001", Str("2004-01-15T12:30:00"), AtomicType.DateTimeStamp);
        AssertCastError("FORG0001", Str("2004-13-15"), AtomicType.Date);
        AssertCastError("XPTY0004", CastImpl(Str("2004-01-15"), AtomicType.Date), AtomicType.Duration);
        AssertCastError("XPTY0004", CastImpl(Str("2004-01-15"), AtomicType.Date), AtomicType.Integer);
        AssertCastError("XPTY0004", CastImpl(Str("12:00:00"), AtomicType.Time), AtomicType.Date);
        AssertCast(CastImpl(Str("2004-01-15"), AtomicType.Date), AtomicType.String, "2004-01-15");
    }
}
