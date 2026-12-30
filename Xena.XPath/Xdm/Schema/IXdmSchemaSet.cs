// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Xdm.Schema;

/// <summary>
/// A compiled set of schema components (the in-scope schema definitions of a stylesheet or an XPath
/// expression), including the built-in types. Immutable and thread-safe. Created by
/// XdmSchemaSupport.
/// </summary>
public interface IXdmSchemaSet
{
    /// <summary>Find a type definition by name.</summary>
    IXdmTypeDefinition? GetTypeDefinition(XdmQName name);

    /// <summary>Find a top-level element declaration by name.</summary>
    IXdmElementDeclaration? GetElementDeclaration(XdmQName name);

    /// <summary>Find a top-level attribute declaration by name.</summary>
    IXdmAttributeDeclaration? GetAttributeDeclaration(XdmQName name);

    /// <summary>
    /// Validate an element (with its subtree) in place: on success every element and attribute of the
    /// subtree carries the type annotation the validation gave it, nilled and the schema ID kinds are
    /// set, and elements that were not assessed are annotated <c>xs:anyType</c>.
    /// </summary>
    void ValidateElement(IXdmNode element, IXdmTypeDefinition? type, bool documentLevel);

    /// <summary>
    /// Validate a document in place, strictly: the document element must be declared, and the
    /// document-level constraints (ID uniqueness, IDREF targets) are checked. On success the tree
    /// carries the schema information as after
    /// boolean), default attributes and default
    /// element content are added, and whitespace text nodes in element-only content are removed. ID
    /// kinds from the DTD are kept unless the schema gives one. Schema location hints in the document
    /// are not followed.
    /// </summary>
    void ValidateDocument(IXdmNode document);
}
