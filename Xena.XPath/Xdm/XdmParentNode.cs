// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Xdm;

/// <summary>A node with children: a document or an element (phoxtrot AbstractXdmParentNode).</summary>
public abstract class XdmParentNode : XdmNode
{
    private XdmNode?[]? children;
    private int childCount;
    private int endOrder;

    /// <summary>Whether XdmStreamReader.Drop took children from this node.</summary>
    internal bool LostChildren { get; set; }

    /// <inheritdoc/>
    public sealed override int EndOrder => this.endOrder;

    /// <inheritdoc/>
    public sealed override int ChildCount => this.childCount;

    /// <inheritdoc/>
    public sealed override string StringValue
    {
        get
        {
            if (this.childCount == 0)
            {
                return string.Empty;
            }

            if (this.childCount == 1 && this.children![0] is XdmTextNode single)
            {
                return single.Value;
            }

            var text = new StringBuilder();
            var stack = new Deque<XdmNode>();

            for (var i = this.childCount - 1; i >= 0; i--)
            {
                stack.Push(this.children![i]!);
            }

            while (stack.Count > 0)
            {
                var current = stack.Pop();

                if (current is XdmTextNode textNode)
                {
                    text.Append(textNode.Value);
                }
                else if (current is XdmElementNode element)
                {
                    for (var i = element.ChildCount - 1; i >= 0; i--)
                    {
                        stack.Push(element.GetChildAtIndex(i));
                    }
                }
            }

            return text.ToString();
        }
    }

    /// <inheritdoc/>
    public sealed override void AppendChild(IXdmNode child)
    {
        ArgumentNullException.ThrowIfNull(child);

        var realChild = (XdmNode)child;

        if (realChild.Parent != null)
        {
            throw new ArgumentException("The child node already has a parent", nameof(child));
        }

        if (ReferenceEquals(realChild, this))
        {
            throw new ArgumentException("A node cannot be appended to itself", nameof(child));
        }

        if (realChild.ChildCount > 0)
        {
            for (var node = this.Parent; node != null; node = node.Parent)
            {
                if (ReferenceEquals(node, realChild))
                {
                    throw new ArgumentException("A node cannot be appended to one of its descendants", nameof(child));
                }
            }
        }

        if (realChild.Kind is XdmNodeKind.Attribute or XdmNodeKind.Namespace or XdmNodeKind.Document)
        {
            throw new ArgumentException("A " + realChild.Kind + " node cannot be a child", nameof(child));
        }

        realChild.InvalidateOrder();
        realChild.SetParent(this);
        realChild.DropNamespaceNodes();
        this.AddChild(realChild);
        this.InvalidateOrder();
    }

    /// <inheritdoc/>
    public sealed override void RemoveChild(IXdmNode child)
    {
        ArgumentNullException.ThrowIfNull(child);

        var realChild = (XdmNode)child;

        if (!ReferenceEquals(realChild.Parent, this) || this.children == null)
        {
            throw new ArgumentException("Not a child of this node", nameof(child));
        }

        this.InvalidateOrder();

        var index = this.IndexOfChild(realChild);

        if (index < 0)
        {
            throw new ArgumentException("Not a child of this node", nameof(child));
        }

        this.RemoveChildAt(index);
        realChild.SetParent(null);
        realChild.DropNamespaceNodes();
    }

    /// <inheritdoc/>
    public sealed override XdmNode GetChildAtIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.childCount);
        return this.children![index]!;
    }

    /// <inheritdoc/>
    public sealed override List<IXdmNode> GetAllChildren()
    {
        var result = new List<IXdmNode>(this.childCount);

        for (var i = 0; i < this.childCount; i++)
        {
            result.Add(this.children![i]!);
        }

        return result;
    }

    /// <summary>Appends a child the tree builder numbers itself, without dropping the numbering.</summary>
    /// <param name="child">The child.</param>
    internal void AppendNumbered(XdmNode child)
    {
        child.SetParent(this);
        this.AddChild(child);
    }

    /// <summary>Detaches a child the tree builder numbered, searching from the end.</summary>
    /// <param name="child">The child.</param>
    /// <returns>Whether it was a child.</returns>
    internal bool DetachNumbered(XdmNode child)
    {
        for (var i = this.childCount - 1; i >= 0; i--)
        {
            if (ReferenceEquals(this.children![i], child))
            {
                this.RemoveChildAt(i);
                child.SetParent(null);
                return true;
            }
        }

        return false;
    }

    /// <summary>Gives back the room of the array of the children no longer needed.</summary>
    internal void TrimChildren()
    {
        if (this.children != null && this.children.Length - this.childCount >= 4)
        {
            Array.Resize(ref this.children, this.childCount);
        }
    }

    /// <summary>Sets the order of the last node of the subtree.</summary>
    /// <param name="value">The order.</param>
    internal void SetEndOrder(int value)
    {
        this.endOrder = value;
    }

    private void AddChild(XdmNode child)
    {
        if (this.children == null)
        {
            this.children = new XdmNode?[1];
        }
        else if (this.childCount == this.children.Length)
        {
            Array.Resize(ref this.children, Math.Max(4, this.childCount + (this.childCount >> 1)));
        }

        this.children[this.childCount++] = child;
    }

    private void RemoveChildAt(int index)
    {
        var moved = this.childCount - index - 1;

        if (moved > 0)
        {
            Array.Copy(this.children!, index + 1, this.children!, index, moved);
        }

        this.children![--this.childCount] = null;
    }

    private int IndexOfChild(XdmNode child)
    {
        for (var i = 0; i < this.childCount; i++)
        {
            if (ReferenceEquals(this.children![i], child))
            {
                return i;
            }
        }

        return -1;
    }
}
