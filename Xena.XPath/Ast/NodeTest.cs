// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Ast;

/// <summary>
/// A node test of a step and the node-kind part of an ItemType. Names are
/// resolved at parse time.
/// </summary>
public sealed record NodeTest(NodeTestKind Kind, bool AnyName, bool AnyNamespace, bool AnyLocalName, XdmQName? Name, XdmQName? TypeName, bool Nillable, NodeTest? Inner, IXdmElementDeclaration? ElementDeclaration, IXdmAttributeDeclaration? AttributeDeclaration, IXdmTypeDefinition? TypeDefinition)
{
    /// <summary>Gets the name, interned (<see cref="XdmQName.Interned"/>), so that a matching name test is decided by identity.</summary>
    public XdmQName? Name { get; init; } = Name?.Interned;

    /// <summary>A node test without schema declarations.</summary>
    public NodeTest(NodeTestKind kind, bool anyName, bool anyNamespace, bool anyLocalName, XdmQName? name, XdmQName? typeName, bool nillable, NodeTest? inner)
        : this(kind, anyName, anyNamespace, anyLocalName, name, typeName, nillable, inner, null, null, null)
    {
    }

    /// <summary><c>node()</c></summary>
    public static readonly NodeTest AnyNode = new NodeTest(NodeTestKind.AnyNode, false, false, false, null, null, false, null);

    /// <summary>Create a plain test for a node kind without arguments.</summary>
    public static NodeTest OfKind(NodeTestKind kind)
    {
        return new NodeTest(kind, false, false, false, null, null, false, null);
    }
}
