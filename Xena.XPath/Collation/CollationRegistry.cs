// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;

namespace Xena.XPath.Collation;

/// <summary>
/// Resolves collation URIs: the Unicode codepoint collation, the HTML ASCII
/// case-insensitive collation, the case-blind collation of the QT3 test suite
/// catalogue and the UCA collation family with its parameters (F&amp;O 3.1
/// section 5.3).
/// </summary>
public sealed class CollationRegistry
{
    /// <summary>The URI of the Unicode codepoint collation.</summary>
    public const string CodepointUri = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    /// <summary>The URI of the HTML ASCII case-insensitive collation.</summary>
    public const string HtmlAsciiCaseInsensitiveUri = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
    /// <summary>The URI of the Unicode Collation Algorithm collation.</summary>
    public static readonly string UcaUri = UcaCollation.UcaUri;
    /// <summary>The case-blind collation the QT3 catalogue declares</summary>
    public const string Qt3CaseBlindUri = "http://www.w3.org/2010/09/qt-fots-catalog/collation/caseblind";

    /// <summary>Maximum number of UCA collations kept</summary>
    private const int CacheSize = 256;

    /// <summary>The Unicode codepoint collation.</summary>
    public static readonly ICollation Codepoint = new CodepointCollation();

    /// <summary>
    /// A collation that compares by code point after a case mapping
    /// (<c>Fold</c>); the collation key is the mapped string. Only the
    /// ASCII case-insensitive subclass matches substrings on the mapped strings,
    /// which is correct because its mapping keeps the string length (so offsets
    /// into the mapped string are offsets into the original). The full
    /// lower-casing of the case-blind collation can change the length (e.g.
    /// U+0130 becomes two chars), so it keeps the default substring matching of
    /// ICollation on the original strings.
    /// </summary>
    private abstract class AbstractFoldingCollation : ICollation
    {
        private readonly string uri;

        internal AbstractFoldingCollation(string uri)
        {
            this.uri = uri;
        }


        protected abstract string Fold(string s);

        public string Uri => this.uri;

        public int Compare(string left, string right)
        {
            return Codepoint.Compare(Fold(left), Fold(right));
        }

        public object GetCollationKey(string value)
        {
            return Fold(value);
        }

        public byte[] GetCollationKeyBytes(string value)
        {
            return CollationSupport.GetCodepointBytes(Fold(value));
        }
    }

    /// <summary>ASCII letters fold, nothing else (HTML ASCII case-insensitive).</summary>
    private sealed class AsciiCaseInsensitiveCollation : AbstractFoldingCollation, ICollation
    {
        internal AsciiCaseInsensitiveCollation(string uri)
            : base(uri)
        {
        }

        /// <summary>
        /// Map the ASCII upper-case letters A-Z to a-z and leave every other char
        /// unchanged, so the length is kept.
        /// </summary>
        internal static string AsciiFold(string s)
        {
            char[]? chars = null;
            for (var i = 0; i < s.Length; ++i)
            {
                var c = s[i];
                if (c >= 'A' && c <= 'Z')
                {
                    if (chars == null)
                        chars = s.ToCharArray();
                    chars[i] = (char)(c + ('a' - 'A'));
                }
            }
            return chars == null ? s : new string(chars);
        }


        protected override string Fold(string s)
        {
            return AsciiFold(s);
        }

        public int[]? FindSubstring(string value, string search)
        {
            return Codepoint.FindSubstring(AsciiFold(value), AsciiFold(search));
        }

        public bool StartsWith(string value, string prefix)
        {
            return AsciiFold(value).StartsWith(AsciiFold(prefix), StringComparison.Ordinal);
        }

        public bool EndsWith(string value, string suffix)
        {
            return AsciiFold(value).EndsWith(AsciiFold(suffix), StringComparison.Ordinal);
        }
    }

    /// <summary>Full lower-casing (the QT3 catalogue's case-blind collation).</summary>
    private sealed class CaseBlindCollation : AbstractFoldingCollation
    {
        internal CaseBlindCollation(string uri)
            : base(uri)
        {
        }


        protected override string Fold(string s)
        {
            return s.ToLowerInvariant();
        }
    }

    /// <summary>The HTML ASCII case-insensitive collation.</summary>
    public static readonly ICollation HtmlAsciiCaseInsensitive = new AsciiCaseInsensitiveCollation(HtmlAsciiCaseInsensitiveUri);

    private static readonly ICollation Qt3CaseBlind = new CaseBlindCollation(Qt3CaseBlindUri);

    // Lock-free reads; when full, about a quarter of the entries is dropped (not LRU)
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ICollation> UcaCache = new(StringComparer.Ordinal);

    private static readonly CollationRegistry Instance = new CollationRegistry();

    private CollationRegistry()
    { }

    /// <summary>Look up a collation by its absolute URI.</summary>
    public static ICollation? GetCollation(string uri)
    {
        try
        {
            return GetCollationOrThrow(uri);
        }
        catch (XPathException)
        {
            return null;
        }
    }

    /// <summary>
    /// Look up a collation by its absolute URI, compared literally: the
    /// codepoint, HTML ASCII case-insensitive and QT3 case-blind collations are
    /// shared constants; the UCA URI with or without query parameters creates a
    /// UCA collation. UCA collations are cached by their full URI (parameter
    /// order and spelling matter); when the cache holds more than 256 entries,
    /// arbitrary entries are dropped until three quarters are left.
    /// </summary>
    public static ICollation GetCollationOrThrow(string uri)
    {
        switch (uri)
        {
            case CodepointUri:
                return Codepoint;
            case HtmlAsciiCaseInsensitiveUri:
                return HtmlAsciiCaseInsensitive;
            case Qt3CaseBlindUri:
                return Qt3CaseBlind;
            default:
                break;
        }
        if (uri.Equals(UcaUri) || uri.StartsWith(UcaUri + "?", StringComparison.Ordinal))
        {
            // Created outside any lock (it initialises the JDK collators); a failed
            // creation throws and is not cached
            if (UcaCache.Count >= CacheSize)
            {
                UcaCache.Clear();
            }

            return UcaCache.GetOrAdd(uri, UcaCollation.Create);
        }
        throw XPathException.Of("FOCH0002", "Unsupported collation '" + uri + "'");
    }

    /// <summary>Resolve a possibly relative collation URI against a base URI.</summary>
    public static string ResolveUri(string uriText, string? baseUri)
    {
        if (baseUri == null || baseUri.Length == 0)
            return uriText;
        try
        {
            if (Uri.TryCreate(uriText, UriKind.Absolute, out _))
                return uriText;
            return new Uri(new Uri(baseUri), uriText).ToString();
        }
        catch (Exception ex) when (ex is UriFormatException || ex is ArgumentException)
        {
            return uriText;
        }
    }

    /// <summary>
    /// Resolve a collation URI as written in an XPath function call: relative
    /// URIs are resolved against the static base URI.
    /// </summary>
    public static ICollation ResolveCollation(string uri, string? baseUri)
    {
        if (CodepointUri.Equals(uri))
            return Codepoint;
        return GetCollationOrThrow(ResolveUri(uri, baseUri));
    }

    /// <summary>The Unicode codepoint collation.</summary>
    private sealed class CodepointCollation : ICollation
    {
        public string Uri => CodepointUri;

        /// <summary>
        /// Compare by Unicode code point (F&amp;O 3.1 section 5.3.2): the first
        /// differing code point decides, otherwise the shorter string (a prefix of
        /// the other) is less.
        /// </summary>
        public int Compare(string left, string right)
        {
            // String.compareTo compares UTF-16 units; codepoint order differs for
            // supplementary characters vs. U+E000..U+FFFF
            return Arith.CompareByCodePoint(left, right);
        }

        public object GetCollationKey(string value)
        {
            return value;
        }

        public int[]? FindSubstring(string value, string search)
        {
            var n = value.IndexOf(search, StringComparison.Ordinal);
            return n < 0 ? null : [n, n + search.Length];
        }

        public bool StartsWith(string value, string prefix)
        {
            return value.StartsWith(prefix, StringComparison.Ordinal);
        }

        public bool EndsWith(string value, string suffix)
        {
            return value.EndsWith(suffix, StringComparison.Ordinal);
        }
    }
}
