// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Tests.Schema;

/// <summary>A global element declaration of the schema of the tests, the head of its substitution group.</summary>
internal sealed class TestElementDeclaration(XdmQName name, IXdmTypeDefinition type, bool nillable = false) : IXdmElementDeclaration
{
    private readonly List<TestElementDeclaration> members = [];

    public XdmQName Name => name;

    public IXdmTypeDefinition TypeDefinition => type;

    public bool IsNillable => nillable;

    public bool IsAbstract => false;

    /// <summary>Add a member of the substitution group of this declaration.</summary>
    public TestElementDeclaration AddMember(TestElementDeclaration member)
    {
        this.members.Add(member);
        return this;
    }

    public IXdmElementDeclaration? GetSubstitutionMember(XdmQName memberName)
    {
        if (name.Equals(memberName))
            return this;
        return this.members.Find(m => m.Name.Equals(memberName));
    }
}
