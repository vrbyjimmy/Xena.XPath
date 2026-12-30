// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;

namespace Xena.XPath.Serialize;

/// <summary>
/// The character repertoire of the output encoding plus the character map and
/// Unicode normalisation step shared by all output methods. The serializer
/// produces a Java string; the encoding only decides which characters must be
/// written as character references (or JSON escapes).
/// </summary>
internal sealed class OutputCharset
{
    private readonly Encoding? encoder;
    private readonly NormalizationForm? normForm;
    private readonly SerializationParams @params;
    private readonly Dictionary<int, bool> encodable = [];

    /// <summary>The .NET encoding of the encoding parameter (Java's Encoding.forName).</summary>
    /// <exception cref="XPathException">SESU0007 if the encoding is not supported.</exception>
    internal static Encoding GetCharset(SerializationParams @params)
    {
        var encoding = @params.Encoding.Trim();
        try
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(encoding) ?? Encoding.GetEncoding(encoding);
        }
        catch (ArgumentException)
        {
            throw XPathException.Of("SESU0007", "Unsupported encoding '" + encoding + "'");
        }
    }

    /// <summary>
    /// Resolve the encoding and the normalisation form of the parameters. For
    /// UTF-8, every other "UTF-" charset and GB18030 no encoder is kept and
    /// every character counts as representable (see CanEncode).
    /// </summary>
    internal OutputCharset(SerializationParams @params)
    {
        this.@params = @params;
        var charset = GetCharset(@params);
        var canonical = charset.WebName.ToUpperInvariant();
        if (charset is UTF8Encoding || canonical.StartsWith("UTF-", StringComparison.Ordinal) || canonical.Equals("GB18030", StringComparison.Ordinal))
            this.encoder = null;
        else
            this.encoder = CodePagesEncodingProvider.Instance.GetEncoding(charset.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback)
                ?? Encoding.GetEncoding(charset.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);
        this.normForm = @params.NormalizationForm switch
        {
            "NFC" => NormalizationForm.FormC,
            "NFD" => NormalizationForm.FormD,
            "NFKC" => NormalizationForm.FormKC,
            "NFKD" => NormalizationForm.FormKD,
            "none" => null,
            _ => throw XPathException.Of("SESU0011", "Unsupported normalization-form '" + @params.NormalizationForm + "'"),
        };
    }

    internal bool CanEncode(int codePoint)
    {
        if (this.encoder == null || codePoint < 0x80)
            return true;
        if (this.encodable.TryGetValue(codePoint, out var known))
            return known;
        bool result;
        try
        {
            this.encoder.GetByteCount(JavaCharacter.ToString(codePoint));
            result = true;
        }
        catch (EncoderFallbackException)
        {
            result = false;
        }
        catch (ArgumentOutOfRangeException)
        {
            // A lone surrogate
            result = false;
        }

        this.encodable[codePoint] = result;
        return result;
    }

    internal bool CanEncodeAll()
    {
        return this.encoder == null;
    }

    /// <summary>
    /// Apply the Unicode normalisation of the normalization-form parameter
    /// (the Unicode normalisation phase, Serialization 3.1 section 4).
    /// </summary>
    internal string Normalize(string s)
    {
        if (this.normForm == null || s.Length == 0)
            return s;
        return JavaText.Normalize(s, this.normForm.Value);
    }


    internal string? GetMapping(int codePoint)
    {
        return this.@params.GetCharacterMapping(codePoint);
    }

    internal bool HasCharacterMap => this.@params.HasCharacterMap;

    /// <summary>Escapes a run of unmapped characters.</summary>
    internal delegate void IEscaper(StringBuilder sb, string run);

    /// <summary>
    /// Apply the character map: mapped characters are written verbatim, the runs
    /// between them are normalised and passed to the escaper.
    /// </summary>
    internal void MapAndEscape(StringBuilder sb, string s, IEscaper escaper)
    {
        if (!HasCharacterMap)
        {
            escaper(sb, Normalize(s));
            return;
        }
        var runStart = 0;
        var i = 0;
        while (i < s.Length)
        {
            var cp = s.CodePointAt(i);
            var len = Arith.CharCount(cp);
            var rep = GetMapping(cp);
            if (rep != null)
            {
                if (i > runStart)
                    escaper(sb, Normalize(s[runStart..i]));
                sb.Append(rep);
                runStart = i + len;
            }
            i += len;
        }
        if (runStart < s.Length)
            escaper(sb, Normalize(s[runStart..]));
    }
}
