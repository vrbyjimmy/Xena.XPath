// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Context;

/// <summary>
/// The URI of a resource an IResourceResolver is asked for: the URI the
/// engine resolved, and the reference as written in the expression or
/// stylesheet with the base URI it was resolved against, for resolvers that
/// resolve references themselves (as JAXP's <c>URIResolver</c> does).
/// </summary>
public sealed record ResourceUri(string AbsoluteUri, string Href, string? BaseUri)
{
    /// <summary>Gets the absolute URI.</summary>
    public string AbsoluteUri { get; } = AbsoluteUri ?? throw new ArgumentNullException(nameof(AbsoluteUri));

    /// <summary>Gets the reference as written.</summary>
    public string Href { get; } = Href ?? throw new ArgumentNullException(nameof(Href));

    /// <summary>
    /// Create a resource URI for an absolute URI that was not resolved from a
    /// reference.
    /// </summary>
    public static ResourceUri Of(string absoluteUri)
    {
        return new ResourceUri(absoluteUri, absoluteUri, null);
    }

    /// <summary>Create a resource URI for a reference resolved against a base URI.</summary>
    public static ResourceUri Of(string absoluteUri, string href, string? baseUri)
    {
        return new ResourceUri(absoluteUri, href, baseUri == null || baseUri.Length == 0 ? null : baseUri);
    }
}
