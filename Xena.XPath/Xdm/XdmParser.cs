// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Runtime.ExceptionServices;
using System.Xml;
using System.Xml.Linq;

namespace Xena.XPath.Xdm;

/// <summary>
/// Parses XML into an XDM tree (in place of phoxtrot XdmParser, which has an XML parser of its own): System.Xml reads the document and
/// <see cref="XdmTreeBuilder"/> builds the tree. The internal DTD subset is read (its default attributes, its entities, at most 1,000,000
/// characters of them, and its ID, IDREF and IDREFS attributes for <c>fn:id</c> and <c>fn:idref</c>); nothing external is loaded.
/// </summary>
public static class XdmParser
{
    /// <summary>Parses a document of a string.</summary>
    /// <param name="xml">The XML.</param>
    /// <param name="recordLocations">Whether the nodes keep their line and column.</param>
    /// <param name="documentUri">The URI of the document, may be <c>null</c>.</param>
    /// <param name="entityResolver">
    /// Reads the external DTD subset and the external entities, their system IDs resolved against <paramref name="documentUri"/>;
    /// <c>null</c> (the default) reads nothing external.
    /// </param>
    /// <returns>The document node.</returns>
    public static IXdmNode Parse(string xml, bool recordLocations = false, string? documentUri = null, XmlResolver? entityResolver = null)
    {
        ArgumentNullException.ThrowIfNull(xml);

        xml = XmlDeclarationText.Apply(xml);
        try
        {
            return ParseText(xml, null, recordLocations, documentUri, entityResolver);
        }
        catch (XmlException ex) when (entityResolver == null && FifthEditionNames.Of(xml, out var mapped) is { } names)
        {
            // A name of XML 1.0 fifth edition the reader of System.Xml refuses: read again, its characters substituted. Not with a
            // resolver: what it loads (an external DTD subset or entity) is not substituted, and the substitutes in it would be restored.
            try
            {
                return ParseText(mapped, names, recordLocations, documentUri, null);
            }
            catch (XmlException)
            {
                // Another error: the one of the text as written, which does not show the substitutes
                ExceptionDispatchInfo.Throw(ex);
                throw;
            }
        }
    }

    /// <summary>Parses a document of a stream (which stays open).</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="recordLocations">Whether the nodes keep their line and column.</param>
    /// <param name="documentUri">The URI of the document, may be <c>null</c>.</param>
    /// <returns>The document node.</returns>
    public static IXdmNode Parse(Stream stream, bool recordLocations = false, string? documentUri = null)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (Xml11Text.ReadXml11(stream, out var bytes) is { } xml11)
        {
            return Parse(xml11, recordLocations, documentUri);
        }

        XmlDeclarationText.Apply(bytes);
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(bytes), ReaderSettings);

            return Parse(reader, recordLocations, documentUri);
        }
        catch (XmlException ex) when (FifthEditionNames.Of(Xml11Text.DecodeAny(bytes), out _) is not null)
        {
            // A name of XML 1.0 fifth edition the reader of System.Xml refuses: read as text, its characters substituted
            try
            {
                return Parse(Xml11Text.DecodeAny(bytes), recordLocations, documentUri);
            }
            catch (XmlException)
            {
                ExceptionDispatchInfo.Throw(ex);
                throw;
            }
        }
    }

    private static IXdmNode ParseText(string xml, FifthEditionNames? names, bool recordLocations, string? documentUri, XmlResolver? entityResolver)
    {
        if (Xml11Text.IsXml11(xml))
        {
            var xml10 = Xml11Text.ToXml10(xml, out var placeholders);
            return ParseXml11(xml10, placeholders, names, recordLocations, documentUri, entityResolver);
        }

        var settings = ReaderSettings;
        settings.XmlResolver = entityResolver;
        using var reader = XmlReader.Create(new StringReader(xml), settings, documentUri);
        if (names == null)
        {
            return Parse(reader, recordLocations, documentUri, entityResolver);
        }

        using var restoring = new RestoringXmlReader(reader, names);
        return Parse(restoring, recordLocations, documentUri, entityResolver);
    }

    /// <summary>Copies a document of LINQ to XML.</summary>
    /// <param name="document">The document.</param>
    /// <param name="documentUri">The URI of the document, may be <c>null</c>.</param>
    /// <returns>The document node.</returns>
    public static IXdmNode Parse(XDocument document, string? documentUri = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        using var reader = document.CreateReader();

        return Parse(reader, false, documentUri ?? (string.IsNullOrEmpty(document.BaseUri) ? null : document.BaseUri));
    }

    /// <summary>
    /// Builds the tree of what a reader reads: the whole document of a reader not read yet; of a reader already on a node, the element
    /// it is on (or the next one) with its content, as the document element.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="recordLocations">Whether the nodes keep their line and column (when the reader knows them).</param>
    /// <param name="documentUri">The URI of the document, may be <c>null</c>.</param>
    /// <returns>The document node.</returns>
    public static IXdmNode Parse(XmlReader reader, bool recordLocations = false, string? documentUri = null)
        => Parse(reader, recordLocations, documentUri, null);

    /// <summary>
    /// Builds the tree of what a reader reads, as <see cref="Parse(XmlReader, bool, string?)"/>, and reads the ID attribute types and
    /// unparsed entities that the external DTD subset declares through a resolver (XmlReader reports neither).
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="recordLocations">Whether the nodes keep their line and column (when the reader knows them).</param>
    /// <param name="documentUri">The URI of the document, may be <c>null</c>.</param>
    /// <param name="dtdResolver">
    /// The resolver of the external DTD subset (give the one the reader loads it with); <c>null</c> reads only the internal subset.
    /// </param>
    /// <returns>The document node.</returns>
    public static IXdmNode Parse(XmlReader reader, bool recordLocations, string? documentUri, XmlResolver? dtdResolver)
    {
        ArgumentNullException.ThrowIfNull(reader);

        if (reader.ReadState == ReadState.Interactive)
        {
            if (reader.MoveToContent() != XmlNodeType.Element)
            {
                throw new XmlException("The reader is on no element: " + reader.NodeType);
            }

            using var subtree = reader.ReadSubtree();

            return Parse(subtree, recordLocations, documentUri ?? (string.IsNullOrEmpty(reader.BaseURI) ? null : reader.BaseURI), dtdResolver);
        }

        return Build(reader, recordLocations, documentUri, null, dtdResolver);
    }

    /// <summary>
    /// Reads the XML 1.0 text <see cref="Xml11Text"/> made of an XML 1.1 document. Namespaces in XML 1.1 allow a prefix to be
    /// undeclared (<c>xmlns:p=""</c>), which the namespace-aware reader of System.Xml refuses: the reader reads the names as written
    /// and <see cref="Build"/> resolves them, by a <see cref="NamespaceScopes"/>. The reader takes the character references of the
    /// control characters XML 1.1 allows as their placeholders (<see cref="Xml11Text.Restore"/>) and is limited as
    /// <see cref="ReaderSettings"/>.
    /// </summary>
    private static IXdmNode ParseXml11(string xml10, char placeholders, FifthEditionNames? names, bool recordLocations, string? documentUri, XmlResolver? entityResolver)
    {
        using var text = new XmlTextReader(documentUri ?? string.Empty, new StringReader(xml10))
        {
            Namespaces = false,
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = entityResolver,
            EntityHandling = EntityHandling.ExpandEntities,
            Normalization = true,
            WhitespaceHandling = WhitespaceHandling.All,
        };
        var settings = ReaderSettings;
        settings.XmlResolver = entityResolver;
        using var reader = XmlReader.Create(text, settings);
        using var restoring = names == null ? null : new RestoringXmlReader(reader, names);

        return Build(restoring ?? reader, recordLocations, documentUri, new NamespaceScopes(placeholders, xml10.Length + MaxCharactersFromEntities), entityResolver);
    }

    /// <summary>
    /// The system identifier of the external entity the reader is in, <c>null</c> in the document entity (whose base URI is the one
    /// of the first node asked for).
    /// </summary>
    private static string? EntitySystemId(XmlReader reader, ref string? documentBase)
    {
        var baseUri = reader.BaseURI;
        documentBase ??= baseUri;
        return string.IsNullOrEmpty(baseUri) || baseUri == documentBase ? null : baseUri;
    }

    /// <summary>
    /// Reads the text of an external DTD subset in the encoding its byte order mark or text declaration names (UTF-8 without either, or
    /// for an encoding .NET does not know).
    /// </summary>
    private static string ReadExternalSubset(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        Encoding? encoding = null;
        if (!(bytes.Length >= 2 && ((bytes[0] == 0xFE && bytes[1] == 0xFF) || (bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF))))
        {
            var head = Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 200));
            var declaration = System.Text.RegularExpressions.Regex.Match(head, "^<\\?xml\\s[^>]*encoding\\s*=\\s*[\"']([A-Za-z][A-Za-z0-9._-]*)[\"']");
            if (declaration.Success)
            {
                try
                {
                    encoding = Encoding.GetEncoding(declaration.Groups[1].Value);
                }
                catch (ArgumentException)
                {
                    // not known to .NET: read as UTF-8
                }
            }
        }

        using var text = new StreamReader(new MemoryStream(bytes), encoding ?? Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return text.ReadToEnd();
    }

    /// <summary>The declarations of the DTD the reader is on: its internal subset and, with a resolver, its external subset.</summary>
    private static DtdAttributeTypes ReadDtd(XmlReader reader, string? documentUri, XmlResolver? dtdResolver)
    {
        var baseUri = string.IsNullOrEmpty(reader.BaseURI) ? documentUri : reader.BaseURI;
        var systemId = reader.GetAttribute("SYSTEM");
        string? external = null;
        string? externalUri = null;
        if (dtdResolver != null && !string.IsNullOrEmpty(systemId))
        {
            try
            {
                var uri = dtdResolver.ResolveUri(string.IsNullOrEmpty(baseUri) ? null : new Uri(baseUri, UriKind.RelativeOrAbsolute), systemId);
                if (dtdResolver.GetEntity(uri, null, typeof(Stream)) is Stream stream)
                {
                    using (stream)
                    {
                        external = ReadExternalSubset(stream);
                    }

                    externalUri = uri.IsAbsoluteUri ? uri.AbsoluteUri : uri.OriginalString;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException or UriFormatException or System.Net.WebException or NotSupportedException)
            {
                // the reader itself reports an external subset it can not read
            }
        }

        return DtdAttributeTypes.Parse(reader.Value, baseUri, external, externalUri);
    }

    private static IXdmNode Build(XmlReader reader, bool recordLocations, string? documentUri, NamespaceScopes? scopes, XmlResolver? dtdResolver)
    {
        var builder = new XdmTreeBuilder(recordLocations);

        if (reader is IXmlLineInfo lineInfo && lineInfo.HasLineInfo())
        {
            builder.SetDocumentLocator(() => (lineInfo.LineNumber, lineInfo.LinePosition));
        }

        builder.StartDocument(documentUri ?? (string.IsNullOrEmpty(reader.BaseURI) ? null : reader.BaseURI));

        var attributes = new List<XdmTreeBuilderAttribute>();
        var dtd = DtdAttributeTypes.Parse(null);

        // the base URI of the document entity: a node whose reader reports another one is in an external entity (its base URI)
        string? documentBase = null;

        // for each open element whether the DTD declares element content: its whitespace is element content whitespace, no text
        var elementContent = new Stack<bool>();

        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when scopes != null:
                    if (!reader.IsEmptyElement)
                    {
                        elementContent.Push(dtd.IsElementContent(reader.Name));
                    }

                    BuildElementOfNames(reader, builder, scopes, attributes, dtd, EntitySystemId(reader, ref documentBase));
                    break;

                case XmlNodeType.Element:
                    var empty = reader.IsEmptyElement;
                    var uri = reader.NamespaceURI;
                    var localName = reader.LocalName;
                    var qualifiedName = reader.Name;

                    attributes.Clear();

                    if (reader.MoveToFirstAttribute())
                    {
                        do
                        {
                            if (reader.NamespaceURI == XdmConstants.NsXmlns)
                            {
                                builder.StartPrefixMapping(reader.Prefix.Length == 0 ? string.Empty : reader.LocalName, reader.Value);
                            }
                            else
                            {
                                var idKind = dtd.IsEmpty ? XdmIdKind.None : dtd.GetKind(qualifiedName, reader.Name);
                                attributes.Add(new XdmTreeBuilderAttribute(reader.NamespaceURI, reader.LocalName, reader.Name, reader.Value, idKind));
                            }
                        }
                        while (reader.MoveToNextAttribute());

                        reader.MoveToElement();
                    }

                    builder.StartElement(uri, localName, qualifiedName, attributes, EntitySystemId(reader, ref documentBase));

                    if (empty)
                    {
                        builder.EndElement();
                    }
                    else
                    {
                        elementContent.Push(dtd.IsElementContent(qualifiedName));
                    }

                    break;

                case XmlNodeType.EndElement:
                    elementContent.TryPop(out _);
                    scopes?.Pop();
                    builder.EndElement();
                    break;

                case XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when reader.Depth == 0:
                    // whitespace outside the document element is no node (XDM: a document has no text children of it)
                    break;

                case XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when elementContent.TryPeek(out var inElementContent) && inElementContent:
                    // element content whitespace (an element the DTD declares with element content) is no text node (XDM 3.1 section 6.7.3)
                    break;

                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    builder.Characters(scopes == null ? reader.Value : scopes.Restore(reader.Value));
                    break;

                case XmlNodeType.DocumentType:
                    dtd = ReadDtd(reader, documentUri, dtdResolver);
                    foreach (var entity in dtd.UnparsedEntities)
                    {
                        builder.UnparsedEntityDecl(entity.Name, entity.PublicId, entity.SystemId);
                    }

                    break;

                case XmlNodeType.EntityReference:
                    // Only a reader of the caller that does not expand entities itself stops on one
                    if (!reader.CanResolveEntity)
                        throw new XmlException("The entity '" + reader.Name + "' is not expanded by the reader");
                    reader.ResolveEntity();
                    break;

                case XmlNodeType.Comment:
                    builder.Comment(reader.Value);
                    break;

                case XmlNodeType.ProcessingInstruction:
                    builder.ProcessingInstruction(reader.Name, reader.Value, EntitySystemId(reader, ref documentBase));
                    break;

                default:
                    break;
            }
        }

        builder.EndDocument();
        return builder.Document;
    }

    /// <summary>The most characters general entities may expand to.</summary>
    private const long MaxCharactersFromEntities = 1_000_000;

    /// <summary>
    /// Gets the settings of a reader of a string or stream (as the SAX parser of phoxtrot): the internal DTD subset is read, its
    /// default attributes are added and its general entities expanded, at most 1,000,000 characters of them (phoxtrot takes the JDK limit of 50,000,000); nothing external is loaded.
    /// </summary>
    private static XmlReaderSettings ReaderSettings => new()
    {
        DtdProcessing = DtdProcessing.Parse,
        XmlResolver = null,
        MaxCharactersFromEntities = MaxCharactersFromEntities,
        IgnoreWhitespace = false,
        IgnoreComments = false,
        IgnoreProcessingInstructions = false,
    };

    /// <summary>Builds an element of a reader that reads names as written, resolving them by the namespace declarations in scope.</summary>
    private static void BuildElementOfNames(XmlReader reader, XdmTreeBuilder builder, NamespaceScopes scopes, List<XdmTreeBuilderAttribute> attributes, DtdAttributeTypes dtd, string? entitySystemId)
    {
        var empty = reader.IsEmptyElement;
        var qualifiedName = reader.Name;
        scopes.Push();
        attributes.Clear();
        var written = new List<(string Name, string Value)>();
        if (reader.MoveToFirstAttribute())
        {
            do
            {
                var name = reader.Name;
                if (name == "xmlns" || name.StartsWith("xmlns:", StringComparison.Ordinal))
                {
                    var prefix = name.Length == 5 ? string.Empty : name[6..];
                    scopes.Declare(prefix, reader.Value);
                    builder.StartPrefixMapping(prefix, reader.Value);
                }
                else
                {
                    written.Add((name, scopes.Restore(reader.Value)));
                }
            }
            while (reader.MoveToNextAttribute());

            reader.MoveToElement();
        }

        var seen = new HashSet<(string, string)>();
        foreach (var (name, value) in written)
        {
            var (attributeUri, attributeLocal) = name.Contains(':', StringComparison.Ordinal) ? scopes.Resolve(name) : (string.Empty, name);
            if (!seen.Add((attributeUri, attributeLocal)))
            {
                throw new XmlException("The attribute {" + attributeUri + "}" + attributeLocal + " is written twice on " + qualifiedName);
            }

            var idKind = dtd.IsEmpty ? XdmIdKind.None : dtd.GetKind(qualifiedName, name);
            attributes.Add(new XdmTreeBuilderAttribute(attributeUri, attributeLocal, name, value, idKind));
        }

        var (uri, localName) = scopes.Resolve(qualifiedName);
        builder.StartElement(uri, localName, qualifiedName, attributes, entitySystemId);
        if (empty)
        {
            scopes.Pop();
            builder.EndElement();
        }
    }
}
