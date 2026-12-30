// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Value;

/// <summary>Test class for class XdmDateTimeValue.</summary>
[TestClass]
public sealed class XdmDateTimeValueTest
{
    private static void RoundTrip(AtomicType type, string @in, string expected)
    {
        Assert.AreEqual(expected, XdmDateTimeValue.Parse(type, @in).ToLexical(type), @in);
    }

    private static void Invalid(AtomicType type, string @in, string code)
    {
        try
        {
            XdmDateTimeValue.Parse(type, @in);
            Assert.Fail("Expected " + code + " for " + type + " '" + @in + "'");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, @in);
        }
    }

    private static int Cmp(AtomicType type, string s1, string s2, int implicitTz)
    {
        return Math.Sign(XdmDateTimeValue.Parse(type, s1)
                                                                                      .CompareTo(XdmDateTimeValue.Parse(type, s2), type, implicitTz));
    }

    [TestMethod]
    public void TestDateTimeLexical()
    {
        var e = AtomicType.DateTime;
        RoundTrip(e, "2004-05-06T07:08:09", "2004-05-06T07:08:09");
        RoundTrip(e, "2004-05-06T07:08:09.5", "2004-05-06T07:08:09.5");
        RoundTrip(e, "2004-05-06T07:08:09.500", "2004-05-06T07:08:09.5");
        RoundTrip(e, "2004-05-06T07:08:09.000", "2004-05-06T07:08:09");
        RoundTrip(e, "2004-05-06T07:08:09.110", "2004-05-06T07:08:09.11");
        RoundTrip(e, "2004-05-06T07:08:09.123456789012345", "2004-05-06T07:08:09.123456789012345");
        RoundTrip(e, "2004-05-06T07:08:09Z", "2004-05-06T07:08:09Z");
        RoundTrip(e, "2004-05-06T07:08:09+00:00", "2004-05-06T07:08:09Z");
        RoundTrip(e, "2004-05-06T07:08:09-00:00", "2004-05-06T07:08:09Z");
        RoundTrip(e, "2004-05-06T07:08:09+14:00", "2004-05-06T07:08:09+14:00");
        RoundTrip(e, "2004-05-06T07:08:09-05:30", "2004-05-06T07:08:09-05:30");
        RoundTrip(e, "  2004-05-06T07:08:09\n", "2004-05-06T07:08:09");
        // 24:00:00 is the first instant of the next day
        RoundTrip(e, "1999-12-31T24:00:00", "2000-01-01T00:00:00");
        RoundTrip(e, "2000-02-28T24:00:00.000Z", "2000-02-29T00:00:00Z");
        // Years beyond 9999, year 0 and negative years
        RoundTrip(e, "12345-01-01T00:00:00", "12345-01-01T00:00:00");
        RoundTrip(e, "0000-01-01T00:00:00", "0000-01-01T00:00:00");
        RoundTrip(e, "-0001-01-01T00:00:00", "-0001-01-01T00:00:00");
        RoundTrip(e, "-12345-01-01T00:00:00", "-12345-01-01T00:00:00");
        RoundTrip(e, "999999999-12-31T23:59:59.999", "999999999-12-31T23:59:59.999");
    }

    [TestMethod]
    public void TestDateTimeInvalid()
    {
        var e = AtomicType.DateTime;
        Invalid(e, "2004-05-06", "FORG0001");
        Invalid(e, "2004-05-06T07:08", "FORG0001");
        Invalid(e, "2004-5-06T07:08:09", "FORG0001");
        Invalid(e, "04-05-06T07:08:09", "FORG0001");
        Invalid(e, "02004-05-06T07:08:09", "FORG0001");
        Invalid(e, "2004-13-06T07:08:09", "FORG0001");
        Invalid(e, "2004-00-06T07:08:09", "FORG0001");
        Invalid(e, "2004-02-30T07:08:09", "FORG0001");
        Invalid(e, "2003-02-29T07:08:09", "FORG0001");
        Invalid(e, "1900-02-29T07:08:09", "FORG0001");
        Invalid(e, "2004-04-31T07:08:09", "FORG0001");
        Invalid(e, "2004-05-06T25:00:00", "FORG0001");
        Invalid(e, "2004-05-06T24:00:01", "FORG0001");
        Invalid(e, "2004-05-06T24:01:00", "FORG0001");
        Invalid(e, "2004-05-06T24:00:00.001", "FORG0001");
        Invalid(e, "2004-05-06T07:60:00", "FORG0001");
        Invalid(e, "2004-05-06T07:08:60", "FORG0001");
        Invalid(e, "2004-05-06T07:08:09.", "FORG0001");
        Invalid(e, "2004-05-06T07:08:09+14:01", "FORG0001");
        Invalid(e, "2004-05-06T07:08:09+15:00", "FORG0001");
        Invalid(e, "2004-05-06T07:08:09+05:60", "FORG0001");
        Invalid(e, "2004-05-06T07:08:09+0500", "FORG0001");
        Invalid(e, "2004-05-06T07:08:09z", "FORG0001");
        Invalid(e, "2004-05-06t07:08:09", "FORG0001");
        Invalid(e, "", "FORG0001");
        Invalid(e, "2004-05-06T07:08:09 Z", "FORG0001");
        // Year overflow: an implementation limit
        Invalid(e, "-25252734927766555-06-06T00:00:00", "FODT0001");
        Invalid(AtomicType.Date, "25252734927766555-07-29", "FODT0001");
    }

    [TestMethod]
    public void TestDateTimeStamp()
    {
        RoundTrip(AtomicType.DateTimeStamp, "2004-05-06T07:08:09Z", "2004-05-06T07:08:09Z");
        Invalid(AtomicType.DateTimeStamp, "2004-05-06T07:08:09", "FORG0001");
    }

    [TestMethod]
    public void TestDateAndTime()
    {
        RoundTrip(AtomicType.Date, "2004-05-06", "2004-05-06");
        RoundTrip(AtomicType.Date, "2004-05-06-05:00", "2004-05-06-05:00");
        RoundTrip(AtomicType.Date, "2000-02-29Z", "2000-02-29Z");
        RoundTrip(AtomicType.Date, "-0044-03-15", "-0044-03-15");
        Invalid(AtomicType.Date, "2004-05-06T00:00:00", "FORG0001");
        Invalid(AtomicType.Date, "2004-05", "FORG0001");

        RoundTrip(AtomicType.Time, "07:08:09", "07:08:09");
        RoundTrip(AtomicType.Time, "07:08:09.010Z", "07:08:09.01Z");
        RoundTrip(AtomicType.Time, "23:59:59.999999999-14:00", "23:59:59.999999999-14:00");
        // For xs:time, 24:00:00 is 00:00:00 of the same (reference) day
        RoundTrip(AtomicType.Time, "24:00:00", "00:00:00");
        Assert.AreEqual(0, Cmp(AtomicType.Time, "24:00:00", "00:00:00", 0));
        Invalid(AtomicType.Time, "24:00:01", "FORG0001");
        Invalid(AtomicType.Time, "7:08:09", "FORG0001");
        Invalid(AtomicType.Time, "07:08", "FORG0001");
    }

    [TestMethod]
    public void TestGregorianTypes()
    {
        RoundTrip(AtomicType.GYear, "2004", "2004");
        RoundTrip(AtomicType.GYear, "-0012Z", "-0012Z");
        RoundTrip(AtomicType.GYear, "0000", "0000");
        RoundTrip(AtomicType.GYearMonth, "2004-02+01:00", "2004-02+01:00");
        RoundTrip(AtomicType.GMonth, "--12", "--12");
        RoundTrip(AtomicType.GMonthDay, "--02-29", "--02-29");
        RoundTrip(AtomicType.GMonthDay, "--12-31Z", "--12-31Z");
        RoundTrip(AtomicType.GDay, "---31", "---31");
        RoundTrip(AtomicType.GDay, "---01-14:00", "---01-14:00");
        Invalid(AtomicType.GYear, "204", "FORG0001");
        Invalid(AtomicType.GYear, "02004", "FORG0001");
        Invalid(AtomicType.GYearMonth, "2004-13", "FORG0001");
        Invalid(AtomicType.GMonth, "--13", "FORG0001");
        Invalid(AtomicType.GMonth, "--12--", "FORG0001");
        Invalid(AtomicType.GMonthDay, "--02-30", "FORG0001");
        Invalid(AtomicType.GMonthDay, "--04-31", "FORG0001");
        Invalid(AtomicType.GDay, "---32", "FORG0001");
        Invalid(AtomicType.GDay, "---00", "FORG0001");
        Invalid(AtomicType.GDay, "--01", "FORG0001");
    }

    [TestMethod]
    public void TestLeapYears()
    {
        Assert.IsTrue(DateTimeCalendar.IsLeapYear(2000));
        Assert.IsTrue(DateTimeCalendar.IsLeapYear(2004));
        Assert.IsFalse(DateTimeCalendar.IsLeapYear(1900));
        Assert.IsFalse(DateTimeCalendar.IsLeapYear(2003));
        // Year 0 (1 BCE) is a leap year; so is -4 (5 BCE)
        Assert.IsTrue(DateTimeCalendar.IsLeapYear(0));
        Assert.IsTrue(DateTimeCalendar.IsLeapYear(-4));
        Assert.IsFalse(DateTimeCalendar.IsLeapYear(-1));
        RoundTrip(AtomicType.Date, "0000-02-29", "0000-02-29");
        Invalid(AtomicType.Date, "-0001-02-29", "FORG0001");
    }

    [TestMethod]
    public void TestCompare()
    {
        var e = AtomicType.DateTime;
        Assert.AreEqual(0, Cmp(e, "2002-04-02T12:00:00-01:00", "2002-04-02T17:00:00+04:00", 0));
        Assert.AreEqual(-1, Cmp(e, "2002-04-02T12:00:00", "2002-04-02T23:00:00+06:00", 0));
        // Implicit timezone -05:00
        Assert.AreEqual(0, Cmp(e, "2002-04-02T12:00:00", "2002-04-02T17:00:00Z", -300));
        Assert.AreEqual(0, Cmp(e, "1999-12-31T24:00:00", "2000-01-01T00:00:00", 0));
        Assert.AreEqual(1, Cmp(e, "2000-01-01T00:00:00.0000001", "2000-01-01T00:00:00", 0));
        Assert.AreEqual(-1, Cmp(e, "-0001-01-01T00:00:00", "0000-01-01T00:00:00", 0));
        Assert.AreEqual(0, Cmp(AtomicType.Date, "2004-12-25Z", "2004-12-25+00:00", 0));
        Assert.AreEqual(0, Cmp(AtomicType.Date, "2004-12-25-12:00", "2004-12-26+12:00", 0));
        // xs:time compares on the reference date 1972-12-31
        Assert.AreEqual(-1, Cmp(AtomicType.Time, "08:00:00+09:00", "17:00:00-06:00", 0));
        Assert.AreEqual(0, Cmp(AtomicType.Time, "21:30:00+10:30", "06:00:00-05:00", 0));
        // g* types (equality only matters)
        Assert.AreEqual(1, Cmp(AtomicType.GYear, "2005-12:00", "2005+12:00", 0));
        Assert.AreEqual(0, Cmp(AtomicType.GDay, "---12-05:00", "---12", -300));
        Assert.AreEqual(0, Cmp(AtomicType.GMonthDay, "--12-25-14:00", "--12-26+10:00", 0));
    }

    [TestMethod]
    public void TestAccessorsAndFactories()
    {
        var v = XdmDateTimeValue.Parse(AtomicType.DateTime, "2004-05-06T07:08:09.25-05:30");
        Assert.AreEqual(2004, v.Year);
        Assert.AreEqual(5, v.Month);
        Assert.AreEqual(6, v.Day);
        Assert.AreEqual(7, v.Hour);
        Assert.AreEqual(8, v.Minute);
        Assert.AreEqual(BigDecimal.Parse("9.25"), v.Second);
        Assert.IsTrue(v.HasTimezone);
        Assert.AreEqual(-330, v.TimezoneMinutes);
        Assert.AreEqual((-330), v.Timezone);
        Assert.IsNull(v.WithTimezone(null).Timezone);

        var v2 = XdmDateTimeValue.Of(2004, 5, 6, 7, 8, BigDecimal.Parse("9.250"), (-330));
        Assert.AreEqual(v, v2);
        Assert.AreEqual(v.GetHashCode(), v2.GetHashCode());

        var v3 = XdmDateTimeValue.OfEpochSeconds(v.GetEpochSeconds(0), (60));
        Assert.AreEqual("2004-05-06T13:38:09.25+01:00", v3.ToLexical(AtomicType.DateTime));
        Assert.AreEqual(0, v.CompareTo(v3, AtomicType.DateTime, 0));

        var v4 = XdmDateTimeValue.OfOffsetDateTime(new DateTimeOffset(2020, 2, 29, 23, 59, 58, 123, TimeSpan.FromHours(2)));
        Assert.AreEqual("2020-02-29T23:59:58.123+02:00", v4.ToLexical(AtomicType.DateTime));

        Assert.AreEqual("1970-01-01T00:00:00", XdmDateTimeValue.OfEpochSeconds(BigDecimal.Zero, null).ToLexical(AtomicType.DateTime));
        Assert.AreEqual("1969-12-31T23:59:59.5", XdmDateTimeValue.OfEpochSeconds(BigDecimal.Parse("-0.5"), null).ToLexical(AtomicType.DateTime));
    }

    [TestMethod]
    public void TestCalendar()
    {
        // 1970-01-01 was a Thursday
        Assert.AreEqual(4, DateTimeCalendar.GetIsoDayOfWeek(0));
        Assert.AreEqual(0, DateTimeCalendar.GetEpochDay(1970, 1, 1));
        Assert.AreEqual(11017, DateTimeCalendar.GetEpochDay(2000, 3, 1));
        var a = DateTimeCalendar.GetCivilFromEpochDay(DateTimeCalendar.GetEpochDay(-4713, 11, 24));
        Assert.AreEqual(-4713, a[0]);
        Assert.AreEqual(11, a[1]);
        Assert.AreEqual(24, a[2]);
        Assert.AreEqual(366, DateTimeCalendar.GetDayOfYear(2004, 12, 31));
        // ISO weeks: 2005-01-01 belongs to week 53 of 2004, 2008-12-29 to week 1
        // of 2009
        Assert.AreEqual(53, DateTimeCalendar.GetIsoWeekOfYear(2005, 1, 1));
        Assert.AreEqual(1, DateTimeCalendar.GetIsoWeekOfYear(2008, 12, 29));
        Assert.AreEqual(1, DateTimeCalendar.GetIsoWeekOfYear(2004, 1, 1));
        // 2005-12-01 is a Thursday: week 1 of December
        Assert.AreEqual(1, DateTimeCalendar.GetWeekOfMonth(2005, 12, 4));
        Assert.AreEqual(2, DateTimeCalendar.GetWeekOfMonth(2005, 12, 7));
        // 2006-01-01 is a Sunday: still in the last week of December 2005
        Assert.AreEqual(5, DateTimeCalendar.GetWeekOfMonth(2006, 1, 1));
        // 2006-01-30 is a Monday whose Thursday is in February: still week 5 of
        // January (format-date-011)
        Assert.AreEqual(5, DateTimeCalendar.GetWeekOfMonth(2006, 1, 30));
        Assert.AreEqual(1, DateTimeCalendar.GetWeekOfMonth(2006, 2, 2));
        Assert.AreEqual(5, DateTimeCalendar.GetWeekOfMonth(2006, 3, 31));
    }
}
