// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Xdm;

/// <summary>
/// Builds an XDM tree from the events of a parser (phoxtrot XdmTreeBuilder, there a SAX handler; here fed by <see cref="XdmParser"/>). It
/// numbers the nodes in document order as they come, joins adjacent text, shares the names and the short values that repeat, and keeps what
/// the document node can tell later: the depth of the deepest element and the namespaces of the attributes below the document element.
/// </summary>
public sealed class XdmTreeBuilder
{
    private const int MaxSharedIndent = 64;
    private const int MaxSharedValue = 32;
    private const int SharedValueSlots = 1024;

    private readonly List<string> pendingPrefixes = [];
    private readonly List<string> pendingUris = [];
    private readonly string?[] spaceIndents = new string?[MaxSharedIndent];
    private readonly string?[] tabIndents = new string?[MaxSharedIndent];
    private readonly Dictionary<(string Uri, string QName), XdmQName> names = [];
    private readonly Deque<string> systemIds = new();
    private readonly bool recordLocations;
    private readonly List<XdmNode> attributeBuffer = [];
    private string? text;
    private StringBuilder textBuilder = new();
    private string?[]? sharedValues;
    private Func<(int Line, int Column)>? locator;
    private XdmDocumentNode? document;
    private XdmParentNode? current;
    private XdmNode.TreeStamp? tree;
    private int order;
    private int depth;
    private int maxDepth;
    private HashSet<string> descendantAttributeNamespaces = [];
    private string? lastDescendantAttributeNamespace;

    /// <summary>Initializes a new instance of the <see cref="XdmTreeBuilder"/> class that keeps no locations.</summary>
    public XdmTreeBuilder()
        : this(false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="XdmTreeBuilder"/> class.</summary>
    /// <param name="recordLocations">Whether the elements, comments and processing instructions keep their line and column.</param>
    public XdmTreeBuilder(bool recordLocations)
    {
        this.recordLocations = recordLocations;
    }

    /// <summary>Gets the node the next one is appended to.</summary>
    public IXdmNode? CurrentNode => this.current;

    /// <summary>Gets the document built.</summary>
    public IXdmNode Document => this.document ?? throw new InvalidOperationException("No document was built yet");

    private bool IsLocated => this.recordLocations && this.locator != null;

    /// <summary>Normalises a tokenised value (an ID): no leading, trailing or double spaces.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The normalised value.</returns>
    public static string NormaliseTokenised(string value)
    {
        if (!value.Contains(' ', StringComparison.Ordinal))
        {
            return value;
        }

        var result = new StringBuilder(value.Length);
        var pendingSpace = false;

        foreach (var c in value)
        {
            if (c == ' ')
            {
                pendingSpace = result.Length > 0;
            }
            else
            {
                if (pendingSpace)
                {
                    result.Append(' ');
                }

                pendingSpace = false;
                result.Append(c);
            }
        }

        return result.ToString();
    }

    /// <summary>Sets where the parser reads, for the locations of the nodes.</summary>
    /// <param name="newLocator">The line and column of the parser now.</param>
    public void SetDocumentLocator(Func<(int Line, int Column)>? newLocator)
    {
        this.locator = newLocator;
    }

    /// <summary>Starts the document.</summary>
    /// <param name="documentUri">Its URI, may be <c>null</c>.</param>
    public void StartDocument(string? documentUri = null)
    {
        this.document = new XdmDocumentNode();
        this.current = this.document;
        this.document.DocumentUri = documentUri;
        this.tree = XdmNode.NewTree();
        this.order = 0;
        this.depth = 0;
        this.maxDepth = 0;
        this.descendantAttributeNamespaces = [];
        this.lastDescendantAttributeNamespace = null;
        this.document.Stamp(this.tree, this.order++);
        this.document.SetEndOrder(int.MaxValue);
    }

    /// <summary>Ends the document.</summary>
    public void EndDocument()
    {
        this.FlushText();

        var doc = this.document!;

        doc.TrimChildren();

        if (this.tree != null && ReferenceEquals(doc.Tree, this.tree))
        {
            doc.SetEndOrder(this.order - 1);
            doc.DropNameIndex();
            doc.SetMaxElementDepth(this.maxDepth);
            doc.SetDescendantAttributeNamespaces(this.descendantAttributeNamespaces);
        }
        else
        {
            doc.AssignDocumentOrder();
        }
    }

    /// <summary>Declares a namespace on the next element.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="uri">The URI, empty to undeclare.</param>
    public void StartPrefixMapping(string prefix, string uri)
    {
        this.pendingPrefixes.Add(prefix);
        this.pendingUris.Add(uri);
    }

    /// <summary>Starts an element.</summary>
    /// <param name="uri">Its namespace URI.</param>
    /// <param name="localName">Its local name.</param>
    /// <param name="qualifiedName">Its name as written.</param>
    /// <param name="attributes">Its attributes (no namespace declarations).</param>
    /// <param name="systemId">The system identifier of the entity it is in, <c>null</c> if that of the document.</param>
    public void StartElement(string uri, string localName, string qualifiedName, IReadOnlyList<XdmTreeBuilderAttribute> attributes, string? systemId = null)
    {
        this.FlushText();

        var name = this.GetName(uri, localName, qualifiedName);
        var located = this.IsLocated;
        var (line, column) = located ? this.locator!() : (0, 0);
        var element = located ? new XdmElementNode.Located(name, line, column) : new XdmElementNode(name);

        for (var i = 0; i < this.pendingPrefixes.Count; i++)
        {
            element.DeclareNamespace(this.pendingPrefixes[i], this.pendingUris[i]);
        }

        this.pendingPrefixes.Clear();
        this.pendingUris.Clear();

        var elementSystemId = this.ApplyEntityBase(element, systemId);

        foreach (var attribute in attributes)
        {
            if (attribute.QualifiedName == "xmlns" || attribute.QualifiedName.StartsWith("xmlns:", StringComparison.Ordinal))
            {
                continue;
            }

            var attributeName = this.GetName(attribute.Uri, attribute.LocalName, attribute.QualifiedName);
            var value = this.GetShared(attribute.Value);
            var idKind = attribute.IdKind;

            // xml:id is an ID whatever the DTD says (xml:id 1.0)
            if (idKind == XdmIdKind.None && attributeName.IsSameName(XdmConstants.NsXml, "id"))
            {
                idKind = XdmIdKind.Id;
            }

            var attributeValue = idKind == XdmIdKind.None ? value : NormaliseTokenised(value);

            if (this.depth > 0)
            {
                var attributeNamespace = attributeName.NamespaceUri;

                if (attributeNamespace.Length > 0 && attributeNamespace != this.lastDescendantAttributeNamespace)
                {
                    this.descendantAttributeNamespaces.Add(attributeNamespace);
                    this.lastDescendantAttributeNamespace = attributeNamespace;
                }
            }

            var attributeNode = new XdmAttributeNode(attributeName, attributeValue) { IdKind = idKind };

            this.attributeBuffer.Add(attributeNode);
        }

        if (this.attributeBuffer.Count > 0)
        {
            element.SetAttributes([.. this.attributeBuffer]);
            this.attributeBuffer.Clear();
        }

        this.Append(element);

        for (var i = 0; i < element.AttributeCount; i++)
        {
            this.StampNode(element.GetAttributeAtIndex(i));
        }

        element.SetEndOrder(int.MaxValue);
        this.current = element;
        this.systemIds.Push(elementSystemId ?? string.Empty);

        if (++this.depth > this.maxDepth)
        {
            this.maxDepth = this.depth;
        }
    }

    /// <summary>Ends the current element.</summary>
    public void EndElement()
    {
        this.FlushText();

        var element = this.current!;

        element.TrimChildren();
        element.SetEndOrder(this.order - 1);
        this.current = (XdmParentNode)element.Parent!;
        this.systemIds.Pop();
        this.depth--;
    }

    /// <summary>Adds text; adjacent text is joined into one node.</summary>
    /// <param name="value">The text.</param>
    public void Characters(string value)
    {
        if (value.Length == 0)
        {
            return;
        }

        if (this.text == null && this.textBuilder.Length == 0)
        {
            this.text = value.Length <= MaxSharedIndent && value[0] == '\n' ? this.GetText(value) : value;
        }
        else
        {
            if (this.text != null)
            {
                this.textBuilder.Append(this.text);
                this.text = null;
            }

            this.textBuilder.Append(value);
        }
    }

    /// <summary>Adds a processing instruction.</summary>
    /// <param name="target">The target.</param>
    /// <param name="data">The data.</param>
    /// <param name="systemId">The system identifier of the entity it is in, <c>null</c> if that of the document.</param>
    public void ProcessingInstruction(string target, string? data, string? systemId = null)
    {
        this.FlushText();

        var name = new XdmQName(target);
        var value = data ?? string.Empty;
        XdmProcessingInstructionNode node;

        if (this.IsLocated)
        {
            var (line, column) = this.locator!();

            node = new XdmProcessingInstructionNode.Located(name, value, line, column);
        }
        else
        {
            node = new XdmProcessingInstructionNode(name, value);
        }

        this.ApplyEntityBase(node, systemId);
        this.Append(node);
    }

    /// <summary>Adds a comment.</summary>
    /// <param name="value">The text.</param>
    public void Comment(string value)
    {
        this.FlushText();

        XdmCommentNode node;

        if (this.IsLocated)
        {
            var (line, column) = this.locator!();

            node = new XdmCommentNode.Located(value, line, column);
        }
        else
        {
            node = new XdmCommentNode(value);
        }

        this.Append(node);
    }

    /// <summary>Adds an unparsed entity of the DTD.</summary>
    /// <param name="name">The name.</param>
    /// <param name="publicId">The public identifier.</param>
    /// <param name="systemId">The system identifier.</param>
    public void UnparsedEntityDecl(string? name, string? publicId, string? systemId)
    {
        if (this.document != null && name != null && systemId != null)
        {
            this.document.AddUnparsedEntity(name, systemId, publicId);
        }
    }

    /// <summary>Adds a parsed entity of the DTD (parameter entities are not kept).</summary>
    /// <param name="name">The name.</param>
    public void EntityDecl(string? name)
    {
        if (this.document != null && name != null && !name.StartsWith('%'))
        {
            this.document.AddParsedEntityName(name);
        }
    }

    private static string GetPrefix(string qualifiedName)
    {
        var index = qualifiedName.IndexOf(':', StringComparison.Ordinal);

        return index < 0 ? string.Empty : qualifiedName[..index];
    }

    private void StampNode(XdmNode node)
    {
        if (this.tree != null)
        {
            // a change of the tree while it is built (a node appended by hand) ends the numbering on the way: the tree is numbered at the end
            if (ReferenceEquals(this.document!.Tree, this.tree))
            {
                node.Stamp(this.tree, this.order++);
            }
            else
            {
                this.tree = null;
            }
        }
    }

    private void Append(XdmNode node)
    {
        this.current!.AppendNumbered(node);
        this.StampNode(node);
    }

    private void FlushText()
    {
        string value;

        if (this.text != null)
        {
            value = this.text;
            this.text = null;
        }
        else if (this.textBuilder.Length > 0)
        {
            value = this.textBuilder.ToString();
            this.textBuilder = new StringBuilder();
        }
        else
        {
            return;
        }

        this.Append(new XdmTextNode(value));
    }

    private string GetShared(string value)
    {
        if (value.Length > MaxSharedValue)
        {
            return value;
        }

        var table = this.sharedValues ??= new string?[SharedValueSlots];
        var hash = StringComparer.Ordinal.GetHashCode(value);
        var slot = (hash ^ (int)((uint)hash >> 16)) & (SharedValueSlots - 1);
        var candidate = table[slot];

        if (value == candidate)
        {
            return candidate;
        }

        table[slot] = value;
        return value;
    }

    // the indentation of pretty printed documents (a line break and spaces or tabs) shared by all its text nodes
    private string GetText(string value)
    {
        var indent = value.Length > 1 ? value[1] : ' ';

        if (indent is ' ' or '\t')
        {
            var i = 1;

            while (i < value.Length && value[i] == indent)
            {
                i++;
            }

            if (i == value.Length)
            {
                var shared = indent == ' ' ? this.spaceIndents : this.tabIndents;

                return shared[value.Length - 1] ??= value;
            }
        }

        return value;
    }

    private string? ApplyEntityBase(XdmNode node, string? systemId)
    {
        var parentSystemId = this.systemIds.Count == 0 ? this.document!.DocumentUri : this.systemIds.Peek();

        if (systemId == null)
        {
            return parentSystemId;
        }

        if (systemId != parentSystemId)
        {
            node.BaseUri = systemId;
        }

        return systemId;
    }

    private XdmQName GetName(string uri, string localName, string qualifiedName)
    {
        if (!this.names.TryGetValue((uri, qualifiedName), out var name))
        {
            name = new XdmQName(uri, localName, GetPrefix(qualifiedName));
            this.names[(uri, qualifiedName)] = name;
        }

        return name;
    }
}
