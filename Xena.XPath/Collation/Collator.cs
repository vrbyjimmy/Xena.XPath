// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;

namespace Xena.XPath.Collation;

/// <summary>
/// The part of <c>java.text.Collator</c> the UCA collation of phoxtrot uses, on the <see cref="CompareInfo"/> of .NET (ICU): a collator of a
/// culture and a strength, whose keys are written as the big-endian 16-bit units the Java keys have, one unit per byte of the key of .NET,
/// ended by a unit 0. Comparing two such keys unit by unit orders as the keys of .NET do.
/// </summary>
internal sealed class Collator
{
    /// <summary>Base letters only.</summary>
    internal const int Primary = 0;

    /// <summary>Base letters and accents.</summary>
    internal const int Secondary = 1;

    /// <summary>Base letters, accents and case.</summary>
    internal const int Tertiary = 2;

    private readonly CompareInfo compareInfo;
    private readonly CompareOptions options;

    private Collator(CultureInfo culture, int strength)
    {
        this.compareInfo = culture.CompareInfo;
        this.options = strength switch
        {
            Primary => CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth,
            Secondary => CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth,
            _ => CompareOptions.None,
        };
    }

    /// <summary>Gets a collator.</summary>
    /// <param name="culture">The culture.</param>
    /// <param name="strength">The strength (<see cref="Primary"/>, <see cref="Secondary"/>, <see cref="Tertiary"/>).</param>
    /// <returns>The collator.</returns>
    internal static Collator GetInstance(CultureInfo culture, int strength) => new(culture, strength);

    /// <summary>Gets the key of a string as big-endian 16-bit units, ended by a unit 0.</summary>
    /// <param name="value">The string.</param>
    /// <returns>The key.</returns>
    internal byte[] GetKeyBytes(string value)
    {
        var key = this.compareInfo.GetSortKey(value, this.options).KeyData;
        var length = Array.IndexOf(key, (byte)0);

        if (length < 0)
        {
            length = key.Length;
        }

        var ret = new byte[(length + 1) * 2];

        for (var i = 0; i < length; i++)
        {
            ret[(i * 2) + 1] = key[i];
        }

        return ret;
    }
}
