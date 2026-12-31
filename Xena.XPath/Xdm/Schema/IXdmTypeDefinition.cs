// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Xdm.Schema;

/// <summary>
/// A schema type definition of the schema component model, simple or complex. Two instances
/// describing the same component are equal.
/// </summary>
public interface IXdmTypeDefinition
{
    /// <summary>Get the name of the type.</summary>
    XdmQName? Name { get; }

    /// <summary>Check whether the type is anonymous.</summary>
    bool IsAnonymous => Name == null;

    /// <summary>Get the type annotation name of a node annotated with this type.</summary>
    XdmQName AnnotationName
    {
        get
        {
            var name = Name;
            return name != null ? name : new XdmQName("", "#anonymous");
        }
    }

    /// <summary>Check whether the definition is part of a full schema component model.</summary>
    bool HasComponentModel => true;

    /// <summary>Check whether the type is a complex type.</summary>
    bool IsComplex { get; }

    /// <summary>Get the content type.</summary>
    XdmContentType ContentType { get; }

    /// <summary>Get the simple type of the content.</summary>
    IXdmTypeDefinition? SimpleContentType { get; }

    /// <summary>Get the variety of a simple type.</summary>
    XdmSimpleVariety? Variety { get; }

    /// <summary>Get the item type of a list type.</summary>
    IXdmTypeDefinition? ItemType { get; }

    /// <summary>Get the member types of a union type.</summary>
    List<IXdmTypeDefinition> MemberTypes { get; }

    /// <summary>
    /// Check whether a union type has facets: a non-empty {facets} property, which a restriction of a union shares
    /// with the union it restricts (an assertion is a facet in XSD 1.1). Such a union is no pure union type
    /// (XPath 3.1 section 2.5.6.1). The default <c>false</c> is the answer of a provider without a component model.
    /// </summary>
    bool HasUnionFacets => false;

    /// <summary>Get the built-in atomic type of an atomic type.</summary>
    XdmQName? BuiltinAtomicType { get; }

    /// <summary>Get the base type definition.</summary>
    IXdmTypeDefinition? BaseType { get; }

    /// <summary>
    /// The schema derivation check: is this type the given type, or derived from it by restriction or
    /// extension? Union membership and list item types are not derivation steps here.
    /// </summary>
    bool IsDerivedFrom(IXdmTypeDefinition @base);

    /// <summary>
    /// The derivation check by name: is this type the named type, or derived from it by restriction or
    /// extension?
    /// </summary>
    bool IsDerivedFrom(XdmQName @base);

    /// <summary>Check whether the type is namespace-sensitive.</summary>
    bool IsNamespaceSensitive { get; }

    /// <summary>
    /// Validate a lexical value against this simple type (or the simple content type of a complex
    /// type).
    /// </summary>
    List<XdmTypedToken> Validate(string lexical, Func<string, string>? namespaceResolver);
}
