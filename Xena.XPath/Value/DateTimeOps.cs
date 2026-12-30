// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;

namespace Xena.XPath.Value;

/// <summary>
/// Arithmetic and casting for the date/time and duration families, called by
/// AtomicArithmetic and
///  Owner: date/time workstream.
/// </summary>
public sealed class DateTimeOps
{
    /// <summary>
    /// Precision of non-terminating decimal results (duration div duration,
    /// duration div number).
    /// </summary>
    public static readonly MathContext DivisionContext = MathContext.Decimal128;

    private static readonly BigDecimal SecondsPerDay = BigDecimal.ValueOf(86400);
    private static readonly BigDecimal Half = BigDecimal.Parse("0.5");
    private static readonly BigDecimal LongMax = BigDecimal.ValueOf(long.MaxValue);

    private static readonly DateTimeOps Instance = new DateTimeOps();

    private DateTimeOps()
    { }


    private static XPathException TypeError(BinaryOp op, XdmAtomic left, XdmAtomic right)
    {
        return XPathException.Type("Operator " +
            op +
            " is not defined for " +
            left.Type.QualifiedName +
            " and " +
            right.Type.QualifiedName);
    }


    private static AtomicType Primitive(AtomicType type)
    {
        return type == AtomicType.DateTimeStamp ? AtomicType.DateTime : type;
    }

    private static bool IsYmd(AtomicType type)
    {
        return type == AtomicType.YearMonthDuration;
    }

    private static bool IsDtd(AtomicType type)
    {
        return type == AtomicType.DayTimeDuration;
    }


    private static BigDecimal? ToDecimal(XdmAtomic number)
    {
        var value = number.Value;
        if (value is BigInteger bi)
            return new BigDecimal(bi);
        if (value is BigDecimal bd)
            return bd;
        if (value is float @float)
        {
            var f = @float;
            if (float.IsNaN(f) || float.IsInfinity(f))
                return null;
            return BigDecimal.Parse(f.ToString("R", CultureInfo.InvariantCulture));
        }
        var d = number.GetAsDouble();
        if (double.IsNaN(d) || double.IsInfinity(d))
            return null;
        return BigDecimal.Parse(d.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Round a scaled month count to a whole number of months the way
    /// <c>fn:round</c> does (half towards positive infinity), as required
    /// for multiplying and dividing an xs:yearMonthDuration by a number (F&amp;O
    /// 3.1 section 10.6).
    /// </summary>
    private static long ToMonths(BigDecimal months)
    {
        // Round half towards positive infinity (fn:round)
        var rounded = months.Add(Half).SetScale(0, RoundingMode.Floor);
        if (rounded.Abs().CompareTo(LongMax) > 0)
            throw new XPathException("FODT0002", "Duration arithmetic overflow");
        return rounded.LongValueExact();
    }

    private static XdmAtomic Duration(AtomicType type, long months, BigDecimal seconds)
    {
        return XdmAtomic.Of(type, XdmDurationValue.Of(months, seconds));
    }

    /// <summary>
    /// Multiply or divide an xs:yearMonthDuration or xs:dayTimeDuration by a
    /// number (F&amp;O 3.1 section 10.6). The number is taken exactly (a double or
    /// float by its shortest decimal form). A year-month result is rounded to
    /// whole months with <c>ToMonths</c>; a day-time product is exact, a
    /// day-time quotient is computed with <c>DivisionContext</c>. Dividing by
    /// an infinity gives a zero-length duration of the same type.
    /// </summary>
    private static XdmAtomic ScaleDuration(XdmAtomic dur, XdmAtomic number, bool divide)
    {
        var type = dur.Type;
        var value = (XdmDurationValue)dur.Value;
        var d = number.GetAsDouble();
        if (double.IsNaN(d))
            throw new XPathException("FOCA0005", "Duration arithmetic with NaN");
        if (divide)
        {
            if (d == 0)
                throw new XPathException("FODT0002", "Division of a duration by zero");
            if (double.IsInfinity(d))
                return Duration(type, 0, BigDecimal.Zero);
        }
        else
            if (double.IsInfinity(d))
                throw new XPathException("FODT0002", "Duration arithmetic overflow");
        var factorOrNull = ToDecimal(number);
        if (factorOrNull == null)
            throw new XPathException("FODT0002", "Duration arithmetic overflow");
        var factor = factorOrNull.Value;
        if (IsYmd(type))
        {
            var months = BigDecimal.ValueOf(value.Months);
            var innerScaled = divide ? months.Divide(factor, DivisionContext) : months.Multiply(factor);
            return Duration(type, ToMonths(innerScaled), BigDecimal.Zero);
        }
        var secs = value.Seconds;
        var scaled = divide ? secs.Divide(factor, DivisionContext) : secs.Multiply(factor);
        return Duration(type, 0, scaled);
    }

    /// <summary>
    /// Arithmetic between two durations (F&amp;O 3.1 section 10.6): both must be
    /// xs:yearMonthDuration or both xs:dayTimeDuration. Addition and subtraction
    /// give a duration of that type (month counts with an overflow check, seconds
    /// exactly); division gives the xs:decimal ratio of the month counts or of the
    /// seconds, computed with <c>DivisionContext</c> and written without
    /// trailing zeros and without a negative scale.
    /// </summary>
    private static XdmAtomic DurationArithmetic(BinaryOp op, XdmAtomic left, XdmAtomic right)
    {
        var lType = left.Type;
        var rType = right.Type;
        var ymd = IsYmd(lType) && IsYmd(rType);
        var dtd = IsDtd(lType) && IsDtd(rType);
        if (!ymd && !dtd)
            throw TypeError(op, left, right);
        var l = (XdmDurationValue)left.Value;
        var r = (XdmDurationValue)right.Value;
        switch (op)
        {
            case BinaryOp.Add:
            case BinaryOp.Subtract:
                {
                    var add = op == BinaryOp.Add;
                    if (ymd)
                    {
                        long months;
                        try
                        {
                            months = add ? Arith.AddExact(l.Months, r.Months)
                                                          : Arith.SubtractExact(l.Months, r.Months);
                        }
                        catch (ArithmeticException)
                        {
                            throw new XPathException("FODT0002", "Duration arithmetic overflow");
                        }
                        return Duration(lType, months, BigDecimal.Zero);
                    }
                    return Duration(lType, 0, add ? l.Seconds.Add(r.Seconds) : l.Seconds
                        .Subtract(r.Seconds));
                }
            case BinaryOp.Divide:
                {
                    var num = ymd ? BigDecimal.ValueOf(l.Months) : l.Seconds;
                    var den = ymd ? BigDecimal.ValueOf(r.Months) : r.Seconds;
                    if (den.Signum == 0)
                        throw new XPathException("FOAR0001", "Division by a zero-length duration");
                    var res = num.Divide(den, DivisionContext).StripTrailingZeros();
                    if (res.Scale < 0)
                        res = res.SetScale(0);
                    return XdmAtomic.Decimal(res);
                }
            default:
                throw TypeError(op, left, right);
        }
    }

    /// <summary>
    /// Add months (end-of-month clamping, F&amp;O 10.8.4 / XSD appendix E) and
    /// then seconds to a date/time value.
    /// </summary>
    private static XdmDateTimeValue AddToDateTime(XdmDateTimeValue dt, long months, BigDecimal seconds)
    {
        var cur = dt;
        if (months != 0)
        {
            var year = cur.Year;
            if (Math.Abs(months) / 12 > 2 * DateTimeCalendar.MaxAbsYear)
                throw new XPathException("FODT0001", "Date/time arithmetic overflow");
            var total = cur.Month - 1 + months;
            var newYear = year + Arith.FloorDiv(total, 12L);
            var newMonth = (int)Arith.FloorMod(total, 12L) + 1;
            if (Math.Abs(newYear) > DateTimeCalendar.MaxAbsYear)
                throw new XPathException("FODT0001", "Date/time arithmetic overflow");
            var day = Math.Min(cur.Day, DateTimeCalendar.GetDaysInMonth(newYear, newMonth));
            cur = XdmDateTimeValue.Of(newYear, newMonth, day, cur.Hour, cur.Minute, cur.Second, cur.Timezone);
        }
        if (seconds.Signum != 0)
        {
            // Work on the local components (timezone 0) and keep the timezone
            var local = cur.WithTimezone(null).GetEpochSeconds(0).Add(seconds);
            cur = XdmDateTimeValue.OfEpochSeconds(local, null).WithTimezone(cur.Timezone);
        }
        return cur;
    }

    /// <summary>
    /// Add a duration to (or subtract it from) a date/time value (F&amp;O 3.1
    /// section 10.8). xs:dateTime and xs:date accept both duration subtypes,
    /// xs:time only xs:dayTimeDuration. For xs:time only the clock is kept: the
    /// seconds of the day plus the duration, modulo 24 hours, on the reference
    /// date 31 December of XdmDateTimeValue.REFERENCE_YEAR. For xs:date
    /// the value is treated as a dateTime at midnight and the time of the result
    /// is dropped again. The timezone of the date/time operand is kept. The result
    /// type is the primitive type of the date/time operand, so an xs:dateTimeStamp
    /// operand gives an xs:dateTime.
    /// </summary>
    private static XdmAtomic AddDurationToDateTime(XdmAtomic dt, XdmAtomic dur, bool subtract, BinaryOp op, XdmAtomic left, XdmAtomic right)
    {
        var dtType = Primitive(dt.Type);
        var durType = dur.Type;
        bool ok;
        switch (dtType)
        {
            case AtomicType.DateTime:
            case AtomicType.Date:
                ok = IsYmd(durType) || IsDtd(durType);
                break;
            case AtomicType.Time:
                ok = IsDtd(durType);
                break;
            default:
                ok = false;
                break;
        }
        if (!ok)
            throw TypeError(op, left, right);
        var d = (XdmDurationValue)dur.Value;
        if (subtract)
            d = d.Negate();
        var value = (XdmDateTimeValue)dt.Value;
        XdmDateTimeValue res;
        switch (dtType)
        {
            case AtomicType.Time:
                {
                    // Only the clock survives, modulo 24 hours, on the reference date
                    var secOfDay = BigDecimal.ValueOf(value.Hour * 3600L + value.Minute * 60L)
                                                                                                  .Add(value.Second)
                                                                                                  .Add(d.Seconds);
                    var mod = secOfDay.Remainder(SecondsPerDay);
                    if (mod.Signum < 0)
                        mod = mod.Add(SecondsPerDay);
                    var @ref = BigDecimal.ValueOf(DateTimeCalendar.GetEpochDay(XdmDateTimeValue.ReferenceYear, 12, 31) *
                        86400L);
                    res = XdmDateTimeValue.OfEpochSeconds(@ref.Add(mod), null).WithTimezone(value.Timezone);
                    break;
                }
            case AtomicType.Date:
                {
                    res = AddToDateTime(value, d.Months, d.Seconds);
                    res = XdmDateTimeValue.Of(res.Year, res.Month, res.Day, 0, 0, BigDecimal.Zero, res.Timezone);
                    break;
                }
            default:
                res = AddToDateTime(value, d.Months, d.Seconds);
                break;
        }
        // op:add-*-to-dateTime returns an xs:dateTime, also for an
        // xs:dateTimeStamp operand such as fn:current-dateTime() (F&O 3.1 section
        // 10.8)
        return XdmAtomic.Of(dtType, res);
    }

    /// <summary>Apply an arithmetic operator to date/time and duration operands.</summary>
    public static XdmAtomic? Arithmetic(BinaryOp op, XdmAtomic left, XdmAtomic right, DynamicContext ctx)
    {
        var l = left.Type;
        var r = right.Type;
        var ldt = l.IsDateTimeFamily;
        var rdt = r.IsDateTimeFamily;
        var lDur = l.IsDurationFamily;
        var rDur = r.IsDurationFamily;
        if (!ldt && !rdt && !lDur && !rDur)
            return null;

        if (ldt && rDur && (op == BinaryOp.Add || op == BinaryOp.Subtract))
            return AddDurationToDateTime(left, right, op == BinaryOp.Subtract, op, left, right);
        if (lDur && rdt && op == BinaryOp.Add)
            return AddDurationToDateTime(right, left, false, op, left, right);
        if (ldt && rdt && op == BinaryOp.Subtract)
        {
            var pl = Primitive(l);
            if (pl != Primitive(r) ||
                (pl != AtomicType.DateTime && pl != AtomicType.Date && pl != AtomicType.Time))
                throw TypeError(op, left, right);
            var tz = ctx.ImplicitTimezoneMinutes;
            var diff = ((XdmDateTimeValue)left.Value).GetEpochSeconds(tz)
                                                                                                                                        .Subtract(((XdmDateTimeValue)right.Value).GetEpochSeconds(tz));
            return Duration(AtomicType.DayTimeDuration, 0, diff);
        }
        if (lDur && rDur)
            return DurationArithmetic(op, left, right);
        if (lDur && right.IsNumeric && (op == BinaryOp.Multiply || op == BinaryOp.Divide))
        {
            if (!IsYmd(l) && !IsDtd(l))
                throw TypeError(op, left, right);
            return ScaleDuration(left, right, op == BinaryOp.Divide);
        }
        if (left.IsNumeric && rDur && op == BinaryOp.Multiply)
        {
            if (!IsYmd(r) && !IsDtd(r))
                throw TypeError(op, left, right);
            return ScaleDuration(right, left, false);
        }
        throw TypeError(op, left, right);
    }

    /// <summary>
    /// Project a date/time payload onto the components of the target type, after
    /// <c>IsCastAllowed</c> accepted the cast: the components the target
    /// type does not have are set to the defaults used for partial values (time
    /// 00:00:00, month and day 1, the reference year
    /// XdmDateTimeValue.REFERENCE_YEAR, December for xs:time and xs:gDay).
    /// The timezone is always kept. xs:dateTime and xs:dateTimeStamp return the
    /// payload unchanged.
    /// </summary>
    private static XdmDateTimeValue CastDateTime(XdmDateTimeValue v, AtomicType target)
    {
        var tz = v.Timezone;
        switch (target)
        {
            case AtomicType.DateTime:
            case AtomicType.DateTimeStamp:
                return v;
            case AtomicType.Date:
                return XdmDateTimeValue.Of(v.Year, v.Month, v.Day, 0, 0, BigDecimal.Zero, tz);
            case AtomicType.Time:
                return XdmDateTimeValue.Of(XdmDateTimeValue.ReferenceYear, 12, 31, v.Hour, v.Minute, v.Second, tz);
            case AtomicType.GYearMonth:
                return XdmDateTimeValue.Of(v.Year, v.Month, 1, 0, 0, BigDecimal.Zero, tz);
            case AtomicType.GYear:
                return XdmDateTimeValue.Of(v.Year, 1, 1, 0, 0, BigDecimal.Zero, tz);
            case AtomicType.GMonthDay:
                return XdmDateTimeValue.Of(XdmDateTimeValue.ReferenceYear, v.Month, v.Day, 0, 0, BigDecimal.Zero, tz);
            case AtomicType.GDay:
                return XdmDateTimeValue.Of(XdmDateTimeValue.ReferenceYear, 12, v.Day, 0, 0, BigDecimal.Zero, tz);
            case AtomicType.GMonth:
                return XdmDateTimeValue.Of(XdmDateTimeValue.ReferenceYear, v.Month, 1, 0, 0, BigDecimal.Zero, tz);
            default:
                throw new ArgumentException("Not a date/time type: " + target);
        }
    }

    /// <summary>
    /// The date/time part of the casting table (F&amp;O 3.1 section 19.1): an
    /// xs:dateTime (or xs:dateTimeStamp) casts to every date/time type, an xs:date
    /// to every one except xs:time, and every other type only to itself.
    /// </summary>
    private static bool IsCastAllowed(AtomicType source, AtomicType target)
    {
        switch (Primitive(source))
        {
            case AtomicType.DateTime:
                return true;
            case AtomicType.Date:
                return target != AtomicType.Time;
            default:
                return source == target;
        }
    }

    /// <summary>
    /// Cast between date/time and duration types (dateTime to date, date to
    /// gYear, duration to yearMonthDuration, ...), following the casting table of
    /// F&amp;O 3.1 section 19.1.
    /// </summary>
    public static XdmAtomic Cast(XdmAtomic value, AtomicType target)
    {
        var source = value.Type;
        if (source.IsDurationFamily && target.IsDurationFamily)
        {
            var d = (XdmDurationValue)value.Value;
            switch (target)
            {
                case AtomicType.YearMonthDuration:
                    return Duration(target, d.Months, BigDecimal.Zero);
                case AtomicType.DayTimeDuration:
                    return Duration(target, 0, d.Seconds);
                default:
                    return XdmAtomic.Of(target, d);
            }
        }
        if (source.IsDateTimeFamily && target.IsDateTimeFamily && IsCastAllowed(source, target))
        {
            var v = (XdmDateTimeValue)value.Value;
            if (target == AtomicType.DateTimeStamp && !v.HasTimezone)
                throw XPathException.InvalidValue("xs:dateTimeStamp requires a timezone");
            return XdmAtomic.Of(target, CastDateTime(v, target));
        }
        throw XPathException.Type("Cannot cast " +
            source.QualifiedName +
            " to " +
            target.QualifiedName);
    }
}
