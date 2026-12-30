// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: the date/time component, adjust and timezone functions of F&amp;O section 9,
/// fn:dateTime and fn:parse-ietf-date.
/// </summary>
public sealed class FnDateTime
{
    private static readonly BigDecimal Sixty = BigDecimal.ValueOf(60);
    private static readonly BigDecimal SecondsPerHour = BigDecimal.ValueOf(3600);
    private static readonly BigDecimal SecondsPerDay = BigDecimal.ValueOf(86400);
    // 10^0 to 10^18, for the long fast path of _getWholeSeconds
    private static readonly long[] PowersOfTen = new long[19];
    static FnDateTime()
    {
        PowersOfTen[0] = 1;
        for (var i = 1; i < PowersOfTen.Length; ++i)
            PowersOfTen[i] = PowersOfTen[i - 1] * 10;
    }

    private static readonly FnDateTime Instance = new FnDateTime();

    private FnDateTime()
    { }


    private static XdmAtomic? Arg(List<XdmSequence> args, int index)
    {
        if (index >= args.Count)
            return null;
        var seq = args[index];
        return seq.IsEmpty ? null : (XdmAtomic)seq.First;
    }

    private static XdmSequence IntegerImpl(long n)
    {
        return XdmSequence.Of(XdmAtomic.Integer(n));
    }

    /// <summary>
    /// The timezone of a date/time value as xs:dayTimeDuration, for
    /// <c>fn:timezone-from-dateTime</c>, <c>-date</c> and
    /// <c>-time</c> (F&amp;O 3.1 sections 9.5.7, 9.5.11 and 9.5.15).
    /// </summary>
    private static XdmSequence TimezoneImpl(XdmDateTimeValue value)
    {
        if (!value.HasTimezone)
            return XdmSequence.Empty;
        return XdmSequence.Of(XdmAtomic.Of(AtomicType.DayTimeDuration, XdmDurationValue.Of(0, BigDecimal.ValueOf(value.TimezoneMinutes *
            60L))));
    }

    /// <summary>
    /// Create a component accessor on a date/time value: an empty argument gives
    /// the empty sequence, otherwise the extractor is applied to the value.
    /// </summary>
    private static XPathFunction DateTimeComponent(Func<XdmDateTimeValue, XdmSequence> extractor)
    {
        return (ctx, args) =>
        {
            var value = Arg(args, 0);
            if (value == null)
                return XdmSequence.Empty;
            return extractor((XdmDateTimeValue)value.Value);
        };
    }

    /// <summary>
    /// Create a component accessor on a duration: an empty argument gives the
    /// empty sequence, otherwise the extractor is applied to the value.
    /// </summary>
    private static XPathFunction DurationComponent(Func<XdmDurationValue, XdmSequence> extractor)
    {
        return (ctx, args) =>
        {
            var value = Arg(args, 0);
            if (value == null)
                return XdmSequence.Empty;
            return extractor((XdmDurationValue)value.Value);
        };
    }

    /// <summary>
    /// The seconds of a duration truncated towards zero as a long, computed without a division of big numbers: for a
    /// value with a scale of 0 to 18 and at most 18 digits the unscaled value is divided by the power of ten of the
    /// scale.
    /// </summary>
    internal static long GetWholeSeconds(BigDecimal seconds)
    {
        var scale = seconds.Scale;
        if (scale < 0 || seconds.Precision > 18)
            return long.MinValue;
        if (scale >= PowersOfTen.Length)
        {
            // At most 18 digits, all after the decimal point
            return 0;
        }
        return seconds.Unscaled.LongValue() / PowersOfTen[scale];
    }

    /// <summary>
    /// Extract an integer component of the day-time part of a duration: the
    /// seconds are divided by the unit with truncation towards zero, and the
    /// remainder modulo <c>nModulo</c> is taken, so the result has the sign
    /// of the duration (F&amp;O 3.1 sections 8.3.3 to 8.3.5). Durations whose
    /// seconds fit in a long are computed with long arithmetic (see
    /// <c>GetWholeSeconds</c>), the others with BigInteger.
    /// </summary>
    private static XdmSequence DurationPart(XdmDurationValue dur, BigDecimal unit, int modulo)
    {
        var wholeSeconds = GetWholeSeconds(dur.Seconds);
        if (wholeSeconds != long.MinValue)
        {
            // Truncating the seconds first gives the same quotient for a whole unit; the long division and remainder
            // truncate towards zero like the BigInteger ones below
            var wholeCount = wholeSeconds / unit.LongValueExact();
            return XdmSequence.Of(XdmAtomic.Integer(modulo > 0 ? wholeCount % modulo : wholeCount));
        }
        // Truncation towards zero keeps the sign of the duration
        var whole = dur.Seconds.DivideToIntegralValue(unit).ToBigInteger();
        var part = modulo > 0 ? whole.Remainder(new BigInteger(modulo)) : whole;
        return XdmSequence.Of(XdmAtomic.Integer(part));
    }


    private static XdmSequence DecimalImpl(BigDecimal value)
    {
        var res = value.Signum == 0 ? BigDecimal.Zero : value.StripTrailingZeros();
        if (res.Scale < 0)
            res = res.SetScale(0);
        return XdmSequence.Of(XdmAtomic.Decimal(res));
    }

    // Must match XPathFunction signature
    /// <summary>
    /// <c>fn:dateTime($arg1 as xs:date?, $arg2 as xs:time?) as
    /// xs:dateTime?</c> (F&amp;O 3.1 section 9.3.1): combine the date
    /// components of the date with the time components of the time. The result
    /// has the timezone of the date if it has one, else that of the time, else
    /// none.
    /// </summary>
    private static XdmSequence DateTimeImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var date = Arg(args, 0);
        var time = Arg(args, 1);
        if (date == null || time == null)
            return XdmSequence.Empty;

        var d = (XdmDateTimeValue)date.Value;
        var t = (XdmDateTimeValue)time.Value;
        if (d.HasTimezone && t.HasTimezone && d.TimezoneMinutes != t.TimezoneMinutes)
            throw new XPathException("FORG0008", "The arguments of fn:dateTime have different timezones");

        var tz = d.HasTimezone ? d.Timezone : t.Timezone;
        return XdmSequence.Of(XdmAtomic.Of(AtomicType.DateTime, XdmDateTimeValue.Of(d.Year, d.Month, d.Day, t.Hour, t.Minute, t.Second, tz)));
    }

    /// <summary>Adjust a value to a timezone (F&amp;O 3.1 section 9.6).</summary>
    private static XdmDateTimeValue Adjust(XdmDateTimeValue value, bool hasTarget, int targetMinutes)
    {
        if (!hasTarget)
            return value.WithTimezone(null);
        int? target = (targetMinutes);
        if (!value.HasTimezone)
            return value.WithTimezone(target);
        return XdmDateTimeValue.OfEpochSeconds(value.GetEpochSeconds(0), target);
    }

    /// <summary>
    /// Create the implementation of <c>fn:adjust-dateTime-to-timezone</c>,
    /// <c>fn:adjust-date-to-timezone</c> or
    /// <c>fn:adjust-time-to-timezone</c> (F&amp;O 3.1 section 9.6) with one
    /// or two arguments. With one argument the target is the implicit timezone of
    /// the dynamic context; with an empty second argument the timezone is
    /// removed. After int) a date
    /// keeps only its date components (time 00:00:00) and a time only its time
    /// components (on the reference date), each with the new timezone. An empty
    /// first argument gives the empty sequence.
    /// </summary>
    private static XPathFunction AdjustFunction(AtomicType type)
    {
        return (ctx, args) =>
        {
            var arg = Arg(args, 0);
            if (arg == null)
                return XdmSequence.Empty;
            var hasTarget = true;
            var target = ctx.ImplicitTimezoneMinutes;
            if (args.Count > 1)
            {
                var tz = Arg(args, 1);
                if (tz == null)
                    hasTarget = false;
                else
                {
                    var dur = (XdmDurationValue)tz.Value;
                    var secs = dur.Seconds;
                    if (dur.Months != 0 ||
                        secs.Abs().CompareTo(BigDecimal.ValueOf(XdmDateTimeValue.MaxTimezoneMinutes * 60L)) > 0 ||
                        secs.Remainder(Sixty).Signum != 0)
                        throw new XPathException("FODT0003", "Invalid timezone value " + dur.ToLexical(AtomicType.DayTimeDuration));
                    target = secs.Divide(Sixty).IntValueExact();
                }
            }
            var value = (XdmDateTimeValue)arg.Value;
            var res = Adjust(value, hasTarget, target);
            if (type == AtomicType.Date)
                res = XdmDateTimeValue.Of(res.Year, res.Month, res.Day, 0, 0, BigDecimal.Zero, res.Timezone);
            else
                if (type == AtomicType.Time)
                    res = XdmDateTimeValue.Of(XdmDateTimeValue.ReferenceYear, 12, 31, res.Hour, res.Minute, res.Second, res.Timezone);
            return XdmSequence.Of(XdmAtomic.Of(type, res));
        };
    }

    /// <summary>
    /// <c>fn:parse-ietf-date($value as xs:string?) as xs:dateTime?</c>
    /// (F&amp;O 3.1 section 9.9.1), delegated to DateTimeIetfParser.
    /// </summary>
    private static XdmSequence ParseIetfDate(DynamicContext ctx, List<XdmSequence> args)
    {
        var arg = Arg(args, 0);
        if (arg == null)
            return XdmSequence.Empty;
        return XdmSequence.Of(XdmAtomic.Of(AtomicType.DateTime, DateTimeIetfParser.Parse(arg.StringValue)));
    }

    /// <summary>
    /// Register <c>fn:dateTime</c>, the duration component functions
    /// <c>fn:years-from-duration</c> to
    /// <c>fn:seconds-from-duration</c> (F&amp;O 3.1 section 8.3; years and
    /// months from the month count, the others from the seconds, all with the
    /// sign of the duration), the date/time component functions of section 9.5,
    /// the timezone adjustment functions of section 9.6 (arity 1 and 2) and
    /// <c>fn:parse-ietf-date</c>. All return the empty sequence for an
    /// empty first argument.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "dateTime", "(xs:date?, xs:time?) as xs:dateTime?", FnDateTime.DateTimeImpl);

        lib.Register(ns, "years-from-duration", "(xs:duration?) as xs:integer?", DurationComponent(d => IntegerImpl(d.Months / 12)));
        lib.Register(ns, "months-from-duration", "(xs:duration?) as xs:integer?", DurationComponent(d => IntegerImpl(d.Months % 12)));
        lib.Register(ns, "days-from-duration", "(xs:duration?) as xs:integer?", DurationComponent(d => DurationPart(d, SecondsPerDay, 0)));
        lib.Register(ns, "hours-from-duration", "(xs:duration?) as xs:integer?", DurationComponent(d => DurationPart(d, SecondsPerHour, 24)));
        lib.Register(ns, "minutes-from-duration", "(xs:duration?) as xs:integer?", DurationComponent(d => DurationPart(d, Sixty, 60)));
        lib.Register(ns, "seconds-from-duration", "(xs:duration?) as xs:decimal?", DurationComponent(d => DecimalImpl(d.Seconds.Remainder(Sixty))));

        lib.Register(ns, "year-from-dateTime", "(xs:dateTime?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Year)));
        lib.Register(ns, "month-from-dateTime", "(xs:dateTime?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Month)));
        lib.Register(ns, "day-from-dateTime", "(xs:dateTime?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Day)));
        lib.Register(ns, "hours-from-dateTime", "(xs:dateTime?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Hour)));
        lib.Register(ns, "minutes-from-dateTime", "(xs:dateTime?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Minute)));
        lib.Register(ns, "seconds-from-dateTime", "(xs:dateTime?) as xs:decimal?", DateTimeComponent(v => DecimalImpl(v.Second)));
        lib.Register(ns, "timezone-from-dateTime", "(xs:dateTime?) as xs:dayTimeDuration?", DateTimeComponent(FnDateTime.TimezoneImpl));

        lib.Register(ns, "year-from-date", "(xs:date?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Year)));
        lib.Register(ns, "month-from-date", "(xs:date?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Month)));
        lib.Register(ns, "day-from-date", "(xs:date?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Day)));
        lib.Register(ns, "timezone-from-date", "(xs:date?) as xs:dayTimeDuration?", DateTimeComponent(FnDateTime.TimezoneImpl));

        lib.Register(ns, "hours-from-time", "(xs:time?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Hour)));
        lib.Register(ns, "minutes-from-time", "(xs:time?) as xs:integer?", DateTimeComponent(v => IntegerImpl(v.Minute)));
        lib.Register(ns, "seconds-from-time", "(xs:time?) as xs:decimal?", DateTimeComponent(v => DecimalImpl(v.Second)));
        lib.Register(ns, "timezone-from-time", "(xs:time?) as xs:dayTimeDuration?", DateTimeComponent(FnDateTime.TimezoneImpl));

        lib.Register(ns, "adjust-dateTime-to-timezone", "(xs:dateTime?) as xs:dateTime?", AdjustFunction(AtomicType.DateTime));
        lib.Register(ns, "adjust-dateTime-to-timezone", "(xs:dateTime?, xs:dayTimeDuration?) as xs:dateTime?", AdjustFunction(AtomicType.DateTime));
        lib.Register(ns, "adjust-date-to-timezone", "(xs:date?) as xs:date?", AdjustFunction(AtomicType.Date));
        lib.Register(ns, "adjust-date-to-timezone", "(xs:date?, xs:dayTimeDuration?) as xs:date?", AdjustFunction(AtomicType.Date));
        lib.Register(ns, "adjust-time-to-timezone", "(xs:time?) as xs:time?", AdjustFunction(AtomicType.Time));
        lib.Register(ns, "adjust-time-to-timezone", "(xs:time?, xs:dayTimeDuration?) as xs:time?", AdjustFunction(AtomicType.Time));

        lib.Register(ns, "parse-ietf-date", "(xs:string?) as xs:dateTime?", FnDateTime.ParseIetfDate);
    }
}
