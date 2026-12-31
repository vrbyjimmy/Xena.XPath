// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Eval;

/// <summary>
/// Node tests of axis steps and the node kind tests of sequence types (XPath
/// 3.1 sections 3.3.2.1 and 2.5.5). Nodes of a schema-validated tree carry their
/// XdmSchemaType, which answers the derivation questions; only
/// built-in type names can occur in a kind test, as there are no in-scope
/// schema types. Otherwise, unless a node carries an explicit annotation with a
/// built-in type (see IXdmNode.getTypeAnnotation()), every element is
/// annotated <c>xs:untyped</c>, every attribute
/// <c>xs:untypedAtomic</c>, and nothing is nilled.
/// </summary>
public sealed class NodeTestMatcher
{
    private static readonly NodeTestMatcher Instance = new NodeTestMatcher();

    private NodeTestMatcher()
    { }

    private static bool IsUntypedAnnotationOf(XdmQName typeName, bool element)
    {
        if (!XdmConstants.NsXs.Equals(typeName.NamespaceUri))
            return false;
        var local = typeName.LocalName;
        if (element)
            return "untyped".Equals(local) || "anyType".Equals(local);
        return "untypedAtomic".Equals(local) ||
            "anyAtomicType".Equals(local) ||
            "anySimpleType".Equals(local) ||
            "anyType".Equals(local);
    }

    private static bool IsSchemaTypeOf(XdmSchemaType schemaType, XdmQName typeName)
    {
        var @namespace = typeName.NamespaceUri;
        var local = typeName.LocalName;
        if (!XdmConstants.NsXs.Equals(@namespace))
            return schemaType.IsDerivedFrom(@namespace, local);
        switch (local)
        {
            case "anyType":
                return true;
            case "anySimpleType":
                return schemaType.IsSimple;
            case "untyped":
            case "untypedAtomic":
                return false;
            case "anyAtomicType":
                {
                    // Atomic: a simple type derived by restriction from a primitive type,
                    // so neither a list nor a union
                    var @base = schemaType.AtomicBase;
                    return schemaType.IsSimple &&
                        !schemaType.IsList &&
                        @base != null &&
                                  schemaType.IsDerivedFrom(XdmConstants.NsXs, @base.LocalName);
                }
            case "numeric":
                // The union of its member types
                return schemaType.IsDerivedFrom(XdmConstants.NsXs, "double") ||
                    schemaType.IsDerivedFrom(XdmConstants.NsXs, "float") ||
                    schemaType.IsDerivedFrom(XdmConstants.NsXs, "decimal");
            default:
                return schemaType.IsDerivedFrom(XdmConstants.NsXs, local);
        }
    }

    /// <summary>
    /// Whether the type annotation of a node is or derives from a named type of
    /// a kind test. A node with a schema type answers through it; a node with an
    /// explicit built-in annotation uses the built-in hierarchy of
    /// Object) (a non-built-in name
    /// gives <c>false</c>); any other node counts as
    /// <c>xs:untyped</c> (element) or <c>xs:untypedAtomic</c>
    /// (attribute).
    /// </summary>
    private static bool IsAnnotationOf(IXdmNode node, XdmQName typeName, bool element)
    {
        var schemaType = node.SchemaType;
        if (schemaType != null)
            return IsSchemaTypeOf(schemaType, typeName);
        var annotation = node.TypeAnnotation;
        if (annotation == null)
            return IsUntypedAnnotationOf(typeName, element);
        return IsSchemaTypeDerivedFrom(ResolveSchemaType(annotation), ResolveSchemaType(typeName));
    }

    private static bool IsPureUnion(IXdmTypeDefinition type)
    {
        // A union with facets, also those of a union it restricts, is no pure union type
        // (XPath 3.1 section 2.5.6.1): a member escapes the facets
        if (type.Variety != XdmSimpleVariety.Union || type.HasUnionFacets)
            return false;
        foreach (var member in type.MemberTypes)
            if (member.Variety != XdmSimpleVariety.Atomic && !IsPureUnion(member))
                return false;
        return true;
    }

    /// <summary>
    /// derives-from(AT, ET) of XPath 3.1 section 2.5.6.1: derivation by
    /// restriction or extension, or membership in a pure union type
    /// (transitively).
    /// </summary>
    private static bool DerivesFrom(IXdmTypeDefinition type, IXdmTypeDefinition target)
    {
        if (type.IsDerivedFrom(target))
            return true;
        if (IsPureUnion(target))
            foreach (var member in target.MemberTypes)
                if (DerivesFrom(type, member))
                    return true;
        return false;
    }

    private static bool IsAnnotationDerivedFrom(IXdmNode node, IXdmTypeDefinition type, bool element)
    {
        var schemaType = node.SchemaType;
        var typeName = type.Name;
        if (schemaType != null)
        {
            var nodeType = schemaType.Definition;
            if (nodeType != null)
                return DerivesFrom(nodeType, type);
            return typeName != null && schemaType.IsDerivedFrom(typeName.NamespaceUri, typeName.LocalName);
        }
        return typeName != null && IsAnnotationOf(node, typeName, element);
    }

    /// <summary>
    /// schema-element(N) (XPath 3.1 section 2.5.5.4): the name is N or in its
    /// substitution group, the type annotation derives from the type of the
    /// declaration of that name, and a nilled element needs a nillable
    /// declaration.
    /// </summary>
    private static bool MatchesSchemaElement(NodeTest test, IXdmNode node)
    {
        var head = test.ElementDeclaration;
        if (head == null || !node.IsElement)
            return false;
        var decl = head.GetSubstitutionMember(node.Name!);
        if (decl == null)
            return false;
        if (node.IsNilled && !decl.IsNillable)
            return false;
        return IsAnnotationDerivedFrom(node, decl.TypeDefinition, true);
    }

    /// <summary>
    /// schema-attribute(N) (XPath 3.1 section 2.5.5.6): an attribute named N
    /// whose type annotation derives from the type of the declaration. A test
    /// without a resolved declaration matches nothing.
    /// </summary>
    private static bool MatchesSchemaAttribute(NodeTest test, IXdmNode node)
    {
        var decl = test.AttributeDeclaration;
        if (decl == null || !node.IsAttribute || !decl.Name.Equals(node.Name))
            return false;
        return IsAnnotationDerivedFrom(node, decl.TypeDefinition, false);
    }

    private static bool MatchesKindName(NodeTest test, IXdmNode node)
    {
        if (test.AnyName || test.Name == null)
            return true;
        return test.Name.Equals(node.Name);
    }

    /// <summary>
    /// Match a name test (XPath 3.1 section 3.3.2.1): <c>*</c> accepts
    /// every name, <c>*:local</c> compares the local name only,
    /// <c>prefix:*</c> (or <c>Q{uri}*</c>) the namespace URI only,
    /// and a QName the expanded name.
    /// </summary>
    private static bool MatchesNameTest(NodeTest test, XdmQName? nodeName)
    {
        if (test.AnyName)
            return true;
        if (nodeName == null)
            return false;
        var testName = test.Name;
        if (testName == null)
            return false;
        if (test.AnyNamespace)
            return testName.LocalName.Equals(nodeName.LocalName);
        if (test.AnyLocalName)
            return testName.NamespaceUri.Equals(nodeName.NamespaceUri);
        return testName.Equals(nodeName);
    }

    /// <summary>
    /// The content check of <c>document-node(E)</c> (XPath 3.1 section
    /// 2.5.5.2): the document has exactly one element child, which matches the
    /// inner test, and no text child that is not empty. Comments and processing
    /// instructions are allowed.
    /// </summary>
    private static bool MatchesDocumentInner(NodeTest inner, IXdmNode doc)
    {
        IXdmNode? element = null;
        var count = doc.ChildCount;
        for (var i = 0; i < count; ++i)
        {
            var child = doc.GetChildAtIndex(i);
            switch (child.Kind)
            {
                case XdmNodeKind.Element:
                    if (element != null)
                        return false;
                    element = child;
                    break;
                case XdmNodeKind.Text:
                    if (child.Value!.Length != 0)
                        return false;
                    break;
                default:
                    break;
            }
        }
        return element != null && MatchesKindTest(inner, element);
    }

    /// <summary>
    /// Get the kind of a node, for the common kinds by a type check on the engine's own node classes
    /// instead of IXdmNode.getKind(), an interface method that sees every node class
    /// (megamorphic) in the hot loops of steps and patterns.
    /// </summary>
    public static XdmNodeKind GetKind(IXdmNode node)
    {
        if (node is XdmElementNode)
            return XdmNodeKind.Element;
        if (node is XdmTextNode)
            return XdmNodeKind.Text;
        if (node is XdmAttributeNode)
            return XdmNodeKind.Attribute;
        return node.Kind;
    }

    /// <summary>Match a node test of an axis step.</summary>
    public static bool Matches(NodeTest test, IXdmNode node, XdmNodeKind principalKind)
    {
        if (test.Kind == NodeTestKind.Name)
        {
            // Optimisation: a type check and a name read from the one element or attribute class
            // instead of two calls of interface methods, which see every node class (megamorphic); this
            // test runs for every node an axis step or a pattern step visits
            if (principalKind == XdmNodeKind.Element && node is XdmElementNode element)
                return MatchesNameTest(test, element.Name);
            if (principalKind == XdmNodeKind.Attribute && node is XdmAttributeNode attr)
                return MatchesNameTest(test, attr.Name);
            if (node.Kind != principalKind)
                return false;
            return MatchesNameTest(test, node.Name);
        }
        return MatchesKindTest(test, node);
    }

    /// <summary>Match a kind test (anything but a name test) as used in sequence types.</summary>
    public static bool MatchesKindTest(NodeTest test, IXdmNode node)
    {
        var kind = GetKind(node);
        switch (test.Kind)
        {
            case NodeTestKind.Name:
                return kind == XdmNodeKind.Element && MatchesNameTest(test, node.Name);
            case NodeTestKind.AnyNode:
                return true;
            case NodeTestKind.Text:
                return kind == XdmNodeKind.Text;
            case NodeTestKind.Comment:
                return kind == XdmNodeKind.Comment;
            case NodeTestKind.ProcessingInstruction:
                return kind == XdmNodeKind.ProcessingInstruction &&
                    (test.Name == null || test.Name.LocalName.Equals(node.Name!.LocalName));
            case NodeTestKind.Element:
                if (kind != XdmNodeKind.Element || !MatchesKindName(test, node))
                    return false;
                if (test.TypeName == null)
                    return true;
                // A nilled element only matches a type followed by '?'
                if (node.IsNilled && !test.Nillable)
                    return false;
                if (test.TypeDefinition != null)
                    return IsAnnotationDerivedFrom(node, test.TypeDefinition, true);
                return IsAnnotationOf(node, test.TypeName, true);
            case NodeTestKind.Attribute:
                if (kind != XdmNodeKind.Attribute || !MatchesKindName(test, node))
                    return false;
                if (test.TypeDefinition != null)
                    return IsAnnotationDerivedFrom(node, test.TypeDefinition, false);
                return test.TypeName == null || IsAnnotationOf(node, test.TypeName, false);
            case NodeTestKind.Document:
                if (kind != XdmNodeKind.Document)
                    return false;
                return test.Inner == null || MatchesDocumentInner(test.Inner, node);
            case NodeTestKind.NamespaceNode:
                return kind == XdmNodeKind.Namespace;
            case NodeTestKind.SchemaElement:
                return MatchesSchemaElement(test, node);
            case NodeTestKind.SchemaAttribute:
                return MatchesSchemaAttribute(test, node);
            default:
                return false;
        }
    }

    /// <summary>
    /// Resolve the type name of a kind test to the built-in schema type hierarchy
    /// used by the subtype judgement: the atomic types, the four special types and
    /// the built-in list types.
    /// </summary>
    internal static object? ResolveSchemaType(XdmQName? typeName)
    {
        if (typeName == null || !XdmConstants.NsXs.Equals(typeName.NamespaceUri))
            return null;
        var local = typeName.LocalName;
        switch (local)
        {
            case "anyType":
            case "anySimpleType":
            case "untyped":
            case "NMTOKENS":
            case "IDREFS":
            case "ENTITIES":
                return local;
            default:
                return AtomicTypes.GetFromLocalName(local);
        }
    }

    /// <summary>
    /// The derivation judgement for the built-in schema types: anyType is the
    /// root, anySimpleType and untyped derive from it, anyAtomicType from
    /// anySimpleType, and the atomic types follow EAtomicType.
    /// </summary>
    internal static bool IsSchemaTypeDerivedFrom(object? derived, object? @base)
    {
        if (derived == null || @base == null)
            return false;
        if ("anyType".Equals(@base))
            return true;
        if ("anySimpleType".Equals(@base))
            return !"anyType".Equals(derived) && !"untyped".Equals(derived);
        if (@base is string)
            return @base.Equals(derived);
        if (@base is AtomicType baseType && derived is AtomicType derivedType)
            return derivedType.IsDerivedFrom(baseType);
        return false;
    }
}
