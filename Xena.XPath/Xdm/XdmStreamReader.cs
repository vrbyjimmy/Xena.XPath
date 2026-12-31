// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;

namespace Xena.XPath.Xdm;

/// <summary>
/// Reads a document as a stream of events (XSLT 3.0 section 19, streaming) and builds its tree only as far as it is read: every
/// node is attached to its parent and numbered in document order when it is read, and the caller detaches what it no longer needs
/// (<see cref="Drop"/>, <see cref="SkipSubtree"/>), so a large document needs only the memory of the part kept.
/// <para/>
/// The document node reports <see cref="XdmDocumentNode.IsStreamed"/>: it never answers a question about the whole document
/// (name indexes, maximum depth). An open element has the end order <see cref="int.MaxValue"/> until its end tag is read.
/// <para/>
/// The settings are those of <see cref="XdmParser"/>: the internal DTD subset is read (default attributes, ID attributes, element
/// content, entities); nothing external is read. A document that the reader can not stream is refused with an
/// <see cref="XdmStreamUnsupportedException"/> when it is opened, and is then to be read in full: XML 1.1, an external DTD subset
/// when the caller reads external entities, an external parsed entity, and a prolog the reader of System.Xml refuses (such as a
/// name of XML 1.0 fifth edition, which <see cref="XdmParser"/> reads; in the middle of the document such a name stays an error).
/// Not thread-safe.
/// </summary>
public sealed class XdmStreamReader : IDisposable
{
    /// <summary>The kinds of events.</summary>
    public enum Event
    {
        /// <summary>The start of an element (the element with its attributes and namespaces, without children yet).</summary>
        Enter,

        /// <summary>The end of an element (all its children read).</summary>
        Exit,

        /// <summary>A text, comment or processing instruction node.</summary>
        Leaf,

        /// <summary>The end of the document (the document node).</summary>
        End,
    }

    private sealed record QueuedEvent(Event Kind, XdmNode Node, int Depth);

    private const int MaxNodes = int.MaxValue - 1;
    private const int MaxDeclarationBytes = 512;

    private readonly XmlReader reader;
    private readonly IXmlLineInfo? lineInfo;
    private readonly Stream? ownedStream;
    private readonly bool readsExternalEntities;
    private readonly Func<XdmQName, bool>? stripWhitespace;
    private readonly bool recordLocations;
    private readonly XdmDocumentNode document;
    private readonly XdmNode.TreeStamp tree;
    private int order;

    // The open elements below the document node, innermost last
    private readonly List<XdmElementNode> spine = [];

    // xml:space="preserve" in effect, per open element
    private readonly List<bool> preserve = [];

    // For each open element whether the DTD declares element content: its whitespace is no text
    private readonly List<bool> elementContent = [];
    private readonly StringBuilder text = new();
    private readonly Queue<QueuedEvent> queue = new();
    private QueuedEvent? current;
    private bool ended;

    // The reader stands on a node not processed yet (after Skip)
    private bool positioned;
    private DtdAttributeTypes dtd = DtdAttributeTypes.Parse(null);

    // The nodes Drop took children from; bounded by the live spine
    private readonly HashSet<IXdmNode> incomplete = new(ReferenceEqualityComparer.Instance);

    /// <summary>Whether a node was dropped.</summary>
    private bool dropped;
    private readonly Dictionary<(string Uri, string QName), XdmQName> names = [];

    private XdmStreamReader(XmlReader reader, Stream? ownedStream, string? systemId, bool readsExternalEntities, Func<XdmQName, bool>? stripWhitespace, bool recordLocations)
    {
        this.reader = reader;
        this.lineInfo = reader as IXmlLineInfo;
        this.ownedStream = ownedStream;
        this.readsExternalEntities = readsExternalEntities;
        this.stripWhitespace = stripWhitespace;
        this.recordLocations = recordLocations && this.lineInfo != null && this.lineInfo.HasLineInfo();
        this.document = new XdmDocumentNode();
        this.document.SetStreamed(true);
        if (systemId != null)
        {
            this.document.DocumentUri = systemId;
        }

        this.tree = XdmNode.NewTree();
        this.document.Stamp(this.tree, this.order++);
        this.document.SetEndOrder(int.MaxValue);
    }

    /// <summary>Gets the document node: the root of the part of the tree read so far and not dropped.</summary>
    public IXdmNode Document => this.document;

    /// <summary>Gets whether the nodes keep their line and column.</summary>
    public bool IsRecordLocations => this.recordLocations;

    /// <summary>Gets the number of open elements (0 outside the document element).</summary>
    public int OpenDepth => this.spine.Count;

    /// <summary>Gets the node of the current event.</summary>
    /// <exception cref="InvalidOperationException"><see cref="Next"/> was not called.</exception>
    public IXdmNode Node => (this.current ?? throw new InvalidOperationException("Next() was not called")).Node;

    /// <summary>Gets the depth of the current event: 1 for the document element and its siblings, 0 for <see cref="Event.End"/>.</summary>
    /// <exception cref="InvalidOperationException"><see cref="Next"/> was not called.</exception>
    public int Depth => (this.current ?? throw new InvalidOperationException("Next() was not called")).Depth;

    /// <summary>
    /// Opens a document of a stream. The head of the stream is read at once: a document that is not streamed is refused here, never
    /// after the first event.
    /// </summary>
    /// <param name="stream">The bytes of the document.</param>
    /// <param name="systemId">The URI of the document, may be <c>null</c>.</param>
    /// <param name="stripWhitespace">
    /// The element names whose whitespace-only text children are removed while reading (xsl:strip-space), or <c>null</c>.
    /// </param>
    /// <param name="recordLocations">Whether elements, comments and processing instructions keep their line and column.</param>
    /// <param name="leaveOpen">Whether the stream stays open when the reader is disposed.</param>
    /// <returns>The reader, before its first event.</returns>
    /// <exception cref="XdmStreamUnsupportedException">The document is to be read in full instead.</exception>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public static XdmStreamReader Open(Stream stream, string? systemId = null, Func<XdmQName, bool>? stripWhitespace = null, bool recordLocations = false, bool leaveOpen = false)
    {
        return Open(stream, systemId, false, stripWhitespace, recordLocations, leaveOpen);
    }

    /// <summary>
    /// Opens a document of a stream, for a caller that would read its external DTD subset and external entities when it reads the
    /// document in full: a document with an external DTD subset is then refused, as the stream reader reads nothing external.
    /// </summary>
    /// <param name="stream">The bytes of the document.</param>
    /// <param name="systemId">The URI of the document, may be <c>null</c>.</param>
    /// <param name="readsExternalEntities">Whether the caller reads external entities when it reads the document in full.</param>
    /// <param name="stripWhitespace">The element names whose whitespace-only text children are removed, or <c>null</c>.</param>
    /// <param name="recordLocations">Whether elements, comments and processing instructions keep their line and column.</param>
    /// <param name="leaveOpen">Whether the stream stays open when the reader is disposed.</param>
    /// <returns>The reader, before its first event.</returns>
    /// <exception cref="XdmStreamUnsupportedException">The document is to be read in full instead; a seekable stream left open is back
    /// at its position of the call, any other stream has to be opened again for that.</exception>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public static XdmStreamReader Open(Stream stream, string? systemId, bool readsExternalEntities, Func<XdmQName, bool>? stripWhitespace, bool recordLocations, bool leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(stream);

        // A refused document of a stream left open goes back to where it started, so the caller can read it in full from there
        var start = leaveOpen && stream.CanSeek ? stream.Position : -1;
        try
        {
            return OpenImpl(stream, systemId, readsExternalEntities, stripWhitespace, recordLocations, leaveOpen);
        }
        catch (XdmStreamUnsupportedException) when (start >= 0)
        {
            stream.Position = start;
            throw;
        }
    }

    private static XdmStreamReader OpenImpl(Stream stream, string? systemId, bool readsExternalEntities, Func<XdmQName, bool>? stripWhitespace, bool recordLocations, bool leaveOpen)
    {
        Stream input;
        try
        {
            // The declaration (in the first 512 bytes): XML 1.1 is read in full, the encoding name is checked, and a version 1.x
            // other than 1.0 and 1.1 is presented as 1.0 (XML 1.0 section 2.8)
            var head = new byte[MaxDeclarationBytes];
            var length = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
            Array.Resize(ref head, length);
            if (Xml11Text.IsXml11Head(head))
            {
                throw new XdmStreamUnsupportedException("XML 1.1 documents are read in full");
            }

            XmlDeclarationText.Apply(head);
            input = new PrefixedStream(head, stream, leaveOpen);
        }
        catch (Exception) when (CloseOnFailure(stream, leaveOpen))
        {
            throw;
        }

        return Create(input, systemId, readsExternalEntities, stripWhitespace, recordLocations, input);
    }

    /// <summary>Opens a document of characters (its encoding declaration is not read).</summary>
    /// <param name="textReader">The characters of the document.</param>
    /// <param name="systemId">The URI of the document, may be <c>null</c>.</param>
    /// <param name="stripWhitespace">The element names whose whitespace-only text children are removed, or <c>null</c>.</param>
    /// <param name="recordLocations">Whether elements, comments and processing instructions keep their line and column.</param>
    /// <returns>The reader, before its first event (the text reader is disposed with it).</returns>
    /// <exception cref="XdmStreamUnsupportedException">The document is to be read in full instead.</exception>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public static XdmStreamReader Open(TextReader textReader, string? systemId = null, Func<XdmQName, bool>? stripWhitespace = null, bool recordLocations = false)
    {
        ArgumentNullException.ThrowIfNull(textReader);

        string head;
        try
        {
            var buffer = new char[MaxDeclarationBytes];
            var length = textReader.ReadBlock(buffer, 0, buffer.Length);
            head = new string(buffer, 0, length);
            if (Xml11Text.IsXml11(head.Length > 0 && head[0] == '\uFEFF' ? head[1..] : head))
            {
                throw new XdmStreamUnsupportedException("XML 1.1 documents are read in full");
            }

            head = XmlDeclarationText.Apply(head);
        }
        catch (Exception)
        {
            textReader.Dispose();
            throw;
        }

        return Create(new PrefixedTextReader(head, textReader), systemId, false, stripWhitespace, recordLocations, null);
    }

    /// <summary>Opens a document of a string.</summary>
    /// <param name="xml">The document.</param>
    /// <param name="systemId">The URI of the document, may be <c>null</c>.</param>
    /// <param name="stripWhitespace">The element names whose whitespace-only text children are removed, or <c>null</c>.</param>
    /// <param name="recordLocations">Whether elements, comments and processing instructions keep their line and column.</param>
    /// <returns>The reader, before its first event.</returns>
    /// <exception cref="XdmStreamUnsupportedException">The document is to be read in full instead.</exception>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public static XdmStreamReader OpenText(string xml, string? systemId = null, Func<XdmQName, bool>? stripWhitespace = null, bool recordLocations = false)
    {
        ArgumentNullException.ThrowIfNull(xml);
        return Open(new StringReader(xml), systemId, stripWhitespace, recordLocations);
    }

    /// <summary>Opens a document of a file.</summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="stripWhitespace">The element names whose whitespace-only text children are removed, or <c>null</c>.</param>
    /// <param name="recordLocations">Whether elements, comments and processing instructions keep their line and column.</param>
    /// <returns>The reader, before its first event (the file is closed with it); its document URI is the file URI.</returns>
    /// <exception cref="XdmStreamUnsupportedException">The document is to be read in full instead.</exception>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public static XdmStreamReader OpenFile(string path, Func<XdmQName, bool>? stripWhitespace = null, bool recordLocations = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        var full = Path.GetFullPath(path);
        return Open(File.OpenRead(full), new Uri(full).AbsoluteUri, stripWhitespace, recordLocations);
    }

    private static bool CloseOnFailure(Stream stream, bool leaveOpen)
    {
        if (!leaveOpen)
        {
            stream.Dispose();
        }

        return false;
    }

    private static XdmStreamReader Create(object input, string? systemId, bool readsExternalEntities, Func<XdmQName, bool>? stripWhitespace, bool recordLocations, Stream? owned)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = 1_000_000,
            IgnoreWhitespace = false,
            IgnoreComments = false,
            IgnoreProcessingInstructions = false,
            CloseInput = true,
        };

        XmlReader xmlReader;
        try
        {
            xmlReader = input is Stream s ? XmlReader.Create(s, settings, systemId) : XmlReader.Create((TextReader)input, settings, systemId);
        }
        catch (Exception)
        {
            (input as IDisposable)?.Dispose();
            throw;
        }

        var ret = new XdmStreamReader(xmlReader, owned, systemId, readsExternalEntities, stripWhitespace, recordLocations);
        try
        {
            // The prolog: up to the start of the document element, the last place a document can be refused
            ret.PumpProlog();
        }
        catch (Exception)
        {
            ret.Dispose();
            throw;
        }

        return ret;
    }

    private void PumpProlog()
    {
        try
        {
            while (!this.ended && (this.queue.Count == 0 || this.LastQueuedIsLeaf()))
            {
                this.Pump();
            }
        }
        catch (XmlException ex) when (ex is not XdmStreamUnsupportedException && this.spine.Count == 0 && !this.ended)
        {
            // Refused before the document element (such as a name of XML 1.0 fifth edition, which System.Xml does not know and the
            // parser reads in full): read in full, where a real error is reported
            throw new XdmStreamUnsupportedException("The prolog is read in full: " + ex.Message, ex);
        }
    }

    private bool LastQueuedIsLeaf()
    {
        QueuedEvent? last = null;
        foreach (var e in this.queue)
        {
            last = e;
        }

        return last!.Kind == Event.Leaf;
    }

    private void Stamp(XdmNode node)
    {
        if (this.order >= MaxNodes)
        {
            throw new XmlException("The streamed document has more than " + MaxNodes + " nodes");
        }

        node.Stamp(this.tree, this.order++);
    }

    private XdmParentNode Top => this.spine.Count == 0 ? this.document : this.spine[^1];

    private (int Line, int Column) Location => this.lineInfo != null ? (this.lineInfo.LineNumber, this.lineInfo.LinePosition) : (0, 0);

    private XdmQName GetName(string uri, string localName, string qualifiedName)
    {
        if (!this.names.TryGetValue((uri, qualifiedName), out var name))
        {
            var index = qualifiedName.IndexOf(':', StringComparison.Ordinal);
            name = new XdmQName(uri, localName, index < 0 ? string.Empty : qualifiedName[..index]);
            this.names[(uri, qualifiedName)] = name;
        }

        return name;
    }

    private static bool HasExternalSubset(XmlReader reader) => !string.IsNullOrEmpty(reader.GetAttribute("SYSTEM"));

    private void ReadDtd()
    {
        if (this.readsExternalEntities && HasExternalSubset(this.reader))
        {
            throw new XdmStreamUnsupportedException("The DOCTYPE names an external DTD subset");
        }

        var baseUri = string.IsNullOrEmpty(this.reader.BaseURI) ? this.document.DocumentUri : this.reader.BaseURI;
        this.dtd = DtdAttributeTypes.Parse(this.reader.Value, baseUri, null, null);
        if (this.dtd.ExternalParsedEntities.Count > 0)
        {
            throw new XdmStreamUnsupportedException("The DTD declares the external parsed entity '" + this.dtd.ExternalParsedEntities[0] + "'");
        }

        // The full parse reads its declarations, which this reader can not
        if (this.readsExternalEntities && this.dtd.ExternalParameterEntities.Count > 0)
        {
            throw new XdmStreamUnsupportedException("The DTD declares the external parameter entity '" + this.dtd.ExternalParameterEntities[0] + "'");
        }

        foreach (var entity in this.dtd.UnparsedEntities)
        {
            this.document.AddUnparsedEntity(entity.Name, entity.SystemId, entity.PublicId);
        }
    }

    private static bool IsWhitespace(string s)
    {
        // The empty string counts as whitespace too
        foreach (var c in s)
        {
            if (c is not (' ' or '\t' or '\r' or '\n'))
            {
                return false;
            }
        }

        return true;
    }

    private void FlushText()
    {
        if (this.text.Length == 0)
        {
            return;
        }

        var value = this.text.ToString();
        this.text.Clear();
        var parent = this.Top;

        // Character data outside the document element is whitespace (anything else is not well-formed) and not part of the tree
        if (ReferenceEquals(parent, this.document))
        {
            return;
        }

        if (this.stripWhitespace != null && !this.preserve[^1] && IsWhitespace(value) && this.stripWhitespace(parent.Name!))
        {
            return;
        }

        var node = new XdmTextNode(value);
        parent.AppendNumbered(node);
        this.Stamp(node);
        this.queue.Enqueue(new QueuedEvent(Event.Leaf, node, this.spine.Count + 1));
    }

    private void StartElement()
    {
        this.FlushText();
        var empty = this.reader.IsEmptyElement;
        var qualifiedName = this.reader.Name;
        var name = this.GetName(this.reader.NamespaceURI, this.reader.LocalName, qualifiedName);
        XdmElementNode element;
        if (this.recordLocations)
        {
            var (line, column) = this.Location;
            element = new XdmElementNode.Located(name, line, column);
        }
        else
        {
            element = new XdmElementNode(name);
        }

        List<XdmNode>? attributes = null;
        if (this.reader.MoveToFirstAttribute())
        {
            do
            {
                if (this.reader.NamespaceURI == XdmConstants.NsXmlns)
                {
                    element.DeclareNamespace(this.reader.Prefix.Length == 0 ? string.Empty : this.reader.LocalName, this.reader.Value);
                    continue;
                }

                var attributeName = this.GetName(this.reader.NamespaceURI, this.reader.LocalName, this.reader.Name);
                var value = this.reader.Value;
                var idKind = this.dtd.IsEmpty ? XdmIdKind.None : this.dtd.GetKind(qualifiedName, this.reader.Name);

                // xml:id is an ID whatever the DTD says (xml:id 1.0)
                if (idKind == XdmIdKind.None && attributeName.IsSameName(XdmConstants.NsXml, "id"))
                {
                    idKind = XdmIdKind.Id;
                }

                var attribute = new XdmAttributeNode(attributeName, idKind == XdmIdKind.None ? value : XdmTreeBuilder.NormaliseTokenised(value)) { IdKind = idKind };
                (attributes ??= []).Add(attribute);
            }
            while (this.reader.MoveToNextAttribute());

            this.reader.MoveToElement();
        }

        if (attributes != null)
        {
            element.SetAttributes([.. attributes]);
        }

        this.Top.AppendNumbered(element);
        this.Stamp(element);
        for (var i = 0; i < element.AttributeCount; i++)
        {
            this.Stamp((XdmNode)element.GetAttributeAtIndex(i));
        }

        element.SetEndOrder(int.MaxValue);
        var inherited = this.preserve.Count != 0 && this.preserve[^1];
        var keep = inherited;
        var space = element.GetAttribute(XdmConstants.NsXml, "space");
        if (space != null)
        {
            var s = (space.Value ?? string.Empty).Trim();
            if (s == "preserve")
            {
                keep = true;
            }
            else if (s == "default")
            {
                keep = false;
            }
        }

        this.spine.Add(element);
        this.preserve.Add(keep);
        this.elementContent.Add(this.dtd.IsElementContent(qualifiedName));
        this.queue.Enqueue(new QueuedEvent(Event.Enter, element, this.spine.Count));

        // An empty element tag gives its end at once
        if (empty)
        {
            this.PopElement();
        }
    }

    private void PopElement()
    {
        var depth = this.spine.Count;
        var element = this.spine[^1];
        this.spine.RemoveAt(this.spine.Count - 1);
        this.preserve.RemoveAt(this.preserve.Count - 1);
        this.elementContent.RemoveAt(this.elementContent.Count - 1);
        element.SetEndOrder(this.order - 1);
        this.queue.Enqueue(new QueuedEvent(Event.Exit, element, depth));
    }

    private void Leaf(XdmNode node)
    {
        this.FlushText();
        this.Top.AppendNumbered(node);
        this.Stamp(node);
        this.queue.Enqueue(new QueuedEvent(Event.Leaf, node, this.spine.Count + 1));
    }

    private void End()
    {
        this.FlushText();
        if (this.spine.Count != 0)
        {
            throw new XmlException("Unexpected end of document inside an element");
        }

        this.document.SetEndOrder(this.order - 1);
        this.ended = true;
        this.queue.Enqueue(new QueuedEvent(Event.End, this.document, 0));
    }

    private bool Advance()
    {
        if (this.positioned)
        {
            this.positioned = false;
            return !this.reader.EOF && this.reader.ReadState == ReadState.Interactive;
        }

        return this.reader.Read();
    }

    private void Pump()
    {
        var queued = this.queue.Count;
        while (this.queue.Count == queued)
        {
            if (!this.Advance())
            {
                this.End();
                return;
            }

            switch (this.reader.NodeType)
            {
                case XmlNodeType.DocumentType:
                    this.ReadDtd();
                    break;

                case XmlNodeType.Element:
                    this.StartElement();
                    break;

                case XmlNodeType.EndElement:
                    this.FlushText();
                    this.PopElement();
                    break;

                case XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when this.spine.Count == 0:
                    // Whitespace outside the document element is no node
                    break;

                case XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when this.elementContent[^1]:
                    // Element content whitespace (an element the DTD declares with element content) is no text (XDM 3.1 section 6.7.3)
                    break;

                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    this.text.Append(this.reader.Value);
                    break;

                case XmlNodeType.Comment:
                    if (this.recordLocations)
                    {
                        var (line, column) = this.Location;
                        this.Leaf(new XdmCommentNode.Located(this.reader.Value ?? string.Empty, line, column));
                    }
                    else
                    {
                        this.Leaf(new XdmCommentNode(this.reader.Value ?? string.Empty));
                    }

                    break;

                case XmlNodeType.ProcessingInstruction:
                {
                    var target = new XdmQName(this.reader.Name);
                    var data = this.reader.Value ?? string.Empty;
                    if (this.recordLocations)
                    {
                        var (line, column) = this.Location;
                        this.Leaf(new XdmProcessingInstructionNode.Located(target, data, line, column));
                    }
                    else
                    {
                        this.Leaf(new XdmProcessingInstructionNode(target, data));
                    }

                    break;
                }

                case XmlNodeType.EntityReference:
                    throw new XmlException("The entity '" + this.reader.Name + "' cannot be expanded");

                default:
                    break;
            }
        }
    }

    /// <summary>Reads the next event.</summary>
    /// <returns>Its kind; <see cref="Event.End"/> again and again at the end.</returns>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public Event Next()
    {
        if (this.queue.Count == 0)
        {
            if (this.ended)
            {
                return Event.End;
            }

            this.Pump();
        }

        this.current = this.queue.Dequeue();
        return this.current.Kind;
    }

    /// <summary>
    /// Detaches a node that was read from its parent, so that it and its subtree can be collected. The numbering of the other nodes
    /// stays; the parent counts as incomplete from then on (<see cref="IsIncomplete"/>).
    /// </summary>
    /// <param name="node">A node of this document; a node without parent is left as it is.</param>
    /// <exception cref="ArgumentException">The node is an open element.</exception>
    public void Drop(IXdmNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Parent is not XdmParentNode parent)
        {
            return;
        }

        if (node.Kind == XdmNodeKind.Element && node.EndOrder == int.MaxValue)
        {
            throw new ArgumentException("An open element cannot be dropped", nameof(node));
        }

        if (parent.DetachNumbered((XdmNode)node))
        {
            this.dropped = true;
            this.incomplete.Add(parent);
            // The incomplete nodes of the detached subtree go with it, else the set keeps it reachable
            if (this.incomplete.Count > 1)
            {
                var start = node.Order;
                var end = node.Kind == XdmNodeKind.Element ? node.EndOrder : start;
                this.incomplete.RemoveWhere(n => n.Order >= start && n.Order <= end);
            }
        }
    }

    /// <summary>
    /// Skips the content of the element whose <see cref="Event.Enter"/> was the last event, without building it, and drops the element.
    /// Its <see cref="Event.Exit"/> is not reported.
    /// </summary>
    /// <exception cref="InvalidOperationException">The last event was no <see cref="Event.Enter"/>.</exception>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public void SkipSubtree()
    {
        var entered = this.current;
        if (entered == null || entered.Kind != Event.Enter)
        {
            throw new InvalidOperationException("SkipSubtree() must directly follow the ENTER of an element");
        }

        // An empty element tag: its end is queued already
        if (this.queue.Count == 1 && this.queue.Peek() is { Kind: Event.Exit } exit && ReferenceEquals(exit.Node, entered.Node))
        {
            this.queue.Dequeue();
            this.current = null;
            this.Drop(entered.Node);
            return;
        }

        if (this.spine.Count == 0 || !ReferenceEquals(this.spine[^1], entered.Node) || this.queue.Count != 0)
        {
            throw new InvalidOperationException("SkipSubtree() must directly follow the ENTER of an element");
        }

        // The reader stands on the start tag of the element: Skip reads up to after its end tag (still checking well-formedness)
        this.reader.Skip();
        this.positioned = true;
        var element = this.spine[^1];
        this.spine.RemoveAt(this.spine.Count - 1);
        this.preserve.RemoveAt(this.preserve.Count - 1);
        this.elementContent.RemoveAt(this.elementContent.Count - 1);
        element.SetEndOrder(this.order - 1);
        this.current = null;
        this.Drop(element);
    }

    /// <summary>Gets whether children of a node were dropped.</summary>
    /// <param name="node">The node, may be <c>null</c>.</param>
    /// <returns>Whether it lost children by <see cref="Drop"/>.</returns>
    public bool IsIncomplete(IXdmNode? node) => node != null && this.incomplete.Contains(node);

    /// <summary>Reads the rest of the document and gives the complete tree, which no longer counts as streamed.</summary>
    /// <returns>The document node.</returns>
    /// <exception cref="InvalidOperationException">Nodes were dropped already.</exception>
    /// <exception cref="XmlException">The document is not well-formed.</exception>
    public IXdmNode ReadAll()
    {
        if (this.dropped)
        {
            throw new InvalidOperationException("Nodes were dropped already");
        }

        while (this.Next() != Event.End)
        {
            // Keep everything
        }

        this.document.SetStreamed(false);
        return this.document;
    }

    /// <summary>Closes the reader and the stream it owns.</summary>
    public void Dispose()
    {
        this.reader.Dispose();
        this.ownedStream?.Dispose();
    }

    /// <summary>A stream of bytes read ahead followed by the rest of another stream.</summary>
    private sealed class PrefixedStream(byte[] head, Stream rest, bool leaveOpen) : Stream
    {
        private int position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => this.Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (this.position < head.Length)
            {
                var n = Math.Min(buffer.Length, head.Length - this.position);
                head.AsSpan(this.position, n).CopyTo(buffer);
                this.position += n;
                return n;
            }

            return rest.Read(buffer);
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing && !leaveOpen)
            {
                rest.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>Characters read ahead followed by the rest of another reader.</summary>
    private sealed class PrefixedTextReader(string head, TextReader rest) : TextReader
    {
        private int position;

        public override int Peek() => this.position < head.Length ? head[this.position] : rest.Peek();

        public override int Read() => this.position < head.Length ? head[this.position++] : rest.Read();

        public override int Read(char[] buffer, int index, int count) => this.Read(buffer.AsSpan(index, count));

        public override int Read(Span<char> buffer)
        {
            if (this.position < head.Length)
            {
                var n = Math.Min(buffer.Length, head.Length - this.position);
                head.AsSpan(this.position, n).CopyTo(buffer);
                this.position += n;
                return n;
            }

            return rest.Read(buffer);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                rest.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
