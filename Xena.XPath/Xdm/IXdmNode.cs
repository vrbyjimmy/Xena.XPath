// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>
/// A node of the XDM tree (phoxtrot IXdmNode): document, element, attribute, text, comment, processing instruction or namespace. Nodes are
/// made by the factories here or by <see cref="XdmTreeBuilder"/>; the implementation is <see cref="XdmNode"/>.
/// </summary>
public interface IXdmNode : IXdmItem
{
    /// <summary>Gets the kind of the node.</summary>
    XdmNodeKind Kind { get; }

    /// <summary>Gets a value indicating whether this is a document node.</summary>
    bool IsDocument => this.Kind == XdmNodeKind.Document;

    /// <summary>Gets a value indicating whether this is an element node.</summary>
    bool IsElement => this.Kind == XdmNodeKind.Element;

    /// <summary>Gets a value indicating whether this is an attribute node.</summary>
    bool IsAttribute => this.Kind == XdmNodeKind.Attribute;

    /// <summary>Gets a value indicating whether this is a text node.</summary>
    bool IsText => this.Kind == XdmNodeKind.Text;

    /// <summary>Gets the name of an element, attribute, processing instruction (its target) or namespace node with a prefix; else <c>null</c>.</summary>
    XdmQName? Name { get; }

    /// <summary>Gets the raw value of an attribute, text, comment, processing instruction or namespace node (its URI); <c>null</c> of the others.</summary>
    string? Value { get; }

    /// <summary>
    /// Gets or sets the schema type an element or attribute node was validated against, <c>null</c> if the node was not
    /// validated. Only elements and attributes accept a value other than <c>null</c>; a schema validator (such as
    /// Xena.Xsd) sets it.
    /// </summary>
    XdmSchemaType? SchemaType
    {
        get => null;

        set
        {
            if (value != null)
            {
                throw new InvalidOperationException("A " + this.Kind + " node has no schema type");
            }
        }
    }

    /// <summary>Gets the parent, <c>null</c> of a root.</summary>
    IXdmNode? Parent { get; }

    /// <summary>Gets the line of the node in its source, 0 if not known.</summary>
    int Line { get; }

    /// <summary>Gets the column of the node in its source, 0 if not known.</summary>
    int Column { get; }

    /// <summary>Gets or sets whether the node is an ID or a reference to one (elements and attributes only).</summary>
    XdmIdKind IdKind { get; set; }

    /// <summary>Gets or sets the type annotation, <c>null</c> for untyped.</summary>
    XdmQName? TypeAnnotation { get; set; }

    /// <summary>Gets or sets a value indicating whether the element is nilled.</summary>
    bool IsNilled { get; set; }

    /// <summary>Gets or sets the document URI (document nodes).</summary>
    string? DocumentUri { get; set; }

    /// <summary>Gets or sets the base URI set on this node itself, <c>null</c> if it has none of its own.</summary>
    string? BaseUri { get; set; }

    /// <summary>Gets or sets a value indicating whether the text is to be written without escaping.</summary>
    bool DisableOutputEscaping { get; set; }

    /// <summary>Gets the number of the children.</summary>
    int ChildCount { get; }

    /// <summary>Gets the number of the attributes.</summary>
    int AttributeCount { get; }

    /// <summary>Gets the declared namespaces of this node (prefix to URI, the empty URI an undeclaration), read only.</summary>
    IReadOnlyDictionary<string, string> DeclaredNamespaces { get; }

    /// <summary>Gets a value indicating whether this node declares a namespace.</summary>
    bool HasDeclaredNamespaces { get; }

    /// <summary>Gets the position of the node in document order within its tree (attributes after their element, namespace nodes not numbered).</summary>
    int Order { get; }

    /// <summary>Gets a value indicating whether the tree of this node is numbered in document order, so that reading the order writes nothing to it.
    /// Trees of <see cref="XdmParser"/> and <see cref="XdmTreeBuilder"/> are numbered as built; a structural change removes the numbering until
    /// <see cref="AssignDocumentOrder()"/> is called again. Always false for a namespace node.</summary>
    bool IsDocumentOrderAssigned => false;

    /// <summary>Gets the order of the last node of the subtree of this node.</summary>
    int EndOrder => this.Order;

    /// <summary>Gets the root of the tree of this node.</summary>
    IXdmNode Root { get; }

    /// <summary>Gets the document node of the tree, <c>null</c> if its root is no document.</summary>
    IXdmNode? OwnerDocument { get; }

    /// <summary>Gets the string value (XDM section 5.13).</summary>
    string StringValue { get; }

    /// <summary>Creates a document node.</summary>
    /// <returns>The node.</returns>
    static IXdmNode CreateDocument()
    {
        return new XdmDocumentNode();
    }

    /// <summary>Creates an element node.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateElement(XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return new XdmElementNode(name);
    }

    /// <summary>Creates an element node with its location.</summary>
    /// <param name="name">The name.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateElement(XdmQName name, int line, int column)
    {
        ArgumentNullException.ThrowIfNull(name);
        return line == 0 && column == 0 ? new XdmElementNode(name) : new XdmElementNode.Located(name, line, column);
    }

    /// <summary>Creates an attribute node.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateAttribute(XdmQName name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        return new XdmAttributeNode(name, value);
    }

    /// <summary>Creates an attribute node with its location.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateAttribute(XdmQName name, string value, int line, int column)
    {
        var node = (XdmAttributeNode)CreateAttribute(name, value);

        node.SetLocation(line, column);
        return node;
    }

    /// <summary>Creates a text node.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateText(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new XdmTextNode(value);
    }

    /// <summary>Creates a text node with its location.</summary>
    /// <param name="value">The text.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateText(string value, int line, int column)
    {
        var node = (XdmTextNode)CreateText(value);

        node.SetLocation(line, column);
        return node;
    }

    /// <summary>Creates a comment node.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateComment(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new XdmCommentNode(value);
    }

    /// <summary>Creates a processing instruction node.</summary>
    /// <param name="target">The target.</param>
    /// <param name="data">The data.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateProcessingInstruction(string target, string data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new XdmProcessingInstructionNode(new XdmQName(target), data);
    }

    /// <summary>Creates a namespace node without parent.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="namespaceUri">The URI.</param>
    /// <returns>The node.</returns>
    static IXdmNode CreateNamespace(string prefix, string namespaceUri)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(namespaceUri);
        return new XdmNamespaceNode(prefix, namespaceUri, 0);
    }

    /// <summary>Compares two nodes in document order; nodes of different trees in a stable order of their trees.</summary>
    /// <param name="left">The first node.</param>
    /// <param name="right">The second node.</param>
    /// <returns>Less than 0, 0 or more than 0.</returns>
    static int CompareDocumentOrder(IXdmNode left, IXdmNode right)
    {
        return XdmNode.CompareDocumentOrder((XdmNode)left, (XdmNode)right);
    }

    /// <summary>Sets the raw value of a node that has one.</summary>
    /// <param name="value">The value.</param>
    void SetValue(string value);

    /// <summary>Sets the location of the node in its source.</summary>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    void SetLocation(int line, int column);

    /// <summary>Adds an unparsed entity (document nodes only); the first declaration of a name wins.</summary>
    /// <param name="name">The name.</param>
    /// <param name="systemId">The system identifier.</param>
    /// <param name="publicId">The public identifier.</param>
    void AddUnparsedEntity(string name, string systemId, string? publicId);

    /// <summary>Gets an unparsed entity: its system and public identifier.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The identifiers, <c>null</c> if none.</returns>
    string?[]? GetUnparsedEntity(string name);

    /// <summary>Adds the name of a parsed entity (document nodes only).</summary>
    /// <param name="name">The name.</param>
    void AddParsedEntityName(string name);

    /// <summary>Gets the names of the parsed entities.</summary>
    /// <returns>A copy.</returns>
    List<string> GetAllParsedEntityNames();

    /// <summary>Gets the names of the unparsed entities.</summary>
    /// <returns>A copy.</returns>
    List<string> GetAllUnparsedEntityNames();

    /// <summary>Appends a child (document and element nodes only).</summary>
    /// <param name="child">The child, of no parent.</param>
    void AppendChild(IXdmNode child);

    /// <summary>Removes a child.</summary>
    /// <param name="child">The child.</param>
    void RemoveChild(IXdmNode child);

    /// <summary>Adds an attribute (element nodes only).</summary>
    /// <param name="attribute">The attribute, of no parent.</param>
    void AddAttribute(IXdmNode attribute);

    /// <summary>Adds attributes (element nodes only).</summary>
    /// <param name="attributes">The attributes, of no parent.</param>
    void AddAttributes(IXdmNode[] attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        foreach (var attribute in attributes)
        {
            this.AddAttribute(attribute);
        }
    }

    /// <summary>Declares a namespace on an element; the empty URI undeclares the prefix.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="namespaceUri">The URI.</param>
    void DeclareNamespace(string prefix, string namespaceUri);

    /// <summary>Declares namespaces of a map that other elements may share; it must not change afterwards.</summary>
    /// <param name="namespaces">The namespaces.</param>
    void DeclareSharedNamespaces(OrderedDictionary<string, string> namespaces);

    /// <summary>Gets a child.</summary>
    /// <param name="index">Its index.</param>
    /// <returns>The child.</returns>
    IXdmNode GetChildAtIndex(int index);

    /// <summary>Gets an attribute.</summary>
    /// <param name="index">Its index.</param>
    /// <returns>The attribute.</returns>
    IXdmNode GetAttributeAtIndex(int index);

    /// <summary>Gets the children.</summary>
    /// <returns>A copy.</returns>
    List<IXdmNode> GetAllChildren();

    /// <summary>Gets the attributes.</summary>
    /// <returns>A copy.</returns>
    List<IXdmNode> GetAllAttributes();

    /// <summary>Visits this node and its descendants in document order, without recursion.</summary>
    /// <param name="includeAttributes">Whether the attributes of each element are visited after it.</param>
    /// <param name="consumer">The visitor.</param>
    void ForEachDescendantOrSelf(bool includeAttributes, Action<IXdmNode> consumer);

    /// <summary>Gets an attribute by its expanded name.</summary>
    /// <param name="namespaceUri">The namespace URI; <c>null</c> is none.</param>
    /// <param name="localName">The local name.</param>
    /// <returns>The attribute, <c>null</c> if none.</returns>
    IXdmNode? GetAttribute(string? namespaceUri, string localName);

    /// <summary>Gets the declared namespaces of this node.</summary>
    /// <returns>A copy.</returns>
    OrderedDictionary<string, string> GetDeclaredNamespaces();

    /// <summary>Gets whether this node shares the very map of its declared namespaces with another.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>Whether it does.</returns>
    bool IsSharingDeclaredNamespaces(IXdmNode? other);

    /// <summary>Gets the URI this node itself declares for a prefix.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <returns>The URI, <c>null</c> if it declares none.</returns>
    string? GetDeclaredNamespaceUri(string prefix);

    /// <summary>Looks up the URI of a prefix in scope of this node.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <returns>The URI, <c>null</c> if the prefix is not bound.</returns>
    string? LookupNamespaceUri(string prefix);

    /// <summary>Gets the namespaces in scope (the <c>xml</c> prefix first).</summary>
    /// <returns>A new map.</returns>
    OrderedDictionary<string, string> GetInScopeNamespaces();

    /// <summary>Gets the namespace nodes of an element, made once.</summary>
    /// <returns>A copy of the list.</returns>
    List<IXdmNode> GetNamespaceNodes();

    /// <summary>Numbers the whole tree of this node in document order.</summary>
    void AssignDocumentOrder()
    {
        this.AssignDocumentOrder(null);
    }

    /// <summary>Numbers the whole tree of this node in document order, visiting each element.</summary>
    /// <param name="elementVisitor">The visitor of the elements, may be <c>null</c>.</param>
    void AssignDocumentOrder(Action<IXdmNode>? elementVisitor);
}
