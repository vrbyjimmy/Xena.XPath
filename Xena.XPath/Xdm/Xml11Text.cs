// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Xena.XPath.Xdm;

/// <summary>
/// Reads an XML 1.1 document with System.Xml, which knows XML 1.0 only (phoxtrot has the XML 1.1 scanner of the JDK): the text of a
/// document declared <c>version="1.1"</c> is turned into the XML 1.0 text of the same content - the version of its declaration is
/// written 1.0, its line ends NEL and LS become line feeds (XML 1.1 section 2.11) and a restricted character (XML 1.1 section 2.2) is
/// refused unless a character reference writes it. A reference of a control character that XML 1.1 allows and XML 1.0 does not
/// (#x1-#x1F but tab, line feed and carriage return) is written as a character of the private use area that the document does not
/// hold, which <see cref="Restore"/> turns back in the text and the attribute values read (the reader of System.Xml refuses such a
/// reference, unless it skips the checks of characters, and with them the normalization of attribute values).
/// A namespace undeclaration (<c>xmlns:p=""</c>, Namespaces in XML 1.1) is read by <see cref="XdmParser"/>, which resolves the names itself.
/// </summary>
internal static partial class Xml11Text
{
    /// <summary>Whether a text is a document declared XML 1.1 (after a byte order mark).</summary>
    /// <param name="xml">The text.</param>
    /// <returns><c>true</c> for an XML 1.1 document.</returns>
    public static bool IsXml11(string xml) => Declaration().Match(xml) is { Success: true } match && match.Groups[1].Value == "1.1";

    /// <summary>Turns the text of an XML 1.1 document into XML 1.0 text of the same content.</summary>
    /// <param name="xml">The text, of a document declared XML 1.1.</param>
    /// <param name="placeholders">The first of the 32 characters that write the control characters #x0-#x1F, for <see cref="Restore"/>.</param>
    /// <returns>The text to read.</returns>
    /// <exception cref="XmlException">A restricted character is in the text.</exception>
    public static string ToXml10(string xml, out char placeholders)
    {
        var text = LineEndsToXml10(xml);
        placeholders = FreePlaceholders(text);
        return ControlReferencesToPlaceholders(text, placeholders);
    }

    /// <summary>Turns the placeholders <see cref="ToXml10"/> wrote back into the control characters.</summary>
    /// <param name="value">A text or an attribute value read.</param>
    /// <param name="placeholders">The first placeholder.</param>
    /// <returns>The value.</returns>
    public static string Restore(string value, char placeholders)
    {
        if (value.AsSpan().IndexOfAnyInRange(placeholders, (char)(placeholders + 31)) < 0)
        {
            return value;
        }

        return string.Create(value.Length, (value, placeholders), static (span, state) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                var c = state.value[i];
                span[i] = c >= state.placeholders && c <= state.placeholders + 31 ? (char)(c - state.placeholders) : c;
            }
        });
    }

    // The first of 32 characters of the private use area (U+E000-U+F8FF) none of which the text holds
    private static char FreePlaceholders(string text)
    {
        for (var first = '\uE000'; first < '\uF8E0'; first = (char)(first + 32))
        {
            if (text.AsSpan().IndexOfAnyInRange(first, (char)(first + 31)) < 0)
            {
                return first;
            }
        }

        throw new XmlException("The document holds the whole private use area.");
    }

    // The references of #x1-#x1F (but tab, line feed, carriage return) as placeholders; comments, CDATA sections and processing
    // instructions hold no reference
    private static string ControlReferencesToPlaceholders(string text, char placeholders)
    {
        if (!text.Contains("&#", StringComparison.Ordinal))
        {
            return text;
        }

        var sb = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            var skipTo = text.AsSpan(i).StartsWith("<!--") ? "-->" : text.AsSpan(i).StartsWith("<![CDATA[") ? "]]>" : text.AsSpan(i).StartsWith("<?") ? "?>" : null;
            if (skipTo != null)
            {
                var end = text.IndexOf(skipTo, i, StringComparison.Ordinal);
                end = end < 0 ? text.Length : end + skipTo.Length;
                sb.Append(text, i, end - i);
                i = end;
                continue;
            }

            if (text[i] == '&' && ControlReference().Match(text, i) is { Success: true } match && match.Index == i)
            {
                var hex = match.Groups[1].Success;
                var digits = hex ? match.Groups[1].Value : match.Groups[2].Value;
                if (int.TryParse(digits, hex ? System.Globalization.NumberStyles.HexNumber : System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var code)
                    && code is >= 1 and <= 0x1F and not 9 and not 10 and not 13)
                {
                    sb.Append((char)(placeholders + code));
                    i += match.Length;
                    continue;
                }
            }

            sb.Append(text[i]);
            i++;
        }

        return sb.ToString();
    }

    private static string LineEndsToXml10(string xml)
    {
        var version = Declaration().Match(xml).Groups[1];
        var sb = new StringBuilder(xml.Length);
        sb.Append(xml, 0, version.Index).Append("1.0");
        var line = 1;
        for (var i = version.Index + version.Length; i < xml.Length; i++)
        {
            var c = xml[i];
            switch (c)
            {
                case '\r':
                    // CR NEL is one line end, as CR LF
                    sb.Append('\n');
                    if (i + 1 < xml.Length && (xml[i + 1] == '\n' || xml[i + 1] == '\u0085'))
                    {
                        i++;
                    }

                    line++;
                    break;
                case '\n' or '\u0085' or '\u2028':
                    sb.Append('\n');
                    line++;
                    break;
                default:
                    if (IsRestricted(c))
                    {
                        throw new XmlException("The restricted character U+" + ((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture)
                            + " of XML 1.1 must be written as a character reference.", null, line, 0);
                    }

                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>Reads the text of a document of a stream, when the stream is of an XML 1.1 document.</summary>
    /// <param name="stream">The stream, read from its start.</param>
    /// <param name="bytes">The bytes of the stream, to read again when it is no XML 1.1 document.</param>
    /// <returns>The text of an XML 1.1 document, else <c>null</c>.</returns>
    public static string? ReadXml11(Stream stream, out byte[] bytes)
    {
        using (var buffer = new MemoryStream())
        {
            stream.CopyTo(buffer);
            bytes = buffer.ToArray();
        }

        return Decode(bytes, true);
    }

    /// <summary>Reads the text of a document of bytes, in the encoding of its byte order mark or its declaration (UTF-8 if neither).</summary>
    /// <param name="bytes">The bytes of the document.</param>
    /// <returns>The text, without a byte order mark.</returns>
    /// <exception cref="XmlException">The declared encoding is unknown.</exception>
    public static string DecodeAny(byte[] bytes) => Decode(bytes, false)!;

    /// <summary>Gets whether the first bytes of a document declare XML 1.1 (an unknown encoding counts as no).</summary>
    /// <param name="head">The first bytes (512 or all, if fewer).</param>
    /// <returns>Whether the document is XML 1.1.</returns>
    public static bool IsXml11Head(byte[] head)
    {
        try
        {
            return Decode(head, true) != null;
        }
        catch (XmlException)
        {
            // The reader reports the unknown encoding
            return false;
        }
    }

    private static string? Decode(byte[] bytes, bool onlyXml11)
    {
        // The declaration is ASCII in every encoding of a declared XML 1.1 document but UTF-16 and UTF-32, read by their byte order mark
        Encoding encoding;
        var start = 0;
        if (bytes.Length >= 2 && ((bytes[0] == 0xFE && bytes[1] == 0xFF) || (bytes[0] == 0xFF && bytes[1] == 0xFE)))
        {
            encoding = bytes[0] == 0xFE ? Encoding.BigEndianUnicode : Encoding.Unicode;
            start = 2;
        }
        else if (bytes.Length >= 4 && ((bytes[0] == 0x3C && bytes[1] == 0) || (bytes[0] == 0 && bytes[1] == 0x3C)))
        {
            // UTF-16 without a byte order mark, by its first character "<" (XML 1.0 appendix F)
            encoding = bytes[0] == 0 ? Encoding.BigEndianUnicode : Encoding.Unicode;
        }
        else
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                start = 3;
            }

            var head = Encoding.Latin1.GetString(bytes, start, Math.Min(bytes.Length - start, 512));
            var match = Declaration().Match(head);
            if (onlyXml11 && (!match.Success || match.Groups[1].Value != "1.1"))
            {
                return null;
            }

            var name = match.Groups[2].Success ? match.Groups[2].Value : "UTF-8";
            try
            {
                encoding = CodePagesEncodingProvider.Instance.GetEncoding(name) ?? Encoding.GetEncoding(name);
            }
            catch (ArgumentException ex)
            {
                throw new XmlException("Unknown encoding " + name + " of the XML declaration.", ex);
            }
        }

        var text = encoding.GetString(bytes, start, bytes.Length - start);
        return !onlyXml11 || IsXml11(text) ? text : null;
    }

    // Char of XML 1.1 that only a character reference may write: #x1-#x8, #xB-#xC, #xE-#x1F, #x7F-#x84, #x86-#x9F
    private static bool IsRestricted(char c) => c is (>= '\u0001' and <= '\u0008') or '\u000B' or '\u000C' or (>= '\u000E' and <= '\u001F')
        or (>= '\u007F' and <= '\u0084') or (>= '\u0086' and <= '\u009F');

    [GeneratedRegex("&#(?:x([0-9A-Fa-f]{1,8})|([0-9]{1,10}));")]
    private static partial System.Text.RegularExpressions.Regex ControlReference();

    [GeneratedRegex("""\A\uFEFF?<\?xml\s+version\s*=\s*["'](1\.[0-9]+)["'](?:\s+encoding\s*=\s*["']([A-Za-z][A-Za-z0-9._-]*)["'])?""")]
    private static partial System.Text.RegularExpressions.Regex Declaration();
}
