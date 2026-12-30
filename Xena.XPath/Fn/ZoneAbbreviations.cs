// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Fn;

/// <summary>
/// The abbreviations of the Olson timezones that <c>[ZN]</c> of format-dateTime writes for a <c>$place</c> (phoxtrot takes them from
/// java.time, pattern <c>zzz</c> of Locale.US). .NET knows no abbreviations, so the zones of the common ones are listed here; a zone that
/// is not listed is written by its offset, as phoxtrot does for a zone whose name java.time gives as an offset.
/// </summary>
internal static class ZoneAbbreviations
{
    private static readonly Dictionary<string, (string Standard, string Daylight)> Names = new(StringComparer.Ordinal)
    {
        ["America/New_York"] = ("EST", "EDT"),
        ["America/Detroit"] = ("EST", "EDT"),
        ["America/Toronto"] = ("EST", "EDT"),
        ["US/Eastern"] = ("EST", "EDT"),
        ["America/Chicago"] = ("CST", "CDT"),
        ["America/Winnipeg"] = ("CST", "CDT"),
        ["US/Central"] = ("CST", "CDT"),
        ["America/Denver"] = ("MST", "MDT"),
        ["America/Edmonton"] = ("MST", "MDT"),
        ["US/Mountain"] = ("MST", "MDT"),
        ["America/Phoenix"] = ("MST", "MST"),
        ["America/Los_Angeles"] = ("PST", "PDT"),
        ["America/Vancouver"] = ("PST", "PDT"),
        ["US/Pacific"] = ("PST", "PDT"),
        ["America/Anchorage"] = ("AKST", "AKDT"),
        ["Pacific/Honolulu"] = ("HST", "HST"),
        ["Etc/UTC"] = ("UTC", "UTC"),
        ["UTC"] = ("UTC", "UTC"),
        ["Etc/GMT"] = ("GMT", "GMT"),
        ["GMT"] = ("GMT", "GMT"),
        ["Europe/London"] = ("GMT", "BST"),
        ["Europe/Dublin"] = ("GMT", "IST"),
        ["Europe/Lisbon"] = ("WET", "WEST"),
        ["Atlantic/Canary"] = ("WET", "WEST"),
        ["Europe/Prague"] = ("CET", "CEST"),
        ["Europe/Bratislava"] = ("CET", "CEST"),
        ["Europe/Vienna"] = ("CET", "CEST"),
        ["Europe/Berlin"] = ("CET", "CEST"),
        ["Europe/Paris"] = ("CET", "CEST"),
        ["Europe/Brussels"] = ("CET", "CEST"),
        ["Europe/Amsterdam"] = ("CET", "CEST"),
        ["Europe/Luxembourg"] = ("CET", "CEST"),
        ["Europe/Madrid"] = ("CET", "CEST"),
        ["Europe/Rome"] = ("CET", "CEST"),
        ["Europe/Warsaw"] = ("CET", "CEST"),
        ["Europe/Budapest"] = ("CET", "CEST"),
        ["Europe/Zurich"] = ("CET", "CEST"),
        ["Europe/Stockholm"] = ("CET", "CEST"),
        ["Europe/Oslo"] = ("CET", "CEST"),
        ["Europe/Copenhagen"] = ("CET", "CEST"),
        ["Europe/Ljubljana"] = ("CET", "CEST"),
        ["Europe/Zagreb"] = ("CET", "CEST"),
        ["Europe/Belgrade"] = ("CET", "CEST"),
        ["Europe/Malta"] = ("CET", "CEST"),
        ["Europe/Helsinki"] = ("EET", "EEST"),
        ["Europe/Tallinn"] = ("EET", "EEST"),
        ["Europe/Riga"] = ("EET", "EEST"),
        ["Europe/Vilnius"] = ("EET", "EEST"),
        ["Europe/Athens"] = ("EET", "EEST"),
        ["Europe/Bucharest"] = ("EET", "EEST"),
        ["Europe/Sofia"] = ("EET", "EEST"),
        ["Europe/Kiev"] = ("EET", "EEST"),
        ["Europe/Kyiv"] = ("EET", "EEST"),
        ["Europe/Moscow"] = ("MSK", "MSK"),
        ["Asia/Tokyo"] = ("JST", "JST"),
        ["Asia/Seoul"] = ("KST", "KST"),
        ["Asia/Kolkata"] = ("IST", "IST"),
        ["Asia/Shanghai"] = ("CST", "CST"),
        ["Asia/Hong_Kong"] = ("HKT", "HKT"),
        ["Australia/Sydney"] = ("AEST", "AEDT"),
        ["Australia/Melbourne"] = ("AEST", "AEDT"),
        ["Australia/Brisbane"] = ("AEST", "AEST"),
        ["Australia/Adelaide"] = ("ACST", "ACDT"),
        ["Australia/Darwin"] = ("ACST", "ACST"),
        ["Australia/Perth"] = ("AWST", "AWST"),
        ["Pacific/Auckland"] = ("NZST", "NZDT"),
    };

    /// <summary>Gets the abbreviation of a zone at an instant.</summary>
    /// <param name="place">The Olson name of the zone.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="instant">The instant.</param>
    /// <returns>The abbreviation, or null if the zone is not listed.</returns>
    public static string? Get(string place, TimeZoneInfo zone, DateTimeOffset instant) =>
        Names.TryGetValue(place, out var names) ? (zone.IsDaylightSavingTime(instant) ? names.Daylight : names.Standard) : null;
}
