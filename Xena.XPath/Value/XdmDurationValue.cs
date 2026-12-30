// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;

namespace Xena.XPath.Value;

/// <summary>
/// Payload of the duration types: a signed number of months and a signed
/// number of seconds (exact decimal), both with the same sign. Equality is by
/// value, independent of the duration subtype (P1Y equals P12M). Owner:
/// date/time workstream.
/// </summary>
public sealed class XdmDurationValue
{
    /// <summary>The zero duration.</summary>
    public static readonly XdmDurationValue Zero = new XdmDurationValue(0, BigDecimal.Zero);

    private static readonly BigDecimal Sixty = BigDecimal.ValueOf(60);
    private static readonly BigDecimal SecondsPerHour = BigDecimal.ValueOf(3600);
    private static readonly BigDecimal SecondsPerDay = BigDecimal.ValueOf(86400);

    private readonly long months;
    private readonly BigDecimal seconds;

    private XdmDurationValue(long months, BigDecimal seconds)
    {
        this.months = months;
        this.seconds = seconds;
    }


    private static BigDecimal Normalise(BigDecimal seconds)
    {
        if (seconds.Signum == 0)
            return BigDecimal.Zero;
        var ret = seconds.StripTrailingZeros();
        return ret.Scale < 0 ? ret.SetScale(0) : ret;
    }


    private static XPathException Invalid(AtomicType type, string lexical)
    {
        return XPathException.InvalidValue("Invalid " + type.QualifiedName + " value '" + lexical + "'");
    }

    private static bool IsDigit(char c)
    {
        return c >= '0' && c <= '9';
    }

    /// <summary>Parse the lexical form of a duration.</summary>
    public static XdmDurationValue Parse(AtomicType type, string lexical)
    {
        var s = XdmDateTimeValue.TrimXmlWhitespace(lexical);
        var len = s.Length;
        var i = 0;
        var neg = false;
        if (i < len && s[i] == '-')
        {
            neg = true;
            i++;
        }
        if (i >= len || s[i] != 'P')
            throw Invalid(type, lexical);
        i++;
        // Designators in their required order: Y M D, then after T: H M S
        var dateOrder = "YMD";
        var timeOrder = "HMS";
        var datePos = 0;
        var timePos = 0;
        var inTime = false;
        var anyComponent = false;
        var anyTimeComponent = false;
        var hasYM = false;
        var hasDT = false;
        var years = BigInteger.Zero;
        var months = BigInteger.Zero;
        var seconds = BigDecimal.Zero;
        while (i < len)
        {
            var c = s[i];
            if (c == 'T')
            {
                if (inTime)
                    throw Invalid(type, lexical);
                inTime = true;
                hasDT = true;
                i++;
                continue;
            }
            var numStart = i;
            while (i < len && IsDigit(s[i]))
                i++;
            var fraction = false;
            if (i < len && s[i] == '.')
            {
                fraction = true;
                var fracStart = ++i;
                while (i < len && IsDigit(s[i]))
                    i++;
                if (i == fracStart)
                    throw Invalid(type, lexical);
            }
            if (i == numStart || i >= len || s[numStart] == '.')
                throw Invalid(type, lexical);
            var designator = s[i];
            var numText = s[numStart..i];
            i++;
            if (inTime)
            {
                var idx = timeOrder.IndexOf(designator, timePos);
                if (idx < 0 || (fraction && designator != 'S'))
                    throw Invalid(type, lexical);
                timePos = idx + 1;
                var num = BigDecimal.Parse(numText);
                if (designator == 'H')
                    seconds = seconds.Add(num.Multiply(SecondsPerHour));
                else
                    if (designator == 'M')
                        seconds = seconds.Add(num.Multiply(Sixty));
                    else
                        seconds = seconds.Add(num);
                anyTimeComponent = true;
            }
            else
            {
                var idx = dateOrder.IndexOf(designator, datePos);
                if (idx < 0 || fraction)
                    throw Invalid(type, lexical);
                datePos = idx + 1;
                if (designator == 'Y')
                {
                    years = BigInteger.Parse(numText, CultureInfo.InvariantCulture);
                    hasYM = true;
                }
                else
                    if (designator == 'M')
                    {
                        months = BigInteger.Parse(numText, CultureInfo.InvariantCulture);
                        hasYM = true;
                    }
                    else
                    {
                        seconds = seconds.Add(BigDecimal.Parse(numText).Multiply(SecondsPerDay));
                        hasDT = true;
                    }
            }
            anyComponent = true;
        }
        if (!anyComponent || (inTime && !anyTimeComponent))
            throw Invalid(type, lexical);
        if (type == AtomicType.YearMonthDuration && hasDT)
            throw Invalid(type, lexical);
        if (type == AtomicType.DayTimeDuration && hasYM)
            throw Invalid(type, lexical);
        var totalMonths = years.Multiply(new BigInteger(12)).Add(months);
        if (totalMonths.GetBitLength() > 63)
            throw XPathException.InvalidValue("Duration '" + lexical + "' is out of range");
        var monthsCount = totalMonths.LongValue();
        if (neg)
        {
            monthsCount = -monthsCount;
            seconds = seconds.Negate();
        }
        return new XdmDurationValue(monthsCount, Normalise(seconds));
    }

    /// <summary>Create a duration from months and seconds.</summary>
    public static XdmDurationValue Of(long months, BigDecimal seconds)
    {
        if ((months > 0 && seconds.Signum < 0) || (months < 0 && seconds.Signum > 0))
            throw new ArgumentException("Months and seconds must have the same sign");
        // Its magnitude has no long: the lexical form refuses it, arithmetic overflows (Java's Math.abs would keep it negative)
        if (months == long.MinValue)
            throw new XPathException("FODT0002", "Duration overflow");
        if (months == 0 && seconds.Signum == 0)
            return Zero;
        return new XdmDurationValue(months, Normalise(seconds));
    }

    /// <summary>Get the months part.</summary>
    public long Months => this.months;

    /// <summary>Get the seconds part.</summary>
    public BigDecimal Seconds => this.seconds;

    /// <summary>Check if this duration is negative.</summary>
    public bool IsNegative => this.months < 0 || this.seconds.Signum < 0;

    /// <summary>Check if this duration is zero.</summary>
    public bool IsZero => this.months == 0 && this.seconds.Signum == 0;

    /// <summary>Negate this duration.</summary>
    public XdmDurationValue Negate()
    {
        if (this.months == long.MinValue)
            throw new XPathException("FODT0002", "Duration overflow");
        return new XdmDurationValue(-this.months, this.seconds.Negate());
    }

    /// <summary>
    /// Append the canonical day-time part (XSD 1.1 part 2, canonical duration
    /// mapping): whole days with <c>D</c>, then, only if hours, minutes or
    /// seconds are not zero, <c>T</c> and the non-zero ones of
    /// <c>H</c>, <c>M</c> and <c>S</c> (seconds in plain
    /// notation without trailing zeros). Hours stay below 24 and minutes below 60,
    /// everything above goes to the next larger unit.
    /// </summary>
    private static void AppendDayTime(StringBuilder sb, BigDecimal absSeconds, bool forceZero)
    {
        var days = absSeconds.DivideAndRemainder(SecondsPerDay);
        var hours = days[1].DivideAndRemainder(SecondsPerHour);
        var minutes = hours[1].DivideAndRemainder(Sixty);
        var d = days[0].ToBigInteger();
        var h = hours[0].IntValue();
        var m = minutes[0].IntValue();
        var s = Normalise(minutes[1]);
        if (d.Signum != 0)
            sb.Append(d).Append('D');
        if (h == 0 && m == 0 && s.Signum == 0)
        {
            if (d.Signum == 0 && forceZero)
                sb.Append("T0S");
            return;
        }
        sb.Append('T');
        if (h != 0)
            sb.Append(h).Append('H');
        if (m != 0)
            sb.Append(m).Append('M');
        if (s.Signum != 0)
            sb.Append(s.ToPlainString()).Append('S');
    }

    /// <summary>Get the canonical lexical form of this duration.</summary>
    public string ToLexical(AtomicType type)
    {
        var sb = new StringBuilder();
        var absMonths = Math.Abs(this.months);
        var absSeconds = this.seconds.Abs();
        switch (type)
        {
            case AtomicType.YearMonthDuration:
                {
                    if (this.months < 0)
                        sb.Append('-');
                    sb.Append('P');
                    var y = absMonths / 12;
                    var m = absMonths % 12;
                    if (y != 0)
                        sb.Append(y).Append('Y');
                    if (m != 0 || y == 0)
                        sb.Append(m).Append('M');
                    return sb.ToString();
                }
            case AtomicType.DayTimeDuration:
                if (this.seconds.Signum < 0)
                    sb.Append('-');
                sb.Append('P');
                AppendDayTime(sb, absSeconds, true);
                return sb.ToString();
            default:
                {
                    if (IsNegative)
                        sb.Append('-');
                    sb.Append('P');
                    var y = absMonths / 12;
                    var m = absMonths % 12;
                    if (y != 0)
                        sb.Append(y).Append('Y');
                    if (m != 0)
                        sb.Append(m).Append('M');
                    AppendDayTime(sb, absSeconds, absMonths == 0);
                    return sb.ToString();
                }
        }
    }

    /// <summary>
    /// Value equality of the XPath duration value space: equal months and
    /// numerically equal seconds, whatever the subtype the value was made for, so
    /// <c>P1Y</c> equals <c>P12M</c> and <c>PT60S</c> equals
    /// <c>PT1M</c>; <c>P1M</c> and <c>P30D</c> stay different.
    /// </summary>
    public override bool Equals(object? o)
    {
        if (o == this)
            return true;
        if (o == null || !GetType().Equals(o.GetType()))
            return false;
        var rhs = (XdmDurationValue)o;
        return this.months == rhs.months && this.seconds.CompareTo(rhs.seconds) == 0;
    }

    public override int GetHashCode()
    {
        return this.months.GetHashCode() * 31 + this.seconds.GetHashCode();
    }


    public override string ToString()
    {
        return ToLexical(AtomicType.Duration);
    }
}
