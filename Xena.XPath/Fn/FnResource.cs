// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:doc, doc-available, unparsed-text, unparsed-text-lines,
/// unparsed-text-available, collection, uri-collection, environment-variable,
/// available-environment-variables. Resources are obtained through the
/// IResourceResolver of the dynamic context;
/// relative URIs are resolved against the static base URI. Documents, texts and
/// collections are cached per run, so the same URI yields the same result
/// within one evaluation (stability).
/// </summary>
public sealed class FnResource
{
    private const string RunCacheDoc = "fn:doc#";
    private const string RunCacheText = "fn:unparsed-text#";
    private const string RunCacheCollection = "fn:collection#";
    private const string RunCacheUriCollection = "fn:uri-collection#";

    private static readonly FnResource Instance = new FnResource();

    private FnResource()
    { }


    private static string? GetOptionalString(XdmSequence seq)
    {
        return seq.IsEmpty ? null : ((XdmAtomic)seq[0]).StringValue;
    }

    /// <summary>Resolve a reference against the static base URI.</summary>
    private static string Resolve(DynamicContext ctx, string href, string invalidCode, string unavailableCode)
    {
        if (!FnUri.IsValidUriReference(href))
            throw XPathException.Of(invalidCode, "'" + href + "' is not a valid URI");
        if (FnUri.IsAbsoluteUri(href))
            return FnUri.ResolveUri(href, href);
        var @base = ctx.StaticContext.BaseUri;
        if (@base == null || !FnUri.IsAbsoluteUri(@base) || FnUri.HasFragment(@base))
            throw XPathException.Of(unavailableCode, "The relative URI '" + href + "' cannot be resolved without a static base URI");
        return FnUri.ResolveUri(href, @base);
    }

    /// <summary>
    /// The common part of <c>fn:doc</c> and <c>fn:doc-available</c>
    /// (F&amp;O 3.1 sections 14.6.1 and 14.6.2): resolve the reference against
    /// the static base URI and return the document the resource resolver delivers
    /// for it. A document is cached in the run cache under its absolute URI, so
    /// the same URI gives the same node within a run; failures are not cached.
    /// </summary>
    private static IXdmNode Doc(DynamicContext ctx, string href)
    {
        var uri = Resolve(ctx, href, "FODC0005", "FODC0002");
        var cache = ctx.RunCache;
        var key = RunCacheDoc + uri;
        if (cache.GetValueOrDefault(key) is IXdmNode cached)
            return cached;
        var doc = ctx.ResourceResolver
            .ResolveDocument(ResourceUri.Of(uri, href, ctx.StaticContext.BaseUri));
        if (doc == null)
            throw XPathException.Of("FODC0002", "The document '" + uri + "' cannot be retrieved");
        cache[key] = doc;
        return doc;
    }

    private static bool IsEncodingName(string s)
    {
        // XML EncName: [A-Za-z] ([A-Za-z0-9._] | '-')*
        if (s.Length == 0)
            return false;
        for (var i = 0; i < s.Length; ++i)
        {
            var c = s[i];
            var letter = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
            if (!letter && (i == 0 || !((c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-')))
                return false;
        }
        return true;
    }

    private static bool IsSupportedEncoding(string s)
    {
        if (!IsEncodingName(s))
            return false;
        try
        {
            return System.Text.Encoding.GetEncoding(s) != null;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsXmlChar(int c)
    {
        return c == 0x9 ||
            c == 0xA ||
            c == 0xD ||
            (c >= 0x20 && c <= 0xD7FF) ||
            (c >= 0xE000 && c <= 0xFFFD) ||
            (c >= 0x10000 && c <= 0x10FFFF);
    }

    private static bool HasOnlyXmlChars(string s)
    {
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            int codePoint = c;
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1]))
                    return false;
                codePoint = char.ConvertToUtf32(c, s[i + 1]);
                i += 2;
            }
            else
            {
                if (char.IsLowSurrogate(c))
                    return false;
                i++;
            }
            if (!IsXmlChar(codePoint))
                return false;
        }
        return true;
    }

    /// <summary>The common part of the unparsed-text functions.</summary>
    private static string UnparsedText(DynamicContext ctx, string href, string? encoding)
    {
        if (encoding != null && !IsSupportedEncoding(encoding))
            throw XPathException.Of("FOUT1190", "The encoding '" + encoding + "' is not supported");
        var uri = Resolve(ctx, href, "FOUT1170", "FOUT1170");
        if (FnUri.HasFragment(uri))
            throw XPathException.Of("FOUT1170", "The URI '" + uri + "' contains a fragment identifier");
        var cache = ctx.RunCache;
        var key = RunCacheText + (encoding == null ? "" : encoding) + "#" + uri;
        if (cache.GetValueOrDefault(key) is string cached)
            return cached;
        var text = ctx.ResourceResolver
            .ResolveText(ResourceUri.Of(uri, href, ctx.StaticContext.BaseUri), encoding);
        if (text == null)
            throw XPathException.Of("FOUT1170", "The resource '" + uri + "' cannot be retrieved");
        if (!HasOnlyXmlChars(text))
            throw XPathException.Of("FOUT1190", "The resource '" + uri + "' contains characters not permitted in XML");
        cache[key] = text;
        return text;
    }

    /// <summary>
    /// <c>fn:unparsed-text-lines($href as xs:string?[, $encoding as
    /// xs:string]) as xs:string*</c> (F&amp;O 3.1 section 14.6.6): read the
    /// text like <c>fn:unparsed-text</c> and split it into lines at line
    /// feed, carriage return or carriage return plus line feed. A line terminator
    /// at the very end does not start another, empty line. An empty
    /// <c>$href</c> gives the empty sequence, but the encoding is still
    /// checked.
    /// </summary>
    private static XdmSequence UnparsedTextLines(DynamicContext ctx, List<XdmSequence> args)
    {
        var href = GetOptionalString(args[0]);
        var encoding = args.Count > 1 ? GetOptionalString(args[1]) : null;
        if (href == null)
        {
            if (encoding != null && !IsSupportedEncoding(encoding))
                throw XPathException.Of("FOUT1190", "The encoding '" + encoding + "' is not supported");
            return XdmSequence.Empty;
        }
        var text = UnparsedText(ctx, href, encoding);
        var builder = new XdmSequence.Builder();
        var start = 0;
        var i = 0;
        var len = text.Length;
        while (i < len)
        {
            var c = text[i];
            if (c == '\n' || c == '\r')
            {
                builder.Add(XdmAtomic.String(text[start..i]));
                if (c == '\r' && i + 1 < len && text[i + 1] == '\n')
                    i++;
                start = i + 1;
            }
            i++;
        }
        if (start < len)
            builder.Add(XdmAtomic.String(text[start..]));
        return builder.Build();
    }


    private static ResourceUri GetCollectionUri(DynamicContext ctx, List<XdmSequence> args)
    {
        var href = args.Count == 0 ? null : GetOptionalString(args[0]);
        if (href == null)
            return ResourceUri.Of("");
        return ResourceUri.Of(Resolve(ctx, href, "FODC0004", "FODC0002"), href, ctx.StaticContext.BaseUri);
    }

    /// <summary>
    /// <c>fn:collection([$arg as xs:string?]) as item()*</c> (F&amp;O 3.1
    /// section 14.6.3): the items the resource resolver delivers for the absolute
    /// collection URI, or for the default collection (empty string) if the
    /// argument is absent or empty. The result is cached per URI in the run
    /// cache.
    /// </summary>
    private static XdmSequence Collection(DynamicContext ctx, List<XdmSequence> args)
    {
        var uri = GetCollectionUri(ctx, args);
        var uriText = uri.AbsoluteUri;
        var cache = ctx.RunCache;
        var key = RunCacheCollection + uri;
        if (cache.GetValueOrDefault(key) is XdmSequence cached)
            return cached;
        var items = ctx.ResourceResolver.ResolveCollection(uri);
        if (items == null)
            throw XPathException.Of("FODC0002", uriText.Length == 0 ? "There is no default collection"
                : "The collection '" + uriText + "' cannot be retrieved");
        var ret = XdmSequence.Of(items);
        cache[key] = ret;
        return ret;
    }

    /// <summary>
    /// <c>fn:uri-collection([$arg as xs:string?]) as xs:anyURI*</c>
    /// (F&amp;O 3.1 section 14.6.4): the URIs the resource resolver delivers for
    /// the absolute collection URI, or for the default collection (empty string)
    /// if the argument is absent or empty. The result is cached per URI in the
    /// run cache.
    /// </summary>
    private static XdmSequence UriCollection(DynamicContext ctx, List<XdmSequence> args)
    {
        var uri = GetCollectionUri(ctx, args);
        var uriText = uri.AbsoluteUri;
        var cache = ctx.RunCache;
        var key = RunCacheUriCollection + uri;
        if (cache.GetValueOrDefault(key) is XdmSequence cached)
            return cached;
        var uris = ctx.ResourceResolver.ResolveUriCollection(uri);
        if (uris == null)
            throw XPathException.Of("FODC0002", uriText.Length == 0 ? "There is no default URI collection"
                : "The URI collection '" + uriText + "' cannot be retrieved");
        var builder = new XdmSequence.Builder();
        foreach (var s in uris)
            builder.Add(XdmAtomic.AnyUri(s));
        var ret = builder.Build();
        cache[key] = ret;
        return ret;
    }

    /// <summary>
    /// <c>fn:doc-available</c>: <c>true</c> if
    /// String) succeeds. A successfully loaded
    /// document stays in the run cache, so a following <c>fn:doc</c>
    /// returns the same node.
    /// </summary>
    private static bool IsDocAvailable(DynamicContext ctx, string? href)
    {
        if (href == null)
            return false;
        try
        {
            Doc(ctx, href);
            return true;
        }
        catch (XPathException)
        {
            return false;
        }
    }

    /// <summary>
    /// <c>fn:unparsed-text-available($href as xs:string?[, $encoding as
    /// xs:string]) as xs:boolean</c> (F&amp;O 3.1 section 14.6.7):
    /// <c>true</c> if the text can be read and decoded. A text that is read
    /// stays in the run cache.
    /// </summary>
    private static bool IsUnparsedTextAvailable(DynamicContext ctx, List<XdmSequence> args)
    {
        var href = GetOptionalString(args[0]);
        if (href == null)
            return false;
        try
        {
            UnparsedText(ctx, href, args.Count > 1 ? GetOptionalString(args[1]) : null);
            return true;
        }
        catch (XPathException)
        {
            return false;
        }
    }

    /// <summary>
    /// <c>fn:unparsed-text($href as xs:string?[, $encoding as xs:string]) as
    /// xs:string?</c> (F&amp;O 3.1 section 14.6.5). An empty
    /// <c>$href</c> gives the empty sequence, but the encoding is still
    /// checked.
    /// </summary>
    private static XdmSequence UnparsedTextCall(DynamicContext ctx, List<XdmSequence> args)
    {
        var href = GetOptionalString(args[0]);
        var encoding = args.Count > 1 ? GetOptionalString(args[1]) : null;
        if (href == null)
        {
            if (encoding != null && !IsSupportedEncoding(encoding))
                throw XPathException.Of("FOUT1190", "The encoding '" + encoding + "' is not supported");
            return XdmSequence.Empty;
        }
        return XdmSequence.Of(XdmAtomic.String(UnparsedText(ctx, href, encoding)));
    }

    /// <summary>
    /// Register the resource functions of F&amp;O 3.1 section 14.6:
    /// <c>fn:doc</c> (empty for an empty argument),
    /// <c>fn:doc-available</c>, <c>fn:unparsed-text</c>,
    /// <c>fn:unparsed-text-lines</c> and
    /// <c>fn:unparsed-text-available</c> (arity 1 and 2),
    /// <c>fn:collection</c> and <c>fn:uri-collection</c> (arity 0 and
    /// 1), <c>fn:environment-variable</c> and
    /// <c>fn:available-environment-variables</c>, which read the
    /// environment variables of the dynamic context (not necessarily those of the
    /// process).
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "doc", "(xs:string?) as document-node()?", (ctx, args) =>
        {
            var href = GetOptionalString(args[0]);
            return href == null ? XdmSequence.Empty : XdmSequence.Of(Doc(ctx, href));
        });
        lib.Register(ns, "doc-available", "(xs:string?) as xs:boolean", (ctx, args) => XdmSequence.Of(XdmAtomic.Bool(IsDocAvailable(ctx, GetOptionalString(args[0])))));
        lib.Register(ns, "unparsed-text", "(xs:string?) as xs:string?", FnResource.UnparsedTextCall);
        lib.Register(ns, "unparsed-text", "(xs:string?, xs:string) as xs:string?", FnResource.UnparsedTextCall);
        lib.Register(ns, "unparsed-text-lines", "(xs:string?) as xs:string*", FnResource.UnparsedTextLines);
        lib.Register(ns, "unparsed-text-lines", "(xs:string?, xs:string) as xs:string*", FnResource.UnparsedTextLines);
        lib.Register(ns, "unparsed-text-available", "(xs:string?) as xs:boolean", (ctx, args) => XdmSequence.Of(XdmAtomic.Bool(IsUnparsedTextAvailable(ctx, args))));
        lib.Register(ns, "unparsed-text-available", "(xs:string?, xs:string) as xs:boolean", (ctx, args) => XdmSequence.Of(XdmAtomic.Bool(IsUnparsedTextAvailable(ctx, args))));
        lib.Register(ns, "collection", "() as item()*", FnResource.Collection);
        lib.Register(ns, "collection", "(xs:string?) as item()*", FnResource.Collection);
        lib.Register(ns, "uri-collection", "() as xs:anyURI*", FnResource.UriCollection);
        lib.Register(ns, "uri-collection", "(xs:string?) as xs:anyURI*", FnResource.UriCollection);
        lib.Register(ns, "environment-variable", "(xs:string) as xs:string?", (ctx, args) =>
        {
            var value = ctx.EnvironmentVariables.GetValueOrDefault(((XdmAtomic)args[0][0]).StringValue);
            return value == null ? XdmSequence.Empty : XdmSequence.Of(XdmAtomic.String(value));
        });
        lib.Register(ns, "available-environment-variables", "() as xs:string*", (ctx, args) =>
        {
            var builder = new XdmSequence.Builder();
            foreach (var name in ctx.EnvironmentVariables.Keys)
                builder.Add(XdmAtomic.String(name));
            return builder.Build();
        });
    }
}
