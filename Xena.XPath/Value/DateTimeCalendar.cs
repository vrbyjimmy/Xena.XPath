// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;

namespace Xena.XPath.Value;

/// <summary>
/// Proleptic Gregorian calendar arithmetic on astronomical year numbers (year 0
/// is 1 BCE, as in XSD 1.1), independent of <c>java.time</c> and of the
/// machine's locale and timezone. Day numbers count from 1970-01-01 (day 0).
/// </summary>
public sealed class DateTimeCalendar
{
    /// <summary>The largest absolute year supported (nine digits).</summary>
    public const long MaxAbsYear = 999_999_999L;

    private static readonly DateTimeCalendar Instance = new DateTimeCalendar();

    private DateTimeCalendar()
    { }

    /// <summary>Check if a year is a leap year in the proleptic Gregorian calendar.</summary>
    public static bool IsLeapYear(long year)
    {
        return Arith.FloorMod(year, 4) == 0 && (Arith.FloorMod(year, 100) != 0 || Arith.FloorMod(year, 400) == 0);
    }

    /// <summary>Get the number of days of a month.</summary>
    public static int GetDaysInMonth(long year, int month)
    {
        switch (month)
        {
            case 4:
            case 6:
            case 9:
            case 11:
                return 30;
            case 2:
                return IsLeapYear(year) ? 29 : 28;
            default:
                return 31;
        }
    }

    /// <summary>Convert a date to the number of days since the epoch.</summary>
    public static long GetEpochDay(long year, int month, int day)
    {
        var y = month <= 2 ? year - 1 : year;
        var era = Arith.FloorDiv(y, 400);
        var yoe = y - era * 400;
        var doy = (153L * (month > 2 ? month - 3 : month + 9) + 2) / 5 + day - 1;
        var doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }

    /// <summary>Convert a number of days since the epoch to a date.</summary>
    public static long[] GetCivilFromEpochDay(long epochDay)
    {
        var z = epochDay + 719468;
        var era = Arith.FloorDiv(z, 146097);
        var doe = z - era * 146097;
        var yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
        var doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        var mp = (5 * doy + 2) / 153;
        var day = doy - (153 * mp + 2) / 5 + 1;
        var month = mp < 10 ? mp + 3 : mp - 9;
        var year = yoe + era * 400 + (month <= 2 ? 1 : 0);
        return new long[] { year, month, day };
    }

    /// <summary>Get the ISO day of week of a day.</summary>
    public static int GetIsoDayOfWeek(long epochDay)
    {
        return (int)Arith.FloorMod(epochDay + 3, 7L) + 1;
    }

    /// <summary>Get the day within the year of a date.</summary>
    public static int GetDayOfYear(long year, int month, int day)
    {
        return (int)(GetEpochDay(year, month, day) - GetEpochDay(year, 1, 1)) + 1;
    }

    /// <summary>Get the ISO 8601 week number of a date.</summary>
    public static int GetIsoWeekOfYear(long year, int month, int day)
    {
        var epochDay = GetEpochDay(year, month, day);
        var thursday = epochDay + (4 - GetIsoDayOfWeek(epochDay));
        var isoYear = GetCivilFromEpochDay(thursday)[0];
        return (int)((thursday - GetEpochDay(isoYear, 1, 1)) / 7) + 1;
    }

    private static int GetMondayOfWeek1(long firstOfMonth)
    {
        var weekDay = GetIsoDayOfWeek(firstOfMonth) - 1;
        return 1 + (3 - weekDay + 7) % 7 - 3;
    }

    /// <summary>
    /// Week within the month the ISO way: weeks run Monday to Sunday and week 1 is
    /// the week containing the month's first Thursday; the days before it belong
    /// to the last week of the previous month. The days after the month's last
    /// full week stay in that month, even when their week's Thursday falls into
    /// the next month (format-date-011 expects 2006-01-30 in week 5 of January).
    /// </summary>
    public static int GetWeekOfMonth(long year, int month, int day)
    {
        var firstOfMonth = GetEpochDay(year, month, 1);
        var mondayOfWeek1 = GetMondayOfWeek1(firstOfMonth);
        if (day >= mondayOfWeek1)
            return (day - mondayOfWeek1) / 7 + 1;
        // The last day of the previous month always lies at or after the Monday of
        // that month's week 1
        var prev = GetCivilFromEpochDay(firstOfMonth - 1);
        var prevDay = (int)prev[2];
        var prevMonday = GetMondayOfWeek1(GetEpochDay(prev[0], (int)prev[1], 1));
        return (prevDay - prevMonday) / 7 + 1;
    }
}
