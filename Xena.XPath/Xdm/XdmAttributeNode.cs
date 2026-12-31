// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>An attribute node (phoxtrot XdmAttributeNode); its location is that of its element.</summary>
public sealed class XdmAttributeNode : XdmValueNode
{
    private readonly XdmQName name;

    /// <summary>Initializes a new instance of the <see cref="XdmAttributeNode"/> class.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    internal XdmAttributeNode(XdmQName name, string value)
        : base(value)
    {
        this.name = name;
    }

    /// <inheritdoc/>
    public override XdmNodeKind Kind => XdmNodeKind.Attribute;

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
    public override int Line => this.Parent?.Line ?? this.OwnLine();

    /// <inheritdoc/>
    public override int Column => this.Parent?.Column ?? this.OwnColumn();
}
