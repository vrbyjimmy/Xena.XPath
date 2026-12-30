// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Xdm;

namespace Xena.XPath.Ops;

/// <summary>The lexical spaces of XML Schema: whitespace, numbers, names, languages, URIs, hex and base64 (phoxtrot XsdLexical).</summary>
public static class XsdLexical
{
    private const string HexUpper = "0123456789ABCDEF";

    /// <summary>Gets whether a character is XML whitespace (space, tab, CR, LF).</summary>
    /// <param name="c">The character.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsXmlWhitespace(char c) => c is ' ' or '\t' or '\r' or '\n';

    /// <summary>Gets whether a string has only XML whitespace (true for the empty string).</summary>
    /// <param name="s">The string.</param>
    /// <returns>Whether it has.</returns>
    public static bool IsAllXmlWhitespace(string s)
    {
        foreach (var c in s)
        {
            if (!IsXmlWhitespace(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Replaces every whitespace character by a space (whiteSpace replace).</summary>
    /// <param name="s">The text.</param>
    /// <returns>The text.</returns>
    public static string ReplaceWhitespace(string s)
    {
        if (s.AsSpan().IndexOfAny('\t', '\r', '\n') < 0)
        {
            return s;
        }

        var chars = s.ToCharArray();

        for (var i = 0; i < chars.Length; i++)
        {
            if (IsXmlWhitespace(chars[i]))
            {
                chars[i] = ' ';
            }
        }

        return new string(chars);
    }

    /// <summary>Collapses whitespace: runs to one space, none at the ends (whiteSpace collapse).</summary>
    /// <param name="s">The text.</param>
    /// <returns>The text.</returns>
    public static string CollapseWhitespace(string s)
    {
        var text = new StringBuilder(s.Length);
        var pendingSpace = false;

        foreach (var c in s)
        {
            if (IsXmlWhitespace(c))
            {
                pendingSpace = text.Length > 0;
            }
            else
            {
                if (pendingSpace)
                {
                    text.Append(' ');
                    pendingSpace = false;
                }

                text.Append(c);
            }
        }

        // Same length is not enough: a tab or line feed between two words became a space
        return text.Equals(s.AsSpan()) ? s : text.ToString();
    }

    /// <summary>Trims whitespace at the ends.</summary>
    /// <param name="s">The text.</param>
    /// <returns>The text.</returns>
    public static string TrimWhitespace(string s) => s.Trim(' ', '\t', '\r', '\n');

    /// <summary>Gets whether a lexical xs:integer.</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsIntegerLexical(string s)
    {
        var i = 0;

        if (i < s.Length && s[i] is '+' or '-')
        {
            i++;
        }

        if (i == s.Length)
        {
            return false;
        }

        for (; i < s.Length; i++)
        {
            if (!char.IsAsciiDigit(s[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Gets whether a lexical xs:decimal.</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsDecimalLexical(string s) => ScanDecimal(s, 0) == s.Length;

    /// <summary>Gets whether a lexical xs:double (or xs:float).</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsDoubleLexical(string s)
    {
        if (s is "INF" or "+INF" or "-INF" or "NaN")
        {
            return true;
        }

        var i = ScanDecimal(s, 0);

        if (i < 0)
        {
            return false;
        }

        if (i == s.Length)
        {
            return true;
        }

        if (s[i] is not ('e' or 'E'))
        {
            return false;
        }

        return IsIntegerLexical(s[(i + 1)..]);
    }

    /// <summary>Gets whether a Name.</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsName(string? s) => XmlNames.IsName(s);

    /// <summary>Gets whether an NCName.</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsNCName(string? s) => XmlNames.IsNCName(s);

    /// <summary>Gets whether an NMTOKEN.</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsNmtoken(string? s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return false;
        }

        for (var i = 0; i < s.Length; i++)
        {
            int c = s[i];

            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                c = char.ConvertToUtf32(s[i], s[i + 1]);
                i++;
            }

            if (!XmlNames.IsNameChar(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Gets whether a lexical QName (prefix:local or local).</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsQNameLexical(string? s)
    {
        if (s == null)
        {
            return false;
        }

        var colon = s.IndexOf(':', StringComparison.Ordinal);

        if (colon < 0)
        {
            return IsNCName(s);
        }

        return IsNCName(s[..colon]) && IsNCName(s[(colon + 1)..]);
    }

    /// <summary>Gets whether an xs:language (parts of 1 to 8 letters, later parts of letters and digits).</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsLanguage(string? s)
    {
        if (s == null)
        {
            return false;
        }

        var i = 0;
        var firstPart = true;

        while (true)
        {
            var partStart = i;

            while (i < s.Length)
            {
                var c = s[i];

                if (!char.IsAsciiLetter(c) && (firstPart || !char.IsAsciiDigit(c)))
                {
                    break;
                }

                i++;
            }

            var partLength = i - partStart;

            if (partLength is < 1 or > 8)
            {
                return false;
            }

            if (i == s.Length)
            {
                return true;
            }

            if (s[i] != '-')
            {
                return false;
            }

            i++;
            firstPart = false;
        }
    }

    /// <summary>Gets whether a lexical xs:anyURI (lenient: no leading colon, percent escapes of two hex digits).</summary>
    /// <param name="s">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsAnyUriLexical(string s)
    {
        if (s.StartsWith(':'))
        {
            return false;
        }

        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '%')
            {
                if (i + 2 >= s.Length || !char.IsAsciiHexDigit(s[i + 1]) || !char.IsAsciiHexDigit(s[i + 2]))
                {
                    return false;
                }

                i += 2;
            }
        }

        return true;
    }

    /// <summary>Decodes hex.</summary>
    /// <param name="s">The text.</param>
    /// <returns>The bytes, <c>null</c> if no hex.</returns>
    public static byte[]? DecodeHex(string s)
    {
        if ((s.Length & 1) != 0)
        {
            return null;
        }

        var result = new byte[s.Length / 2];

        for (var i = 0; i < s.Length; i += 2)
        {
            var high = HexValue(s[i]);
            var low = HexValue(s[i + 1]);

            if (high < 0 || low < 0)
            {
                return null;
            }

            result[i / 2] = (byte)((high << 4) | low);
        }

        return result;
    }

    /// <summary>Encodes hex in capitals.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The text.</returns>
    public static string EncodeHex(byte[] bytes)
    {
        var result = new char[bytes.Length * 2];

        for (var i = 0; i < bytes.Length; i++)
        {
            result[i * 2] = HexUpper[bytes[i] >> 4];
            result[(i * 2) + 1] = HexUpper[bytes[i] & 0x0f];
        }

        return new string(result);
    }

    /// <summary>Decodes base64 as XML Schema has it: single spaces between the characters, the unused bits of the padding zero.</summary>
    /// <param name="s">The text (whitespace collapsed).</param>
    /// <returns>The bytes, <c>null</c> if no base64.</returns>
    public static byte[]? DecodeBase64(string s)
    {
        var text = new StringBuilder(s.Length);

        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];

            if (c == ' ')
            {
                if (i == 0 || i == s.Length - 1 || s[i + 1] == ' ')
                {
                    return null;
                }
            }
            else
            {
                text.Append(c);
            }
        }

        var length = text.Length;

        if (length % 4 != 0)
        {
            return null;
        }

        if (length == 0)
        {
            return [];
        }

        var padding = 0;

        if (text[length - 1] == '=')
        {
            padding++;

            if (text[length - 2] == '=')
            {
                padding++;
            }
        }

        var result = new byte[(length / 4 * 3) - padding];
        var output = 0;

        for (var i = 0; i < length; i += 4)
        {
            var last = i + 4 == length;
            var n0 = Base64Value(text[i]);
            var n1 = Base64Value(text[i + 1]);

            if (n0 < 0 || n1 < 0)
            {
                return null;
            }

            if (last && padding == 2)
            {
                if ((n1 & 0x0f) != 0)
                {
                    return null;
                }

                result[output++] = (byte)((n0 << 2) | (n1 >> 4));
                continue;
            }

            var n2 = Base64Value(text[i + 2]);

            if (n2 < 0)
            {
                return null;
            }

            if (last && padding == 1)
            {
                if ((n2 & 0x03) != 0)
                {
                    return null;
                }

                result[output++] = (byte)((n0 << 2) | (n1 >> 4));
                result[output++] = (byte)(((n1 & 0x0f) << 4) | (n2 >> 2));
                continue;
            }

            var n3 = Base64Value(text[i + 3]);

            if (n3 < 0)
            {
                return null;
            }

            result[output++] = (byte)((n0 << 2) | (n1 >> 4));
            result[output++] = (byte)(((n1 & 0x0f) << 4) | (n2 >> 2));
            result[output++] = (byte)(((n2 & 0x03) << 6) | n3);
        }

        return result;
    }

    private static int ScanDecimal(string s, int start)
    {
        var i = start;

        if (i < s.Length && s[i] is '+' or '-')
        {
            i++;
        }

        var digits = 0;

        while (i < s.Length && char.IsAsciiDigit(s[i]))
        {
            i++;
            digits++;
        }

        if (i < s.Length && s[i] == '.')
        {
            i++;

            while (i < s.Length && char.IsAsciiDigit(s[i]))
            {
                i++;
                digits++;
            }
        }

        return digits == 0 ? -1 : i;
    }

    private static int HexValue(char c)
    {
        return c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'f' => c - 'a' + 10,
            >= 'A' and <= 'F' => c - 'A' + 10,
            _ => -1,
        };
    }

    private static int Base64Value(char c)
    {
        return c switch
        {
            >= 'A' and <= 'Z' => c - 'A',
            >= 'a' and <= 'z' => c - 'a' + 26,
            >= '0' and <= '9' => c - '0' + 52,
            '+' => 62,
            '/' => 63,
            _ => -1,
        };
    }
}
