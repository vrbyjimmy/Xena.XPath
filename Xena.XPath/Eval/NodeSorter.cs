// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Eval;

/// <summary>Sorting node sequences into document order.</summary>
public sealed class NodeSorter
{
    private static readonly NodeSorter Instance = new NodeSorter();

    private NodeSorter()
    { }

    /// <summary>Sort a sequence of nodes into document order and remove duplicates.</summary>
    public static XdmSequence SortAndDeduplicate(XdmSequence seq)
    {
        var size = seq.Count;
        var nodes = new IXdmNode[size];
        var sorted = true;
        for (var i = 0; i < size; ++i)
        {
            var item = seq[i];
            if (!(item is IXdmNode node))
                throw XPathException.Type("Expected a sequence of nodes, but found a non-node item");
            nodes[i] = node;
            if (sorted && i > 0 && IXdmNode.CompareDocumentOrder(nodes[i - 1], node) >= 0)
                sorted = false;
        }
        if (sorted)
            return seq;

        Array.Sort(nodes, IXdmNode.CompareDocumentOrder);
        var builder = new XdmSequence.Builder();
        IXdmNode? prev = null;
        foreach (var node in nodes)
        {
            if (node != prev)
                builder.Add(node);
            prev = node;
        }
        return builder.Build();
    }
}
