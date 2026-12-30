// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Xdm.Schema;

/// <summary>A top-level element declaration.</summary>
public interface IXdmElementDeclaration
{
    /// <summary>Get the name of the declared element.</summary>
    XdmQName Name { get; }

    /// <summary>Get the type definition of the declared element.</summary>
    IXdmTypeDefinition TypeDefinition { get; }

    /// <summary>Check whether the declaration is nillable.</summary>
    bool IsNillable { get; }

    /// <summary>Check whether the declaration is abstract.</summary>
    bool IsAbstract { get; }

    /// <summary>Find a declaration by name in the substitution group of this declaration.</summary>
    IXdmElementDeclaration? GetSubstitutionMember(XdmQName name);
}
