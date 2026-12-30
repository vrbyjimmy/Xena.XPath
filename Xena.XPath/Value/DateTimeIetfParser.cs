// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;
using Xena.XPath.Numerics;

namespace Xena.XPath.Value;

/// <summary>
/// Parser for the IETF date grammar of <c>fn:parse-ietf-date</c> (F&amp;O
/// 3.1 section 9.9.1), a recursive-descent implementation of the grammar:
///
/// <pre>
/// input     ::= S? (dayname ","? S)? ((datespec S time) | asctime) S?
/// datespec  ::= daynum dsep monthname dsep year
/// asctime   ::= monthname dsep daynum S time S year
/// dsep      ::= S | (S? "-" S?)
/// time      ::= hours ":" minutes (":" seconds)? (S? timezone)?
/// timezone  ::= tzname | tzoffset (S? "(" S? tzname S? ")")?
/// tzoffset  ::= ("+"|"-") hours ":"? minutes?
/// </pre>
///
/// Names are matched case-insensitively. A two-digit year is 19xx; a missing
/// timezone is UTC.
/// </summary>
public sealed class DateTimeIetfParser
{
    private static readonly string[] DayNames = { "monday",
        "tuesday",
        "wednesday",
        "thursday",
        "friday",
        "saturday",
        "sunday",
        "mon",
        "tue",
        "wed",
        "thu",
        "fri",
        "sat",
        "sun" };
    private static readonly string[] MonthNames = { "jan",
        "feb",
        "mar",
        "apr",
        "may",
        "jun",
        "jul",
        "aug",
        "sep",
        "oct",
        "nov",
        "dec" };
    // Longest names first, so "UTC" wins over "UT"
    private static readonly string[] TzNames = { "utc", "gmt", "est", "edt", "cst", "cdt", "mst", "mdt", "pst", "pdt", "ut" };
    private static readonly int[] TzOffsets = { 0, 0, -300, -240, -360, -300, -420, -360, -480, -420, 0 };

    private readonly string input;
    private readonly string lower;
    private int pos;

    private int day;
    private int month;
    private int year;
    private int hour;
    private int minute;
    private BigDecimal second = BigDecimal.Zero;
    private int tz;

    private DateTimeIetfParser(string input)
    {
        this.input = input;
        this.lower = input.ToLowerInvariant();
    }


    private XPathException Error(string msg)
    {
        return new XPathException("FORG0010", "Invalid IETF date '" + this.input + "': " + msg);
    }

    private bool AtEnd()
    {
        return this.pos >= this.input.Length;
    }

    private char Peek()
    {
        return this.pos < this.input.Length ? input[this.pos] : '\0';
    }

    private static bool IsSpace(char c)
    {
        return c == ' ' || c == '\t' || c == '\n' || c == '\r';
    }

    private static bool IsDigit(char c)
    {
        return c >= '0' && c <= '9';
    }

    private bool SkipSpace()
    {
        var start = this.pos;
        while (!AtEnd() && IsSpace(Peek()))
            this.pos++;
        return this.pos > start;
    }

    /// <summary>Consume the mandatory <c>S</c> of the grammar.</summary>
    private void RequireSpace()
    {
        if (!SkipSpace())
            throw Error("whitespace expected at position " + this.pos);
    }

    private int MatchName(string[] names)
    {
        for (var i = 0; i < names.Length; ++i)
        {
            var name = names[i];
            if (string.CompareOrdinal(this.lower, this.pos, name, 0, name.Length) == 0)
            {
                var end = this.pos + name.Length;
                // A name must not continue with another letter
                if (end < this.input.Length && char.IsLetter(input[end]))
                    continue;
                this.pos = end;
                return i;
            }
        }
        return -1;
    }

    private int DigitRun()
    {
        var i = this.pos;
        while (i < this.input.Length && IsDigit(this.input[i]))
            i++;
        return i - this.pos;
    }

    /// <summary>
    /// Consume the complete run of ASCII digits at the current position and return
    /// its value. The run must have between <c>nMin</c> and
    /// <c>nMax</c> digits; a longer run is an error, it is not split.
    /// </summary>
    private int Digits(int min, int max, string what)
    {
        var run = DigitRun();
        if (run < min || run > max)
            throw Error("invalid " + what);
        var ret = int.Parse(input[this.pos..(this.pos + run)], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        this.pos += run;
        return ret;
    }

    /// <summary>Read exactly n digits (the run may be longer).</summary>
    private int FixedDigits(int n)
    {
        var ret = int.Parse(input[this.pos..(this.pos + n)], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        this.pos += n;
        return ret;
    }

    /// <summary>
    /// Consume a <c>dsep</c>: whitespace, or a hyphen with optional
    /// whitespace around it.
    /// </summary>
    private void Dsep()
    {
        var space = SkipSpace();
        if (Peek() == '-')
        {
            this.pos++;
            SkipSpace();
        }
        else
            if (!space)
                throw Error("date separator expected");
    }

    /// <summary>
    /// Consume a three-letter English month name (case-insensitive) and store its
    /// number 1..12.
    /// </summary>
    private void Month()
    {
        var idx = MatchName(MonthNames);
        if (idx < 0)
            throw Error("month name expected");
        this.month = idx + 1;
    }

    /// <summary>
    /// Consume the year, which must be exactly two or four digits; 1900 is added
    /// to a two-digit year.
    /// </summary>
    private void Year()
    {
        var run = DigitRun();
        if (run != 2 && run != 4)
            throw Error("invalid year");
        this.year = Digits(run, run, "year");
        if (run == 2)
            this.year += 1900;
    }

    /// <summary>Try to read a tzoffset at the current position.</summary>
    private int? TzOffset()
    {
        var sign = Peek();
        if (sign != '+' && sign != '-')
            return null;
        this.pos++;
        var run = DigitRun();
        int hours;
        var minutes = 0;
        if (run >= 1 && run <= 2 && this.pos + run < this.input.Length && this.input[this.pos + run] == ':')
        {
            hours = Digits(run, run, "timezone hours");
            this.pos++;
            var minRun = DigitRun();
            if (minRun == 2)
                minutes = Digits(2, 2, "timezone minutes");
            else
                if (minRun != 0)
                    throw Error("invalid timezone minutes");
        }
        else
            switch (run)
            {
                case 1:
                case 2:
                    hours = Digits(run, run, "timezone hours");
                    break;
                case 3:
                    hours = FixedDigits(1);
                    minutes = FixedDigits(2);
                    break;
                case 4:
                    hours = FixedDigits(2);
                    minutes = FixedDigits(2);
                    break;
                default:
                    throw Error("invalid timezone offset");
            }
        if (minutes > 59 || hours * 60 + minutes > XdmDateTimeValue.MaxTimezoneMinutes)
            throw Error("timezone offset out of range");
        var total = hours * 60 + minutes;
        return (sign == '-' ? -total : total);
    }

    /// <summary>Optional timezone after a time; position is restored if there is none.</summary>
    private void OptionalTimezone()
    {
        var saved = this.pos;
        SkipSpace();
        var name = MatchName(TzNames);
        if (name >= 0)
        {
            this.tz = TzOffsets[name];
            return;
        }
        var offset = TzOffset();
        if (offset == null)
        {
            this.pos = saved;
            return;
        }
        this.tz = offset.Value;
        // Optional parenthesised zone name
        var beforeComment = this.pos;
        SkipSpace();
        if (Peek() == '(')
        {
            this.pos++;
            SkipSpace();
            if (MatchName(TzNames) < 0)
                throw Error("timezone name expected in comment");
            SkipSpace();
            if (Peek() != ')')
                throw Error("')' expected");
            this.pos++;
        }
        else
            this.pos = beforeComment;
    }

    /// <summary>
    /// Consume <c>time</c>: one or two digit hours, a colon, two digit
    /// minutes, optionally a colon and two digit seconds with an optional fraction
    /// of at least one digit, then the optional timezone. Only the syntax is
    /// checked here, the ranges are checked by <c>Parse</c>.
    /// </summary>
    private void Time()
    {
        this.hour = Digits(1, 2, "hours");
        if (Peek() != ':')
            throw Error("':' expected");
        this.pos++;
        this.minute = Digits(2, 2, "minutes");
        if (Peek() == ':')
        {
            this.pos++;
            var start = this.pos;
            Digits(2, 2, "seconds");
            if (Peek() == '.')
            {
                this.pos++;
                if (DigitRun() == 0)
                    throw Error("fractional seconds expected");
                this.pos += DigitRun();
            }
            this.second = BigDecimal.Parse(this.input[start..this.pos]);
        }
        OptionalTimezone();
    }

    /// <summary>
    /// Parse the whole input: optional leading whitespace, an optional day name
    /// (which is not checked against the date) with optional comma and mandatory
    /// whitespace, then either <c>datespec S time</c> (when a digit follows)
    /// or <c>asctime</c>, then optional trailing whitespace. After the
    /// syntax the day is checked against the month length and the time against
    /// 0..23:59:59.999...; <c>24:00</c> or <c>24:00:00</c> (with zero
    /// seconds) is accepted and becomes 00:00:00 of the next day. Without a
    /// timezone the offset stays 0 (UTC).
    /// </summary>
    private XdmDateTimeValue ParseImpl()
    {
        SkipSpace();
        // Optional day name
        var saved = this.pos;
        if (MatchName(DayNames) >= 0)
        {
            if (Peek() == ',')
                this.pos++;
            RequireSpace();
        }
        else
            this.pos = saved;

        if (IsDigit(Peek()))
        {
            // datespec S time
            this.day = Digits(1, 2, "day");
            Dsep();
            Month();
            Dsep();
            Year();
            RequireSpace();
            Time();
        }
        else
        {
            // asctime
            Month();
            Dsep();
            this.day = Digits(1, 2, "day");
            RequireSpace();
            Time();
            RequireSpace();
            Year();
        }
        SkipSpace();
        if (!AtEnd())
            throw Error("unexpected trailing content");

        if (this.day < 1 || this.day > DateTimeCalendar.GetDaysInMonth(this.year, this.month))
            throw Error("day out of range");
        var endOfDay = false;
        if (this.hour == 24 && this.minute == 0 && this.second.Signum == 0)
        {
            endOfDay = true;
            this.hour = 0;
        }
        if (this.hour > 23 || this.minute > 59 || this.second.CompareTo(BigDecimal.ValueOf(60)) >= 0)
            throw Error("time out of range");
        var ret = XdmDateTimeValue.Of(this.year, this.month, this.day, this.hour, this.minute, this.second, (this.tz));
        if (!endOfDay)
            return ret;
        var next = DateTimeCalendar.GetCivilFromEpochDay(ret.EpochDay + 1);
        return XdmDateTimeValue.Of(next[0], (int)next[1], (int)next[2], 0, 0, BigDecimal.Zero, ret.Timezone);
    }

    /// <summary>Parse an IETF date string, as <c>fn:parse-ietf-date</c> does.</summary>
    public static XdmDateTimeValue Parse(string input)
    {
        return new DateTimeIetfParser(input).ParseImpl();
    }
}
