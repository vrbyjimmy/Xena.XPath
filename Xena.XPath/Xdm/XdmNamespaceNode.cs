// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>A namespace node (phoxtrot XdmNamespaceNode): its value is the URI, its name the prefix (none of the default namespace).</summary>
public sealed class XdmNamespaceNode : XdmValueNode
{
    private readonly XdmQName? name;

    /// <summary>Initializes a new instance of the <see cref="XdmNamespaceNode"/> class.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="namespaceUri">The URI.</param>
    /// <param name="namespaceIndex">The position among the namespace nodes of its element.</param>
    internal XdmNamespaceNode(string prefix, string namespaceUri, int namespaceIndex)
        : base(namespaceUri)
    {
        this.name = prefix.Length == 0 ? null : new XdmQName(prefix);
        this.NamespaceIndex = namespaceIndex;
    }

    /// <inheritdoc/>
    public override XdmNodeKind Kind => XdmNodeKind.Namespace;

    /// <inheritdoc/>
    public override XdmQName? Name => this.name;

    /// <summary>Gets the position among the namespace nodes of its element: their document order.</summary>
    internal int NamespaceIndex { get; }
}
