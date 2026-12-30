// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Pattern;

/// <summary>
/// A set of anchor nodes of a selection pattern: the context nodes from which
/// the equivalent expression of the pattern selects a given candidate node. It
/// is either a finite set or the complement of a finite set (patterns that do
/// not depend on the context node, such as <c>/a</c> or
/// <c>$v</c>, select the candidate from every anchor or from none).
/// Nodes have identity semantics.
/// </summary>
sealed class AnchorSet
{
    private readonly bool complement;
    private readonly HashSet<IXdmNode> nodes;

    private AnchorSet(bool complement, HashSet<IXdmNode> nodes)
    {
        this.complement = complement;
        this.nodes = nodes;
    }


    internal static AnchorSet CreateEmpty()
    {
        return new AnchorSet(false, new());
    }


    internal static AnchorSet CreateAll()
    {
        return new AnchorSet(true, new());
    }


    internal static AnchorSet CreateComplementOf(HashSet<IXdmNode> excluded)
    {
        return new AnchorSet(true, new(excluded));
    }

    internal bool IsComplement => this.complement;


    internal HashSet<IXdmNode> Nodes => this.nodes;

    internal bool IsDefinitelyEmpty => !this.complement && this.nodes.Count == 0;

    /// <summary>Add one node in place.</summary>
    internal void Add(IXdmNode node)
    {
        if (this.complement)
            this.nodes.Remove(node);
        else
            this.nodes.Add(node);
    }


    internal AnchorSet GetUnion(AnchorSet other)
    {
        HashSet<IXdmNode> set = new();
        if (!this.complement && !other.complement)
        {
            set.UnionWith(this.nodes);
            set.UnionWith(other.nodes);
            return new AnchorSet(false, set);
        }
        if (this.complement && other.complement)
        {
            // co(A) | co(B) = co(A & B)
            foreach (var node in this.nodes)
                if (other.nodes.Contains(node))
                    set.Add(node);
            return new AnchorSet(true, set);
        }
        // F | co(E) = co(E \ F)
        var finite = this.complement ? other : this;
        var co = this.complement ? this : other;
        foreach (var node in co.nodes)
            if (!finite.nodes.Contains(node))
                set.Add(node);
        return new AnchorSet(true, set);
    }


    internal AnchorSet GetIntersection(AnchorSet other)
    {
        HashSet<IXdmNode> set = new();
        if (this.complement && other.complement)
        {
            // co(A) & co(B) = co(A | B)
            set.UnionWith(this.nodes);
            set.UnionWith(other.nodes);
            return new AnchorSet(true, set);
        }
        if (!this.complement && !other.complement)
        {
            foreach (var node in this.nodes)
                if (other.nodes.Contains(node))
                    set.Add(node);
            return new AnchorSet(false, set);
        }
        // F & co(E) = F \ E
        var finite = this.complement ? other : this;
        var co = this.complement ? this : other;
        foreach (var node in finite.nodes)
            if (!co.nodes.Contains(node))
                set.Add(node);
        return new AnchorSet(false, set);
    }


    internal AnchorSet GetDifference(AnchorSet other)
    {
        HashSet<IXdmNode> set = new();
        if (!this.complement && !other.complement)
        {
            foreach (var node in this.nodes)
                if (!other.nodes.Contains(node))
                    set.Add(node);
            return new AnchorSet(false, set);
        }
        if (!this.complement)
        {
            // F \ co(E) = F & E
            foreach (var node in this.nodes)
                if (other.nodes.Contains(node))
                    set.Add(node);
            return new AnchorSet(false, set);
        }
        if (!other.complement)
        {
            // co(E) \ F = co(E | F)
            set.UnionWith(this.nodes);
            set.UnionWith(other.nodes);
            return new AnchorSet(true, set);
        }
        // co(A) \ co(B) = B \ A
        foreach (var node in other.nodes)
            if (!this.nodes.Contains(node))
                set.Add(node);
        return new AnchorSet(false, set);
    }
}
