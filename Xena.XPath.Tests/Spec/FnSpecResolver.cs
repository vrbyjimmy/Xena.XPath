// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>rsResolver</c> (fn_resource_test.go): an
/// in-memory resource resolver serving fixed texts, documents and collections.
/// </summary>
sealed class FnSpecResolver : IResourceResolver
{
    private Dictionary<string, string> texts = new();
    private Dictionary<string, IXdmNode> docs = new();
    private Dictionary<string, List<IXdmNode>> colls = new();
    private readonly bool collections;

    internal FnSpecResolver(bool collections)
    {
        this.collections = collections;
    }

    internal FnSpecResolver()
        : this(true)
    {
    }

    /// <summary>
    /// Parse a document and give it a document and base URI (go-xslt's
    /// <c>rsDoc</c>).
    /// </summary>
    internal static IXdmNode Doc(string xml, string @base)
    {
        var ret = SpecTestHelper.Parse(xml);
        ret.DocumentUri = @base;
        ret.BaseUri = @base;
        return ret;
    }

    internal FnSpecResolver Text(string uri, string text)
    {
        this.texts[uri] = text;
        return this;
    }

    internal FnSpecResolver Doc(string uri, IXdmNode doc)
    {
        this.docs[uri] = doc;
        return this;
    }

    internal FnSpecResolver Coll(string uri, params IXdmNode[] docs)
    {
        this.colls[uri] = new(docs);
        return this;
    }

    public IXdmNode? ResolveDocument(ResourceUri uri)
    {
        return this.docs.GetValueOrDefault(uri.AbsoluteUri);
    }

    public string? ResolveText(ResourceUri uri, string? encoding)
    {
        return this.texts.GetValueOrDefault(uri.AbsoluteUri);
    }


    public IReadOnlyList<IXdmItem>? ResolveCollection(ResourceUri uri)
    {
        return this.collections ? colls.GetValueOrDefault(uri.AbsoluteUri) : null;
    }
}
