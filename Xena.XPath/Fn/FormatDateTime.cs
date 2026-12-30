// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// The picture-string language of <c>fn:format-date</c>,
/// <c>fn:format-time</c> and <c>fn:format-dateTime</c> (F&amp;O 3.1
/// section 9.8): components, presentation and width modifiers, languages
/// (English plus German, French and Italian names and words), calendars (AD and
/// ISO; other known calendars fall back to AD with a "[Calendar: AD]" marker)
/// and the <c>$place</c> argument (Olson timezone names, DST included).
/// </summary>
public sealed class FormatDateTime
{
    private const string ComponentLetters = "YMDdFWwHhPmsfZzCE";
    /// <summary>Width modifiers are clamped to this, so a crafted picture cannot exhaust memory.</summary>
    private const int MaxWidth = 1000;

    private static readonly HashSet<string> KnownCalendars = ["AD",
        "AH",
        "AME",
        "AM",
        "AP",
        "AS",
        "BE",
        "CB",
        "CE",
        "CL",
        "CS",
        "EE",
        "FE",
        "ISO",
        "JE",
        "KE",
        "KY",
        "ME",
        "MS",
        "NS",
        "OS",
        "RS",
        "SE",
        "SH",
        "SS",
        "TE",
        "VE",
        "VS"];

    private static readonly string[] MonthsEn = { "January",
        "February",
        "March",
        "April",
        "May",
        "June",
        "July",
        "August",
        "September",
        "October",
        "November",
        "December" };
    private static readonly string[] DaysEn = { "Monday",
        "Tuesday",
        "Wednesday",
        "Thursday",
        "Friday",
        "Saturday",
        "Sunday" };
    private static readonly string[] MonthsDe = { "Januar",
        "Februar",
        "März",
        "April",
        "Mai",
        "Juni",
        "Juli",
        "August",
        "September",
        "Oktober",
        "November",
        "Dezember" };
    private static readonly string[] DaysDe = { "Montag",
        "Dienstag",
        "Mittwoch",
        "Donnerstag",
        "Freitag",
        "Samstag",
        "Sonntag" };
    private static readonly string[] MonthsFr = { "janvier",
        "février",
        "mars",
        "avril",
        "mai",
        "juin",
        "juillet",
        "août",
        "septembre",
        "octobre",
        "novembre",
        "décembre" };
    private static readonly string[] DaysFr = { "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche" };
    private static readonly string[] MonthsIt = { "gennaio",
        "febbraio",
        "marzo",
        "aprile",
        "maggio",
        "giugno",
        "luglio",
        "agosto",
        "settembre",
        "ottobre",
        "novembre",
        "dicembre" };
    private static readonly string[] DaysIt = { "lunedì",
        "martedì",
        "mercoledì",
        "giovedì",
        "venerdì",
        "sabato",
        "domenica" };

    private static readonly FormatDateTime Instance = new FormatDateTime();

    /// <summary>The per-call decisions for $language, $calendar and $place.</summary>
    private sealed class Options
    {
        internal bool langFallback;
        internal string calPrefix = "";
        internal bool usedLang;
        // The abbreviation of the zone of $place, null if none
        internal string? zoneName;
        // null = English
        internal string? lang;
    }

    /// <summary>A width modifier: 0 means unspecified.</summary>
    private sealed record Width(string Modifier, int Min, int Max)
    { }

    /// <summary>A parsed timezone digit pattern.</summary>
    private sealed record TzPattern(int HourDigits, int MinuteDigits, string Separator, int Zero)
    { }

    /// <summary>A parsed fractional-seconds pattern.</summary>
    private sealed class FracPattern
    {
        internal int mandatory;
        internal int total;
        internal int zero = '0';
        internal readonly Dictionary<int, int> seps = new Dictionary<int, int>();
    }

    private FormatDateTime()
    { }


    private static XPathException Err(string msg)
    {
        return new XPathException("FOFD1340", msg);
    }

    /// <summary>
    /// Validate the $calendar argument (a lexical QName or Q{uri}local) and
    /// return the "[Calendar: AD]" prefix for a calendar that is not implemented.
    /// </summary>
    private static string CalendarPrefix(string calendar)
    {
        var cal = JavaText.Strip(calendar);
        var namespaced = false;
        var local = cal;
        if (cal.StartsWith("Q{", StringComparison.Ordinal))
        {
            var i = cal.IndexOf('}');
            if (i < 0)
                throw Err("Invalid calendar name '" + calendar + "'");
            namespaced = i > 2;
            local = cal[(i + 1)..];
        }
        else
        {
            var i = cal.IndexOf(':');
            if (i >= 0)
            {
                if (!XmlNames.IsNCName(cal[0..i]))
                    throw Err("Invalid calendar name '" + calendar + "'");
                namespaced = true;
                local = cal[(i + 1)..];
            }
        }
        if (!XmlNames.IsNCName(local))
            throw Err("Invalid calendar name '" + calendar + "'");
        if (namespaced)
            return "[Calendar: AD]";
        if (local.Equals("AD") || local.Equals("ISO"))
            return "";
        if (KnownCalendars.Contains(local))
            return "[Calendar: AD]";
        throw Err("Unknown calendar '" + calendar + "'");
    }


    private static string[] MonthNames(Options opts)
    {
        if (opts.lang == null)
            return MonthsEn;
        switch (opts.lang)
        {
            case "de":
                return MonthsDe;
            case "fr":
                return MonthsFr;
            default:
                return MonthsIt;
        }
    }


    private static string[] DayNames(Options opts)
    {
        if (opts.lang == null)
            return DaysEn;
        switch (opts.lang)
        {
            case "de":
                return DaysDe;
            case "fr":
                return DaysFr;
            default:
                return DaysIt;
        }
    }

    private static int ParsePositiveInt(string s)
    {
        if (s.Length == 0 || s.Length > 9)
            return -1;
        foreach (var c in s.ToCharArray())
            if (c < '0' || c > '9')
                return -1;
        return int.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Separate the presentation modifier from an optional trailing ",min-max"
    /// width modifier, split at the last comma whose tail parses as a width.
    /// </summary>
    private static Width SplitWidth(string rest)
    {
        var k = rest.LastIndexOf(',');
        if (k < 0)
            return new Width(rest, 0, 0);
        var tail = rest[(k + 1)..];
        var dash = tail.IndexOf('-');
        var parts = dash < 0 ? new string[] { tail }
                                                                              : new string[] { tail[0..dash], tail[(dash + 1)..] };
        var vals = new int[parts.Length];
        for (var i = 0; i < parts.Length; ++i)
        {
            var p = parts[i];
            if (p.Equals("*"))
                continue;
            var n = ParsePositiveInt(p);
            if (n < 0)
                return new Width(rest, 0, 0);
            if (n == 0)
                throw Err("Zero width modifier");
            vals[i] = Math.Min(n, MaxWidth);
        }
        var min = vals[0];
        var max = vals.Length == 2 ? vals[1] : 0;
        if (min > 0 && max > 0 && min > max)
            throw Err("Width modifier minimum " + min + " exceeds maximum " + max);
        return new Width(rest[0..k], min, max);
    }


    private static string PadRight(string s, int min)
    {
        var n = s.CodePointCount();
        return n < min ? s + " ".Repeat(min - n) : s;
    }

    private static bool IsAsciiDigits(string s)
    {
        if (s.Length == 0)
            return false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c < '0' || c > '9')
                return false;
        }
        return true;
    }

    private static int CountDigits(string s)
    {
        var ret = 0;
        Arith.IterateCodePoints(s, c => { if (FormatInteger.IsDigit(c)) ret++; });
        return ret;
    }

    private static int CountChar(string s, char c)
    {
        var ret = 0;
        foreach (var x in s.ToCharArray())
            if (x == c)
                ret++;
        return ret;
    }


    private static int[] EffectiveWidths(int mandatory, int total, int wMin, int wMax)
    {
        var min = Math.Max(mandatory, wMin);
        var max = 0;
        if (total > 1)
            max = total;
        if (wMax > 0)
            max = wMax;
        if (max > 0 && max < min)
            max = min;
        return new int[] { min, max };
    }


    private static string ApplyNameModifier(string name, string mod)
    {
        if (mod.StartsWith("Nn", StringComparison.Ordinal))
            return FormatWords.TitleCase(name);
        if (mod.StartsWith("N", StringComparison.Ordinal))
            return JavaCase.ToUpperRoot(name);
        if (mod.StartsWith("n", StringComparison.Ordinal))
            return JavaCase.ToLowerRoot(name);
        return FormatWords.TitleCase(name);
    }

    /// <summary>
    /// Present a component value per the presentation modifier (F&amp;O 3.1
    /// sections 9.8.4.1 to 9.8.4.4). A second modifier <c>o</c> (ordinal)
    /// is taken off; <c>t</c> and <c>c</c> are ignored, and so is
    /// <c>a</c> after a digit or <c>#</c>. A maximum width below 10
    /// on the year first reduces the value to that many low-order digits. Then: a
    /// modifier containing <c>N</c> or <c>n</c> on a component with a
    /// name gives the name in that case, shortened to the conventional three
    /// letters (if the width range allows) or truncated if it exceeds the maximum
    /// width, and for months and days padded with spaces to the minimum width;
    /// <c>I</c>/<c>i</c> give Roman and <c>a</c>/<c>A</c>
    /// alphabetic numbering for values above 0, padded with spaces;
    /// <c>w</c>, <c>W</c> and <c>Ww</c> spell the number in
    /// words. Anything else is a decimal digit pattern (default <c>1</c>; a
    /// modifier that is no valid pattern and does not look like one falls back to
    /// <c>1</c>): the number is padded with zeros to the minimum width,
    /// only the year is cut to the maximum width, the digits are rendered in the
    /// pattern's digit family and grouping, then the ordinal suffix and a minus
    /// sign are added. Using names, words or ordinals marks the language as used,
    /// for the "[Language: en]" fallback marker.
    /// </summary>
    private static string PresentNumberOrName(char comp, long num, string? name, string modifier, int wMin, int wMax, Options opts)
    {
        var mod = modifier;
        var ordinal = false;
        var len = mod.Length;
        if (len > 1)
        {
            var last = mod[len - 1];
            if (last == 'o')
            {
                ordinal = true;
                mod = mod[0..(len - 1)];
            }
            else
                if (last == 't' || last == 'c')
                    mod = mod[0..(len - 1)];
                else
                    if (last == 'a')
                    {
                        var p = mod[len - 2];
                        if (p == '#' || (p >= '0' && p <= '9'))
                            mod = mod[0..(len - 1)];
                    }
        }
        var value = num;
        // A maximum width on the year keeps its low-order digits whatever the
        // numbering
        if (comp == 'Y' && wMax > 0 && wMax < 10)
        {
            long p = 1;
            for (var i = 0; i < wMax; ++i)
                p *= 10;
            value %= p;
        }
        if ((mod.IndexOf('N') >= 0 || mod.IndexOf('n') >= 0) && name != null)
        {
            opts.usedLang = true;
            var innerS = ApplyNameModifier(name, mod);
            if (wMax > 0 && innerS.CodePointCount() > wMax)
            {
                // A name that must be shortened takes its conventional three-letter
                // abbreviation when that fits the width, else it is truncated
                var cut = wMin <= 3 && 3 <= wMax ? 3 : wMax;
                innerS = innerS[0..innerS.OffsetByCodePoints(0, cut)];
            }
            // Section 9.8.4.3: "If FN is shorter than the minimum width, then it is
            // padded by appending spaces to the end of the name." That section
            // covers the integer-valued components only, so of the named ones M
            // and F, not the am/pm marker P
            if (comp == 'M' || comp == 'F')
                innerS = PadRight(innerS, wMin);
            return innerS;
        }
        if (mod.Equals("I") || mod.Equals("i"))
        {
            if (value > 0)
                return PadRight(FormatInteger.ToRoman(value, mod.Equals("I")), wMin);
        }
        else
            if (mod.Equals("a") || mod.Equals("A"))
            {
                if (value > 0)
                    return PadRight(FormatInteger.ToAlphabetic(value, FormatInteger.GetLatinAlphabet(mod.Equals("A"))), wMin);
            }
            else
                if (mod.Equals("w") || mod.Equals("W") || mod.Equals("Ww"))
                {
                    opts.usedLang = true;
                    return FormatWords.Spell(value, mod, ordinal, opts.lang, "");
                }
        if (ordinal)
            opts.usedLang = true;
        if (mod.Length == 0)
            mod = "1";
        FormatInteger.DigitPattern? dp = null;
        int mandatory;
        int digitSigns;
        if (IsAsciiDigits(mod))
        {
            // Fast path (go-xslt 3928a52): a picture of ASCII digits only ([D01],
            // [Y0001], the default "1") has a mandatory digit per character, the
            // ASCII digit family and no grouping separator, so the zero-padded number
            // is its rendering
            mandatory = mod.Length;
            digitSigns = mod.Length;
        }
        else
        {
            dp = FormatInteger.ParseDigitPattern(mod)!;
            if (dp == null)
            {
                if (FormatInteger.IsDigitPatternPicture(mod) || mod.IndexOf('#') >= 0)
                    throw Err("Invalid presentation modifier [" + comp + mod + "]");
                dp = FormatInteger.ParseDigitPattern("1")!;
                mod = "1";
            }
            mandatory = dp!.Mandatory;
            digitSigns = CountDigits(mod) + CountChar(mod, '#');
        }
        var w = EffectiveWidths(mandatory, digitSigns, wMin, wMax);
        var neg = value < 0;
        var s = Convert.ToString(Math.Abs(value), CultureInfo.InvariantCulture);
        // Only the year is cut to its low-order digits (section 9.8.4.4); for
        // every other component "The maximum width, if specified, is ignored"
        // (section 9.8.4.3)
        if (comp == 'Y' && w[1] > 0 && s.Length > w[1])
            s = s[(s.Length - w[1])..];
        if (s.Length < w[0])
            s = "0".Repeat(w[0] - s.Length) + s;
        if (dp != null)
            s = dp.Render(s);
        if (ordinal)
            s += FormatWords.GetOrdinalSuffix(value);
        return neg ? "-" + s : s;
    }

    /// <summary>
    /// Parse the digit pattern of a fractional seconds presentation modifier:
    /// mandatory digits, optional <c>#</c> signs and grouping separators.
    /// </summary>
    private static FracPattern? ParseFracPattern(string pattern)
    {
        var ret = new FracPattern();
        var cPs = Arith.GetCodePoints(pattern);
        var famZero = -1;
        var sawOptional = false;
        var lastWasSep = false;
        for (var i = 0; i < cPs.Length; ++i)
        {
            var c = cPs[i];
            if (c == '#')
            {
                sawOptional = true;
                ret.total++;
                lastWasSep = false;
            }
            else
                if (FormatInteger.IsDigit(c))
                {
                    if (sawOptional)
                        return null;
                    var z = c - FormatInteger.GetDigitValue(c);
                    if (famZero < 0)
                        famZero = z;
                    else
                        if (z != famZero)
                            return null;
                    ret.mandatory++;
                    ret.total++;
                    lastWasSep = false;
                }
                else
                {
                    if (i == 0 || i == cPs.Length - 1 || lastWasSep || JavaCharacter.IsLetter(c) || FormatInteger.IsNumber(c))
                        return null;
                    ret.seps[ret.total] = c;
                    lastWasSep = true;
                }
        }
        if (ret.total == 0)
            return null;
        if (famZero >= 0)
            ret.zero = famZero;
        return ret;
    }

    /// <summary>
    /// Render the fractional seconds: the significant digits truncated to the
    /// maximum width and zero-filled on the right to the minimum.
    /// </summary>
    private static string FormatFractional(BigDecimal second, string modifier, int wMin, int wMax)
    {
        var mod = modifier.Length == 0 ? "1" : modifier;
        var fp = ParseFracPattern(mod);
        if (fp == null)
        {
            if (FormatInteger.IsDigitPatternPicture(mod) || mod.IndexOf('#') >= 0)
                throw Err("Invalid presentation modifier [f" + mod + "]");
            mod = "1";
            fp = ParseFracPattern(mod);
        }
        var w = EffectiveWidths(fp!.mandatory, fp.total, wMin, wMax);
        var frac = second.Subtract(second.SetScale(0, RoundingMode.Floor));
        var s = "";
        if (frac.Signum != 0)
        {
            var plain = frac.ToPlainString();
            s = plain[(plain.IndexOf('.') + 1)..];
        }
        if (s.Length < 9)
            s = s + "0".Repeat(9 - s.Length);
        if (w[1] > 0 && s.Length > w[1])
            s = s[0..w[1]];
        var end = s.Length;
        while (end > w[0] && s[end - 1] == '0')
            end--;
        s = s[0..end];
        if (s.Length < w[0])
            s = s + "0".Repeat(w[0] - s.Length);
        var digits = Arith.GetCodePoints(FormatInteger.MapDigitsToFamily(s, fp.zero));
        var sb = new StringBuilder();
        for (var i = 0; i < digits.Length; ++i)
        {
            var sep = fp.seps.GetValueOrDefault(i, -1);
            if (sep >= 0 && i > 0)
                sb.AppendCodePoint(sep);
            sb.AppendCodePoint(digits[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Split a timezone digit pattern into hour digits, minute digits, their
    /// separator and the digit family; no digits at all means "00:00".
    /// </summary>
    private static TzPattern ParseTzPattern(string mod)
    {
        var h = 0;
        var m = 0;
        var zero = -1;
        var inMinutes = false;
        var sep = new StringBuilder();
        foreach (var c in Arith.GetCodePoints(mod))
        {
            if (FormatInteger.IsDigit(c) || c == '#')
            {
                if (c != '#' && zero < 0)
                    zero = c - FormatInteger.GetDigitValue(c);
                if (inMinutes)
                    m++;
                else
                    h++;
            }
            else
            {
                if (h > 0)
                    inMinutes = true;
                if (inMinutes && m == 0)
                    sep.AppendCodePoint(c);
            }
        }
        if (h == 0)
            return new TzPattern(2, 2, ":", '0');
        return new TzPattern(h, m, m > 0 ? sep.ToString() : "", zero < 0 ? '0' : zero);
    }


    private static string Pad(int n, int width)
    {
        var s = Convert.ToString(n, CultureInfo.InvariantCulture);
        return s.Length < width ? "0".Repeat(width - s.Length) + s : s;
    }

    /// <summary>Render [Z]/[z] per F&amp;O 3.1 section 9.8.4.6.</summary>
    private static string FormatTimezone(XdmDateTimeValue value, char comp, string modifier, int wMax)
    {
        var mod = modifier;
        var traditional = false;
        if (mod.Length > 1 && mod[mod.Length - 1] == 't')
        {
            traditional = true;
            mod = mod[0..(mod.Length - 1)];
        }
        var military = mod.Equals("Z");
        if (!value.HasTimezone)
            return military ? "J" : "";
        var off = value.TimezoneMinutes;
        var sign = off < 0 ? "-" : "+";
        off = Math.Abs(off);
        var hh = off / 60;
        var mm = off % 60;
        if (military)
        {
            if (mm == 0 && hh <= 12)
            {
                if (hh == 0)
                    return "Z";
                if (sign.Equals("+"))
                    return ((char)(hh <= 9 ? 'A' + hh - 1 : 'K' + hh - 10)).ToString();
                return ((char)('N' + hh - 1)).ToString();
            }
            mod = "00:00";
        }
        if (traditional && off == 0 && comp == 'Z')
            return "Z";
        var tz = ParseTzPattern(mod);
        var hDigits = tz.HourDigits;
        var mDigits = tz.MinuteDigits;
        var sep = tz.Separator;
        var zero = tz.Zero;
        if (mod.Length == 0 && wMax >= 1 && wMax <= 4)
        {
            hDigits = 2;
            mDigits = 0;
            sep = "";
        }
        string s;
        if (sep.Length == 0 && hDigits <= 2)
        {
            s = Pad(hh, hDigits);
            if (mm != 0)
                s += ":" + Pad(mm, 2);
        }
        else
            if (sep.Length == 0)
                s = Pad(hh * 100 + mm, hDigits);
            else
                s = Pad(hh, hDigits) + sep + Pad(mm, mDigits);
        s = sign + FormatInteger.MapDigitsToFamily(s, zero);
        return comp == 'z' ? "GMT" + s : s;
    }

    /// <summary>
    /// Format one variable marker (F&amp;O 3.1 section 9.8.4.1): check the
    /// component specifier, split off the width modifier, take the value of the
    /// component (year without sign, month, day, day in year, ISO day of week,
    /// hour 0-23 or 1-12, am/pm, minute, second, fractional seconds, timezone,
    /// era "AD"/"BC", calendar "Gregorian", ISO week of year, week of month) and
    /// present it. Defaults where no modifier is given: <c>n</c> for the
    /// day name and am/pm, <c>01</c> for minutes and seconds,
    /// <c>1</c> otherwise. <c>[ZN]</c>/<c>[zN]</c> give the
    /// zone abbreviation when a <c>$place</c> moved the value.
    /// </summary>
    private static string FormatComponent(XdmDateTimeValue value, AtomicType type, string marker, Options opts)
    {
        if (marker.Length == 0)
            throw Err("Empty variable marker in date/time picture");
        var compCount = marker.CodePointAt(0);
        if (compCount > 0x7F || ComponentLetters.IndexOf((char)compCount) < 0)
            throw Err("Unknown component specifier [" + JavaCharacter.ToString(compCount) + "] in date/time picture");
        var compChar = (char)compCount;
        if (type == AtomicType.Date && "HhPmsf".IndexOf(compChar, StringComparison.Ordinal) >= 0)
            throw new XPathException("FOFD1350", "Component [" + compChar + "] is not available in an xs:date");
        if (type == AtomicType.Time && "YMDdFWwE".IndexOf(compChar, StringComparison.Ordinal) >= 0)
            throw new XPathException("FOFD1350", "Component [" + compChar + "] is not available in an xs:time");
        var width = SplitWidth(marker[1..]);
        var mod = width.Modifier;
        var wMin = width.Min;
        var wMax = width.Max;

        long num = 0;
        string? name = null;
        switch (compChar)
        {
            case 'Y':
                num = Math.Abs(value.Year);
                break;
            case 'M':
                num = value.Month;
                name = MonthNames(opts)[value.Month - 1];
                break;
            case 'D':
                num = value.Day;
                break;
            case 'd':
                num = DateTimeCalendar.GetDayOfYear(value.Year, value.Month, value.Day);
                break;
            case 'F':
                {
                    var dow = DateTimeCalendar.GetIsoDayOfWeek(value.EpochDay);
                    num = dow;
                    name = DayNames(opts)[dow - 1];
                    // F&O 3.1 section 9.8.4.1: the default presentation of F is n (a
                    // lower-case name)
                    if (mod.Length == 0)
                        mod = "n";
                    break;
                }
            case 'H':
                num = value.Hour;
                break;
            case 'h':
                num = value.Hour % 12;
                if (num == 0)
                    num = 12;
                break;
            case 'P':
                name = value.Hour >= 12 ? "pm" : "am";
                if (mod.Length == 0)
                    mod = "n";
                break;
            case 'm':
                num = value.Minute;
                if (mod.Length == 0)
                    mod = "01";
                break;
            case 's':
                num = value.Second.IntValue();
                if (mod.Length == 0)
                    mod = "01";
                break;
            case 'f':
                return FormatFractional(value.Second, mod, wMin, wMax);
            case 'Z':
            case 'z':
                if (mod == "N" && opts.zoneName != null)
                    return opts.zoneName;
                return FormatTimezone(value, compChar, mod, wMax);
            case 'E':
                opts.usedLang = true;
                return value.Year < 0 ? "BC" : "AD";
            case 'C':
                opts.usedLang = true;
                return "Gregorian";
            case 'W':
                num = DateTimeCalendar.GetIsoWeekOfYear(value.Year, value.Month, value.Day);
                break;
            case 'w':
                num = DateTimeCalendar.GetWeekOfMonth(value.Year, value.Month, value.Day);
                break;
            default:
                break;
        }
        return PresentNumberOrName(compChar, num, name, mod, wMin, wMax, opts);
    }

    private static bool IsPrintableAscii(string s)
    {
        var len = s.Length;
        for (var i = 0; i < len; ++i)
        {
            var c = s[i];
            if (c <= ' ' || c >= 0x7f)
                return false;
        }
        return true;
    }


    private static string StripWhitespace(string s)
    {
        // Optimisation: a marker of printable ASCII characters (the usual one) has no whitespace or
        // space character and is used as it is
        if (IsPrintableAscii(s))
            return s;
        var sb = new StringBuilder();
        foreach (var c in Arith.GetCodePoints(s))
            if (!JavaCharacter.IsWhitespace(c) && !JavaCharacter.IsSpaceChar(c))
                sb.AppendCodePoint(c);
        return sb.ToString();
    }

    /// <summary>
    /// Process the picture string: the calendar prefix of the options first, then
    /// literal text as it is, <c>[[</c> and <c>]]</c> as single
    /// brackets, and every <c>[...]</c> marker through
    /// Options).
    /// A lone <c>]</c> is copied as it is. If the language fell back to
    /// English and some name, word or ordinal was used, the result starts with
    /// "[Language: en]".
    /// </summary>
    private static string FormatPicture(XdmDateTimeValue value, AtomicType type, string picture, Options opts)
    {
        var sb = new StringBuilder(opts.calPrefix);
        var len = picture.Length;
        var i = 0;
        while (i < len)
        {
            var c = picture[i];
            if (c == '[')
            {
                if (i + 1 < len && picture[i + 1] == '[')
                {
                    sb.Append('[');
                    i += 2;
                    continue;
                }
                var j = picture.IndexOf(']', i + 1);
                if (j < 0)
                    throw Err("Unclosed '[' in date/time picture '" + picture + "'");
                var marker = StripWhitespace(picture[(i + 1)..j]);
                sb.Append(FormatComponent(value, type, marker, opts));
                i = j + 1;
            }
            else
                if (c == ']')
                {
                    if (i + 1 < len && picture[i + 1] == ']')
                    {
                        sb.Append(']');
                        i += 2;
                        continue;
                    }
                    sb.Append(']');
                    i++;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
        }
        if (opts.langFallback && opts.usedLang)
            return "[Language: en]" + sb.ToString();
        return sb.ToString();
    }

    /// <summary>Format a date/time value.</summary>
    public static string Format(XdmDateTimeValue value, AtomicType type, string picture, string? language, string? calendar, string? place)
    {
        var opts = new Options();
        if (language != null)
        {
            var lang = JavaText.Strip(language).ToLowerInvariant();
            opts.lang = FormatWords.GetNativeLanguage(lang);
            if (opts.lang == null)
                opts.langFallback = lang.Length != 0 && !lang.Equals("en") && !lang.StartsWith("en-", StringComparison.Ordinal);
        }
        if (calendar != null)
            opts.calPrefix = CalendarPrefix(calendar);
        var effective = value;
        if (place != null && value.HasTimezone && place.IndexOf('/') >= 0)
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(JavaText.Strip(place), out var zone))
            {
                var epoch = value.GetEpochSeconds(0);

                try
                {
                    var instant = DateTimeOffset.FromUnixTimeSeconds(epoch.SetScale(0, RoundingMode.Floor).LongValueExact());
                    var offsetMinutes = (int)zone.GetUtcOffset(instant).TotalMinutes;

                    if (Math.Abs(offsetMinutes) <= XdmDateTimeValue.MaxTimezoneMinutes)
                    {
                        effective = XdmDateTimeValue.OfEpochSeconds(epoch, offsetMinutes);
                        opts.zoneName = ZoneAbbreviations.Get(JavaText.Strip(place), zone, instant);
                    }
                }
                catch (Exception ex) when (ex is ArgumentException || ex is ArithmeticException)
                {
                    // An instant out of range: format without moving
                }
            }
        }
        return FormatPicture(effective, type, picture, opts);
    }
}
