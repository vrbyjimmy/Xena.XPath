// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Xdm;

namespace Xena.XPath.Eval;

/// <summary>
/// The 13 XPath axes over IXdmNode (a port of go-xslt's
/// <c>axes.go</c>). Every traversal is iterative. Nodes are delivered in
/// axis order: document order for forward axes, reverse document order for
/// reverse axes.
/// </summary>
public sealed class AxisNavigator
{
    /// <summary>
    /// The number of children above which a child step with a name asks the name
    /// index; below it comparing the children is as cheap as the binary search.
    /// </summary>
    private const int MinChildrenForIndex = 32;

    private static readonly AxisNavigator Instance = new AxisNavigator();

    private AxisNavigator()
    { }

    /// <summary>Append the node to the output list if it passes the filter.</summary>
    private static void AddImpl(IXdmNode node, Predicate<IXdmNode> filter, ICollection<IXdmNode> @out)
    {
        if (filter(node))
            @out.Add(node);
    }

    /// <summary>The descendants of aNode in document order (pre-order, without attributes).</summary>
    private static void AddDescendants(IXdmNode node, Predicate<IXdmNode> filter, ICollection<IXdmNode> @out)
    {
        var count = node.ChildCount;
        if (count == 0)
            return;
        Deque<IXdmNode> stack = new();
        for (var i = count - 1; i >= 0; --i)
            stack.Push(node.GetChildAtIndex(i));
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            AddImpl(cur, filter, @out);
            for (var i = cur.ChildCount - 1; i >= 0; --i)
                stack.Push(cur.GetChildAtIndex(i));
        }
    }

    /// <summary>aNode and its descendants in reverse document order.</summary>
    private static void AddSubtreeReverse(IXdmNode node, Predicate<IXdmNode> filter, ICollection<IXdmNode> @out)
    {
        List<IXdmNode> all = new();
        all.Add(node);
        AddDescendants(node, x => true, all);
        for (var i = all.Count - 1; i >= 0; --i)
            AddImpl(all[i], filter, @out);
    }

    private static int GetChildIndex(IXdmNode parent, IXdmNode node)
    {
        var count = parent.ChildCount;
        for (var i = 0; i < count; ++i)
            if (parent.GetChildAtIndex(i) == node)
                return i;
        return -1;
    }

    private static bool IsAttributeLike(IXdmNode node)
    {
        return node.Kind == XdmNodeKind.Attribute || node.Kind == XdmNodeKind.Namespace;
    }

    /// <summary>
    /// The following axis: walking up from the node, each following sibling of
    /// the node and of every ancestor is added together with its descendants, in
    /// document order. For an attribute or namespace node the walk starts at its
    /// parent element, whose descendants (but not other attributes) come first.
    /// Attributes and namespace nodes are never added. A parentless attribute
    /// adds nothing.
    /// </summary>
    private static void AddFollowing(IXdmNode node, Predicate<IXdmNode> filter, ICollection<IXdmNode> @out)
    {
        var cur = node;
        if (IsAttributeLike(node))
        {
            // Everything after the owner element follows the attribute, including the
            // children of that element
            cur = node.Parent;
            if (cur == null)
                return;
            AddDescendants(cur, filter, @out);
        }
        for (; cur != null; cur = cur.Parent)
        {
            var parent = cur.Parent;
            if (parent == null)
                break;
            var index = GetChildIndex(parent, cur);
            if (index < 0)
                continue;
            var count = parent.ChildCount;
            for (var i = index + 1; i < count; ++i)
            {
                var sibling = parent.GetChildAtIndex(i);
                AddImpl(sibling, filter, @out);
                AddDescendants(sibling, filter, @out);
            }
        }
    }

    /// <summary>
    /// The preceding axis: walking up from the node, the subtrees of the
    /// preceding siblings of the node and of every ancestor are added in reverse
    /// document order, so ancestors themselves are excluded. For an attribute or
    /// namespace node the walk starts at its parent element.
    /// </summary>
    private static void AddPreceding(IXdmNode node, Predicate<IXdmNode> filter, ICollection<IXdmNode> @out)
    {
        // The owner element of an attribute is its ancestor, so it is excluded
        var cur = IsAttributeLike(node) ? node.Parent : node;
        for (; cur != null; cur = cur.Parent)
        {
            var parent = cur.Parent;
            if (parent == null)
                break;
            var index = GetChildIndex(parent, cur);
            for (var i = index - 1; i >= 0; --i)
                AddSubtreeReverse(parent.GetChildAtIndex(i), filter, @out);
        }
    }

    /// <summary>
    /// The following-sibling (document order) or preceding-sibling (reverse
    /// document order) axis. Attribute and namespace nodes and parentless nodes
    /// have no siblings.
    /// </summary>
    private static void AddSiblings(IXdmNode node, bool following, Predicate<IXdmNode> filter, ICollection<IXdmNode> @out)
    {
        if (IsAttributeLike(node))
            return;
        var parent = node.Parent;
        if (parent == null)
            return;
        var index = GetChildIndex(parent, node);
        if (index < 0)
            return;
        if (following)
        {
            var count = parent.ChildCount;
            for (var i = index + 1; i < count; ++i)
                AddImpl(parent.GetChildAtIndex(i), filter, @out);
        }
        else
            for (var i = index - 1; i >= 0; --i)
                AddImpl(parent.GetChildAtIndex(i), filter, @out);
    }


    private static XdmDocumentNode? GetCommonDocument(List<IXdmNode> contextNodes)
    {
        if (!(contextNodes[0].Root is XdmDocumentNode doc))
            return null;
        var previous = -1;
        foreach (var node in contextNodes)
        {
            if (node.Kind == XdmNodeKind.Namespace || node.Order <= previous || node.Root != doc)
                return null;
            previous = node.Order;
        }
        return doc;
    }

    /// <summary>
    /// Add the nodes of a sorted index list whose order lies in the subtree
    /// interval of a context node: <c>(getOrder (), getEndOrder ()]</c>,
    /// or <c>[getOrder (), getEndOrder ()]</c> with bSelf. A context node
    /// inside the interval of an earlier one adds nothing new and is skipped, so
    /// the result is in document order and free of duplicates.
    /// </summary>
    private static void AddInSubtrees(IReadOnlyList<IXdmNode> sorted, List<IXdmNode> contextNodes, bool self, ICollection<IXdmNode> @out)
    {
        var size = sorted.Count;
        var pos = 0;
        var covered = -1;
        foreach (var node in contextNodes)
        {
            var start = node.Order;
            if (start <= covered)
                continue;
            var end = node.EndOrder;
            covered = end;
            pos = XdmDocumentNode.GetLowerBound(sorted, pos, self ? start : start + 1);
            while (pos < size && sorted[pos].Order <= end)
                @out.Add(sorted[pos++]);
        }
    }

    /// <summary>
    /// Collect the elements with a name on the descendant or descendant-or-self
    /// axis of context nodes from the name index of their document, instead of
    /// walking the subtrees. The descendants of a node are the nodes whose order
    /// lies in <c>(getOrder (), getEndOrder ()]</c>, so each context node
    /// cuts an interval out of the sorted index. A context node inside the
    /// interval of an earlier one adds nothing new and is skipped, so the result
    /// is in document order and free of duplicates.
    /// </summary>
    public static bool CollectNamedDescendants(Axis axis, List<IXdmNode> contextNodes, XdmQName name, ICollection<IXdmNode> @out)
    {
        if (axis != Axis.Descendant && axis != Axis.DescendantOrSelf)
            throw new ArgumentException("Not a descendant axis: " + axis);
        if (contextNodes.Count == 0)
            return true;
        var doc = GetCommonDocument(contextNodes);
        if (doc == null)
            return false;
        // Optimisation: the descendants by name from the document's element index instead of a walk
        // over the subtrees. Built on demand; null if the tree is not numbered
        var elements = doc.GetElementsByName(name);
        if (elements == null)
            return false;
        AddInSubtrees(elements, contextNodes, axis == Axis.DescendantOrSelf, @out);
        return true;
    }

    private static bool ExistsInSubtree(IXdmNode node, Predicate<IXdmNode> filter)
    {
        Deque<IXdmNode> stack = new();
        stack.Push(node);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            if (filter(cur))
                return true;
            for (var i = cur.ChildCount - 1; i >= 0; --i)
                stack.Push(cur.GetChildAtIndex(i));
        }
        return false;
    }

    /// <summary>
    /// Early exit: does the preceding or following axis of a node contain a node that passes the
    /// filter? The same nodes as List) selects, visited
    /// until the first one passes (the subtrees of the siblings of the node and its ancestors, nearest
    /// first), without collecting them.
    /// </summary>
    public static bool ExistsOnPrecedingOrFollowing(Axis axis, IXdmNode node, Predicate<IXdmNode>? filter)
    {
        if (axis != Axis.Preceding && axis != Axis.Following)
            throw new ArgumentException("Not the preceding or following axis: " + axis);
        var realFilter = filter != null ? filter : x => true;
        var following = axis == Axis.Following;
        var cur = node;
        if (IsAttributeLike(node))
        {
            cur = node.Parent;
            if (cur == null)
                return false;
            // The children of the owner element follow its attributes
            if (following)
                for (var i = 0; i < cur.ChildCount; ++i)
                    if (ExistsInSubtree(cur.GetChildAtIndex(i), realFilter))
                        return true;
        }
        for (; cur != null; cur = cur.Parent)
        {
            var parent = cur.Parent;
            if (parent == null)
                break;
            var index = GetChildIndex(parent, cur);
            if (index < 0)
                continue;
            if (following)
            {
                var count = parent.ChildCount;
                for (var i = index + 1; i < count; ++i)
                    if (ExistsInSubtree(parent.GetChildAtIndex(i), realFilter))
                        return true;
            }
            else
                for (var i = index - 1; i >= 0; --i)
                    if (ExistsInSubtree(parent.GetChildAtIndex(i), realFilter))
                        return true;
        }
        return false;
    }

    /// <summary>
    /// Collect the elements with a name on the preceding or following axis of a node from the name
    /// index of its document, instead of walking all preceding or following nodes. In a numbered tree
    /// a node's subtree is the interval <c>[getOrder (), getEndOrder ()]</c>: the preceding
    /// elements of a node are those whose subtree ends before the node starts (which excludes its
    /// ancestors), the following elements those that start after its subtree ends. An attribute
    /// shares the preceding nodes of its element, and its following nodes start right after it (the
    /// children of its element are numbered after its attributes).
    /// </summary>
    public static bool CollectNamedPrecedingOrFollowing(Axis axis, IXdmNode node, XdmQName name, ICollection<IXdmNode> @out)
    {
        if (axis != Axis.Preceding && axis != Axis.Following)
            throw new ArgumentException("Not the preceding or following axis: " + axis);
        if (node.Kind == XdmNodeKind.Namespace || !(node.Root is XdmDocumentNode doc))
            return false;
        // Built on demand, as walking the axis visits a large part of the document anyway; null if
        // the tree is not numbered
        var elements = doc.GetElementsByName(name);
        if (elements == null)
            return false;
        var size = elements.Count;
        if (axis == Axis.Following)
        {
            var after = IsAttributeLike(node) ? node.Order : node.EndOrder;
            for (var i = XdmDocumentNode.GetLowerBound(elements, 0, after + 1); i < size; ++i)
                @out.Add(elements[i]);
            return true;
        }
        var start = IsAttributeLike(node) ? node.Parent : node;
        if (start == null)
            return true;
        var startCount = start.Order;
        // The elements that start before the node, latest first; the ancestors among them end after
        // it starts
        for (var i = XdmDocumentNode.GetLowerBound(elements, 0, startCount) - 1; i >= 0; --i)
        {
            var element = elements[i];
            if (element.EndOrder < startCount)
                @out.Add(element);
        }
        return true;
    }

    /// <summary>
    /// The list of a document's name index that is the complete result of a named child or
    /// descendant step from one node, so that a caller can keep a sequence of it instead of copying
    /// the nodes on every step: the kept child elements by name of a node with many children (see
    /// List)), or all elements with the name for a
    /// descendant step from a node whose subtree contains all of them, such as <c>//name</c>
    /// from the document node. The list keeps its identity as long as the index of the document
    /// stays, which a structural change of the tree ends.
    /// </summary>
    public static IReadOnlyList<IXdmNode>? GetNamedIndexList(Axis axis, IXdmNode node, XdmQName name)
    {
        if (axis == Axis.Child)
        {
            if (node.ChildCount <= MinChildrenForIndex || !(node.Root is XdmDocumentNode innerDoc))
                return null;
            return innerDoc.GetChildElementsByName(node, name);
        }
        if (axis != Axis.Descendant && axis != Axis.DescendantOrSelf)
            return null;
        if (node.Kind == XdmNodeKind.Namespace || !(node.Root is XdmDocumentNode doc))
            return null;
        var elements = doc.GetElementsByName(name);
        if (elements == null || elements.Count == 0)
            return elements;
        // All of them in the interval of the subtree, as _addInSubtrees would select them
        var start = axis == Axis.DescendantOrSelf ? node.Order : node.Order + 1;
        if (elements[0].Order < start || elements[elements.Count - 1].Order > node.EndOrder)
            return null;
        return elements;
    }

    /// <summary>
    /// Collect the attributes with a name of the context nodes and their
    /// descendants (the path <c>descendant-or-self::node()/attribute::N</c>,
    /// as in <c>//@N</c>) from the attribute index of their document. The
    /// attributes of an element are numbered after it and before its children,
    /// so the attributes in the subtree of a node are those whose order lies in
    /// <c>(getOrder (), getEndOrder ()]</c>.
    /// </summary>
    public static bool CollectNamedSubtreeAttributes(List<IXdmNode> contextNodes, XdmQName name, ICollection<IXdmNode> @out)
    {
        if (contextNodes.Count == 0)
            return true;
        var doc = GetCommonDocument(contextNodes);
        if (doc == null)
            return false;
        // Optimisation: the attributes by name from the document's attribute index instead of a walk
        var attributes = doc.GetAttributesByName(name);
        if (attributes == null)
            return false;
        AddInSubtrees(attributes, contextNodes, false, @out);
        return true;
    }

    /// <summary>
    /// Collect the child elements with a name. The child elements of a node with
    /// many children in a numbered document come from
    /// XdmQName), which
    /// keeps them, so that a repeated step does not go through all children
    /// again; otherwise the children are compared by name.
    /// </summary>
    public static void CollectNamedChildren(IXdmNode node, XdmQName name, ICollection<IXdmNode> @out)
    {
        var count = node.ChildCount;
        if (count == 0)
            return;
        // Optimisation for nodes with many children (the root of a large document): the kept child
        // elements by name, so that a repeated step does not scan all children again
        if (count > MinChildrenForIndex && node.Root is XdmDocumentNode doc)
        {
            var children = doc.GetChildElementsByName(node, name);
            if (children != null)
            {
                foreach (var child in children)
                {
                    @out.Add(child);
                }

                return;
            }
        }
        for (var i = 0; i < count; ++i)
        {
            // Optimisation: the element class is final, so a type check and a direct call instead of
            // two calls through the interface
            if (node.GetChildAtIndex(i) is XdmElementNode child && name.Equals(child.Name))
                @out.Add(child);
        }
    }

    /// <summary>Get the principal node kind of an axis.</summary>
    public static XdmNodeKind GetPrincipalNodeKind(Axis axis)
    {
        switch (axis)
        {
            case Axis.Attribute:
                return XdmNodeKind.Attribute;
            case Axis.Namespace:
                return XdmNodeKind.Namespace;
            default:
                return XdmNodeKind.Element;
        }
    }

    /// <summary>Collect the nodes of an axis that pass a filter.</summary>
    public static void Collect(Axis axis, IXdmNode node, Predicate<IXdmNode>? filter, ICollection<IXdmNode> @out)
    {
        var realFilter = filter != null ? filter : x => true;
        switch (axis)
        {
            case Axis.Child:
                {
                    var count = node.ChildCount;
                    for (var i = 0; i < count; ++i)
                        AddImpl(node.GetChildAtIndex(i), realFilter, @out);
                    break;
                }
            case Axis.Descendant:
                AddDescendants(node, realFilter, @out);
                break;
            case Axis.DescendantOrSelf:
                AddImpl(node, realFilter, @out);
                AddDescendants(node, realFilter, @out);
                break;
            case Axis.Attribute:
                {
                    var count = node.AttributeCount;
                    for (var i = 0; i < count; ++i)
                        AddImpl(node.GetAttributeAtIndex(i), realFilter, @out);
                    break;
                }
            case Axis.Self:
                AddImpl(node, realFilter, @out);
                break;
            case Axis.Namespace:
                foreach (var ns in node.GetNamespaceNodes())
                    AddImpl(ns, realFilter, @out);
                break;
            case Axis.FollowingSibling:
                AddSiblings(node, true, realFilter, @out);
                break;
            case Axis.PrecedingSibling:
                AddSiblings(node, false, realFilter, @out);
                break;
            case Axis.Following:
                AddFollowing(node, realFilter, @out);
                break;
            case Axis.Preceding:
                AddPreceding(node, realFilter, @out);
                break;
            case Axis.Parent:
                {
                    var parent = node.Parent;
                    if (parent != null)
                        AddImpl(parent, realFilter, @out);
                    break;
                }
            case Axis.Ancestor:
                for (var cur = node.Parent; cur != null; cur = cur.Parent)
                    AddImpl(cur, realFilter, @out);
                break;
            case Axis.AncestorOrSelf:
                for (var cur = node; cur != null; cur = cur.Parent)
                    AddImpl(cur, realFilter, @out);
                break;
            default:
                throw new InvalidOperationException("Unsupported axis " + axis);
        }
    }

    /// <summary>Collect all nodes of an axis from a context node.</summary>
    public static List<IXdmNode> GetAxisNodes(Axis axis, IXdmNode node)
    {
        List<IXdmNode> ret = new();
        Collect(axis, node, null, ret);
        return ret;
    }
}
