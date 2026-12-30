// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Value;

/// <summary>Test class for class XdmDurationValue.</summary>
[TestClass]
public sealed class XdmDurationValueTest
{
    private static void RoundTrip(AtomicType type, string @in, string expected)
    {
        Assert.AreEqual(expected, XdmDurationValue.Parse(type, @in).ToLexical(type), @in);
    }

    private static void Invalid(AtomicType type, string @in)
    {
        try
        {
            XdmDurationValue.Parse(type, @in);
            Assert.Fail("Expected FORG0001 for " + type + " '" + @in + "'");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FORG0001", ex.Code, @in);
        }
    }

    [TestMethod]
    public void TestDuration()
    {
        var e = AtomicType.Duration;
        RoundTrip(e, "P1Y2M3DT10H30M23S", "P1Y2M3DT10H30M23S");
        RoundTrip(e, "-P1Y2M3DT10H30M23.25S", "-P1Y2M3DT10H30M23.25S");
        RoundTrip(e, "P0Y", "PT0S");
        RoundTrip(e, "PT0S", "PT0S");
        RoundTrip(e, "-PT0S", "PT0S");
        RoundTrip(e, "P13M", "P1Y1M");
        RoundTrip(e, "PT36H", "P1DT12H");
        RoundTrip(e, "PT1M1231.432S", "PT21M31.432S");
        RoundTrip(e, "P31DT3H2M10.001S", "P31DT3H2M10.001S");
        RoundTrip(e, "P1Y", "P1Y");
        RoundTrip(e, "P1Y0M0D", "P1Y");
        RoundTrip(e, "PT0.000S", "PT0S");
        RoundTrip(e, "P1234567890DT1.123456789012S", "P1234567890DT1.123456789012S");
        RoundTrip(e, "P768614336404564650Y", "P768614336404564650Y");
        Invalid(e, "P");
        Invalid(e, "PT");
        Invalid(e, "P1YT");
        Invalid(e, "1Y");
        Invalid(e, "P-1Y");
        Invalid(e, "P1.5Y");
        Invalid(e, "PT1.5H");
        Invalid(e, "PT.5S");
        Invalid(e, "PT5.S");
        Invalid(e, "P1D2Y");
        Invalid(e, "PT1S2M");
        Invalid(e, "P1Y1Y");
        Invalid(e, "P1H");
        Invalid(e, "PT1D");
        Invalid(e, "p1Y");
        Invalid(e, "P768614336404564651Y");
    }

    [TestMethod]
    public void TestYearMonthDuration()
    {
        var e = AtomicType.YearMonthDuration;
        RoundTrip(e, "P1Y2M", "P1Y2M");
        RoundTrip(e, "-P2Y6M", "-P2Y6M");
        RoundTrip(e, "P0Y", "P0M");
        RoundTrip(e, "P24M", "P2Y");
        RoundTrip(e, "-P0M", "P0M");
        Invalid(e, "P1D");
        Invalid(e, "P1Y1D");
        Invalid(e, "PT1H");
        Invalid(e, "P1YT0S");
    }

    [TestMethod]
    public void TestDayTimeDuration()
    {
        var e = AtomicType.DayTimeDuration;
        RoundTrip(e, "P3DT4H5M6S", "P3DT4H5M6S");
        RoundTrip(e, "-PT4H5M", "-PT4H5M");
        RoundTrip(e, "PT0S", "PT0S");
        RoundTrip(e, "P0D", "PT0S");
        RoundTrip(e, "PT24H", "P1D");
        RoundTrip(e, "PT3.10S", "PT3.1S");
        Invalid(e, "P1Y");
        Invalid(e, "P1M");
        Invalid(e, "P0Y1D");
    }

    [TestMethod]
    public void TestValue()
    {
        var a = XdmDurationValue.Parse(AtomicType.Duration, "P1Y");
        var b = XdmDurationValue.Parse(AtomicType.YearMonthDuration, "P12M");
        Assert.AreEqual(a, b);
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        Assert.AreEqual(12, a.Months);
        Assert.AreEqual(BigDecimal.Zero, a.Seconds);

        var c = XdmDurationValue.Parse(AtomicType.DayTimeDuration, "PT1.50S");
        var d = XdmDurationValue.Of(0, BigDecimal.Parse("1.5"));
        Assert.AreEqual(c, d);
        Assert.AreEqual(c.GetHashCode(), d.GetHashCode());
        Assert.AreNotEqual(c, a);

        var e = XdmDurationValue.Parse(AtomicType.Duration, "-P1MT1S");
        Assert.AreEqual(-1, e.Months);
        Assert.AreEqual(BigDecimal.Parse("-1"), e.Seconds);
        Assert.IsTrue(e.IsNegative);
        Assert.AreEqual("P1MT1S", e.Negate().ToLexical(AtomicType.Duration));
        Assert.AreEqual("-P1M", e.ToLexical(AtomicType.YearMonthDuration));
        Assert.AreEqual("-PT1S", e.ToLexical(AtomicType.DayTimeDuration));
        Assert.IsTrue(XdmDurationValue.Of(0, BigDecimal.Zero).IsZero);

        Assert.Throws<ArgumentException>(() => XdmDurationValue.Of(1, BigDecimal.One.Negate()));
    }
}
