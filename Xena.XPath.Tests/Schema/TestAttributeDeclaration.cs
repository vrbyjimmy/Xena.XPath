// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Tests.Schema;

/// <summary>A global attribute declaration of the schema of the tests.</summary>
internal sealed class TestAttributeDeclaration(XdmQName name, IXdmTypeDefinition type) : IXdmAttributeDeclaration
{
    public XdmQName Name => name;

    public IXdmTypeDefinition TypeDefinition => type;
}
