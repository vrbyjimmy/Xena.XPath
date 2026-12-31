// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;

namespace Xena.XPath.Xdm;

/// <summary>
/// The XML declaration of a document before System.Xml reads it, as phoxtrot XmlDeclaration: the encoding name must match production 81
/// (EncName), and a version number of production 26 other than 1.0 and 1.1 (1.2, 1.10...) is read as 1.0 (XML 1.0 fifth edition,
/// section 2.8), which System.Xml refuses. The version is written over in place, its closing quote and spaces after it, so the line and
/// column of every node stay as in the document.
/// </summary>
internal static partial class XmlDeclarationText
{
    /// <summary>The characters within which an XML declaration must end.</summary>
    private const int MaxDeclarationLength = 512;

    private const string Version10 = "1.0";

    /// <summary>Checks the declaration of a document of a string and presents its version 1.x as 1.0.</summary>
    /// <param name="xml">The text.</param>
    /// <returns>The text to read.</returns>
    /// <exception cref="XmlException">The encoding name is no EncName.</exception>
    public static string Apply(string xml)
    {
        var start = xml.Length > 0 && xml[0] == '\uFEFF' ? 1 : 0;
        var head = xml.Substring(start, Math.Min(xml.Length - start, MaxDeclarationLength));
        var end = DeclarationEnd(head);
        if (end < 0)
        {
            return xml;
        }

        var range = VersionToReplace(head[..end]);
        if (range is null)
        {
            return xml;
        }

        var chars = xml.ToCharArray();
        ReplaceVersion(chars, start + range.Value.Start, start + range.Value.Quote);
        return new string(chars);
    }

    /// <summary>
    /// Checks the declaration of a document of bytes, in an encoding that writes the declaration as ASCII does or in UTF-16 (with or
    /// without byte order mark), and presents its version 1.x as 1.0. Other encodings (UCS-4, EBCDIC) are left to the reader.
    /// </summary>
    /// <param name="bytes">The bytes, changed in place.</param>
    /// <exception cref="XmlException">The encoding name is no EncName.</exception>
    public static void Apply(byte[] bytes)
    {
        var start = 0;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            start = 3;
        }
        else if (bytes.Length >= 2 && ((bytes[0] == 0xFE && bytes[1] == 0xFF) || (bytes[0] == 0xFF && bytes[1] == 0xFE)))
        {
            start = 2;
        }

        if (bytes.Length - start < 4)
        {
            return;
        }

        // The width of a code unit and the position of the ASCII byte in it, from "<?"
        int width;
        int ascii;
        if (bytes[start] == '<' && bytes[start + 1] == '?')
        {
            width = 1;
            ascii = 0;
        }
        else if (bytes[start] == 0 && bytes[start + 1] == '<' && bytes[start + 2] == 0 && bytes[start + 3] == '?')
        {
            width = 2;
            ascii = 1;
        }
        else if (bytes[start] == '<' && bytes[start + 1] == 0 && bytes[start + 2] == '?' && bytes[start + 3] == 0)
        {
            width = 2;
            ascii = 0;
        }
        else
        {
            return;
        }

        var units = Math.Min((bytes.Length - start) / width, MaxDeclarationLength);
        var sb = new StringBuilder(units);
        for (var i = 0; i < units; i++)
        {
            var pos = start + (i * width);
            var b = bytes[pos + ascii];

            // Only ASCII is looked at; the other byte of a UTF-16 code unit must be zero
            if (b is 0 or >= 0x80 || (width == 2 && bytes[pos + 1 - ascii] != 0))
            {
                break;
            }

            sb.Append((char)b);

            // The declaration ends with "?>"; a '>' inside a literal (a damaged encoding name) does not end it
            if (b == '>' && i > 0 && sb[i - 1] == '?')
            {
                break;
            }
        }

        var head = sb.ToString();
        var end = DeclarationEnd(head);
        if (end < 0)
        {
            return;
        }

        var range = VersionToReplace(head[..end]);
        if (range is null)
        {
            return;
        }

        var chars = head.ToCharArray(0, end);
        ReplaceVersion(chars, range.Value.Start, range.Value.Quote);
        for (var i = range.Value.Start; i <= range.Value.Quote; i++)
        {
            bytes[start + (i * width) + ascii] = (byte)chars[i];
        }
    }

    /// <summary>The index after the <c>?&gt;</c> that ends the XML declaration at the start of the text, else -1.</summary>
    private static int DeclarationEnd(string text)
    {
        if (text.Length < 6 || !text.StartsWith("<?xml", StringComparison.Ordinal) || text[5] is not (' ' or '\t' or '\r' or '\n'))
        {
            return -1;
        }

        var index = text.IndexOf("?>", 6, StringComparison.Ordinal);
        return index < 0 ? -1 : index + 2;
    }

    /// <summary>
    /// Checks the encoding name of a declaration and finds a version number to present as 1.0: its start and the index of its closing
    /// quote, <c>null</c> if there is none.
    /// </summary>
    private static (int Start, int Quote)? VersionToReplace(string declaration)
    {
        var version = VersionInfo().Match(declaration);

        // Any other form is the reader's error
        if (!version.Success)
        {
            return null;
        }

        var group = version.Groups[1].Success ? version.Groups[1] : version.Groups[2];
        var encoding = EncodingDecl().Match(declaration, version.Index + version.Length);
        if (encoding.Success)
        {
            var name = encoding.Groups[1].Success ? encoding.Groups[1].Value : encoding.Groups[2].Value;
            if (!EncName().IsMatch(name))
            {
                throw new XmlException("The encoding name '" + name + "' of the XML declaration is no EncName (XML 1.0 production 81)");
            }
        }

        if (group.Value is Version10 or "1.1" || !VersionNum().IsMatch(group.Value))
        {
            return null;
        }

        return (group.Index, group.Index + group.Length);
    }

    /// <summary>Writes 1.0, its closing quote and spaces over a version number and its closing quote.</summary>
    private static void ReplaceVersion(char[] chars, int start, int quoteIndex)
    {
        var quote = chars[quoteIndex];
        for (var i = start; i <= quoteIndex; i++)
        {
            var inValue = i - start;
            chars[i] = inValue < Version10.Length ? Version10[inValue] : inValue == Version10.Length ? quote : ' ';
        }
    }

    // The start of an XML declaration up to its version number (productions 23, 24, 25, 26)
    [System.Text.RegularExpressions.GeneratedRegex("""\G<\?xml[ \t\r\n]+version[ \t\r\n]*=[ \t\r\n]*(?:"([^"]*)"|'([^']*)')""")]
    private static partial System.Text.RegularExpressions.Regex VersionInfo();

    // The encoding declaration after the version (production 80)
    [System.Text.RegularExpressions.GeneratedRegex("""\G[ \t\r\n]+encoding[ \t\r\n]*=[ \t\r\n]*(?:"([^"]*)"|'([^']*)')""")]
    private static partial System.Text.RegularExpressions.Regex EncodingDecl();

    // Production 26, VersionNum
    [System.Text.RegularExpressions.GeneratedRegex(@"\A1\.[0-9]+\z")]
    private static partial System.Text.RegularExpressions.Regex VersionNum();

    // Production 81, EncName
    [System.Text.RegularExpressions.GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9._-]*\z")]
    private static partial System.Text.RegularExpressions.Regex EncName();
}
