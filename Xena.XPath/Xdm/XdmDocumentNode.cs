// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Collections.Concurrent;

namespace Xena.XPath.Xdm;

/// <summary>
/// A document node (phoxtrot XdmDocumentNode): its entities and the indexes of the elements and attributes of its tree by name, made on
/// demand and dropped when the tree changes.
/// </summary>
public sealed class XdmDocumentNode : XdmParentNode
{
    // an index of the elements is made once a document is asked for so many lookups by name (its number of nodes divided by this)
    private const int IndexRequestsDivisor = 4;

    private OrderedDictionary<string, string?[]>? unparsedEntities;
    private List<string>? parsedEntityNames;
    private volatile NameIndex? nameIndex;
    private volatile NameIndex? attributeIndex;
    private volatile ChildLists? childLists;
    private int indexRequests;
    private TreeStamp? indexRequestTree;
    private int maxElementDepth;
    private TreeStamp? maxElementDepthTree;
    private HashSet<string>? descendantAttributeNamespaces;

    // Built by XdmStreamReader: only a part of the document is attached
    private bool streamed;

    /// <summary>Initializes a new instance of the <see cref="XdmDocumentNode"/> class.</summary>
    internal XdmDocumentNode()
    {
    }

    /// <inheritdoc/>
    public override XdmNodeKind Kind => XdmNodeKind.Document;

    /// <summary>
    /// Gets whether this document is read as a stream (<see cref="XdmStreamReader"/>): only the part read so far and not dropped
    /// is attached, so no question about the whole document (name indexes, maximum depth) is answered from it.
    /// </summary>
    public bool IsStreamed => this.streamed;

    /// <summary>Marks this document as built by an <see cref="XdmStreamReader"/> (or not) and drops the name indexes.</summary>
    /// <param name="value">Whether it is streamed.</param>
    internal void SetStreamed(bool value)
    {
        this.streamed = value;
        this.nameIndex = null;
        this.attributeIndex = null;
        this.childLists = null;
    }

    /// <summary>Gets the depth of the deepest element (the document element is 1) as the tree builder found it; -1 when not known.</summary>
    public int MaxElementDepth
    {
        get
        {
            var stamp = this.Tree;

            return stamp == null || this.streamed || !ReferenceEquals(stamp, this.maxElementDepthTree) ? -1 : this.maxElementDepth;
        }
    }

    /// <summary>Gets the first index in a list sorted in document order of a node of an order not below one.</summary>
    /// <param name="sorted">The nodes sorted in document order.</param>
    /// <param name="from">The first index to look at.</param>
    /// <param name="order">The order.</param>
    /// <returns>The index.</returns>
    public static int GetLowerBound(IReadOnlyList<IXdmNode> sorted, int from, int order)
    {
        var low = from;
        var high = sorted.Count;

        while (low < high)
        {
            var mid = (int)((uint)(low + high) >> 1);

            if (sorted[mid].Order < order)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }

    /// <summary>Gets whether an attribute of a namespace is on an element below the document element; <c>null</c> when not known.</summary>
    /// <param name="namespaceUri">The namespace URI, not empty.</param>
    /// <returns>Whether there is one.</returns>
    public bool? HasDescendantAttributeNamespace(string namespaceUri)
    {
        ArgumentException.ThrowIfNullOrEmpty(namespaceUri);

        var stamp = this.Tree;

        if (stamp == null || this.streamed || !ReferenceEquals(stamp, this.maxElementDepthTree) || this.descendantAttributeNamespaces == null)
        {
            return null;
        }

        return this.descendantAttributeNamespaces.Contains(namespaceUri);
    }

    /// <summary>Gets the elements of a name in document order, of an index made on the first call.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The elements; <c>null</c> when the tree is not numbered.</returns>
    public IReadOnlyList<IXdmNode>? GetElementsByName(XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var index = this.GetIndex(false);

        if (index == null)
        {
            return null;
        }

        return index.Nodes.TryGetValue(name, out var nodes) ? nodes : [];
    }

    /// <summary>Gets the elements of a name of the index, made only once the document is asked often enough.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The elements; <c>null</c> when there is no index (yet).</returns>
    public IReadOnlyList<IXdmNode>? GetElementsByNameWhenRepeated(XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var stamp = this.Tree;

        if (stamp == null || this.streamed)
        {
            return null;
        }

        var index = this.nameIndex;

        if (index == null || !ReferenceEquals(index.Tree, stamp))
        {
            if (!ReferenceEquals(this.indexRequestTree, stamp))
            {
                this.indexRequestTree = stamp;
                this.indexRequests = 0;
            }

            if (++this.indexRequests < this.EndOrder / IndexRequestsDivisor)
            {
                return null;
            }

            return this.GetElementsByName(name);
        }

        return index.Nodes.TryGetValue(name, out var nodes) ? nodes : [];
    }

    /// <summary>Gets the child elements of a name of a parent, kept per tree.</summary>
    /// <param name="parent">The parent.</param>
    /// <param name="name">The name.</param>
    /// <returns>The children; <c>null</c> when the tree is not numbered.</returns>
    public IReadOnlyList<IXdmNode>? GetChildElementsByName(IXdmNode parent, XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(name);

        var stamp = this.Tree;

        if (stamp == null || this.streamed)
        {
            return null;
        }

        var lists = this.childLists;

        if (lists == null || !ReferenceEquals(lists.Tree, stamp))
        {
            lists = new ChildLists(stamp);
            this.childLists = lists;
        }

        var index = this.nameIndex;
        IReadOnlyList<IXdmNode>? elements = null;

        if (index != null && ReferenceEquals(index.Tree, stamp))
        {
            if (!index.Nodes.TryGetValue(name, out var named))
            {
                return [];
            }

            elements = named;
        }

        return lists.Children.GetOrAdd(new ChildKey(parent, name), key => CollectChildElements(elements, key.Parent, key.Name));
    }

    /// <summary>Gets the attributes of a name in document order, of an index made on the first call.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The attributes; <c>null</c> when the tree is not numbered.</returns>
    public IReadOnlyList<IXdmNode>? GetAttributesByName(XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var index = this.GetIndex(true);

        if (index == null)
        {
            return null;
        }

        return index.Nodes.TryGetValue(name, out var nodes) ? nodes : [];
    }

    /// <inheritdoc/>
    public override void AddUnparsedEntity(string name, string systemId, string? publicId)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(systemId);
        this.unparsedEntities ??= [];
        this.unparsedEntities.TryAdd(name, [systemId, publicId]);
    }

    /// <inheritdoc/>
    public override string?[]? GetUnparsedEntity(string name)
    {
        return this.unparsedEntities != null && this.unparsedEntities.TryGetValue(name, out var entity) ? (string?[])entity.Clone() : null;
    }

    /// <inheritdoc/>
    public override void AddParsedEntityName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        this.parsedEntityNames ??= [];
        this.parsedEntityNames.Add(name);
    }

    /// <inheritdoc/>
    public override List<string> GetAllParsedEntityNames()
    {
        return this.parsedEntityNames == null ? [] : [.. this.parsedEntityNames];
    }

    /// <inheritdoc/>
    public override List<string> GetAllUnparsedEntityNames()
    {
        return this.unparsedEntities == null ? [] : [.. this.unparsedEntities.Keys];
    }

    /// <summary>Drops the indexes, after a change of the tree.</summary>
    internal void DropNameIndex()
    {
        this.nameIndex = null;
        this.attributeIndex = null;
        this.childLists = null;
        this.maxElementDepthTree = null;
    }

    /// <summary>Keeps the depth of the deepest element the tree builder found.</summary>
    /// <param name="depth">The depth.</param>
    internal void SetMaxElementDepth(int depth)
    {
        this.maxElementDepth = depth;
        this.maxElementDepthTree = this.Tree;
        this.descendantAttributeNamespaces = null;
    }

    /// <summary>Keeps the namespaces of the attributes below the document element the tree builder found.</summary>
    /// <param name="namespaces">The namespaces.</param>
    internal void SetDescendantAttributeNamespaces(HashSet<string> namespaces)
    {
        this.descendantAttributeNamespaces = namespaces;
    }

    private static IReadOnlyList<IXdmNode> CollectChildElements(IReadOnlyList<IXdmNode>? elements, IXdmNode parent, XdmQName name)
    {
        var result = new List<IXdmNode>();
        var count = parent.ChildCount;
        var from = elements == null ? 0 : GetLowerBound(elements, 0, parent.Order + 1);
        var to = elements == null ? 0 : GetLowerBound(elements, from, parent.EndOrder + 1);

        // the elements of the name within the subtree, when fewer than the children
        if (elements != null && to - from < count)
        {
            for (var i = from; i < to; i++)
            {
                var element = elements[i];

                if (ReferenceEquals(element.Parent, parent))
                {
                    result.Add(element);
                }
            }
        }
        else
        {
            for (var i = 0; i < count; i++)
            {
                if (parent.GetChildAtIndex(i) is XdmElementNode child && name.Equals(child.Name))
                {
                    result.Add(child);
                }
            }
        }

        return result.AsReadOnly();
    }

    private NameIndex? GetIndex(bool attributes)
    {
        var stamp = this.Tree;

        if (stamp == null || this.streamed)
        {
            return null;
        }

        var index = attributes ? this.attributeIndex : this.nameIndex;

        if (index == null || !ReferenceEquals(index.Tree, stamp))
        {
            index = this.BuildNameIndex(stamp, attributes);

            if (attributes)
            {
                this.attributeIndex = index;
            }
            else
            {
                this.nameIndex = index;
            }
        }

        return index;
    }

    private NameIndex BuildNameIndex(TreeStamp stamp, bool attributes)
    {
        var collected = new Dictionary<XdmQName, List<IXdmNode>>();
        var stack = new Deque<XdmNode>();

        for (var i = this.ChildCount - 1; i >= 0; i--)
        {
            stack.Push(this.GetChildAtIndex(i));
        }

        while (stack.Count > 0)
        {
            if (stack.Pop() is not XdmElementNode element)
            {
                continue;
            }

            if (attributes)
            {
                for (var i = 0; i < element.AttributeCount; i++)
                {
                    var attribute = element.GetAttributeAtIndex(i);

                    if (!collected.TryGetValue(attribute.Name!, out var list))
                    {
                        collected[attribute.Name!] = list = [];
                    }

                    list.Add(attribute);
                }
            }
            else
            {
                if (!collected.TryGetValue(element.Name, out var list))
                {
                    collected[element.Name] = list = [];
                }

                list.Add(element);
            }

            for (var i = element.ChildCount - 1; i >= 0; i--)
            {
                stack.Push(element.GetChildAtIndex(i));
            }
        }

        var nodes = new Dictionary<XdmQName, IReadOnlyList<IXdmNode>>(collected.Count);

        foreach (var entry in collected)
        {
            nodes[entry.Key] = entry.Value.AsReadOnly();
        }

        return new NameIndex(stamp, nodes);
    }

    /// <summary>The key of the child elements of a name of a parent.</summary>
    private readonly record struct ChildKey(IXdmNode Parent, XdmQName Name);

    /// <summary>The nodes of a tree by their name, of one numbering of it.</summary>
    private sealed class NameIndex(TreeStamp tree, Dictionary<XdmQName, IReadOnlyList<IXdmNode>> nodes)
    {
        public TreeStamp Tree { get; } = tree;

        public Dictionary<XdmQName, IReadOnlyList<IXdmNode>> Nodes { get; } = nodes;
    }

    /// <summary>The child elements of a name of the parents asked, of one numbering of the tree.</summary>
    private sealed class ChildLists(TreeStamp tree)
    {
        public TreeStamp Tree { get; } = tree;

        public ConcurrentDictionary<ChildKey, IReadOnlyList<IXdmNode>> Children { get; } = new();
    }
}
