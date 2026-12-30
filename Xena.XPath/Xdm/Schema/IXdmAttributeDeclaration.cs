// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Xdm.Schema;

/// <summary>A top-level attribute declaration.</summary>
public interface IXdmAttributeDeclaration
{
    /// <summary>Get the name of the declared attribute.</summary>
    XdmQName Name { get; }

    /// <summary>Get the type definition of the declared attribute.</summary>
    IXdmTypeDefinition TypeDefinition { get; }
}
