// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>The characters and names of XML 1.0 fifth edition (phoxtrot XmlNames, there of ph-commons XmlNameChars).</summary>
public static class XmlNames
{
    /// <summary>Gets the NameStartChar ranges without the colon, as inclusive (low, high) pairs.</summary>
    public static int[] NCNameStartRanges =>
    [
        'A', 'Z', '_', '_', 'a', 'z', 0xC0, 0xD6, 0xD8, 0xF6, 0xF8, 0x2FF, 0x370, 0x37D, 0x37F, 0x1FFF, 0x200C, 0x200D, 0x2070, 0x218F,
        0x2C00, 0x2FEF, 0x3001, 0xD7FF, 0xF900, 0xFDCF, 0xFDF0, 0xFFFD, 0x10000, 0xEFFFF,
    ];

    /// <summary>Gets the characters a NameChar may have beyond a NameStartChar, as inclusive (low, high) pairs.</summary>
    public static int[] NameCharExtraRanges => ['-', '-', '.', '.', '0', '9', 0xB7, 0xB7, 0x300, 0x36F, 0x203F, 0x2040];

    /// <summary>Gets whether a code point may start an NCName.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it may.</returns>
    public static bool IsNCNameStartChar(int c)
    {
        return c is >= 'A' and <= 'Z' or '_' or >= 'a' and <= 'z'
               or >= 0xC0 and <= 0xD6 or >= 0xD8 and <= 0xF6 or >= 0xF8 and <= 0x2FF or >= 0x370 and <= 0x37D or >= 0x37F and <= 0x1FFF
               or >= 0x200C and <= 0x200D or >= 0x2070 and <= 0x218F or >= 0x2C00 and <= 0x2FEF or >= 0x3001 and <= 0xD7FF
               or >= 0xF900 and <= 0xFDCF or >= 0xFDF0 and <= 0xFFFD or >= 0x10000 and <= 0xEFFFF;
    }

    /// <summary>Gets whether a code point may be in an NCName.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it may.</returns>
    public static bool IsNCNameChar(int c)
    {
        return IsNCNameStartChar(c) || c is '-' or '.' or >= '0' and <= '9' or 0xB7 or >= 0x300 and <= 0x36F or >= 0x203F and <= 0x2040;
    }

    /// <summary>Gets whether a code point may start a Name.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it may.</returns>
    public static bool IsNameStartChar(int c)
    {
        return c == ':' || IsNCNameStartChar(c);
    }

    /// <summary>Gets whether a code point may be in a Name.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it may.</returns>
    public static bool IsNameChar(int c)
    {
        return c == ':' || IsNCNameChar(c);
    }

    /// <summary>Gets whether a string is an NCName.</summary>
    /// <param name="s">The string.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsNCName(string? s)
    {
        return IsName(s, false);
    }

    /// <summary>Gets whether a string is a Name.</summary>
    /// <param name="s">The string.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsName(string? s)
    {
        return IsName(s, true);
    }

    private static bool IsName(string? s, bool colon)
    {
        if (string.IsNullOrEmpty(s))
        {
            return false;
        }

        var first = true;

        for (var i = 0; i < s.Length; i++)
        {
            int c = s[i];

            if (char.IsHighSurrogate(s[i]))
            {
                if (i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1]))
                {
                    return false;
                }

                c = char.ConvertToUtf32(s[i], s[i + 1]);
                i++;
            }

            var ok = first ? (colon ? IsNameStartChar(c) : IsNCNameStartChar(c)) : (colon ? IsNameChar(c) : IsNCNameChar(c));

            if (!ok)
            {
                return false;
            }

            first = false;
        }

        return true;
    }
}
