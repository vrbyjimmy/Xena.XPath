// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// A type definition of the small schema of the tests: a built-in atomic type, a restriction of one
/// by a facet, a list, a union or a complex type. The engine sees schemas only through
/// <see cref="IXdmTypeDefinition"/>, so this stands in for a schema provider.
/// </summary>
internal sealed class TestTypeDefinition : IXdmTypeDefinition
{
    private TestTypeDefinition(XdmQName? name)
    {
        this.Name = name;
    }

    public XdmQName? Name { get; }

    public bool HasComponentModel { get; set; } = true;

    public bool IsComplex { get; private init; }

    public XdmContentType ContentType { get; private init; } = XdmContentType.Simple;

    public IXdmTypeDefinition? SimpleContentType => this.IsComplex ? this.Content : this;

    public XdmSimpleVariety? Variety { get; private init; }

    public IXdmTypeDefinition? ItemType { get; private init; }

    public List<IXdmTypeDefinition> MemberTypes { get; private init; } = [];

    public bool HasUnionFacets { get; private init; }

    public XdmQName? BuiltinAtomicType { get; private init; }

    public IXdmTypeDefinition? BaseType { get; private init; }

    public bool IsNamespaceSensitive => this.BuiltinAtomicType is { LocalName: "QName" or "NOTATION" } || (this.IsComplex && this.Content is { IsNamespaceSensitive: true });

    /// <summary>The simple content of a complex type.</summary>
    private TestTypeDefinition? Content { get; init; }

    /// <summary>The facet of a restriction: whether a lexical form of the base type is allowed.</summary>
    private Func<string, bool>? Facet { get; init; }

    /// <summary>A built-in atomic type of XML Schema (xs:integer, xs:date...).</summary>
    public static TestTypeDefinition Builtin(string localName)
    {
        var name = new XdmQName(XdmConstants.NsXs, localName, "xs");
        return new TestTypeDefinition(name) { Variety = XdmSimpleVariety.Atomic, BuiltinAtomicType = name };
    }

    /// <summary>An atomic type restricting another one by a facet.</summary>
    public static TestTypeDefinition Restriction(XdmQName? name, TestTypeDefinition @base, Func<string, bool> facet)
    {
        return new TestTypeDefinition(name) { Variety = XdmSimpleVariety.Atomic, BuiltinAtomicType = @base.BuiltinAtomicType, BaseType = @base, Facet = facet };
    }

    public static TestTypeDefinition List(XdmQName name, TestTypeDefinition itemType)
    {
        return new TestTypeDefinition(name) { Variety = XdmSimpleVariety.List, ItemType = itemType };
    }

    public static TestTypeDefinition Union(XdmQName name, params TestTypeDefinition[] members)
    {
        return new TestTypeDefinition(name) { Variety = XdmSimpleVariety.Union, MemberTypes = [.. members] };
    }

    /// <summary>A union type with facets of its own (a pattern or an enumeration): no pure union type.</summary>
    public static TestTypeDefinition FacetedUnion(XdmQName name, params TestTypeDefinition[] members)
    {
        return new TestTypeDefinition(name) { Variety = XdmSimpleVariety.Union, MemberTypes = [.. members], HasUnionFacets = true };
    }

    /// <summary>A complex type; one of simple content has the given simple type as its content.</summary>
    public static TestTypeDefinition Complex(XdmQName name, XdmContentType contentType, TestTypeDefinition? content = null, TestTypeDefinition? @base = null)
    {
        return new TestTypeDefinition(name) { IsComplex = true, ContentType = contentType, Content = content, BaseType = @base };
    }

    public bool IsDerivedFrom(IXdmTypeDefinition @base)
    {
        for (IXdmTypeDefinition? type = this; type != null; type = type.BaseType)
            if (ReferenceEquals(type, @base))
                return true;
        return false;
    }

    public bool IsDerivedFrom(XdmQName @base)
    {
        if (XdmConstants.NsXs.Equals(@base.NamespaceUri) &&
            (@base.LocalName == "anyType" || (@base.LocalName == "anySimpleType" && !this.IsComplex)))
            return true;
        for (IXdmTypeDefinition? type = this; type != null; type = type.BaseType)
            if (@base.Equals(type.Name))
                return true;
        if (this.Variety != XdmSimpleVariety.Atomic || this.BuiltinAtomicType == null || !XdmConstants.NsXs.Equals(@base.NamespaceUri))
            return false;
        var own = AtomicTypes.GetFromLocalName(this.BuiltinAtomicType.LocalName);
        var target = AtomicTypes.GetFromLocalName(@base.LocalName);
        return own != null && target != null && own.Value.IsDerivedFrom(target.Value);
    }

    public List<XdmTypedToken> Validate(string lexical, Func<string, string>? namespaceResolver)
    {
        if (this.IsComplex)
        {
            if (this.Content == null)
                throw new XdmValidationException(this.Name + " has no simple content");
            return this.Content.Validate(lexical, namespaceResolver);
        }
        switch (this.Variety)
        {
            case XdmSimpleVariety.List:
                var items = new List<XdmTypedToken>();
                foreach (var token in lexical.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    items.AddRange(this.ItemType!.Validate(token, namespaceResolver));
                return items;
            case XdmSimpleVariety.Union:
                foreach (var member in this.MemberTypes)
                    try
                    {
                        return member.Validate(lexical, namespaceResolver);
                    }
                    catch (XdmValidationException)
                    {
                        // The next member
                    }
                throw new XdmValidationException("'" + lexical + "' is valid for no member of " + this.Name);
            default:
                var value = lexical.Trim();
                if (this.BaseType != null)
                    this.BaseType.Validate(value, namespaceResolver);
                else
                    if (this.IsNamespaceSensitive)
                    {
                        var colon = value.IndexOf(':', StringComparison.Ordinal);
                        if (colon > 0 && string.IsNullOrEmpty(namespaceResolver?.Invoke(value[..colon])))
                            throw new XdmValidationException("No namespace is bound to the prefix of '" + value + "'");
                    }
                    else
                        try
                        {
                            AtomicCaster.CastFromString(value, AtomicTypes.GetFromLocalName(this.BuiltinAtomicType!.LocalName)!.Value, null);
                        }
                        catch (XPathException ex)
                        {
                            throw new XdmValidationException(ex.Message);
                        }
                if (this.Facet != null && !this.Facet(value))
                    throw new XdmValidationException("'" + value + "' breaks a facet of " + this.Name);
                return [new XdmTypedToken(value, this.BuiltinAtomicType!, this)];
        }
    }

    public override string ToString() => this.Name?.EQName ?? "#anonymous";
}
