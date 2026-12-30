// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Numerics;

/// <summary>
/// The case mappings of Java's <c>String.toUpperCase(Locale.ROOT)</c> and <c>toLowerCase(Locale.ROOT)</c>, which XPath's upper-case and
/// lower-case follow: the simple mappings of .NET's invariant culture, plus the unconditional full mappings of Unicode SpecialCasing.txt
/// (ß to SS, ligatures, …) and, in lower case, İ to i̇ and the final sigma.
/// </summary>
public static class JavaCase
{
    /// <summary>The unconditional upper-case mappings to more than one code point (SpecialCasing.txt).</summary>
    private static readonly Dictionary<int, string> UpperSpecial = new()
    {
        [0x00DF] = "\u0053\u0053",
        [0xFB00] = "\u0046\u0046",
        [0xFB01] = "\u0046\u0049",
        [0xFB02] = "\u0046\u004C",
        [0xFB03] = "\u0046\u0046\u0049",
        [0xFB04] = "\u0046\u0046\u004C",
        [0xFB05] = "\u0053\u0054",
        [0xFB06] = "\u0053\u0054",
        [0x1DF95] = "\u0053\u0053",
        [0x0587] = "\u0535\u0552",
        [0xFB13] = "\u0544\u0546",
        [0xFB14] = "\u0544\u0535",
        [0xFB15] = "\u0544\u053B",
        [0xFB16] = "\u054E\u0546",
        [0xFB17] = "\u0544\u053D",
        [0x0149] = "\u02BC\u004E",
        [0x0390] = "\u0399\u0308\u0301",
        [0x03B0] = "\u03A5\u0308\u0301",
        [0x01F0] = "\u004A\u030C",
        [0x1E96] = "\u0048\u0331",
        [0x1E97] = "\u0054\u0308",
        [0x1E98] = "\u0057\u030A",
        [0x1E99] = "\u0059\u030A",
        [0x1E9A] = "\u0041\u02BE",
        [0x1F50] = "\u03A5\u0313",
        [0x1F52] = "\u03A5\u0313\u0300",
        [0x1F54] = "\u03A5\u0313\u0301",
        [0x1F56] = "\u03A5\u0313\u0342",
        [0x1FB6] = "\u0391\u0342",
        [0x1FC6] = "\u0397\u0342",
        [0x1FD2] = "\u0399\u0308\u0300",
        [0x1FD3] = "\u0399\u0308\u0301",
        [0x1FD6] = "\u0399\u0342",
        [0x1FD7] = "\u0399\u0308\u0342",
        [0x1FE2] = "\u03A5\u0308\u0300",
        [0x1FE3] = "\u03A5\u0308\u0301",
        [0x1FE4] = "\u03A1\u0313",
        [0x1FE6] = "\u03A5\u0342",
        [0x1FE7] = "\u03A5\u0308\u0342",
        [0x1FF6] = "\u03A9\u0342",
        [0x1F80] = "\u1F08\u0399",
        [0x1F81] = "\u1F09\u0399",
        [0x1F82] = "\u1F0A\u0399",
        [0x1F83] = "\u1F0B\u0399",
        [0x1F84] = "\u1F0C\u0399",
        [0x1F85] = "\u1F0D\u0399",
        [0x1F86] = "\u1F0E\u0399",
        [0x1F87] = "\u1F0F\u0399",
        [0x1F88] = "\u1F08\u0399",
        [0x1F89] = "\u1F09\u0399",
        [0x1F8A] = "\u1F0A\u0399",
        [0x1F8B] = "\u1F0B\u0399",
        [0x1F8C] = "\u1F0C\u0399",
        [0x1F8D] = "\u1F0D\u0399",
        [0x1F8E] = "\u1F0E\u0399",
        [0x1F8F] = "\u1F0F\u0399",
        [0x1F90] = "\u1F28\u0399",
        [0x1F91] = "\u1F29\u0399",
        [0x1F92] = "\u1F2A\u0399",
        [0x1F93] = "\u1F2B\u0399",
        [0x1F94] = "\u1F2C\u0399",
        [0x1F95] = "\u1F2D\u0399",
        [0x1F96] = "\u1F2E\u0399",
        [0x1F97] = "\u1F2F\u0399",
        [0x1F98] = "\u1F28\u0399",
        [0x1F99] = "\u1F29\u0399",
        [0x1F9A] = "\u1F2A\u0399",
        [0x1F9B] = "\u1F2B\u0399",
        [0x1F9C] = "\u1F2C\u0399",
        [0x1F9D] = "\u1F2D\u0399",
        [0x1F9E] = "\u1F2E\u0399",
        [0x1F9F] = "\u1F2F\u0399",
        [0x1FA0] = "\u1F68\u0399",
        [0x1FA1] = "\u1F69\u0399",
        [0x1FA2] = "\u1F6A\u0399",
        [0x1FA3] = "\u1F6B\u0399",
        [0x1FA4] = "\u1F6C\u0399",
        [0x1FA5] = "\u1F6D\u0399",
        [0x1FA6] = "\u1F6E\u0399",
        [0x1FA7] = "\u1F6F\u0399",
        [0x1FA8] = "\u1F68\u0399",
        [0x1FA9] = "\u1F69\u0399",
        [0x1FAA] = "\u1F6A\u0399",
        [0x1FAB] = "\u1F6B\u0399",
        [0x1FAC] = "\u1F6C\u0399",
        [0x1FAD] = "\u1F6D\u0399",
        [0x1FAE] = "\u1F6E\u0399",
        [0x1FAF] = "\u1F6F\u0399",
        [0x1FB3] = "\u0391\u0399",
        [0x1FBC] = "\u0391\u0399",
        [0x1FC3] = "\u0397\u0399",
        [0x1FCC] = "\u0397\u0399",
        [0x1FF3] = "\u03A9\u0399",
        [0x1FFC] = "\u03A9\u0399",
        [0x1FB2] = "\u1FBA\u0399",
        [0x1FB4] = "\u0386\u0399",
        [0x1FC2] = "\u1FCA\u0399",
        [0x1FC4] = "\u0389\u0399",
        [0x1FF2] = "\u1FFA\u0399",
        [0x1FF4] = "\u038F\u0399",
        [0x1FB7] = "\u0391\u0342\u0399",
        [0x1FC7] = "\u0397\u0342\u0399",
        [0x1FF7] = "\u03A9\u0342\u0399",
    };

    /// <summary>Maps a string to upper case as Java's <c>toUpperCase(Locale.ROOT)</c>.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The upper-case text.</returns>
    public static string ToUpperRoot(string text)
    {
        StringBuilder? sb = null;
        for (var i = 0; i < text.Length; i++)
        {
            var length = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
            var c = length == 2 ? char.ConvertToUtf32(text[i], text[i + 1]) : text[i];
            if (UpperSpecial.TryGetValue(c, out var special))
            {
                sb ??= new StringBuilder(text.Length + 8).Append(text, 0, i);
                sb.Append(special);
            }
            else
            {
                var mapped = text.Substring(i, length).ToUpperInvariant();
                if (sb == null && mapped != text.Substring(i, length))
                {
                    sb = new StringBuilder(text.Length).Append(text, 0, i);
                }

                sb?.Append(mapped);
            }

            i += length - 1;
        }

        return sb?.ToString() ?? text;
    }

    /// <summary>
    /// Maps a string to lower case as Java's <c>toLowerCase(Locale.ROOT)</c>: İ (U+0130) becomes i with a combining dot above, a capital
    /// sigma at the end of a word a final sigma.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The lower-case text.</returns>
    public static string ToLowerRoot(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\u0130')
            {
                sb.Append("i\u0307");
            }
            else if (c == '\u03A3')
            {
                sb.Append(IsFinalSigma(text, i) ? '\u03C2' : '\u03C3');
            }
            else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                sb.Append(text.Substring(i, 2).ToLowerInvariant());
                i++;
            }
            else
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        return sb.ToString();
    }

    /// <summary>The Final_Sigma condition of Unicode: a cased letter before (skipping case-ignorable ones), none after.</summary>
    private static bool IsFinalSigma(string text, int index)
    {
        var before = false;
        for (var j = index - 1; j >= 0; j--)
        {
            var c = text[j];
            if (IsCaseIgnorable(c))
            {
                continue;
            }

            before = IsCased(c);
            break;
        }

        if (!before)
        {
            return false;
        }

        for (var j = index + 1; j < text.Length; j++)
        {
            var c = text[j];
            if (IsCaseIgnorable(c))
            {
                continue;
            }

            return !IsCased(c);
        }

        return true;
    }

    private static bool IsCased(char c) => char.IsUpper(c) || char.IsLower(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.TitlecaseLetter;

    private static bool IsCaseIgnorable(char c)
    {
        var category = char.GetUnicodeCategory(c);
        return category is System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.EnclosingMark
            or System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.ModifierLetter
            or System.Globalization.UnicodeCategory.ModifierSymbol
            || c is '\'' or '.' or ':' or '\u00B7' or '\u2019';
    }
}
