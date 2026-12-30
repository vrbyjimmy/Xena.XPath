// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ops;
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;

namespace Xena.XPath.Value;

/// <summary>
/// Payload of the date/time types (xs:dateTime, xs:dateTimeStamp, xs:date, xs:time and the g*
/// types): the XSD 1.1 value space with years of up to nine digits (including year 0, which is 1
/// BCE, and negative years), fractional seconds without rounding, and an optional timezone offset in
/// minutes.
/// <para/>
/// Every value carries all seven components. Components a type does not have hold the reference
/// values of F&amp;O 3.1 section 10.4 (year 1972, month 12, day 31 for xs:time; year 1972 and month
/// 12 for xs:gDay; year 1972, month 1, day 1 as far as missing for the other g* types), so values
/// of one type compare correctly as instants. The type itself is not part of the payload.
/// </summary>
public sealed class XdmDateTimeValue
{
    /// <summary>Reference year for types without a year (a leap year).</summary>
    public const int ReferenceYear = 1972;
    /// <summary>The largest timezone offset in minutes.</summary>
    public const int MaxTimezoneMinutes = 14 * 60;

    private static readonly BigDecimal Sixty = BigDecimal.ValueOf(60);
    private static readonly BigDecimal SecondsPerDay = BigDecimal.ValueOf(86400);

    private readonly long year;
    private readonly int month;
    private readonly int day;
    private readonly int hour;
    private readonly int minute;
    private readonly BigDecimal second;
    private readonly bool hasTimezone;
    private readonly int timezoneMinutes;

    /// <summary>
    /// Store the components as they are, without any check; the callers validate. Without a timezone
    /// the stored offset is forced to 0, so that <c>Equals</c> does not depend on it.
    /// </summary>
    private XdmDateTimeValue(long year, int month, int day, int hour, int minute, BigDecimal second, bool hasTimezone, int timezoneMinutes)
    {
        this.year = year;
        this.month = month;
        this.day = day;
        this.hour = hour;
        this.minute = minute;
        this.second = second;
        this.hasTimezone = hasTimezone;
        this.timezoneMinutes = hasTimezone ? timezoneMinutes : 0;
    }


    private static BigDecimal NormaliseSeconds(BigDecimal second)
    {
        if (second.Signum == 0)
            return BigDecimal.Zero;
        var ret = second.StripTrailingZeros();
        return ret.Scale < 0 ? ret.SetScale(0) : ret;
    }


    private static XPathException InvalidImpl(AtomicType type, string lexical)
    {
        return XPathException.InvalidValue("Invalid " + type.QualifiedName + " value '" + lexical + "'");
    }

    private static bool IsDigit(char c)
    {
        return c >= '0' && c <= '9';
    }

    private static int DigitsFrom(string s, int start)
    {
        var i = start;
        while (i < s.Length && IsDigit(s[i]))
            i++;
        return i;
    }

    private static bool TwoDigitsAt(string s, int i)
    {
        return i + 2 <= s.Length && IsDigit(s[i]) && IsDigit(s[i + 1]);
    }

    private static int TwoDigitsImpl(string s, int i)
    {
        return (s[i] - '0') * 10 + (s[i + 1] - '0');
    }

    /// <summary>Lexical scanner state for one parse call.</summary>
    private sealed class Scanner
    {
        private readonly string s;
        private readonly AtomicType type;
        private int pos;

        internal Scanner(string s, AtomicType type)
        {
            this.s = s;
            this.type = type;
        }


        internal XPathException Invalid()
        {
            return InvalidImpl(this.type, this.s);
        }

        /// <summary>Consume the given character.</summary>
        internal void Expect(char c)
        {
            if (this.pos >= this.s.Length || this.s[this.pos] != c)
                throw Invalid();
            this.pos++;
        }

        /// <summary>Consume exactly two digits; no range check is done here.</summary>
        internal int TwoDigits()
        {
            if (!TwoDigitsAt(this.s, this.pos))
                throw Invalid();
            var ret = TwoDigitsImpl(this.s, this.pos);
            this.pos += 2;
            return ret;
        }

        /// <summary>
        /// Consume a year (XSD 1.1 part 2 <c>yearFrag</c>): an optional minus sign and at least
        /// four digits, where a year of more than four digits must not start with <c>0</c>. Year
        /// <c>0000</c> is allowed.
        /// </summary>
        internal long Year()
        {
            var start = this.pos;
            if (this.pos < this.s.Length && this.s[this.pos] == '-')
                this.pos++;
            var digitStart = this.pos;
            var end = DigitsFrom(this.s, this.pos);
            var len = end - digitStart;
            if (len < 4)
                throw Invalid();
            // More than four digits must not have a leading zero
            if (len > 4 && this.s[digitStart] == '0')
                throw Invalid();
            this.pos = end;
            if (len > 9)
                throw new XPathException("FODT0001", "Year '" + this.s[start..end] + "' is outside the supported range");
            return long.Parse(s[start..end], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Consume seconds: two digits, optionally followed by a dot and at least one digit. The range
        /// is checked by <c>Build</c>.
        /// </summary>
        internal BigDecimal Seconds()
        {
            if (!TwoDigitsAt(this.s, this.pos))
                throw Invalid();
            var end = this.pos + 2;
            if (end < this.s.Length && this.s[end] == '.')
            {
                var fracEnd = DigitsFrom(this.s, end + 1);
                if (fracEnd == end + 1)
                    throw Invalid();
                end = fracEnd;
            }
            var ret = BigDecimal.Parse(this.s[this.pos..end]);
            this.pos = end;
            return ret;
        }


        internal int? TimezoneAtEnd()
        {
            var rest = this.s.Length - this.pos;
            if (rest == 0)
                return null;
            if (rest == 1 && this.s[this.pos] == 'Z')
                return (0);
            if (rest == 6)
            {
                var sign = this.s[this.pos];
                if ((sign == '+' || sign == '-') &&
                    TwoDigitsAt(this.s, this.pos + 1) &&
                    this.s[this.pos + 3] == ':' &&
                    TwoDigitsAt(this.s, this.pos + 4))
                {
                    var h = TwoDigitsImpl(this.s, this.pos + 1);
                    var m = TwoDigitsImpl(this.s, this.pos + 4);
                    if (m > 59 || h * 60 + m > MaxTimezoneMinutes)
                        throw Invalid();
                    var total = h * 60 + m;
                    return (sign == '-' ? -total : total);
                }
            }
            throw Invalid();
        }
    }

    /// <summary>
    /// Validate components and build the value; 24:00:00 rolls into the next day (or, for xs:time, to
    /// 00:00:00 of the same reference day).
    /// </summary>
    private static XdmDateTimeValue Build(Scanner scanner, long year, int month, int day, int hour, int minute, BigDecimal second, int? tz, bool isTime)
    {
        if (month < 1 || month > 12)
            throw scanner.Invalid();
        if (day < 1 || day > DateTimeCalendar.GetDaysInMonth(year, month))
            throw scanner.Invalid();
        if (minute > 59 || second.CompareTo(Sixty) >= 0)
            throw scanner.Invalid();
        if (hour > 24 || (hour == 24 && (minute != 0 || second.Signum != 0)))
            throw scanner.Invalid();
        var hasTz = tz != null;
        var tzCount = hasTz ? tz!.Value : 0;
        if (hour == 24)
        {
            if (isTime)
                return new XdmDateTimeValue(year, month, day, 0, 0, BigDecimal.Zero, hasTz, tzCount);
            var next = DateTimeCalendar.GetCivilFromEpochDay(DateTimeCalendar.GetEpochDay(year, month, day) +
                1);
            if (Math.Abs(next[0]) > DateTimeCalendar.MaxAbsYear)
                throw new XPathException("FODT0001", "Year is outside the supported range");
            return new XdmDateTimeValue(next[0], (int)next[1], (int)next[2], 0, 0, BigDecimal.Zero, hasTz, tzCount);
        }
        return new XdmDateTimeValue(year, month, day, hour, minute, NormaliseSeconds(second), hasTz, tzCount);
    }

    /// <summary>Remove leading and trailing XML whitespace from a string.</summary>
    public static string TrimXmlWhitespace(string s)
    {
        return XsdLexical.TrimWhitespace(s);
    }

    /// <summary>Parse a lexical value.</summary>
    public static XdmDateTimeValue Parse(AtomicType type, string lexical)
    {
        var s = TrimXmlWhitespace(lexical);
        var sc = new Scanner(s, type);
        switch (type)
        {
            case AtomicType.DateTime:
            case AtomicType.DateTimeStamp:
                {
                    var year = sc.Year();
                    sc.Expect('-');
                    var month = sc.TwoDigits();
                    sc.Expect('-');
                    var day = sc.TwoDigits();
                    sc.Expect('T');
                    var hour = sc.TwoDigits();
                    sc.Expect(':');
                    var minute = sc.TwoDigits();
                    sc.Expect(':');
                    var sec = sc.Seconds();
                    var tz = sc.TimezoneAtEnd();
                    if (type == AtomicType.DateTimeStamp && tz == null)
                        throw XPathException.InvalidValue("xs:dateTimeStamp requires a timezone: '" + lexical + "'");
                    return Build(sc, year, month, day, hour, minute, sec, tz, false);
                }
            case AtomicType.Date:
                {
                    var year = sc.Year();
                    sc.Expect('-');
                    var month = sc.TwoDigits();
                    sc.Expect('-');
                    var day = sc.TwoDigits();
                    return Build(sc, year, month, day, 0, 0, BigDecimal.Zero, sc.TimezoneAtEnd(), false);
                }
            case AtomicType.Time:
                {
                    var hour = sc.TwoDigits();
                    sc.Expect(':');
                    var minute = sc.TwoDigits();
                    sc.Expect(':');
                    var sec = sc.Seconds();
                    return Build(sc, ReferenceYear, 12, 31, hour, minute, sec, sc.TimezoneAtEnd(), true);
                }
            case AtomicType.GYearMonth:
                {
                    var year = sc.Year();
                    sc.Expect('-');
                    var month = sc.TwoDigits();
                    return Build(sc, year, month, 1, 0, 0, BigDecimal.Zero, sc.TimezoneAtEnd(), false);
                }
            case AtomicType.GYear:
                {
                    var year = sc.Year();
                    return Build(sc, year, 1, 1, 0, 0, BigDecimal.Zero, sc.TimezoneAtEnd(), false);
                }
            case AtomicType.GMonthDay:
                {
                    sc.Expect('-');
                    sc.Expect('-');
                    var month = sc.TwoDigits();
                    sc.Expect('-');
                    var day = sc.TwoDigits();
                    return Build(sc, ReferenceYear, month, day, 0, 0, BigDecimal.Zero, sc.TimezoneAtEnd(), false);
                }
            case AtomicType.GDay:
                {
                    sc.Expect('-');
                    sc.Expect('-');
                    sc.Expect('-');
                    var day = sc.TwoDigits();
                    return Build(sc, ReferenceYear, 12, day, 0, 0, BigDecimal.Zero, sc.TimezoneAtEnd(), false);
                }
            case AtomicType.GMonth:
                {
                    sc.Expect('-');
                    sc.Expect('-');
                    var month = sc.TwoDigits();
                    return Build(sc, ReferenceYear, month, 1, 0, 0, BigDecimal.Zero, sc.TimezoneAtEnd(), false);
                }
            default:
                throw new ArgumentException("Not a date/time type: " + type);
        }
    }

    /// <summary>
    /// Create a value from components. Components the target type does not have should hold the
    /// reference values (see the class comment).
    /// </summary>
    public static XdmDateTimeValue Of(long year, int month, int day, int hour, int minute, BigDecimal second, int? timezoneMinutes)
    {
        if (Math.Abs(year) > DateTimeCalendar.MaxAbsYear)
            throw new XPathException("FODT0001", "Year " + year + " is outside the supported range");
        if (month < 1 ||
            month > 12 ||
            day < 1 ||
            day > DateTimeCalendar.GetDaysInMonth(year, month) ||
            hour < 0 ||
            hour > 23 ||
            minute < 0 ||
            minute > 59 ||
            second.Signum < 0 ||
            second.CompareTo(Sixty) >= 0)
            throw new ArgumentException("Invalid date/time components");
        if (timezoneMinutes != null && Math.Abs(timezoneMinutes.Value) > MaxTimezoneMinutes)
            throw new ArgumentException("Invalid timezone offset " + timezoneMinutes);
        return new XdmDateTimeValue(year, month, day, hour, minute, NormaliseSeconds(second), timezoneMinutes != null, timezoneMinutes == null ? 0 : timezoneMinutes.Value);
    }

    /// <summary>Create the value at a given instant, displayed in a timezone.</summary>
    public static XdmDateTimeValue OfEpochSeconds(BigDecimal epochSeconds, int? timezoneMinutes)
    {
        var tz = timezoneMinutes == null ? 0 : timezoneMinutes.Value;
        var local = epochSeconds.Add(BigDecimal.ValueOf(tz * 60L));
        var dayAndRest = local.DivideAndRemainder(SecondsPerDay);
        var days = dayAndRest[0].ToBigInteger();
        var rest = dayAndRest[1];
        if (rest.Signum < 0)
        {
            rest = rest.Add(SecondsPerDay);
            days = days.Subtract(BigInteger.One);
        }
        // ~ 3.66e11 days for 999,999,999 years
        if (days.Abs().CompareTo(new BigInteger(400_000_000_000L)) > 0)
            throw new XPathException("FODT0001", "Date/time value is outside the supported range");
        var civil = DateTimeCalendar.GetCivilFromEpochDay(days.LongValueExact());
        var wholeRest = rest.SetScale(0, RoundingMode.Floor);
        var secOfDay = wholeRest.IntValueExact();
        var second = rest.Subtract(wholeRest).Add(BigDecimal.ValueOf(secOfDay % 60));
        return Of(civil[0], (int)civil[1], (int)civil[2], secOfDay / 3600, secOfDay / 60 % 60, second, timezoneMinutes);
    }

    /// <summary>Create an xs:dateTime payload from a java.time value.</summary>
    public static XdmDateTimeValue OfOffsetDateTime(DateTimeOffset dateTime)
    {
        var second = BigDecimal.ValueOf(dateTime.Second).Add(BigDecimal.ValueOf((dateTime.Ticks % TimeSpan.TicksPerSecond) * 100, 9));
        return Of(dateTime.Year, dateTime.Month, dateTime.Day, dateTime.Hour, dateTime.Minute, second, (int)dateTime.Offset.TotalMinutes);
    }

    /// <summary>Get the year component.</summary>
    public long Year => this.year;

    /// <summary>Get the month component.</summary>
    public int Month => this.month;

    /// <summary>Get the day component.</summary>
    public int Day => this.day;

    /// <summary>Get the hour component.</summary>
    public int Hour => this.hour;

    /// <summary>Get the minute component.</summary>
    public int Minute => this.minute;

    /// <summary>Get the seconds component.</summary>
    public BigDecimal Second => this.second;

    /// <summary>Check if this value has a timezone.</summary>
    public bool HasTimezone => this.hasTimezone;

    /// <summary>Get the timezone offset in minutes.</summary>
    public int TimezoneMinutes => this.timezoneMinutes;

    /// <summary>Get the timezone offset as an optional value.</summary>
    public int? Timezone => this.hasTimezone ? (timezoneMinutes) : null;

    /// <summary>Get the local date as epoch day.</summary>
    public long EpochDay => DateTimeCalendar.GetEpochDay(this.year, this.month, this.day);

    /// <summary>Get the instant of this value as seconds since the epoch.</summary>
    public BigDecimal GetEpochSeconds(int implicitTimezoneMinutes)
    {
        var tz = this.hasTimezone ? timezoneMinutes : implicitTimezoneMinutes;
        var whole = EpochDay * 86400 + this.hour * 3600L + this.minute * 60L - tz * 60L;
        return BigDecimal.ValueOf(whole).Add(this.second);
    }

    /// <summary>Get a copy of this value with another timezone.</summary>
    public XdmDateTimeValue WithTimezone(int? timezoneMinutes)
    {
        return new XdmDateTimeValue(this.year, this.month, this.day, this.hour, this.minute, this.second, timezoneMinutes != null, timezoneMinutes == null ? 0 : timezoneMinutes.Value);
    }


    private static string Pad2(int n)
    {
        return n < 10 ? "0" + n : Convert.ToString(n, CultureInfo.InvariantCulture);
    }

    /// <summary>Format a year for the lexical form.</summary>
    public static string FormatYear(long year)
    {
        var abs = Convert.ToString(Math.Abs(year), CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        if (year < 0)
            sb.Append('-');
        for (var i = abs.Length; i < 4; ++i)
            sb.Append('0');
        return sb.Append(abs).ToString();
    }

    /// <summary>Format a timezone offset for the lexical form.</summary>
    public static string FormatTimezone(int minutes)
    {
        if (minutes == 0)
            return "Z";
        var abs = Math.Abs(minutes);
        return (minutes < 0 ? "-" : "+") + Pad2(abs / 60) + ":" + Pad2(abs % 60);
    }


    private string FormatSeconds()
    {
        var whole = this.second.SetScale(0, RoundingMode.Floor);
        var wholeText = Pad2(whole.IntValue());
        if (this.second.Scale <= 0)
            return wholeText;
        var plain = this.second.ToPlainString();
        return wholeText + plain[plain.IndexOf('.')..];
    }

    /// <summary>Get the canonical lexical form of this payload.</summary>
    public string ToLexical(AtomicType type)
    {
        var sb = new StringBuilder();
        switch (type)
        {
            case AtomicType.DateTime:
            case AtomicType.DateTimeStamp:
                sb.Append(FormatYear(this.year))
                              .Append('-')
                              .Append(Pad2(this.month))
                              .Append('-')
                              .Append(Pad2(this.day))
                              .Append('T')
                              .Append(Pad2(this.hour))
                              .Append(':')
                              .Append(Pad2(this.minute))
                              .Append(':')
                              .Append(FormatSeconds());
                break;
            case AtomicType.Date:
                sb.Append(FormatYear(this.year)).Append('-').Append(Pad2(this.month)).Append('-').Append(Pad2(this.day));
                break;
            case AtomicType.Time:
                sb.Append(Pad2(this.hour)).Append(':').Append(Pad2(this.minute)).Append(':').Append(FormatSeconds());
                break;
            case AtomicType.GYearMonth:
                sb.Append(FormatYear(this.year)).Append('-').Append(Pad2(this.month));
                break;
            case AtomicType.GYear:
                sb.Append(FormatYear(this.year));
                break;
            case AtomicType.GMonthDay:
                sb.Append("--").Append(Pad2(this.month)).Append('-').Append(Pad2(this.day));
                break;
            case AtomicType.GDay:
                sb.Append("---").Append(Pad2(this.day));
                break;
            case AtomicType.GMonth:
                sb.Append("--").Append(Pad2(this.month));
                break;
            default: throw new ArgumentException("Not a date/time type: " + type);
        }
        if (this.hasTimezone)
            sb.Append(FormatTimezone(this.timezoneMinutes));
        return sb.ToString();
    }

    /// <summary>
    /// Compare two values of the same type for ordering or equality (F&amp;O 3.1 section 10.4): both
    /// are normalised to UTC, a value without timezone takes the implicit timezone. xs:time values and
    /// the g* types compare on their reference dates.
    /// </summary>
    public int CompareTo(XdmDateTimeValue other, AtomicType type, int implicitTimezoneMinutes)
    {
        return GetEpochSeconds(implicitTimezoneMinutes).CompareTo(other.GetEpochSeconds(implicitTimezoneMinutes));
    }

    /// <summary>
    /// Identity of the stored components, not equality of the XPath values: two values with the same
    /// instant in different timezones, or with and without a timezone, are different here. Use
    /// int) for the XPath <c>eq</c>.
    /// </summary>
    public override bool Equals(object? o)
    {
        if (o == this)
            return true;
        if (o == null || !GetType().Equals(o.GetType()))
            return false;
        var rhs = (XdmDateTimeValue)o;
        return this.year == rhs.year &&
            this.month == rhs.month &&
            this.day == rhs.day &&
            this.hour == rhs.hour &&
            this.minute == rhs.minute &&
            this.second.Equals(rhs.second) &&
            this.hasTimezone == rhs.hasTimezone &&
            this.timezoneMinutes == rhs.timezoneMinutes;
    }

    public override int GetHashCode()
    {
        var ret = this.year.GetHashCode();
        ret = ret * 31 + this.month;
        ret = ret * 31 + this.day;
        ret = ret * 31 + this.hour;
        ret = ret * 31 + this.minute;
        ret = ret * 31 + this.second.GetHashCode();
        ret = ret * 31 + (this.hasTimezone ? 1 : 0);
        return ret * 31 + this.timezoneMinutes;
    }


    public override string ToString()
    {
        return ToLexical(AtomicType.DateTime);
    }
}
