// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath.Numerics;
using Xena.XPath.Xdm;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Value;

/// <summary>Test class for class AtomicLexical.</summary>
[TestClass]
public sealed class AtomicLexicalTest
{
    private static void AssertDouble(string expected, double d)
    {
        Assert.AreEqual(expected, AtomicLexical.FormatDouble(d));
        Assert.AreEqual(expected, XdmAtomic.Double(d).Lexical);
    }

    private static void AssertFloat(string expected, float f)
    {
        Assert.AreEqual(expected, AtomicLexical.FormatFloat(f));
        Assert.AreEqual(expected, XdmAtomic.Float(f).Lexical);
    }

    [TestMethod]
    public void TestDoubleSpecialValues()
    {
        AssertDouble("NaN", double.NaN);
        AssertDouble("INF", double.PositiveInfinity);
        AssertDouble("-INF", double.NegativeInfinity);
        AssertDouble("0", 0d);
        AssertDouble("-0", -0d);
    }

    [TestMethod]
    public void TestDoublePlainRange()
    {
        AssertDouble("1", 1d);
        AssertDouble("-1", -1d);
        AssertDouble("1.5", 1.5);
        AssertDouble("100", 100d);
        AssertDouble("123456.789", 123456.789);
        AssertDouble("999999", 999999d);
        AssertDouble("999999.9", 999999.9);
        AssertDouble("0.000001", 1e-6);
        AssertDouble("0.0000015", 1.5e-6);
        AssertDouble("0.001", 0.001);
        AssertDouble("0.1", 0.1);
        AssertDouble("0.30000000000000004", 0.1 + 0.2);
        AssertDouble("-0.5", -0.5);
    }

    [TestMethod]
    public void TestDoubleExponentRange()
    {
        AssertDouble("1.0E6", 1e6);
        AssertDouble("1.0000001E6", 1000000.1);
        AssertDouble("1.2345678E7", 12345678d);
        AssertDouble("1.0E22", 1e22);
        AssertDouble("1.0E21", 1e21);
        AssertDouble("1.0E23", 1e23);
        AssertDouble("-1.5E10", -1.5e10);
        AssertDouble("9.99E-7", 9.99e-7);
        AssertDouble("1.0E-7", 1e-7);
        AssertDouble("1.26743233E15", 1.26743233E15);
        AssertDouble("4.9E-324", double.Epsilon);
        AssertDouble("1.7976931348623157E308", double.MaxValue);
        AssertDouble("-1.0E-300", -1e-300);
    }

    [TestMethod]
    public void TestFloat()
    {
        AssertFloat("NaN", float.NaN);
        AssertFloat("INF", float.PositiveInfinity);
        AssertFloat("-INF", float.NegativeInfinity);
        AssertFloat("0", 0f);
        AssertFloat("-0", -0f);
        // float precision: shortest digits at 32 bit, not the widened double
        AssertFloat("1.01", 1.01f);
        AssertFloat("0.1", 0.1f);
        AssertFloat("0.3", 0.1f + 0.2f);
        AssertFloat("1.0E6", 1e6f);
        AssertFloat("999999", 999999f);
        AssertFloat("1.6777216E7", 16777216f);
        AssertFloat("3.4028235E38", float.MaxValue);
        AssertFloat("1.4E-45", float.Epsilon);
        // The float nearest 1e-6 is slightly below 1e-6
        AssertFloat("1.0E-6", 1e-6f);
        AssertFloat("0.0000011", 1.1e-6f);
        AssertFloat("-2.5", -2.5f);
    }

    [TestMethod]
    public void TestDecimal()
    {
        Assert.AreEqual("1.5", AtomicLexical.FormatDecimal(BigDecimal.Parse("1.5")));
        Assert.AreEqual("10", AtomicLexical.FormatDecimal(BigDecimal.Parse("10.00")));
        Assert.AreEqual("1000", AtomicLexical.FormatDecimal(BigDecimal.Parse("1E+3")));
        Assert.AreEqual("0", AtomicLexical.FormatDecimal(BigDecimal.Parse("0.000")));
        Assert.AreEqual("0", AtomicLexical.FormatDecimal(BigDecimal.Parse("-0.0")));
        Assert.AreEqual("-0.5", AtomicLexical.FormatDecimal(BigDecimal.Parse("-0.50")));
        Assert.AreEqual("0.0000000001", AtomicLexical.FormatDecimal(BigDecimal.Parse("1E-10")));
        Assert.AreEqual("123456789012345678901234567890.1234567890123456789", AtomicLexical.FormatDecimal(BigDecimal.Parse("123456789012345678901234567890.12345678901234567890")));
        Assert.AreEqual("1.5", XdmAtomic.Decimal(BigDecimal.Parse("1.50")).Lexical);
    }

    [TestMethod]
    public void TestOtherTypes()
    {
        Assert.AreEqual("42", XdmAtomic.Integer(42).Lexical);
        Assert.AreEqual("-7", XdmAtomic.Integer(-7).Lexical);
        Assert.AreEqual("123456789012345678901234567890", XdmAtomic.Integer(BigInteger.Parse("123456789012345678901234567890", CultureInfo.InvariantCulture)).Lexical);
        Assert.AreEqual("127", XdmAtomic.Of(AtomicType.Byte, new BigInteger(127)).Lexical);
        Assert.AreEqual("true", XdmAtomic.True.Lexical);
        Assert.AreEqual("false", XdmAtomic.False.Lexical);
        Assert.AreEqual("hi", XdmAtomic.String("hi").Lexical);
        Assert.AreEqual(" u ", XdmAtomic.Untyped(" u ").Lexical);
        Assert.AreEqual("http://x", XdmAtomic.AnyUri("http://x").Lexical);
        Assert.AreEqual("0FA0", XdmAtomic.Of(AtomicType.HexBinary, new byte[] { 0x0f, (byte)0xa0 }).Lexical);
        Assert.AreEqual("", XdmAtomic.Of(AtomicType.HexBinary, new byte[0]).Lexical);
        Assert.AreEqual("AQID", XdmAtomic.Of(AtomicType.Base64Binary, new byte[] { 1, 2, 3 }).Lexical);
        Assert.AreEqual("AQI=", XdmAtomic.Of(AtomicType.Base64Binary, new byte[] { 1, 2 }).Lexical);
        Assert.AreEqual("p:l", XdmAtomic.QName(new XdmQName("urn:x", "l", "p")).Lexical);
        Assert.AreEqual("l", XdmAtomic.QName(new XdmQName("urn:x", "l")).Lexical);
        Assert.AreEqual("p:n", XdmAtomic.Of(AtomicType.Notation, new XdmQName("urn:x", "n", "p")).Lexical);
    }

    [TestMethod]
    public void TestDateTimeDelegation()
    {
        var date = XdmAtomic.Of(AtomicType.Date, XdmDateTimeValue.Parse(AtomicType.Date, "2004-01-15"));
        Assert.AreEqual("2004-01-15", date.Lexical);
        var dur = XdmAtomic.Of(AtomicType.Duration, XdmDurationValue.Parse(AtomicType.Duration, "P1Y2M3DT4H"));
        Assert.AreEqual("P1Y2M3DT4H", dur.Lexical);
    }
}
