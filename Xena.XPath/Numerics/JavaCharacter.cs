// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;

namespace Xena.XPath.Numerics;

/// <summary>The code point tests of <c>java.lang.Character</c> that phoxtrot uses, on the Unicode data of .NET.</summary>
public static class JavaCharacter
{
    /// <summary>The highest code point.</summary>
    public const int MaxCodePoint = 0x10FFFF;

    /// <summary>Gets the general category of a code point (a lone surrogate is <see cref="UnicodeCategory.Surrogate"/>).</summary>
    /// <param name="c">The code point.</param>
    /// <returns>The category.</returns>
    public static UnicodeCategory GetType(int c) => CharUnicodeInfo.GetUnicodeCategory(c);

    /// <summary>Gets whether a code point is an upper-case letter.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsUpperCase(int c) => GetType(c) == UnicodeCategory.UppercaseLetter;

    /// <summary>Gets whether a code point is a lower-case letter.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsLowerCase(int c) => GetType(c) == UnicodeCategory.LowercaseLetter;

    /// <summary>Gets whether a code point is a decimal digit (category Nd).</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsDigit(int c) => GetType(c) == UnicodeCategory.DecimalDigitNumber;

    /// <summary>Gets whether a code point is a letter (categories Lu, Ll, Lt, Lm, Lo).</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsLetter(int c) => GetType(c) is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
        or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter;

    /// <summary>Gets whether a code point is assigned.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsDefined(int c) => GetType(c) != UnicodeCategory.OtherNotAssigned;

    /// <summary>Gets whether a code point is a space separator (Zs, Zl, Zp).</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsSpaceChar(int c) => GetType(c) is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    /// <summary>Gets whether a code point is white space as Java's <c>Character.isWhitespace</c> takes it.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsWhitespace(int c) =>
        c is >= 0x9 and <= 0xD or >= 0x1C and <= 0x1F ||
        (IsSpaceChar(c) && c != 0xA0 && c != 0x2007 && c != 0x202F);

    /// <summary>
    /// Gets the value of a digit in a radix, -1 if the code point is none (Java's <c>Character.digit(int, int)</c>): a decimal
    /// digit of any script, or a Latin letter (also full width) for the values from 10.
    /// </summary>
    /// <param name="c">The code point.</param>
    /// <param name="radix">The radix, 2 to 36.</param>
    /// <returns>The value.</returns>
    public static int Digit(int c, int radix)
    {
        if (radix is < 2 or > 36)
        {
            return -1;
        }

        var value = -1;
        if (c is >= 'a' and <= 'z')
        {
            value = c - 'a' + 10;
        }
        else if (c is >= 'A' and <= 'Z')
        {
            value = c - 'A' + 10;
        }
        else if (c is >= 0xFF41 and <= 0xFF5A)
        {
            value = c - 0xFF41 + 10;
        }
        else if (c is >= 0xFF21 and <= 0xFF3A)
        {
            value = c - 0xFF21 + 10;
        }
        else if (c is >= 0 and <= MaxCodePoint && (c >= 0x10000 || !char.IsSurrogate((char)c)))
        {
            var digit = CharUnicodeInfo.GetDecimalDigitValue(char.ConvertFromUtf32(c), 0);
            value = digit is >= 0 and <= 9 ? digit : -1;
        }

        return value < radix ? value : -1;
    }

    /// <summary>Maps a code point to upper case (one code point, as Java's <c>Character.toUpperCase(int)</c>).</summary>
    /// <param name="c">The code point.</param>
    /// <returns>The upper-case code point.</returns>
    public static int ToUpperCase(int c) => MapCase(c, true);

    /// <summary>Maps a code point to lower case (one code point, as Java's <c>Character.toLowerCase(int)</c>).</summary>
    /// <param name="c">The code point.</param>
    /// <returns>The lower-case code point.</returns>
    public static int ToLowerCase(int c) => MapCase(c, false);

    /// <summary>
    /// Gets the text of a code point, as Java's <c>Character.toString(int)</c>: a surrogate code point is the one char
    /// (<c>char.ConvertFromUtf32</c> refuses it).
    /// </summary>
    /// <param name="c">The code point.</param>
    /// <returns>Its text.</returns>
    public static string ToString(int c) => c < 0x10000 ? ((char)c).ToString() : char.ConvertFromUtf32(c);

    /// <summary>Gets the high surrogate of a code point above the BMP.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>The surrogate.</returns>
    public static char HighSurrogate(int c) => char.ConvertFromUtf32(c)[0];

    /// <summary>Gets the low surrogate of a code point above the BMP.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>The surrogate.</returns>
    public static char LowSurrogate(int c) => char.ConvertFromUtf32(c)[1];

    private static int MapCase(int c, bool upper)
    {
        if (c < 0x10000)
        {
            return char.IsSurrogate((char)c) ? c : upper ? char.ToUpperInvariant((char)c) : char.ToLowerInvariant((char)c);
        }

        var text = char.ConvertFromUtf32(c);
        var mapped = upper ? text.ToUpperInvariant() : text.ToLowerInvariant();
        return mapped.Length == 2 ? char.ConvertToUtf32(mapped, 0) : c;
    }
}
