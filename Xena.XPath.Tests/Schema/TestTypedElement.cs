// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Schema;

/// <summary>An element of a schema-validated tree: its schema type is what a validator would have given it.</summary>
internal sealed class TestTypedElement : XdmElementNode
{
    public TestTypedElement(XdmQName name, XdmSchemaType? schemaType)
        : base(name)
    {
        this.SchemaType = schemaType;
    }
}
