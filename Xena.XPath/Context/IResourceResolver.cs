// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Context;

/// <summary>
/// Host hook that gives the XPath functions access to external resources
/// (<c>fn:doc</c>, <c>fn:collection</c>,
/// <c>fn:unparsed-text</c>, <c>fn:json-doc</c>,
/// <c>fn:uri-collection</c>), and the XSLT compiler access to stylesheet
/// modules (<c>ResolveStylesheetModule</c>). The default resolver
/// in DynamicContext resolves nothing. Every resource is named by a
/// ResourceUri: the URI the engine resolved, and the reference as
/// written with its base URI.
/// <para/>
/// Node locations: the documents a transformation or query reads
/// (<c>ResolveDocument</c>, <c>ResolveCollection</c>)
/// need none and should be parsed without (the default of XdmParser);
/// only stylesheet modules need them.
/// </summary>
public interface IResourceResolver
{
    /// <summary>Resolve and parse an XML document.</summary>
    IXdmNode? ResolveDocument(ResourceUri uri);

    /// <summary>
    /// Resolve a stylesheet module to compile: the target of
    /// <c>xsl:include</c> and <c>xsl:import</c>, a library package
    /// named by its location, and the <c>stylesheet-location</c> or
    /// <c>package-location</c> of <c>fn:transform</c>. Its elements,
    /// comments and processing instructions must carry the location the parser
    /// reports (the <c>recordLocations</c> parameter of <c>XdmParser.Parse</c>): the errors of the
    /// stylesheet report the line and column of its elements, and
    /// <c>xsl:try</c> tells the errors of global variables apart by them.
    /// Unlike for <c>ResolveDocument</c>, the same URI need not yield
    /// the same node.
    /// <para/>
    /// The default implementation calls <see cref="ResolveDocument"/>, which need not record
    /// locations. A resolver that serves stylesheet modules must override this method and parse the
    /// module with locations; otherwise errors in its modules have no line and column, and
    /// <c>xsl:try</c> may take an error of a template for one of a global
    /// variable.
    /// </summary>
    IXdmNode? ResolveStylesheetModule(ResourceUri uri)
    {
        return ResolveDocument(uri);
    }

    /// <summary>Resolve a text resource and decode it.</summary>
    /// <summary>
    /// Open a document for streamed processing (XSLT 3.0 section 19), with the parser settings <see cref="ResolveDocument"/> would
    /// use and without node locations (no streamed path reads them). The default implementation streams nothing, and the document is
    /// then read in full by <see cref="ResolveDocument"/>.
    /// </summary>
    /// <param name="uri">The URI of the document, without fragment identifier.</param>
    /// <param name="stripWhitespace">
    /// The element names whose whitespace-only text children are to be removed while reading (xsl:strip-space), or <c>null</c>;
    /// pass it to <see cref="XdmStreamReader.Open(Stream, string?, Func{XdmQName, bool}?, bool, bool)"/>.
    /// </param>
    /// <returns>The open reader (the caller disposes it), or <c>null</c> if this resolver does not stream the document.</returns>
    /// <exception cref="System.Xml.XmlException">
    /// The document cannot be read; an <see cref="XdmStreamUnsupportedException"/> means it is to be read in full instead.
    /// </exception>
    XdmStreamReader? OpenDocumentStream(ResourceUri uri, Func<XdmQName, bool>? stripWhitespace)
    {
        return null;
    }

    string? ResolveText(ResourceUri uri, string? encoding);

    /// <summary>
    /// Resolve a collection for <c>fn:collection</c>. The default
    /// implementation knows no collection.
    /// </summary>
    IReadOnlyList<IXdmItem>? ResolveCollection(ResourceUri uri)
    {
        return null;
    }

    /// <summary>
    /// Resolve a URI collection for <c>fn:uri-collection</c>. The default
    /// implementation returns the document URIs of the document nodes of
    /// <c>ResolveCollection</c>.
    /// </summary>
    IReadOnlyList<string>? ResolveUriCollection(ResourceUri uri)
    {
        var items = ResolveCollection(uri);
        if (items == null)
            return null;
        List<string> ret = new();
        foreach (var item in items)
            if (item is IXdmNode node && node.DocumentUri != null)
                ret.Add(node.DocumentUri);
        return ret;
    }
}
