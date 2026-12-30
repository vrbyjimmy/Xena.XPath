// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnDateTime.</summary>
[TestClass]
public sealed class FnDateTimeTest
{
    private static readonly FunctionLibrary Lib = new FunctionLibrary();
    static FnDateTimeTest()
    {
        FnDateTime.Register(Lib);
    }

    private static XdmSequence AImpl(AtomicType type, string lexical)
    {
        if (type.IsDurationFamily)
            return XdmSequence.Of(XdmAtomic.Of(type, XdmDurationValue.Parse(type, lexical)));
        if (type == AtomicType.String)
            return XdmSequence.Of(XdmAtomic.String(lexical));
        return XdmSequence.Of(XdmAtomic.Of(type, XdmDateTimeValue.Parse(type, lexical)));
    }

    private static string Lex(XdmSequence seq)
    {
        if (seq.IsEmpty)
            return "()";
        var a = (XdmAtomic)seq.First;
        var v = a.Value;
        string? value;
        if (v is XdmDateTimeValue dt)
            value = dt.ToLexical(a.Type);
        else
            if (v is XdmDurationValue dur)
                value = dur.ToLexical(a.Type);
            else
                if (v is BigDecimal bd)
                    value = bd.ToPlainString();
                else
                    value = v.ToString();
        return a.Type.LocalName + ":" + value;
    }

    private static string CallTz(int implicitTz, string name, params XdmSequence[] args)
    {
        var def = Lib.GetFunction(new XdmQName(XdmConstants.NsFn, name), args.Length);
        Assert.IsNotNull(def, name + "#" + args.Length);
        var ctx = new DynamicContext(new StaticContext());
        ctx.SetImplicitTimezoneMinutes(implicitTz);
        return Lex(def.Impl(ctx, [.. args]));
    }

    private static string CallImpl(string name, params XdmSequence[] args)
    {
        return CallTz(0, name, args);
    }

    private static void Err(string code, string name, params XdmSequence[] args)
    {
        try
        {
            CallImpl(name, args);
            Assert.Fail("Expected " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code);
        }
    }

    private static XdmSequence Dt(string s)
    {
        return AImpl(AtomicType.DateTime, s);
    }

    private static XdmSequence DateImpl(string s)
    {
        return AImpl(AtomicType.Date, s);
    }

    private static XdmSequence TimeImpl(string s)
    {
        return AImpl(AtomicType.Time, s);
    }

    private static XdmSequence Dtd(string s)
    {
        return AImpl(AtomicType.DayTimeDuration, s);
    }

    [TestMethod]
    public void TestDateTimeConstructor()
    {
        Assert.AreEqual("dateTime:2004-05-06T07:08:09", CallImpl("dateTime", DateImpl("2004-05-06"), TimeImpl("07:08:09")));
        Assert.AreEqual("dateTime:1999-12-31T12:00:00Z", CallImpl("dateTime", DateImpl("1999-12-31"), TimeImpl("12:00:00Z")));
        Assert.AreEqual("dateTime:1999-12-31T12:00:00+01:00", CallImpl("dateTime", DateImpl("1999-12-31+01:00"), TimeImpl("12:00:00")));
        Assert.AreEqual("dateTime:1999-12-31T00:00:00", CallImpl("dateTime", DateImpl("1999-12-31"), TimeImpl("24:00:00")));
        Assert.AreEqual("dateTime:-0044-03-15T12:00:00.123", CallImpl("dateTime", DateImpl("-0044-03-15"), TimeImpl("12:00:00.123")));
        Assert.AreEqual("()", CallImpl("dateTime", XdmSequence.Empty, TimeImpl("07:08:09")));
        Assert.AreEqual("()", CallImpl("dateTime", DateImpl("2004-05-06"), XdmSequence.Empty));
        Err("FORG0008", "dateTime", DateImpl("1999-12-31+01:00"), TimeImpl("12:00:00Z"));
    }

    [TestMethod]
    public void TestComponents()
    {
        var dt = Dt("2004-05-06T07:08:09.5+02:00");
        Assert.AreEqual("integer:2004", CallImpl("year-from-dateTime", dt));
        Assert.AreEqual("integer:5", CallImpl("month-from-dateTime", dt));
        Assert.AreEqual("integer:6", CallImpl("day-from-dateTime", dt));
        Assert.AreEqual("integer:7", CallImpl("hours-from-dateTime", dt));
        Assert.AreEqual("integer:8", CallImpl("minutes-from-dateTime", dt));
        Assert.AreEqual("decimal:9.5", CallImpl("seconds-from-dateTime", dt));
        Assert.AreEqual("decimal:9", CallImpl("seconds-from-dateTime", Dt("2004-05-06T07:08:09")));
        Assert.AreEqual("dayTimeDuration:PT2H", CallImpl("timezone-from-dateTime", dt));
        Assert.AreEqual("dayTimeDuration:PT0S", CallImpl("timezone-from-dateTime", Dt("2004-05-06T07:08:09Z")));
        Assert.AreEqual("()", CallImpl("timezone-from-dateTime", Dt("2004-05-06T07:08:09")));
        Assert.AreEqual("()", CallImpl("year-from-dateTime", XdmSequence.Empty));
        Assert.AreEqual("integer:-44", CallImpl("year-from-dateTime", Dt("-0044-03-15T00:00:00")));
        Assert.AreEqual("integer:2000", CallImpl("year-from-dateTime", Dt("1999-12-31T24:00:00")));
        Assert.AreEqual("integer:0", CallImpl("hours-from-dateTime", Dt("1999-12-31T24:00:00")));

        Assert.AreEqual("integer:2004", CallImpl("year-from-date", DateImpl("2004-05-06")));
        Assert.AreEqual("integer:5", CallImpl("month-from-date", DateImpl("2004-05-06")));
        Assert.AreEqual("integer:6", CallImpl("day-from-date", DateImpl("2004-05-06")));
        Assert.AreEqual("dayTimeDuration:-PT5H", CallImpl("timezone-from-date", DateImpl("2004-05-06-05:00")));

        Assert.AreEqual("integer:7", CallImpl("hours-from-time", TimeImpl("07:08:09")));
        Assert.AreEqual("integer:0", CallImpl("hours-from-time", TimeImpl("24:00:00")));
        Assert.AreEqual("integer:8", CallImpl("minutes-from-time", TimeImpl("07:08:09")));
        Assert.AreEqual("decimal:9.001", CallImpl("seconds-from-time", TimeImpl("07:08:09.001")));
        Assert.AreEqual("dayTimeDuration:PT14H", CallImpl("timezone-from-time", TimeImpl("07:08:09+14:00")));
    }

    [TestMethod]
    public void TestDurationComponents()
    {
        var d = AImpl(AtomicType.Duration, "P2Y6M3DT4H5M6.25S");
        Assert.AreEqual("integer:2", CallImpl("years-from-duration", d));
        Assert.AreEqual("integer:6", CallImpl("months-from-duration", d));
        Assert.AreEqual("integer:3", CallImpl("days-from-duration", d));
        Assert.AreEqual("integer:4", CallImpl("hours-from-duration", d));
        Assert.AreEqual("integer:5", CallImpl("minutes-from-duration", d));
        Assert.AreEqual("decimal:6.25", CallImpl("seconds-from-duration", d));
        Assert.AreEqual("integer:-2", CallImpl("years-from-duration", AImpl(AtomicType.YearMonthDuration, "-P2Y6M")));
        Assert.AreEqual("integer:-6", CallImpl("months-from-duration", AImpl(AtomicType.YearMonthDuration, "-P2Y6M")));
        Assert.AreEqual("integer:1", CallImpl("years-from-duration", AImpl(AtomicType.YearMonthDuration, "P20M")));
        Assert.AreEqual("integer:0", CallImpl("years-from-duration", Dtd("P400D")));
        Assert.AreEqual("integer:-4", CallImpl("hours-from-duration", Dtd("-PT4H5M")));
        Assert.AreEqual("integer:12", CallImpl("hours-from-duration", Dtd("P3DT12H32M12S")));
        Assert.AreEqual("integer:3", CallImpl("hours-from-duration", Dtd("PT123H")));
        Assert.AreEqual("integer:5", CallImpl("days-from-duration", Dtd("PT123H")));
        Assert.AreEqual("integer:-30", CallImpl("minutes-from-duration", Dtd("-P5DT12H30M")));
        Assert.AreEqual("decimal:1.03", CallImpl("seconds-from-duration", Dtd("P3DT8H2M1.03S")));
        Assert.AreEqual("decimal:-10.5", CallImpl("seconds-from-duration", Dtd("-PT10.5S")));
        Assert.AreEqual("decimal:-16", CallImpl("seconds-from-duration", Dtd("-PT256S")));
        Assert.AreEqual("()", CallImpl("seconds-from-duration", XdmSequence.Empty));
    }

    [TestMethod]
    public void TestAdjustDateTime()
    {
        var tz = -300;
        var f = "adjust-dateTime-to-timezone";
        Assert.AreEqual("dateTime:2002-03-07T10:00:00-05:00", CallTz(tz, f, Dt("2002-03-07T10:00:00")));
        Assert.AreEqual("dateTime:2002-03-07T12:00:00-05:00", CallTz(tz, f, Dt("2002-03-07T10:00:00-07:00")));
        Assert.AreEqual("dateTime:2002-03-07T10:00:00-10:00", CallTz(tz, f, Dt("2002-03-07T10:00:00"), Dtd("-PT10H")));
        Assert.AreEqual("dateTime:2002-03-07T07:00:00-10:00", CallTz(tz, f, Dt("2002-03-07T10:00:00-07:00"), Dtd("-PT10H")));
        Assert.AreEqual("dateTime:2002-03-08T03:00:00+10:00", CallTz(tz, f, Dt("2002-03-07T10:00:00-07:00"), Dtd("PT10H")));
        Assert.AreEqual("dateTime:2002-03-06T15:00:00-08:00", CallTz(tz, f, Dt("2002-03-07T00:00:00+01:00"), Dtd("-PT8H")));
        Assert.AreEqual("dateTime:2002-03-07T10:00:00", CallTz(tz, f, Dt("2002-03-07T10:00:00"), XdmSequence.Empty));
        Assert.AreEqual("dateTime:2002-03-07T10:00:00", CallTz(tz, f, Dt("2002-03-07T10:00:00-07:00"), XdmSequence.Empty));
        Assert.AreEqual("dateTime:2002-03-07T10:00:00.123Z", CallTz(tz, f, Dt("2002-03-07T10:00:00.123Z"), Dtd("PT0S")));
        Assert.AreEqual("()", CallTz(tz, f, XdmSequence.Empty));
        Err("FODT0003", f, Dt("2002-03-07T10:00:00"), Dtd("PT14H0M0.001S"));
        Err("FODT0003", f, Dt("2002-03-07T10:00:00"), Dtd("-PT15H"));
        Err("FODT0003", f, Dt("2002-03-07T10:00:00"), Dtd("PT5H30S"));
    }

    [TestMethod]
    public void TestAdjustDate()
    {
        var tz = -300;
        var f = "adjust-date-to-timezone";
        Assert.AreEqual("date:2002-03-07-05:00", CallTz(tz, f, DateImpl("2002-03-07")));
        Assert.AreEqual("date:2002-03-07-05:00", CallTz(tz, f, DateImpl("2002-03-07-07:00")));
        Assert.AreEqual("date:2002-03-07-10:00", CallTz(tz, f, DateImpl("2002-03-07"), Dtd("-PT10H")));
        Assert.AreEqual("date:2002-03-06-10:00", CallTz(tz, f, DateImpl("2002-03-07-07:00"), Dtd("-PT10H")));
        Assert.AreEqual("date:2002-03-07", CallTz(tz, f, DateImpl("2002-03-07"), XdmSequence.Empty));
        Assert.AreEqual("date:2002-03-07", CallTz(tz, f, DateImpl("2002-03-07-07:00"), XdmSequence.Empty));
    }

    [TestMethod]
    public void TestAdjustTime()
    {
        var tz = -300;
        var f = "adjust-time-to-timezone";
        Assert.AreEqual("time:10:00:00-05:00", CallTz(tz, f, TimeImpl("10:00:00")));
        Assert.AreEqual("time:12:00:00-05:00", CallTz(tz, f, TimeImpl("10:00:00-07:00")));
        Assert.AreEqual("time:10:00:00-10:00", CallTz(tz, f, TimeImpl("10:00:00"), Dtd("-PT10H")));
        Assert.AreEqual("time:07:00:00-10:00", CallTz(tz, f, TimeImpl("10:00:00-07:00"), Dtd("-PT10H")));
        Assert.AreEqual("time:10:00:00", CallTz(tz, f, TimeImpl("10:00:00-07:00"), XdmSequence.Empty));
        Assert.AreEqual("time:03:00:00+10:00", CallTz(tz, f, TimeImpl("10:00:00-07:00"), Dtd("PT10H")));
        // The adjusted time is on the reference date again, so it equals the
        // parsed literal
        var adjusted = (XdmDateTimeValue)((XdmAtomic)Lib.GetFunction(new XdmQName(XdmConstants.NsFn, f), 2)!
                                                                                                                                                            .Impl
                                                                                                                                                                (new DynamicContext(new StaticContext()), [TimeImpl("03:00:00+10:00"), Dtd("-PT10H")])
                                                                                                                                                            .First).Value;
        Assert.AreEqual(XdmDateTimeValue.Parse(AtomicType.Time, "07:00:00-10:00"), adjusted);
    }

    [TestMethod]
    public void TestParseIetfDate()
    {
        var f = "parse-ietf-date";
        var expected = "dateTime:2014-08-20T19:36:01Z";
        foreach (var s in new string[] { "Wed, 20 Aug 2014 19:36:01 GMT", "  Wed, 20 Aug 2014 19:36:01 GMT", "Wed, 20 Aug 2014 19:36:01 GMT    ", "Wed 20 Aug 2014 19:36:01 GMT", "Wednesday 20 Aug 2014 19:36:01 GMT", "wed, 20 aug 2014 19:36:01 gmt", "WED, 20 AUG 2014 19:36:01 GMT", "WED, 20 AUG 2014 19:36:01", "Wed, 20 Aug 2014 19:36:01GMT", " 20 Aug 2014 19:36:01 GMT", "Aug 20 19:36:01 2014", "Wed, 20 Aug 2014 19:36:01 UT", "Wed, 20 Aug 2014 19:36:01 UTC", "Wed, 20 Aug 2014 14:36:01 EST", "Wed, 20 Aug 2014 15:36:01 EDT", "Wed, 20 Aug 2014 13:36:01 CST", "Wed, 20 Aug 2014 12:36:01 PDT", "Wed, 20 Aug 2014 14:36:01 -05:00(EST)", "Wed, 20 Aug 2014 14:36:01 -05:00  (  EST  )", "Wed, 20 Aug 2014 14:36:01-05:00", "Wed, 20 Aug 2014 14:36:01-05", "Wed, 20 Aug 2014 14:36:01-05:", "Wed, 20 Aug 2014 14:36:01 -0500", "Wed, 20 Aug 2014 14:36:01 -500", "Wed, 20 - Aug - 2014 19:36:01", "Wed, 20- Aug- 2014 19:36:01", "Wed, 20 -Aug -2014 19:36:01", "Aug-20 19:36:01 2014" })
        {
            // Compare as instants: the lexical form keeps the parsed timezone
            var parsed = (XdmDateTimeValue)((XdmAtomic)Lib.GetFunction(new XdmQName(XdmConstants.NsFn, f), 1)!
                                                                                                                                                          .Impl
                                                                                                                                                              (new DynamicContext(new StaticContext()), [AImpl(AtomicType.String, s)])
                                                                                                                                                          .First).Value;
            Assert.AreEqual(0, parsed.CompareTo(XdmDateTimeValue.Parse(AtomicType.DateTime, "2014-08-20T19:36:01Z"), AtomicType.DateTime, 0), s);
        }
        Assert.AreEqual(expected, CallImpl(f, AImpl(AtomicType.String, "Wed, 20 Aug 2014 19:36:01 GMT")));
        Assert.AreEqual("dateTime:2014-08-20T14:36:01-05:00", CallImpl(f, AImpl(AtomicType.String, "Wed, 20 Aug 2014 14:36:01 -05:00")));
        Assert.AreEqual("dateTime:1914-08-20T19:36:01Z", CallImpl(f, AImpl(AtomicType.String, "20 Aug 14 19:36:01")));
        Assert.AreEqual("dateTime:2014-08-20T19:36:01.25Z", CallImpl(f, AImpl(AtomicType.String, "Wed, 20 Aug 2014 19:36:01.25 GMT")));
        Assert.AreEqual("dateTime:2014-09-09T09:36:00Z", CallImpl(f, AImpl(AtomicType.String, "Tue, 9 Sep 2014 9:36 GMT")));
        Assert.AreEqual("dateTime:2014-08-21T00:00:00Z", CallImpl(f, AImpl(AtomicType.String, "Aug 20 24:00:00 2014")));
        Assert.AreEqual("dateTime:2014-08-21T00:00:00Z", CallImpl(f, AImpl(AtomicType.String, "Aug 20 24:00 2014")));
        Assert.AreEqual("dateTime:2014-08-20T19:36:01-05:00", CallImpl(f, AImpl(AtomicType.String, "Aug 20 19:36:01 -5 2014")));
        Assert.AreEqual("()", CallImpl(f, XdmSequence.Empty));

        foreach (var s in new string[] { "2014-08-20T19:36:01Z", "Wed, 020 Aug 2014 19:36:01 GMT", "Wed, 20 August 2014 19:36:01 GMT", "Wed, 20 Aug 114 19:36:01 GMT", "Wed, 20 Aug 2014 19:36:01 CET", "Mon, 32 Aug 2014 19:36:01 GMT", "Sat, 29 Feb 2014 19:36:01 GMT", "Feb 28 19:36:01 GMT -2000", "Wed, 00 Aug 2014 19:36:01 GMT", "Boy 20 Aug 2014 19:36:01 GMT", "Manchester, 20 Aug 2014 19:36:01 GMT", "Aug,20 19:36:01 2014", "Aug20 19:36:01 2014", "Wed,20 Aug 2014 19:36:01", "Aug 2014 19:36:01", "20Aug 2014 19:36:01", "20 Aug2014 19:36:01", "Aug 20 19:36:01GMT2014", "Aug 20 19:36:01GMT Manchester", "Aug 20 19:36:01GMT 014", "Wed, 20 Aug 2014 19:36:01 GMT Manchester", "Aug 20 19.36.01GMT 2014", "Aug 20 19:3:01GMT 2014", "Aug 20 19:36:0.1GMT 2014", "Aug 20 19:36:GMT 2014", "Aug 20 19:36:01.GMT 2014", "Aug 20 19:36:01 -05:0 2014", "Aug 20 19:36:01 -05:00 () 2014", "Aug 20 19:36:01 -05:00 (CET) 2014", "Aug 20 19:36:01 -05:00 EST 2014", "Aug 20 19:36(EST) 2014", "", "Aug 20 29:36:01GMT 2014", "Aug 20 19:66:01GMT 2014", "Aug 20 19:36:71GMT 2014", "Aug 20 19:36:01 -15:00 2014", "Aug 20 19:36:01 -05:60 2014" })
            Err("FORG0010", f, AImpl(AtomicType.String, s));
    }

    [TestMethod]
    public void TestAllRegistered()
    {
        foreach (var s in new string[] { "dateTime#2", "years-from-duration#1", "months-from-duration#1", "days-from-duration#1", "hours-from-duration#1", "minutes-from-duration#1", "seconds-from-duration#1", "year-from-dateTime#1", "month-from-dateTime#1", "day-from-dateTime#1", "hours-from-dateTime#1", "minutes-from-dateTime#1", "seconds-from-dateTime#1", "timezone-from-dateTime#1", "year-from-date#1", "month-from-date#1", "day-from-date#1", "timezone-from-date#1", "hours-from-time#1", "minutes-from-time#1", "seconds-from-time#1", "timezone-from-time#1", "adjust-dateTime-to-timezone#1", "adjust-dateTime-to-timezone#2", "adjust-date-to-timezone#1", "adjust-date-to-timezone#2", "adjust-time-to-timezone#1", "adjust-time-to-timezone#2", "parse-ietf-date#1" })
        {
            var hash = s.IndexOf('#');
            Assert.IsTrue(Lib.GetFunction(new XdmQName(XdmConstants.NsFn, s[0..hash]), int.Parse(s[(hash + 1)..], CultureInfo.InvariantCulture)) != null, s);
        }
    }

    /// <summary>The components of the day-time part as the BigInteger computation before the long fast path gave them.</summary>
    private static string ExpectedPart(BigDecimal seconds, long unit, int modulo)
    {
        var whole = seconds.DivideToIntegralValue(BigDecimal.ValueOf(unit)).ToBigInteger();
        return "integer:" + (modulo > 0 ? whole.Remainder(new BigInteger(modulo)) : whole);
    }

    [TestMethod]
    public void TestDurationPartsFastPath()
    {
        string[] values = { "0",
            "0.5",
            "-0.5",
            "59.999",
            "60",
            "-60",
            "3599.9999999",
            "86399.999999999999",
            "86400",
            "-86400.000001",
            "123456789.123456789",
            "0.0000000000000000001",
            "-0.00000000000000000012",
            "999999999999999999",
            "-999999999999999999",
            "1000000000000000000",
            "-1000000000000000000.5",
            "92233720368547758070",
            "123456789012345678901234567890.123" };
        foreach (var value in values)
        {
            var seconds = BigDecimal.Parse(value);
            var whole = FnDateTime.GetWholeSeconds(seconds);
            if (whole != long.MinValue)
                Assert.AreEqual(seconds.SetScale(0, RoundingMode.Down).LongValueExact(), whole, value);
            var dur = XdmSequence.Of(XdmAtomic.Of(AtomicType.DayTimeDuration, XdmDurationValue.Of(0, seconds)));
            Assert.AreEqual(ExpectedPart(seconds, 86400, 0), CallImpl("days-from-duration", dur), value);
            Assert.AreEqual(ExpectedPart(seconds, 3600, 24), CallImpl("hours-from-duration", dur), value);
            Assert.AreEqual(ExpectedPart(seconds, 60, 60), CallImpl("minutes-from-duration", dur), value);
        }
        // A large value takes the BigInteger path
        Assert.AreEqual(long.MinValue, FnDateTime.GetWholeSeconds(BigDecimal.Parse("1000000000000000000")));
    }
}
