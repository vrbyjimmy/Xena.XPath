// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>An element node (phoxtrot XdmElementNode): attributes, declared namespaces, children.</summary>
public class XdmElementNode : XdmParentNode
{
    private static readonly Lock NamespaceNodesLock = new();

    private readonly XdmQName name;
    private XdmNode[]? attributes;

    /// <summary>Initializes a new instance of the <see cref="XdmElementNode"/> class.</summary>
    /// <param name="name">The name.</param>
    internal XdmElementNode(XdmQName name)
    {
        this.name = name;
    }

    /// <inheritdoc/>
    public override XdmNodeKind Kind => XdmNodeKind.Element;

    /// <inheritdoc/>
    public override XdmQName Name => this.name;

    /// <inheritdoc/>
    public override XdmIdKind IdKind
    {
        get => this.StoredIdKind;
        set => this.StoredIdKind = value;
    }

    /// <inheritdoc/>
    public override XdmSchemaType? SchemaType { get; set; }

    /// <inheritdoc/>
    public override int AttributeCount => this.attributes?.Length ?? 0;

    /// <inheritdoc/>
    public override void AddAttribute(IXdmNode attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        if (attribute is not XdmAttributeNode realAttribute)
        {
            throw new ArgumentException("Not an attribute node", nameof(attribute));
        }

        if (realAttribute.Parent != null)
        {
            throw new ArgumentException("The attribute node already has a parent", nameof(attribute));
        }

        realAttribute.InvalidateOrder();
        realAttribute.SetParent(this);

        if (this.attributes == null)
        {
            this.attributes = [realAttribute];
        }
        else
        {
            var count = this.attributes.Length;

            Array.Resize(ref this.attributes, count + 1);
            this.attributes[count] = realAttribute;
        }

        this.InvalidateOrder();
    }

    /// <inheritdoc/>
    public override void AddAttributes(IXdmNode[] attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        // all checked before any is added
        foreach (var attribute in attributes)
        {
            ArgumentNullException.ThrowIfNull(attribute);

            if (attribute is not XdmAttributeNode)
            {
                throw new ArgumentException("Not an attribute node", nameof(attributes));
            }

            if (attribute.Parent != null)
            {
                throw new ArgumentException("The attribute node already has a parent", nameof(attributes));
            }
        }

        if (attributes.Length == 0)
        {
            return;
        }

        var old = this.attributes?.Length ?? 0;
        var added = new XdmNode[old + attributes.Length];

        if (old > 0)
        {
            Array.Copy(this.attributes!, added, old);
        }

        for (var i = 0; i < attributes.Length; i++)
        {
            var realAttribute = (XdmAttributeNode)attributes[i];

            realAttribute.InvalidateOrder();
            realAttribute.SetParent(this);
            added[old + i] = realAttribute;
        }

        this.attributes = added;
        this.InvalidateOrder();
    }

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, string namespaceUri)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(namespaceUri);
        this.DeclareNamespaceInternal(prefix, namespaceUri);
        this.DropNamespaceNodes();
    }

    /// <inheritdoc/>
    public override void DeclareSharedNamespaces(OrderedDictionary<string, string> namespaces)
    {
        ArgumentNullException.ThrowIfNull(namespaces);

        if (namespaces.Count == 0)
        {
            return;
        }

        if (this.HasDeclaredNamespaces)
        {
            foreach (var entry in namespaces)
            {
                this.DeclareNamespaceInternal(entry.Key, entry.Value);
            }
        }
        else
        {
            this.ShareNamespaces(namespaces);
        }

        this.DropNamespaceNodes();
    }

    /// <inheritdoc/>
    public override XdmNode GetAttributeAtIndex(int index)
    {
        if (this.attributes == null)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "No attributes");
        }

        return this.attributes[index];
    }

    /// <inheritdoc/>
    public override List<IXdmNode> GetAllAttributes()
    {
        return this.attributes == null ? [] : new List<IXdmNode>(this.attributes);
    }

    /// <inheritdoc/>
    public override IXdmNode? GetAttribute(string? namespaceUri, string localName)
    {
        if (this.attributes != null)
        {
            foreach (var attribute in this.attributes)
            {
                if (attribute.Name!.IsSameName(namespaceUri, localName))
                {
                    return attribute;
                }
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public override List<IXdmNode> GetNamespaceNodes()
    {
        lock (NamespaceNodesLock)
        {
            var nodes = this.NamespaceNodes;

            if (nodes == null)
            {
                nodes = [];

                foreach (var entry in this.GetInScopeNamespaces())
                {
                    var namespaceNode = new XdmNamespaceNode(entry.Key, entry.Value, nodes.Count);

                    namespaceNode.SetParent(this);
                    nodes.Add(namespaceNode);
                }

                this.NamespaceNodes = nodes;
            }

            return [.. nodes];
        }
    }

    /// <summary>Sets the attributes the tree builder made (no checks, numbered by it).</summary>
    /// <param name="attributes">The attributes.</param>
    internal void SetAttributes(XdmNode[] attributes)
    {
        foreach (var attribute in attributes)
        {
            attribute.SetParent(this);
        }

        this.attributes = attributes;
    }

    /// <summary>An element that keeps its location in its own fields.</summary>
    internal sealed class Located : XdmElementNode
    {
        private int line;
        private int column;

        /// <summary>Initializes a new instance of the <see cref="Located"/> class.</summary>
        /// <param name="name">The name.</param>
        /// <param name="line">The line.</param>
        /// <param name="column">The column.</param>
        internal Located(XdmQName name, int line, int column)
            : base(name)
        {
            this.line = line;
            this.column = column;
        }

        /// <inheritdoc/>
        public override int Line => this.line;

        /// <inheritdoc/>
        public override int Column => this.column;

        /// <inheritdoc/>
        public override void SetLocation(int line, int column)
        {
            this.line = line;
            this.column = column;
        }
    }
}
