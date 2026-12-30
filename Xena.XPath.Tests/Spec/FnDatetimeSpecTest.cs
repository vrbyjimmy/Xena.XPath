// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>fn_datetime_spec_test.go</c>: duration and
/// date/time component functions, fn:dateTime and the current date/time
/// functions of F&amp;O 3.1.
/// </summary>
[TestClass]
public sealed class FnDatetimeSpecTest
{
    /// <summary>
    /// The examples of F&amp;O 3.1 §8.2 (duration components) and §9.5 (date/time
    /// component extraction).
    /// </summary>
    [TestMethod]
    public void TestDTSpecComponents()
    {
        Run(// §8.2 duration components
            Ok("years-from-duration(xs:yearMonthDuration(\"P20Y15M\"))", "21"), Ok("years-from-duration(xs:yearMonthDuration(\"-P15M\"))", "-1"), Ok("years-from-duration(xs:dayTimeDuration(\"-P2DT15H\"))", "0"), Ok("months-from-duration(xs:yearMonthDuration(\"P20Y15M\"))", "3"), Ok("months-from-duration(xs:yearMonthDuration(\"-P20Y18M\"))", "-6"), Ok("months-from-duration(xs:dayTimeDuration(\"-P2DT15H0M0S\"))", "0"), Ok("days-from-duration(xs:dayTimeDuration(\"P3DT10H\"))", "3"), Ok("days-from-duration(xs:dayTimeDuration(\"P3DT55H\"))", "5"), Ok("days-from-duration(xs:yearMonthDuration(\"P3Y5M\"))", "0"), Ok("days-from-duration(xs:dayTimeDuration(\"-P3DT10H\"))", "-3"), Ok("hours-from-duration(xs:dayTimeDuration(\"P3DT10H\"))", "10"), Ok("hours-from-duration(xs:dayTimeDuration(\"P3DT12H32M12S\"))", "12"), Ok("hours-from-duration(xs:dayTimeDuration(\"PT123H\"))", "3"), Ok("hours-from-duration(xs:dayTimeDuration(\"-P3DT10H\"))", "-10"), Ok("minutes-from-duration(xs:dayTimeDuration(\"P3DT10H\"))", "0"), Ok("minutes-from-duration(xs:dayTimeDuration(\"-P5DT12H30M\"))", "-30"), Ok("seconds-from-duration(xs:dayTimeDuration(\"P3DT10H12.5S\"))", "12.5"), Ok("seconds-from-duration(xs:dayTimeDuration(\"-PT256S\"))", "-16"), Ok("seconds-from-duration(xs:dayTimeDuration(\"P3DT8H2M1.03S\"))", "1.03"), Ok("seconds-from-duration(xs:dayTimeDuration(\"PT0S\"))", "0"), Ok("seconds-from-duration(xs:dayTimeDuration(\"PT1S\")) instance of xs:decimal", "true"), Ok("count(years-from-duration(()))", "0"), Ok("count(seconds-from-duration(()))", "0"),
                // §9.5 dateTime components
                Ok("year-from-dateTime(xs:dateTime(\"1999-05-31T13:20:00-05:00\"))", "1999"), Ok("year-from-dateTime(xs:dateTime(\"1999-05-31T21:30:00-05:00\"))", "1999"), Ok("year-from-dateTime(xs:dateTime(\"1999-12-31T19:20:00\"))", "1999"), Ok("year-from-dateTime(xs:dateTime(\"1999-12-31T24:00:00\"))", "2000"), Ok("year-from-dateTime(xs:dateTime(\"-0002-06-06T00:00:00\"))", "-2"), Ok("month-from-dateTime(xs:dateTime(\"1999-05-31T13:20:00-05:00\"))", "5"), Ok("month-from-dateTime(xs:dateTime(\"1999-12-31T19:20:00-05:00\"))", "12"), Ok("month-from-dateTime(adjust-dateTime-to-timezone(xs:dateTime(\"1999-12-31T19:20:00-05:00\"), xs:dayTimeDuration(\"PT0S\")))", "1"), Ok("day-from-dateTime(xs:dateTime(\"1999-05-31T13:20:00-05:00\"))", "31"), Ok("day-from-dateTime(xs:dateTime(\"1999-12-31T20:00:00-05:00\"))", "31"), Ok("day-from-dateTime(adjust-dateTime-to-timezone(xs:dateTime(\"1999-12-31T19:20:00-05:00\"), xs:dayTimeDuration(\"PT0S\")))", "1"), Ok("hours-from-dateTime(xs:dateTime(\"1999-05-31T08:20:00-05:00\"))", "8"), Ok("hours-from-dateTime(xs:dateTime(\"1999-12-31T21:20:00-05:00\"))", "21"), Ok("hours-from-dateTime(adjust-dateTime-to-timezone(xs:dateTime(\"1999-12-31T21:20:00-05:00\"), xs:dayTimeDuration(\"PT0S\")))", "2"), Ok("hours-from-dateTime(xs:dateTime(\"1999-12-31T12:00:00\"))", "12"), Ok("hours-from-dateTime(xs:dateTime(\"1999-12-31T24:00:00\"))", "0"), Ok("minutes-from-dateTime(xs:dateTime(\"1999-05-31T13:20:00-05:00\"))", "20"), Ok("minutes-from-dateTime(xs:dateTime(\"1999-05-31T13:30:00+05:30\"))", "30"), Ok("seconds-from-dateTime(xs:dateTime(\"1999-05-31T13:20:00-05:00\"))", "0"), Ok("seconds-from-dateTime(xs:dateTime(\"1999-05-31T13:20:12.25Z\"))", "12.25"), Ok("string(timezone-from-dateTime(xs:dateTime(\"1999-05-31T13:20:00-05:00\")))", "-PT5H"), Ok("string(timezone-from-dateTime(xs:dateTime(\"2000-06-12T13:20:00Z\")))", "PT0S"), Ok("count(timezone-from-dateTime(xs:dateTime(\"2004-08-27T00:00:00\")))", "0"), Ok("count(year-from-dateTime(()))", "0"),
                // §9.5 date components
                Ok("year-from-date(xs:date(\"1999-05-31\"))", "1999"), Ok("year-from-date(xs:date(\"2000-01-01+05:00\"))", "2000"), Ok("year-from-date(xs:date(\"-0002-06-01\"))", "-2"), Ok("month-from-date(xs:date(\"1999-05-31-05:00\"))", "5"), Ok("month-from-date(xs:date(\"2000-01-01+05:00\"))", "1"), Ok("day-from-date(xs:date(\"1999-05-31-05:00\"))", "31"), Ok("day-from-date(xs:date(\"2000-01-01+05:00\"))", "1"), Ok("string(timezone-from-date(xs:date(\"1999-05-31-05:00\")))", "-PT5H"), Ok("string(timezone-from-date(xs:date(\"2000-06-12Z\")))", "PT0S"), Ok("count(timezone-from-date(xs:date(\"2000-06-12\")))", "0"),
                // §9.5 time components
                Ok("hours-from-time(xs:time(\"11:23:00\"))", "11"), Ok("hours-from-time(xs:time(\"21:23:00\"))", "21"), Ok("hours-from-time(xs:time(\"01:23:00+05:00\"))", "1"), Ok("hours-from-time(adjust-time-to-timezone(xs:time(\"01:23:00+05:00\"), xs:dayTimeDuration(\"PT0S\")))", "20"), Ok("hours-from-time(xs:time(\"24:00:00\"))", "0"), Ok("minutes-from-time(xs:time(\"13:00:00Z\"))", "0"), Ok("minutes-from-time(xs:time(\"13:45:00Z\"))", "45"), Ok("seconds-from-time(xs:time(\"13:20:10.5\"))", "10.5"), Ok("string(timezone-from-time(xs:time(\"13:20:00-05:00\")))", "-PT5H"), Ok("count(timezone-from-time(xs:time(\"13:20:00\")))", "0"), Ok("count(hours-from-time(()))", "0"));
    }

    /// <summary>F&amp;O 3.1 §9.3.1 fn:dateTime.</summary>
    [TestMethod]
    public void TestDTSpecDateTimeConstructor()
    {
        Run(Ok("string(dateTime(xs:date(\"1999-12-31\"), xs:time(\"12:00:00\")))", "1999-12-31T12:00:00"), Ok("string(dateTime(xs:date(\"1999-12-31\"), xs:time(\"24:00:00\")))", "1999-12-31T00:00:00"),
                // A timezone on either argument goes onto the result.
                Ok("string(dateTime(xs:date(\"1999-12-31Z\"), xs:time(\"12:00:00\")))", "1999-12-31T12:00:00Z"), Ok("string(dateTime(xs:date(\"1999-12-31\"), xs:time(\"12:00:00+01:00\")))", "1999-12-31T12:00:00+01:00"), Ok("string(dateTime(xs:date(\"1999-12-31+01:00\"), xs:time(\"12:00:00+01:00\")))", "1999-12-31T12:00:00+01:00"), Ok("string(dateTime(xs:date(\"1999-12-31\"), xs:time(\"12:00:00.25\")))", "1999-12-31T12:00:00.25"), Ok("dateTime(xs:date(\"1999-12-31\"), xs:time(\"12:00:00\")) instance of xs:dateTime", "true"),
                // Either argument empty → empty sequence.
                Ok("count(dateTime((), xs:time(\"12:00:00\")))", "0"), Ok("count(dateTime(xs:date(\"1999-12-31\"), ()))", "0"),
                // FORG0008: both have a timezone and they differ.
                Err("dateTime(xs:date(\"1999-12-31+01:00\"), xs:time(\"12:00:00Z\"))", "FORG0008"));
    }

    /// <summary>
    /// fn:current-dateTime/-date/-time and fn:implicit-timezone (F&amp;O 3.1
    /// §15.3-15.6): they are taken from the dynamic context (here pinned) and are
    /// stable within one evaluation.
    /// </summary>
    [TestMethod]
    public void TestDTSpecCurrent()
    {
        var now = new DateTimeOffset(2020, 2, 29, 23, 15, 30, 500, TimeSpan.Zero);
        Run(Env().DynamicSetup(x =>
        {
            x.SetCurrentDateTime(now);
            return x;
        }), Ok("string(current-dateTime())", "2020-02-29T23:15:30.5Z"), Ok("string(current-date())", "2020-02-29Z"), Ok("string(current-time())", "23:15:30.5Z"), Ok("current-dateTime() eq dateTime(current-date(), current-time())", "true"), Ok("current-dateTime() instance of xs:dateTime", "true"), Ok("timezone-from-dateTime(current-dateTime()) eq implicit-timezone()", "true"));
    }

    /// <summary>
    /// fn:default-language (F&amp;O 3.1 'default language' in the dynamic
    /// context): the host's setting when one is configured, an xs:language in
    /// every case.
    /// </summary>
    [TestMethod]
    public void TestDTSpecDefaultLanguage()
    {
        Run(Env().DynamicSetup(x =>
        {
            x.SetDefaultLanguage("de");
            return x;
        }), Ok("default-language()", "de"));
        Run(Ok("default-language() instance of xs:language", "true"));
    }
}
