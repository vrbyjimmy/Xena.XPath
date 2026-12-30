// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Value;

/// <summary>
/// Property based tests for the date, time and duration arithmetic of
/// DateTimeOps and the functions on these types (F&amp;O 3.1 sections
/// 9 and 10), with <see cref="DateTime"/> (proleptic Gregorian, like XSD) as
/// the reference: addition and subtraction of durations, the difference of two
/// dateTimes, comparison across timezones, timezone adjustment, component
/// extraction, month arithmetic of dates and <c>fn:format-dateTime</c>
/// with numeric pictures. The OffsetDateTime of java.time is <see cref="OffsetDateTime"/>: a local
/// <see cref="DateTime"/> and an offset, whose instant may lie outside the range of <see cref="DateTimeOffset"/>.
/// </summary>
[TestClass]
public sealed class DateTimeArithmeticPropertyTest
{
    private const long TicksPerMilli = TimeSpan.TicksPerMillisecond;

    private static readonly string[] VarNames = ["a", "b", "c"];

    private static readonly DateTime Max = new(9999, 12, 31, 23, 59, 59, 999);

    /// <summary>Timezone offsets in minutes: whole and quarter hours, odd minutes and the extremes</summary>
    private static readonly Generator<int> Offsets = Generators.OneOf(
        Generators.Ints(-56, 56).Map(x => x * 15),
        Generators.Ints(-840, 840),
        Generators.Of(0, -840, 840));

    /// <summary>Local dateTimes with millisecond precision between the years 1 and 9999 (a value past 9999 is drawn again)</summary>
    private static readonly Generator<DateTime> LocalDateTimes = Generators.OneOf(
            Generators.Lists(Generators.Ints(0, int.MaxValue), 4, 4).Map(x => AddTicks(
                new DateTime(1 + (x[0] % 9999), 1, 1),
                ((x[1] % 366) * TimeSpan.TicksPerDay) + ((x[2] % 86400) * TimeSpan.TicksPerSecond) + ((x[3] % 1000) * TicksPerMilli))),
            Generators.Lists(Generators.Ints(0, 3000), 2, 2).Map(x => AddTicks(
                new DateTime(2000, 1, 1),
                (x[0] * TimeSpan.TicksPerDay) + (x[1] * TimeSpan.TicksPerMinute))))
        .Filter(x => x != null)
        .Map(x => x!.Value);

    private static readonly Generator<OffsetDateTime> DateTimes = LocalDateTimes.FlatMap(ldt => Offsets.Map(offset => new OffsetDateTime(ldt, offset * 60)));

    /// <summary>Day-time durations in milliseconds, up to about 300 years either way</summary>
    private static readonly Generator<long> DurationMillis = Generators.OneOf(
        Generators.Longs(-10_000_000_000_000L, 10_000_000_000_000L),
        Generators.Longs(-100_000_000L, 100_000_000L),
        Generators.Longs(-86_400_000L * 400, 86_400_000L * 400).Map(x => x / 1000 * 1000),
        Generators.Of(0L, 1L, -1L, 86_400_000L));

    private readonly Dictionary<string, CompiledXPath> cache = [];
    private readonly StaticContext staticCtx = new();

    public DateTimeArithmeticPropertyTest()
    {
        foreach (var name in VarNames)
        {
            this.staticCtx.DeclareVariable(new XdmQName(name));
        }
    }

    /// <summary>
    /// Adding a dayTimeDuration to a dateTime adds the time to the local value
    /// and keeps the timezone (F&amp;O 3.1 section 10.8.4, XSD 1.1 appendix E);
    /// subtracting it again gives the original value.
    /// </summary>
    [TestMethod]
    public void TestAddDayTimeDuration()
    {
        new PropertyChecker().SetTries(2000).ForAll(DateTimes, DurationMillis, Generators.Booleans(), (odt, millis, canonical) =>
        {
            var expectedLocal = AddTicks(odt.Local, millis * TicksPerMilli);
            if (expectedLocal == null)
            {
                return;
            }

            var expected = new OffsetDateTime(expectedLocal.Value, odt.OffsetSeconds);
            var dt = canonical ? Lexical(odt) : NonCanonicalLexical(odt);
            var dur = DurationLexical(millis);
            var msg = dt + " + " + dur;
            Assert.AreEqual(Lexical(expected), this.Eval("string(xs:dateTime($a) + xs:dayTimeDuration($b))", dt, dur).StringValue, msg);
            Assert.AreEqual(Lexical(expected), this.Eval("string(xs:dayTimeDuration($b) + xs:dateTime($a))", dt, dur).StringValue, msg);
            this.AssertTrue(msg, "xs:dateTime($a) + xs:dayTimeDuration($b) - xs:dayTimeDuration($b) eq xs:dateTime($a)", dt, dur);
            this.AssertTrue(msg, "xs:dateTime($a) - xs:dayTimeDuration($b) eq xs:dateTime($a) + xs:dayTimeDuration($b) * -1", dt, dur);
        });
    }

    /// <summary>
    /// The difference of two dateTimes is the dayTimeDuration between their
    /// instants, whatever their timezones (F&amp;O 3.1 section 10.8.1), and
    /// adding it back gives the same instant.
    /// </summary>
    [TestMethod]
    public void TestSubtractDateTimes()
    {
        new PropertyChecker().SetTries(2000).ForAll(DateTimes, DateTimes, (odt1, odt2) =>
        {
            var millis = (odt1.InstantTicks - odt2.InstantTicks) / TicksPerMilli;
            var s1 = Lexical(odt1);
            var s2 = Lexical(odt2);
            var msg = s1 + " - " + s2;
            this.AssertTrue(msg, "xs:dateTime($a) - xs:dateTime($b) eq xs:dayTimeDuration($c)", s1, s2, DurationLexical(millis));
            this.AssertTrue(msg, "xs:dateTime($b) + (xs:dateTime($a) - xs:dateTime($b)) eq xs:dateTime($a)", s1, s2);
        });
    }

    /// <summary>
    /// The value comparisons of dateTimes with different timezones compare the
    /// instants (F&amp;O 3.1 section 10.4.6), as do <c>min</c>,
    /// <c>max</c> and <c>distinct-values</c>.
    /// </summary>
    [TestMethod]
    public void TestCompareAcrossTimezones()
    {
        // The second dateTime is often the same instant in another timezone
        var pairs = Generators.OneOf(
            Generators.Lists(DateTimes, 2, 2).Map(x => new OffsetDateTime?[] { x[0], x[1] }),
            DateTimes.FlatMap(odt => Offsets.Map(offset => new OffsetDateTime?[] { odt, odt.WithOffsetSameInstant(offset * 60) }))
                .Filter(x => x[1] != null))
            .Map(x => new[] { x[0]!.Value, x[1]!.Value });
        new PropertyChecker().SetTries(2000).ForAll(pairs, pair =>
        {
            var cmp = Math.Sign(pair[0].InstantTicks.CompareTo(pair[1].InstantTicks));
            var s1 = Lexical(pair[0]);
            var s2 = Lexical(pair[1]);
            var msg = s1 + " vs. " + s2 + " expected " + cmp;
            Assert.AreEqual(cmp < 0, this.Eval("xs:dateTime($a) lt xs:dateTime($b)", s1, s2).BooleanValue, msg);
            Assert.AreEqual(cmp == 0, this.Eval("xs:dateTime($a) eq xs:dateTime($b)", s1, s2).BooleanValue, msg);
            Assert.AreEqual(cmp > 0, this.Eval("xs:dateTime($a) gt xs:dateTime($b)", s1, s2).BooleanValue, msg);
            Assert.AreEqual(cmp <= 0, this.Eval("xs:dateTime($a) le xs:dateTime($b)", s1, s2).BooleanValue, msg);
            Assert.AreEqual(cmp == 0 ? "1" : "2", this.Eval("string(count(distinct-values((xs:dateTime($a), xs:dateTime($b)))))", s1, s2).StringValue, msg);
            Assert.AreEqual(cmp <= 0 ? s1 : s2, this.Eval("string(min((xs:dateTime($a), xs:dateTime($b))))", s1, s2).StringValue, msg);
            Assert.AreEqual(cmp >= 0 ? s1 : s2, this.Eval("string(max((xs:dateTime($a), xs:dateTime($b))))", s1, s2).StringValue, msg);
        });
    }

    /// <summary>
    /// <c>fn:adjust-dateTime-to-timezone</c> keeps the instant and sets
    /// the timezone, and the component functions of the result give the local
    /// value in the new timezone (F&amp;O 3.1 sections 10.5 and 10.7.1);
    /// adjusting to the empty sequence drops the timezone and keeps the local
    /// value.
    /// </summary>
    [TestMethod]
    public void TestAdjustToTimezone()
    {
        new PropertyChecker().SetTries(2000).ForAll(DateTimes, Offsets, (odt, offset) =>
        {
            if (odt.WithOffsetSameInstant(offset * 60) is not { } expected)
            {
                return;
            }

            var dt = Lexical(odt);
            var tz = DurationLexical(offset * 60_000L);
            var msg = dt + " to " + tz;
            var adjust = "adjust-dateTime-to-timezone(xs:dateTime($a), xs:dayTimeDuration($b))";
            Assert.AreEqual(Lexical(expected), this.Eval("string(" + adjust + ")", dt, tz).StringValue, msg);
            this.AssertTrue(msg, adjust + " eq xs:dateTime($a)", dt, tz);
            this.AssertTrue(msg, "timezone-from-dateTime(" + adjust + ") eq xs:dayTimeDuration($b)", dt, tz);
            var local = expected.Local;
            var seconds = BigDecimal.ValueOf((local.Second * 1000L) + local.Millisecond, 3).StripTrailingZeros().ToPlainString();
            Assert.AreEqual(
                local.Year + " " + local.Month + " " + local.Day + " " + local.Hour + " " + local.Minute + " " + seconds,
                this.Eval(
                    "let $d := " + adjust + " return string-join((year-from-dateTime($d), month-from-dateTime($d), day-from-dateTime($d), "
                        + "hours-from-dateTime($d), minutes-from-dateTime($d), seconds-from-dateTime($d)), ' ')",
                    dt,
                    tz).StringValue,
                msg);
            Assert.AreEqual(LocalLexical(odt.Local), this.Eval("string(adjust-dateTime-to-timezone(xs:dateTime($a), ()))", dt).StringValue, msg);
        });
    }

    /// <summary>
    /// Adding months to a date pins the day to the last day of the resulting
    /// month (F&amp;O 3.1 section 10.8.3 with XSD 1.1 appendix E.3.3), as
    /// <see cref="DateTime.AddMonths"/> does; the difference of two dates
    /// without timezone is a whole number of days.
    /// </summary>
    [TestMethod]
    public void TestDateArithmetic()
    {
        var dates = LocalDateTimes.Map(x => x.Date);
        new PropertyChecker().SetTries(2000).ForAll(dates, dates, Generators.Ints(-30_000, 30_000), (date1, date2, months) =>
        {
            var s1 = DateText(date1);
            var s2 = DateText(date2);
            var ym = (months < 0 ? "-P" : "P") + Math.Abs(months) + "M";
            var msg = s1 + " + " + ym;
            var expectedYear = (int)Math.Floor(((date1.Year * 12.0) + date1.Month - 1 + months) / 12);
            if (expectedYear >= 1 && expectedYear <= 9999)
            {
                var expected = DateText(date1.AddMonths(months));
                Assert.AreEqual(expected, this.Eval("string(xs:date($a) + xs:yearMonthDuration($b))", s1, ym).StringValue, msg);
                Assert.AreEqual(
                    expected,
                    this.Eval("string(xs:date($a) - xs:yearMonthDuration($b))", s1, (months > 0 ? "-P" : "P") + Math.Abs(months) + "M").StringValue,
                    msg);
            }

            var days = (long)(date1 - date2).TotalDays;
            this.AssertTrue(s1 + " - " + s2, "xs:date($a) - xs:date($b) eq xs:dayTimeDuration($c)", s1, s2, (days < 0 ? "-P" : "P") + Math.Abs(days) + "D");
        });
    }

    /// <summary>
    /// <c>fn:format-dateTime</c> with zero-padded numeric components gives
    /// the digits of the value (F&amp;O 3.1 section 9.8.4), the day in year,
    /// the English day name and the ISO week agree with <see cref="DateTime"/>.
    /// </summary>
    [TestMethod]
    public void TestFormatDateTime()
    {
        new PropertyChecker().SetTries(2000).ForAll(DateTimes, odt =>
        {
            var dt = Lexical(odt);
            var local = odt.Local;
            var expectedLocal = local.ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fff", CultureInfo.InvariantCulture);
            Assert.AreEqual(expectedLocal, this.Eval("format-dateTime(xs:dateTime($a), '[Y0001]-[M01]-[D01]T[H01]:[m01]:[s01].[f001]')", dt).StringValue, dt);
            Assert.AreEqual(local.DayOfYear.ToString(CultureInfo.InvariantCulture), this.Eval("format-dateTime(xs:dateTime($a), '[d]')", dt).StringValue, dt);
            Assert.AreEqual(local.DayOfWeek.ToString(), this.Eval("format-dateTime(xs:dateTime($a), '[FNn]', 'en', (), ())", dt).StringValue, dt);
            Assert.AreEqual(ISOWeek.GetWeekOfYear(local).ToString(CultureInfo.InvariantCulture), this.Eval("format-dateTime(xs:dateTime($a), '[W]')", dt).StringValue, dt);
            Assert.AreEqual(Timezone(odt.OffsetSeconds, false), this.Eval("format-dateTime(xs:dateTime($a), '[Z]')", dt).StringValue, dt);
        });
    }

    /// <summary>
    /// Sums, differences and integer multiples of dayTimeDurations agree with
    /// millisecond arithmetic, and the component functions return the parts of
    /// the canonical value with its sign (F&amp;O 3.1 sections 8.2 and 8.4).
    /// </summary>
    [TestMethod]
    public void TestDurationArithmetic()
    {
        new PropertyChecker().SetTries(2000).ForAll(DurationMillis, DurationMillis, Generators.Ints(-1000, 1000), (n1, n2, factor) =>
        {
            var s1 = DurationLexical(n1);
            var s2 = DurationLexical(n2);
            var msg = s1 + " / " + s2;
            this.AssertTrue(msg, "xs:dayTimeDuration($a) + xs:dayTimeDuration($b) eq xs:dayTimeDuration($c)", s1, s2, DurationLexical(n1 + n2));
            this.AssertTrue(msg, "xs:dayTimeDuration($a) - xs:dayTimeDuration($b) eq xs:dayTimeDuration($c)", s1, s2, DurationLexical(n1 - n2));
            this.AssertTrue(
                msg,
                "xs:dayTimeDuration($a) * xs:integer($b) eq xs:dayTimeDuration($c)",
                s1,
                factor.ToString(CultureInfo.InvariantCulture),
                DurationLexical(n1 * factor));
            Assert.AreEqual(n1 < n2, this.Eval("xs:dayTimeDuration($a) lt xs:dayTimeDuration($b)", s1, s2).BooleanValue, msg);
            var abs = Math.Abs(n1);
            var sign = n1 < 0 ? -1L : 1L;
            var seconds = BigDecimal.ValueOf((abs / 1000 % 60 * 1000) + (abs % 1000), 3).Multiply(BigDecimal.ValueOf(sign)).StripTrailingZeros();
            Assert.AreEqual(
                (sign * (abs / 86_400_000)) + " " + (sign * (abs / 3_600_000 % 24)) + " " + (sign * (abs / 60_000 % 60)) + " " + seconds.ToPlainString(),
                this.Eval(
                    "let $d := xs:dayTimeDuration($a) return string-join((days-from-duration($d), hours-from-duration($d), "
                        + "minutes-from-duration($d), seconds-from-duration($d)), ' ')",
                    s1).StringValue,
                msg);
        });
    }

    /// <summary>Adds ticks to a local dateTime, <c>null</c> past 9999-12-31T23:59:59.999 or before the year 1.</summary>
    private static DateTime? AddTicks(DateTime value, long ticks)
    {
        var result = value.Ticks + ticks;
        return result < 0 || result > Max.Ticks ? null : new DateTime(result);
    }

    private static string Timezone(int offsetSeconds, bool canonical)
    {
        if (offsetSeconds == 0 && canonical)
        {
            return "Z";
        }

        var minutes = Math.Abs(offsetSeconds / 60);
        return (offsetSeconds < 0 ? "-" : "+") + Pad(minutes / 60, 2) + ":" + Pad(minutes % 60, 2);
    }

    private static string Pad(int value, int digits) => value.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');

    /// <summary>The text of a date as Java's <c>LocalDate.toString</c>.</summary>
    private static string DateText(DateTime date) => date.ToString("yyyy'-'MM'-'dd", CultureInfo.InvariantCulture);

    /// <summary>The local part in the canonical form: no trailing fraction zeros.</summary>
    private static string LocalLexical(DateTime ldt)
    {
        var text = ldt.ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss", CultureInfo.InvariantCulture);
        return ldt.Millisecond == 0 ? text : text + "." + Pad(ldt.Millisecond, 3).TrimEnd('0');
    }

    /// <summary>The canonical lexical form of an xs:dateTime (XSD 1.1 section 3.3.8).</summary>
    private static string Lexical(OffsetDateTime odt) => LocalLexical(odt.Local) + Timezone(odt.OffsetSeconds, true);

    /// <summary>A lexical form that is not canonical for a zero offset (+00:00 instead of Z).</summary>
    private static string NonCanonicalLexical(OffsetDateTime odt) => LocalLexical(odt.Local) + Timezone(odt.OffsetSeconds, false);

    /// <summary>A dayTimeDuration lexical form with the seconds only, e.g. <c>-PT12.5S</c>.</summary>
    private static string DurationLexical(long millis)
    {
        var seconds = BigDecimal.ValueOf(Math.Abs(millis), 3).StripTrailingZeros();
        return (millis < 0 ? "-" : "") + "PT" + seconds.ToPlainString() + "S";
    }

    /// <summary>Evaluate with the strings bound to <c>$a</c>, <c>$b</c> and <c>$c</c>.</summary>
    private XdmAtomic Eval(string expr, params string[] values)
    {
        var xPath = this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
        var ctx = xPath.CreateDynamicContext();
        for (var i = 0; i < VarNames.Length; ++i)
        {
            ctx = ctx.WithVariable(new XdmQName(VarNames[i]), i < values.Length ? XdmSequence.Of(XdmAtomic.String(values[i])) : XdmSequence.Empty);
        }

        var result = xPath.Evaluate(ctx);
        Assert.AreEqual(1, result.Count, expr);
        return (XdmAtomic)result[0];
    }

    private void AssertTrue(string msg, string expr, params string[] values)
    {
        Assert.IsTrue(this.Eval(expr, values).BooleanValue, msg + ": " + expr);
    }

    /// <summary>The OffsetDateTime of java.time: a local dateTime and its offset.</summary>
    private readonly record struct OffsetDateTime(DateTime Local, int OffsetSeconds)
    {
        /// <summary>Gets the ticks of the instant (may be negative).</summary>
        public long InstantTicks => this.Local.Ticks - (this.OffsetSeconds * TimeSpan.TicksPerSecond);

        /// <summary>The same instant at another offset, <c>null</c> when its local value is out of the years 1 to 9999.</summary>
        public OffsetDateTime? WithOffsetSameInstant(int offsetSeconds) =>
            AddTicks(this.Local, (offsetSeconds - this.OffsetSeconds) * TimeSpan.TicksPerSecond) is { } local ? new OffsetDateTime(local, offsetSeconds) : null;
    }
}
