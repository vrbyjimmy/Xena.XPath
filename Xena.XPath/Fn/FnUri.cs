// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:resolve-uri, encode-for-uri, iri-to-uri,
/// escape-html-uri. URI references are resolved per RFC 3986 section 5.2 on the
/// raw strings: no case normalisation and no percent-encoding of spaces or
/// non-ASCII characters (the LEIRI characters F&amp;O allows).
/// </summary>
public sealed class FnUri
{
    /// <summary>
    /// A URI reference split into its five RFC 3986 components (appendix B). A
    /// <c>null</c> component is absent, which differs from an empty one.
    /// </summary>
    private sealed class UriRef
    {
        internal string? scheme;
        internal string? authority;
        internal string path = "";
        internal string? query;
        internal string? fragment;


        internal string AsString
        {
            get
            {
                var sb = new StringBuilder();
                if (this.scheme != null)
                    sb.Append(this.scheme).Append(':');
                if (this.authority != null)
                    sb.Append("//").Append(this.authority);
                sb.Append(this.path);
                if (this.query != null)
                    sb.Append('?').Append(this.query);
                if (this.fragment != null)
                    sb.Append('#').Append(this.fragment);
                return sb.ToString();
            }
        }
    }

    private static readonly char[] Hex = "0123456789ABCDEF".ToCharArray();

    private static readonly FnUri Instance = new FnUri();

    private FnUri()
    { }

    private static int IndexOfAny(string s, string chars, int from)
    {
        for (var i = from; i < s.Length; ++i)
            if (chars.IndexOf(s[i], StringComparison.Ordinal) >= 0)
                return i;
        return -1;
    }

    /// <summary>Split per the RFC 3986 appendix B regular expression, purely lexically.</summary>
    private static UriRef Split(string s)
    {
        var ret = new UriRef();
        var rest = s;
        var schemeEnd = IndexOfAny(rest, ":/?#", 0);
        if (schemeEnd > 0 && rest[schemeEnd] == ':')
        {
            ret.scheme = rest[0..schemeEnd];
            rest = rest[(schemeEnd + 1)..];
        }
        if (rest.StartsWith("//", StringComparison.Ordinal))
        {
            rest = rest[2..];
            var end = IndexOfAny(rest, "/?#", 0);
            if (end < 0)
                end = rest.Length;
            ret.authority = rest[0..end];
            rest = rest[end..];
        }
        var hash = rest.IndexOf('#');
        if (hash >= 0)
        {
            ret.fragment = rest[(hash + 1)..];
            rest = rest[0..hash];
        }
        var query = rest.IndexOf('?');
        if (query >= 0)
        {
            ret.query = rest[(query + 1)..];
            rest = rest[0..query];
        }
        ret.path = rest;
        return ret;
    }

    private static bool IsAsciiLetter(char c)
    {
        return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    }

    private static bool IsHexDigit(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
    }

    private static bool IsSchemeValid(string s)
    {
        if (s.Length == 0 || !IsAsciiLetter(s[0]))
            return false;
        for (var i = 1; i < s.Length; ++i)
        {
            var c = s[i];
            if (!IsAsciiLetter(c) && !(c >= '0' && c <= '9') && c != '+' && c != '-' && c != '.')
                return false;
        }
        return true;
    }

    private static bool HasValidEscapes(string? s)
    {
        if (s != null)
            for (var i = 0; i < s.Length; ++i)
                if (s[i] == '%')
                    if (i + 2 >= s.Length || !IsHexDigit(s[i + 1]) || !IsHexDigit(s[i + 2]))
                        return false;
        return true;
    }

    /// <summary>
    /// The RFC 3986 checks that make a reference invalid, without rejecting the
    /// LEIRI characters (spaces, non-ASCII) an implementation may accept.
    /// </summary>
    private static bool IsValid(UriRef @ref)
    {
        if (@ref.scheme != null)
        {
            if (!IsSchemeValid(@ref.scheme))
                return false;
        }
        else
        {
            // No colon in the first segment of a relative path
            var slash = @ref.path.IndexOf('/');
            var first = slash < 0 ? @ref.path : @ref.path[0..slash];
            if (first.IndexOf(':') >= 0)
                return false;
        }
        // "#" is not in the repertoire of a fragment
        if (@ref.fragment != null && @ref.fragment.IndexOf('#') >= 0)
            return false;
        return HasValidEscapes(@ref.authority) &&
            HasValidEscapes(@ref.path) &&
            HasValidEscapes(@ref.query) &&
            HasValidEscapes(@ref.fragment);
    }

    /// <summary>RFC 3986 section 5.2.4.</summary>
    private static string RemoveDotSegments(string path)
    {
        var @out = new List<string>();
        var @in = path;
        while (@in.Length != 0)
        {
            if (@in.StartsWith("../", StringComparison.Ordinal))
                @in = @in[3..];
            else
                if (@in.StartsWith("./", StringComparison.Ordinal))
                    @in = @in[2..];
                else
                    if (@in.StartsWith("/./", StringComparison.Ordinal))
                        @in = @in[2..];
                    else
                        if (@in.Equals("/."))
                            @in = "/";
                        else
                            if (@in.StartsWith("/../", StringComparison.Ordinal))
                            {
                                @in = @in[3..];
                                if (@out.Count != 0)
                                    @out.RemoveLast();
                            }
                            else
                                if (@in.Equals("/.."))
                                {
                                    @in = "/";
                                    if (@out.Count != 0)
                                        @out.RemoveLast();
                                }
                                else
                                    if (@in.Equals(".") || @in.Equals(".."))
                                        @in = "";
                                    else
                                    {
                                        // Move the first segment including its leading "/"
                                        var start = @in[0] == '/' ? 1 : 0;
                                        var end = @in.IndexOf('/', start);
                                        if (end < 0)
                                            end = @in.Length;
                                        @out.Add(@in[0..end]);
                                        @in = @in[end..];
                                    }
        }
        return string.Join("", @out);
    }

    /// <summary>Check if a string is a valid URI reference.</summary>
    public static bool IsValidUriReference(string s)
    {
        return IsValid(Split(s));
    }

    /// <summary>Check if a string is an absolute URI.</summary>
    public static bool IsAbsoluteUri(string s)
    {
        var @ref = Split(s);
        return @ref.scheme != null && IsValid(@ref);
    }

    /// <summary>Check if a URI reference has a fragment identifier.</summary>
    public static bool HasFragment(string s)
    {
        return Split(s).fragment != null;
    }

    /// <summary>
    /// Resolve a URI reference against a base URI per RFC 3986 section 5.2
    /// (strict), on the raw strings.
    /// </summary>
    public static string ResolveUri(string relative, string baseText)
    {
        var rel = Split(relative);
        if (!IsValid(rel))
            throw XPathException.Of("FORG0002", "Invalid relative URI reference '" + relative + "'");
        if (rel.scheme != null)
        {
            rel.path = RemoveDotSegments(rel.path);
            return rel.AsString;
        }
        var @base = Split(baseText);
        if (@base.scheme == null || @base.fragment != null || !IsValid(@base))
            throw XPathException.Of("FORG0002", "Invalid base URI '" + baseText + "'");
        var target = new UriRef();
        if (rel.authority != null)
        {
            target.authority = rel.authority;
            target.path = RemoveDotSegments(rel.path);
            target.query = rel.query;
        }
        else
        {
            if (rel.path.Length == 0)
            {
                target.path = @base.path;
                target.query = rel.query != null ? rel.query : @base.query;
            }
            else
            {
                if (rel.path.StartsWith("/", StringComparison.Ordinal))
                    target.path = RemoveDotSegments(rel.path);
                else
                {
                    // Merge (section 5.2.3)
                    string merged;
                    if (@base.authority != null && @base.path.Length == 0)
                        merged = "/" + rel.path;
                    else
                    {
                        var slash = @base.path.LastIndexOf('/');
                        merged = slash >= 0 ? @base.path[0..(slash + 1)] + rel.path : rel.path;
                    }
                    target.path = RemoveDotSegments(merged);
                }
                target.query = rel.query;
            }
            target.authority = @base.authority!;
        }
        target.scheme = @base.scheme;
        target.fragment = rel.fragment;
        return target.AsString;
    }

    /// <summary>
    /// Append a code point as the percent-encoded bytes of its UTF-8 form, with
    /// upper-case hex digits.
    /// </summary>
    private static void AppendEscaped(StringBuilder sb, int codePoint)
    {
        var bytes = Encoding.UTF8.GetBytes(JavaCharacter.ToString(codePoint));
        foreach (var b in bytes)
            sb.Append('%').Append(Hex[(b >> 4) & 0xf]).Append(Hex[b & 0xf]);
    }

    private static bool IsUnreserved(int c)
    {
        return (c >= 'A' && c <= 'Z') ||
            (c >= 'a' && c <= 'z') ||
            (c >= '0' && c <= '9') ||
            c == '-' ||
            c == '_' ||
            c == '.' ||
            c == '~';
    }

    /// <summary>Implement <c>fn:encode-for-uri</c>.</summary>
    public static string EncodeForUri(string s)
    {
        var sb = new StringBuilder(s.Length);
        Arith.IterateCodePoints(s, c =>
        {
            if (IsUnreserved(c))
                sb.Append((char)c);
            else
                AppendEscaped(sb, c);
        });
        return sb.ToString();
    }

    /// <summary>Implement <c>fn:iri-to-uri</c>.</summary>
    public static string IriToUri(string s)
    {
        var sb = new StringBuilder(s.Length);
        Arith.IterateCodePoints(s, c =>
        {
            if (c <= 0x20 || c >= 0x7f || "<>\"{}|\\^`".Contains((char)c))
                AppendEscaped(sb, c);
            else
                sb.Append((char)c);
        });
        return sb.ToString();
    }

    /// <summary>Implement <c>fn:escape-html-uri</c>.</summary>
    public static string EscapeHtmlUri(string s)
    {
        var sb = new StringBuilder(s.Length);
        Arith.IterateCodePoints(s, c =>
        {
            if (c >= 32 && c <= 126)
                sb.Append((char)c);
            else
                AppendEscaped(sb, c);
        });
        return sb.ToString();
    }


    private static string GetOptionalString(XdmSequence seq)
    {
        return seq.IsEmpty ? "" : ((XdmAtomic)seq[0]).StringValue;
    }

    /// <summary>
    /// <c>fn:resolve-uri($relative as xs:string?[, $base as xs:string]) as
    /// xs:anyURI?</c> (F&amp;O 3.1 section 6.1). Without <c>$base</c>
    /// the static base URI is used. An absolute <c>$relative</c> is
    /// returned with its dot segments removed, without looking at the base;
    /// otherwise it is resolved with String).
    /// </summary>
    private static XdmSequence ResolveUriImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var relative = GetOptionalString(args[0]);
        string? @base;
        if (args.Count > 1)
            @base = ((XdmAtomic)args[1][0]).StringValue;
        else
            @base = ctx.StaticContext.BaseUri;
        if (IsAbsoluteUri(relative))
            return XdmSequence.Of(XdmAtomic.AnyUri(ResolveUri(relative, relative)));
        if (@base == null)
        {
            if (!IsValidUriReference(relative))
                throw XPathException.Of("FORG0002", "Invalid relative URI reference '" + relative + "'");
            throw XPathException.Of("FONS0005", "The static base URI is absent");
        }
        return XdmSequence.Of(XdmAtomic.AnyUri(ResolveUri(relative, @base)));
    }

    /// <summary>
    /// Register <c>fn:resolve-uri</c> (arity 1 and 2),
    /// <c>fn:encode-for-uri</c>, <c>fn:iri-to-uri</c> and
    /// <c>fn:escape-html-uri</c> (F&amp;O 3.1 section 6). The last three
    /// return the zero-length string for an empty argument.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "resolve-uri", "(xs:string?) as xs:anyURI?", FnUri.ResolveUriImpl);
        lib.Register(ns, "resolve-uri", "(xs:string?, xs:string) as xs:anyURI?", FnUri.ResolveUriImpl);
        lib.Register(ns, "encode-for-uri", "(xs:string?) as xs:string", (ctx, args) => XdmSequence.Of(XdmAtomic.String(EncodeForUri(GetOptionalString(args[0])))));
        lib.Register(ns, "iri-to-uri", "(xs:string?) as xs:string", (ctx, args) => XdmSequence.Of(XdmAtomic.String(IriToUri(GetOptionalString(args[0])))));
        lib.Register(ns, "escape-html-uri", "(xs:string?) as xs:string", (ctx, args) => XdmSequence.Of(XdmAtomic.String(EscapeHtmlUri(GetOptionalString(args[0])))));
    }
}
