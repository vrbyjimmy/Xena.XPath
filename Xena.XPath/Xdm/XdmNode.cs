// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>
/// The base of every node of the XDM tree (phoxtrot AbstractXdmNode): parent, document order and the details few nodes have (namespaces,
/// type annotation, location...) kept apart, so that a node of a big document stays small. Not thread-safe while built; read by many threads.
/// </summary>
public abstract class XdmNode : IXdmNode
{
    private static long treeCounter;

    private XdmNode? parent;
    private int order;
    private TreeStamp? tree;
    private Details? details;

    // Whether this node or a descendant holds namespace nodes made once: DropNamespaceNodes walks only these, so a tree built from the
    // leaves up (fn:json-to-xml) costs no walk of each subtree it appends
    private bool namespaceNodesBelow;

    /// <inheritdoc/>
    public abstract XdmNodeKind Kind { get; }

    /// <inheritdoc/>
    public virtual XdmQName? Name => null;

    /// <inheritdoc/>
    public virtual string? Value => null;

    /// <inheritdoc/>
    IXdmNode? IXdmNode.Parent => this.parent;

    /// <summary>Gets the parent, <c>null</c> of a root.</summary>
    public XdmNode? Parent => this.parent;

    /// <inheritdoc/>
    public virtual int Line => this.details?.Line ?? 0;

    /// <inheritdoc/>
    public virtual int Column => this.details?.Column ?? 0;

    /// <inheritdoc/>
    public virtual XdmIdKind IdKind
    {
        get => XdmIdKind.None;

        set
        {
            if (value != XdmIdKind.None)
            {
                throw new InvalidOperationException("A " + this.Kind + " node has no ID kind");
            }
        }
    }

    /// <inheritdoc/>
    public virtual XdmSchemaType? SchemaType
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

    /// <summary>
    /// Gets or sets the type annotation: the name of the <see cref="SchemaType"/> if there is one, otherwise the built-in
    /// annotation stored here, <c>null</c> if none was stored. Setting it is ignored for the getter while a schema type is set.
    /// </summary>
    public XdmQName? TypeAnnotation
    {
        get => this.SchemaType is { } schemaType ? schemaType.Name : this.details?.TypeAnnotation;

        set
        {
            if (value != null || this.details != null)
            {
                this.GetDetails().TypeAnnotation = value;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsNilled
    {
        get => this.details?.Nilled ?? false;

        set
        {
            if (value || this.details != null)
            {
                this.GetDetails().Nilled = value;
            }
        }
    }

    /// <inheritdoc/>
    public string? DocumentUri
    {
        get => this.details?.DocumentUri;

        set
        {
            if (value != null || this.details != null)
            {
                this.GetDetails().DocumentUri = value;
            }
        }
    }

    /// <inheritdoc/>
    public string? BaseUri
    {
        get => this.details?.BaseUri;

        set
        {
            if (value != null || this.details != null)
            {
                this.GetDetails().BaseUri = value;
            }
        }
    }

    /// <inheritdoc/>
    public bool DisableOutputEscaping
    {
        get => this.details?.DisableOutputEscaping ?? false;

        set
        {
            if (value || this.details != null)
            {
                this.GetDetails().DisableOutputEscaping = value;
            }
        }
    }

    /// <inheritdoc/>
    public virtual int ChildCount => 0;

    /// <inheritdoc/>
    public virtual int AttributeCount => 0;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> DeclaredNamespaces => this.Namespaces is { } namespaces ? new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(namespaces) : EmptyNamespaces.Map;

    /// <inheritdoc/>
    public bool HasDeclaredNamespaces => this.Namespaces is { Count: > 0 };

    /// <inheritdoc/>
    public int Order => this.order;

    /// <inheritdoc/>
    public bool IsDocumentOrderAssigned => this is not XdmNamespaceNode && this.tree != null;

    /// <inheritdoc/>
    public virtual int EndOrder => this.order;

    /// <inheritdoc/>
    IXdmNode IXdmNode.Root => this.Root;

    /// <summary>Gets the root of the tree of this node.</summary>
    public XdmNode Root
    {
        get
        {
            var node = this;

            while (node.parent != null)
            {
                node = node.parent;
            }

            return node;
        }
    }

    /// <inheritdoc/>
    public IXdmNode? OwnerDocument
    {
        get
        {
            var root = this.Root;

            return root.Kind == XdmNodeKind.Document ? root : null;
        }
    }

    /// <inheritdoc/>
    public abstract string StringValue { get; }

    /// <summary>Gets the tree stamp of the numbering of this node, <c>null</c> while not numbered.</summary>
    internal TreeStamp? Tree => this.tree;

    /// <summary>Gets the namespace nodes made once (elements).</summary>
    internal List<IXdmNode>? NamespaceNodes
    {
        get => this.details?.NamespaceNodes;

        set
        {
            if (value != null || this.details != null)
            {
                this.GetDetails().NamespaceNodes = value;
            }

            if (value != null)
            {
                for (var node = this; node != null && !node.namespaceNodesBelow; node = node.parent)
                {
                    node.namespaceNodesBelow = true;
                }
            }
        }
    }

    /// <summary>Gets or sets the ID kind kept in the details (elements and attributes).</summary>
    internal XdmIdKind StoredIdKind
    {
        get => this.details?.IdKind ?? XdmIdKind.None;

        set
        {
            if (value != XdmIdKind.None || this.details != null)
            {
                this.GetDetails().IdKind = value;
            }
        }
    }

    private OrderedDictionary<string, string>? Namespaces => this.details?.Namespaces;

    /// <inheritdoc/>
    public virtual void SetValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        throw new InvalidOperationException("A " + this.Kind + " node has no raw value");
    }

    /// <inheritdoc/>
    public virtual void SetLocation(int line, int column)
    {
        if (line != 0 || column != 0 || this.details != null)
        {
            var d = this.GetDetails();

            d.Line = line;
            d.Column = column;
        }
    }

    /// <inheritdoc/>
    public virtual void AddUnparsedEntity(string name, string systemId, string? publicId)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(systemId);
        throw new InvalidOperationException("Only a document node has unparsed entities");
    }

    /// <inheritdoc/>
    public virtual string?[]? GetUnparsedEntity(string name)
    {
        return null;
    }

    /// <inheritdoc/>
    public virtual void AddParsedEntityName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        throw new InvalidOperationException("Only a document node has entities");
    }

    /// <inheritdoc/>
    public virtual List<string> GetAllParsedEntityNames()
    {
        return [];
    }

    /// <inheritdoc/>
    public virtual List<string> GetAllUnparsedEntityNames()
    {
        return [];
    }

    /// <inheritdoc/>
    public virtual void AppendChild(IXdmNode child)
    {
        ArgumentNullException.ThrowIfNull(child);
        throw new InvalidOperationException("A " + this.Kind + " node cannot have children");
    }

    /// <inheritdoc/>
    public virtual void RemoveChild(IXdmNode child)
    {
        ArgumentNullException.ThrowIfNull(child);
        throw new ArgumentException("Not a child of this node", nameof(child));
    }

    /// <inheritdoc/>
    public virtual void AddAttribute(IXdmNode attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);
        throw new InvalidOperationException("Only an element can have attributes");
    }

    /// <inheritdoc/>
    public virtual void AddAttributes(IXdmNode[] attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        foreach (var attribute in attributes)
        {
            this.AddAttribute(attribute);
        }
    }

    /// <inheritdoc/>
    public virtual void DeclareNamespace(string prefix, string namespaceUri)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(namespaceUri);
        throw new InvalidOperationException("Only an element can declare namespaces");
    }

    /// <inheritdoc/>
    public virtual void DeclareSharedNamespaces(OrderedDictionary<string, string> namespaces)
    {
        ArgumentNullException.ThrowIfNull(namespaces);
        throw new InvalidOperationException("Only an element can declare namespaces");
    }

    /// <inheritdoc/>
    IXdmNode IXdmNode.GetChildAtIndex(int index) => this.GetChildAtIndex(index);

    /// <summary>Gets a child.</summary>
    /// <param name="index">Its index.</param>
    /// <returns>The child.</returns>
    public virtual XdmNode GetChildAtIndex(int index)
    {
        throw new ArgumentOutOfRangeException(nameof(index), "No children");
    }

    /// <inheritdoc/>
    IXdmNode IXdmNode.GetAttributeAtIndex(int index) => this.GetAttributeAtIndex(index);

    /// <summary>Gets an attribute.</summary>
    /// <param name="index">Its index.</param>
    /// <returns>The attribute.</returns>
    public virtual XdmNode GetAttributeAtIndex(int index)
    {
        throw new ArgumentOutOfRangeException(nameof(index), "No attributes");
    }

    /// <inheritdoc/>
    public virtual List<IXdmNode> GetAllChildren()
    {
        return [];
    }

    /// <inheritdoc/>
    public virtual List<IXdmNode> GetAllAttributes()
    {
        return [];
    }

    /// <inheritdoc/>
    public virtual IXdmNode? GetAttribute(string? namespaceUri, string localName)
    {
        return null;
    }

    /// <inheritdoc/>
    public OrderedDictionary<string, string> GetDeclaredNamespaces()
    {
        var namespaces = this.Namespaces;

        return namespaces == null ? [] : new OrderedDictionary<string, string>(namespaces);
    }

    /// <inheritdoc/>
    public bool IsSharingDeclaredNamespaces(IXdmNode? other)
    {
        var namespaces = this.Namespaces;

        return namespaces is { Count: > 0 } && other is XdmNode otherNode && ReferenceEquals(otherNode.Namespaces, namespaces);
    }

    /// <inheritdoc/>
    public string? GetDeclaredNamespaceUri(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);

        var namespaces = this.Namespaces;

        return namespaces != null && namespaces.TryGetValue(prefix, out var uri) ? uri : null;
    }

    /// <inheritdoc/>
    public string? LookupNamespaceUri(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);

        if (prefix == "xml")
        {
            return XdmConstants.NsXml;
        }

        for (var node = this; node != null; node = node.parent)
        {
            var namespaces = node.Namespaces;

            if (namespaces != null && namespaces.TryGetValue(prefix, out var uri))
            {
                return uri.Length == 0 ? null : uri;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public OrderedDictionary<string, string> GetInScopeNamespaces()
    {
        var path = new Deque<XdmNode>();

        for (var node = this; node != null; node = node.parent)
        {
            path.Push(node);
        }

        var result = new OrderedDictionary<string, string> { ["xml"] = XdmConstants.NsXml };

        foreach (var node in path)
        {
            var namespaces = node.Namespaces;

            if (namespaces == null)
            {
                continue;
            }

            foreach (var entry in namespaces)
            {
                if (entry.Value.Length == 0)
                {
                    result.Remove(entry.Key);
                }
                else
                {
                    result[entry.Key] = entry.Value;
                }
            }
        }

        return result;
    }

    /// <inheritdoc/>
    public virtual List<IXdmNode> GetNamespaceNodes()
    {
        return [];
    }

    /// <inheritdoc/>
    public void ForEachDescendantOrSelf(bool includeAttributes, Action<IXdmNode> consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        VisitWithAttributes(this, includeAttributes, consumer);

        if (this is not XdmParentNode self || self.ChildCount == 0)
        {
            return;
        }

        // the stack of the parents and of the index of the next child of each, without recursion
        var parents = new XdmParentNode?[16];
        var nextIndex = new int[16];

        parents[0] = self;

        var depth = 1;

        while (depth > 0)
        {
            var top = depth - 1;
            var parentNode = parents[top]!;
            var index = nextIndex[top];

            if (index >= parentNode.ChildCount)
            {
                parents[top] = null;
                depth = top;
                continue;
            }

            nextIndex[top] = index + 1;

            var child = parentNode.GetChildAtIndex(index);

            VisitWithAttributes(child, includeAttributes, consumer);

            if (child is XdmParentNode childParent && childParent.ChildCount > 0)
            {
                if (depth == parents.Length)
                {
                    Array.Resize(ref parents, depth * 2);
                    Array.Resize(ref nextIndex, depth * 2);
                }

                parents[depth] = childParent;
                nextIndex[depth] = 0;
                depth++;
            }
        }
    }

    /// <inheritdoc/>
    public void AssignDocumentOrder()
    {
        this.AssignDocumentOrder(null);
    }

    /// <inheritdoc/>
    public void AssignDocumentOrder(Action<IXdmNode>? elementVisitor)
    {
        var root = this.Root;
        var stamp = NewTree();

        if (IsFlatTree(root))
        {
            AssignFlatDocumentOrder(root, stamp, elementVisitor);
            return;
        }

        var number = 0;
        var stack = new Deque<XdmNode>();
        var open = new Deque<XdmParentNode>();

        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            // the subtrees left before this node end at the node numbered last
            while (open.Count > 0 && open.Peek() != current.parent)
            {
                open.Pop().SetEndOrder(number - 1);
            }

            if (elementVisitor != null && current.Kind == XdmNodeKind.Element)
            {
                elementVisitor(current);
            }

            current.tree = stamp;
            current.order = number++;

            for (var i = 0; i < current.AttributeCount; i++)
            {
                var attribute = current.GetAttributeAtIndex(i);

                attribute.tree = stamp;
                attribute.order = number++;
            }

            if (current is XdmParentNode parentNode)
            {
                open.Push(parentNode);

                for (var i = parentNode.ChildCount - 1; i >= 0; i--)
                {
                    stack.Push(parentNode.GetChildAtIndex(i));
                }
            }
        }

        while (open.Count > 0)
        {
            open.Pop().SetEndOrder(number - 1);
        }
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var name = this.Name;

        return this.Kind + (name != null ? " " + name : string.Empty);
    }

    /// <summary>Compares two nodes in document order (namespace nodes right after their element, in their order).</summary>
    /// <param name="left">The first node.</param>
    /// <param name="right">The second node.</param>
    /// <returns>Less than 0, 0 or more than 0.</returns>
    internal static int CompareDocumentOrder(XdmNode left, XdmNode right)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }

        var leftAnchor = left is XdmNamespaceNode && left.parent != null ? left.parent : left;
        var rightAnchor = right is XdmNamespaceNode && right.parent != null ? right.parent : right;

        if (leftAnchor.tree == null)
        {
            leftAnchor.AssignDocumentOrder();
        }

        if (rightAnchor.tree == null)
        {
            rightAnchor.AssignDocumentOrder();
        }

        if (!ReferenceEquals(leftAnchor.tree, rightAnchor.tree))
        {
            return leftAnchor.tree!.Sequence.CompareTo(rightAnchor.tree!.Sequence);
        }

        if (leftAnchor.order != rightAnchor.order)
        {
            return leftAnchor.order.CompareTo(rightAnchor.order);
        }

        var leftSub = !ReferenceEquals(leftAnchor, left) && left is XdmNamespaceNode leftNamespace ? 1 + leftNamespace.NamespaceIndex : 0;
        var rightSub = !ReferenceEquals(rightAnchor, right) && right is XdmNamespaceNode rightNamespace ? 1 + rightNamespace.NamespaceIndex : 0;

        return leftSub.CompareTo(rightSub);
    }

    /// <summary>Makes the stamp of a new numbering of a tree.</summary>
    /// <returns>The stamp, later than all before it.</returns>
    internal static TreeStamp NewTree()
    {
        return new TreeStamp(Interlocked.Increment(ref treeCounter));
    }

    /// <summary>Stamps the node with its tree and number (the tree builder numbers as it goes).</summary>
    /// <param name="stamp">The stamp.</param>
    /// <param name="number">The number.</param>
    internal void Stamp(TreeStamp stamp, int number)
    {
        this.tree = stamp;
        this.order = number;
    }

    /// <summary>Drops the namespace nodes made of this node and its descendants: their in-scope namespaces changed (a declaration, a new parent).</summary>
    internal void DropNamespaceNodes()
    {
        if (!this.namespaceNodesBelow)
        {
            return;
        }

        var stack = new Deque<XdmNode>();

        stack.Push(this);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            current.namespaceNodesBelow = false;

            if (current.details != null)
            {
                current.details.NamespaceNodes = null;
            }

            for (var i = 0; i < current.ChildCount; i++)
            {
                var child = current.GetChildAtIndex(i);

                if (child.namespaceNodesBelow)
                {
                    stack.Push(child);
                }
            }
        }
    }

    /// <summary>Drops the numbering of the whole tree of this node, after a change of it.</summary>
    internal void InvalidateOrder()
    {
        if (this.tree == null)
        {
            return;
        }

        var root = this.Root;
        var stack = new Deque<XdmNode>();

        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            current.tree = null;

            for (var i = 0; i < current.AttributeCount; i++)
            {
                current.GetAttributeAtIndex(i).tree = null;
            }

            for (var i = 0; i < current.ChildCount; i++)
            {
                stack.Push(current.GetChildAtIndex(i));
            }
        }

        if (root is XdmDocumentNode document)
        {
            document.DropNameIndex();
        }
    }

    /// <summary>Sets the parent.</summary>
    /// <param name="newParent">The parent.</param>
    internal void SetParent(XdmNode? newParent)
    {
        this.parent = newParent;
    }

    /// <summary>Declares a namespace, copying a shared map first.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="namespaceUri">The URI.</param>
    internal void DeclareNamespaceInternal(string prefix, string namespaceUri)
    {
        var d = this.GetDetails();

        if (d.Namespaces == null)
        {
            d.Namespaces = [];
        }
        else if (d.NamespacesShared)
        {
            d.Namespaces = new OrderedDictionary<string, string>(d.Namespaces);
            d.NamespacesShared = false;
        }

        d.Namespaces[prefix] = namespaceUri;
    }

    /// <summary>Takes a map of namespaces shared with other elements.</summary>
    /// <param name="namespaces">The map, not changed afterwards.</param>
    internal void ShareNamespaces(OrderedDictionary<string, string> namespaces)
    {
        var d = this.GetDetails();

        d.Namespaces = namespaces;
        d.NamespacesShared = true;
    }

    /// <summary>Gets the location kept in the details (the nodes that take theirs from the parent).</summary>
    /// <returns>The line.</returns>
    internal int OwnLine() => this.details?.Line ?? 0;

    /// <summary>Gets the location kept in the details (the nodes that take theirs from the parent).</summary>
    /// <returns>The column.</returns>
    internal int OwnColumn() => this.details?.Column ?? 0;

    private static void VisitWithAttributes(XdmNode node, bool includeAttributes, Action<IXdmNode> consumer)
    {
        consumer(node);

        if (includeAttributes)
        {
            for (var i = 0; i < node.AttributeCount; i++)
            {
                consumer(node.GetAttributeAtIndex(i));
            }
        }
    }

    private static bool IsFlatTree(XdmNode root)
    {
        if (root is XdmParentNode parentNode)
        {
            for (var i = 0; i < parentNode.ChildCount; i++)
            {
                if (parentNode.GetChildAtIndex(i) is XdmParentNode)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void AssignFlatDocumentOrder(XdmNode root, TreeStamp stamp, Action<IXdmNode>? elementVisitor)
    {
        if (elementVisitor != null && root.Kind == XdmNodeKind.Element)
        {
            elementVisitor(root);
        }

        var number = 0;

        root.tree = stamp;
        root.order = number++;

        for (var i = 0; i < root.AttributeCount; i++)
        {
            var attribute = root.GetAttributeAtIndex(i);

            attribute.tree = stamp;
            attribute.order = number++;
        }

        if (root is XdmParentNode parentNode)
        {
            for (var i = 0; i < parentNode.ChildCount; i++)
            {
                var child = parentNode.GetChildAtIndex(i);

                child.tree = stamp;
                child.order = number++;
            }

            parentNode.SetEndOrder(number - 1);
        }
    }

    private Details GetDetails()
    {
        return this.details ??= new Details();
    }

    /// <summary>The identity of one numbering of a tree: nodes of the same stamp are ordered by their numbers, trees by their stamps.</summary>
    internal sealed class TreeStamp
    {
        /// <summary>Initializes a new instance of the <see cref="TreeStamp"/> class.</summary>
        /// <param name="sequence">The sequence number.</param>
        internal TreeStamp(long sequence)
        {
            this.Sequence = sequence;
        }

        /// <summary>Gets the sequence number: the order of the trees.</summary>
        internal long Sequence { get; }
    }

    /// <summary>What few nodes have, kept apart.</summary>
    private sealed class Details
    {
        public OrderedDictionary<string, string>? Namespaces { get; set; }

        public bool NamespacesShared { get; set; }

        public XdmQName? TypeAnnotation { get; set; }

        public bool Nilled { get; set; }

        public string? DocumentUri { get; set; }

        public string? BaseUri { get; set; }

        public bool DisableOutputEscaping { get; set; }

        public int Line { get; set; }

        public int Column { get; set; }

        public XdmIdKind IdKind { get; set; }

        public List<IXdmNode>? NamespaceNodes { get; set; }
    }

    /// <summary>The empty map of namespaces.</summary>
    private static class EmptyNamespaces
    {
        public static readonly IReadOnlyDictionary<string, string> Map = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(new Dictionary<string, string>());
    }
}
