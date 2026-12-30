// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// An element of a schema-validated tree: its schema type is what a validator would have given it
/// (the nodes of the engine have none, as no validator of the port annotates them).
/// </summary>
internal sealed class TestTypedElement(XdmQName name, XdmSchemaType? schemaType) : XdmElementNode(name), IXdmNode
{
    public XdmSchemaType? SchemaType => schemaType;
}
