// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Numerics;

/// <summary>The code point operations on strings that Java has and .NET has not (XPath counts characters as code points).</summary>
public static class JavaText
{
    /// <summary>Removes the characters up to U+0020 at both ends, as Java's <c>String.trim</c> (not all Unicode white space, as <c>string.Trim</c>).</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without them.</returns>
    public static string TrimControl(string text) => Trim(text, static c => c <= ' ');

    /// <summary>
    /// Removes Java's white space (<c>Character.isWhitespace</c>) at both ends, as Java's <c>String.strip</c>: the space separators but the
    /// no-break ones (U+00A0, U+2007, U+202F), the line and paragraph separators, tab, line feed, U+000B, form feed, carriage return and
    /// U+001C to U+001F. <c>string.Trim</c> also removes the no-break spaces and U+0085.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without them.</returns>
    public static string Strip(string text) => Trim(text, IsJavaWhitespace);

    /// <summary>
    /// Normalizes a text to a Unicode normalization form as Java's <c>Normalizer.normalize</c>: a lone surrogate stays as it is and
    /// the runs between them are normalized (<c>string.Normalize</c> refuses a text with a lone surrogate).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="form">The normalization form.</param>
    /// <returns>The normalized text.</returns>
    public static string Normalize(string text, NormalizationForm form)
    {
        var loneAt = IndexOfLoneSurrogate(text, 0);
        if (loneAt < 0)
        {
            return text.Normalize(form);
        }

        var sb = new StringBuilder(text.Length);
        var start = 0;
        while (loneAt >= 0)
        {
            sb.Append(text[start..loneAt].Normalize(form)).Append(text[loneAt]);
            start = loneAt + 1;
            loneAt = IndexOfLoneSurrogate(text, start);
        }

        return sb.Append(text[start..].Normalize(form)).ToString();
    }

    private static int IndexOfLoneSurrogate(string text, int start)
    {
        for (var i = start; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(text[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsJavaWhitespace(char c) =>
        c is (>= '\t' and <= '\r') or (>= '\u001C' and <= '\u001F')
        || (c is not ('\u00A0' or '\u2007' or '\u202F') && char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.SpaceSeparator
            or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator);

    private static string Trim(string text, Func<char, bool> remove)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && remove(text[start]))
            start++;
        while (end > start && remove(text[end - 1]))
            end--;
        return start == 0 && end == text.Length ? text : text[start..end];
    }

    extension(StringBuilder sb)
    {
        /// <summary>Appends a code point (a lone surrogate as itself).</summary>
        /// <param name="c">The code point.</param>
        /// <returns>The builder.</returns>
        public StringBuilder AppendCodePoint(int c) => c >= 0x10000 ? sb.Append(char.ConvertFromUtf32(c)) : sb.Append((char)c);
    }

    extension(string text)
    {
        /// <summary>Gets the code point at an index.</summary>
        /// <param name="index">The index.</param>
        /// <returns>The code point.</returns>
        public int CodePointAt(int index) => Arith.CodePointAt(text, index);

        /// <summary>Gets the number of code points.</summary>
        /// <returns>The number.</returns>
        public int CodePointCount() => Arith.CodePointCount(text);

        /// <summary>Gets the index that is a number of code points after an index.</summary>
        /// <param name="index">The index.</param>
        /// <param name="codePoints">The number of code points.</param>
        /// <returns>The index.</returns>
        public int OffsetByCodePoints(int index, int codePoints)
        {
            var ret = index;

            for (var i = 0; i < codePoints; i++)
            {
                ret += Arith.CharCount(Arith.CodePointAt(text, ret));
            }

            return ret;
        }
    }

    extension(string text)
    {
        /// <summary>Repeats the string.</summary>
        /// <param name="count">How many times.</param>
        /// <returns>The repetition.</returns>
        public string Repeat(int count) => count <= 0 ? string.Empty : new StringBuilder(text.Length * count).Insert(0, text, count).ToString();
    }

    extension<T>(List<T> list)
    {
        /// <summary>Removes the last item.</summary>
        /// <returns>The item removed.</returns>
        public T RemoveLast()
        {
            var ret = list[^1];
            list.RemoveAt(list.Count - 1);
            return ret;
        }
    }

    extension<TKey, TValue>(Dictionary<TKey, TValue> dictionary)
        where TKey : notnull
    {
        /// <summary>Gets the value of a key, adding the one a function makes if there is none.</summary>
        /// <param name="key">The key.</param>
        /// <param name="factory">Makes the value.</param>
        /// <returns>The value.</returns>
        public TValue ComputeIfAbsent(TKey key, Func<TKey, TValue> factory)
        {
            if (!dictionary.TryGetValue(key, out var ret))
            {
                ret = factory(key);
                dictionary[key] = ret;
            }

            return ret;
        }
    }
}
