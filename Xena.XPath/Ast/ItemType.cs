// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Ast;

/// <summary>A parsed ItemType.</summary>
public sealed record ItemType(ItemType.ItemKind Kind, AtomicType? AtomicType, NodeTest? NodeTest, bool Wildcard, List<SeqType>? ParamTypes, SeqType? ReturnType, AtomicType? MapKeyType, SeqType? ValueType, IXdmTypeDefinition? SchemaType)
{
    /// <summary>The ItemType kinds.</summary>
    public enum ItemKind
    {
        /// <summary><c>item()</c></summary>
        Item,
        /// <summary>An atomic type.</summary>
        Atomic,
        /// <summary>A node kind test.</summary>
        Node,
        /// <summary>A function test.</summary>
        Function,
        /// <summary>A map test.</summary>
        Map,
        /// <summary>An array test.</summary>
        Array
    }

    /// <summary>An item type without a user-defined schema type.</summary>
    public ItemType(ItemKind kind, AtomicType? atomicType, NodeTest? nodeTest, bool wildcard, List<SeqType>? paramTypes, SeqType? returnType, AtomicType? mapKeyType, SeqType? valueType)
        : this(kind, atomicType, nodeTest, wildcard, paramTypes, returnType, mapKeyType, valueType, null)
    {
    }

    /// <summary><c>item()</c></summary>
    public static readonly ItemType Item = new ItemType(ItemKind.Item, null, null, false, null, null, null, null);

    /// <summary>Create an atomic item type of a built-in type.</summary>
    public static ItemType Atomic(AtomicType type)
    {
        return new ItemType(ItemKind.Atomic, type, null, false, null, null, null, null);
    }

    /// <summary>Create an atomic item type of a user-defined simple type.</summary>
    public static ItemType SchemaAtomic(AtomicType builtin, IXdmTypeDefinition schemaType)
    {
        return new ItemType(ItemKind.Atomic, builtin, null, false, null, null, null, null, schemaType);
    }

    /// <summary>Create a node item type.</summary>
    public static ItemType Node(NodeTest test)
    {
        return new ItemType(ItemKind.Node, null, test, false, null, null, null, null);
    }
}
