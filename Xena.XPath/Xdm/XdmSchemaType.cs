// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Xdm;

/// <summary>
/// The schema type of a node of a schema-validated tree (see
/// IXdmSchemaSet): the type definition of the node together
/// with what XPath needs from it: the type annotation name, whether the type is simple, and the
/// built-in atomic type of the typed value. Instances are usually shared by all nodes of the same
/// type.
/// <para/>
/// With a provider that has no schema component model (the JDK validator,
/// IXdmTypeDefinition.hasComponentModel()), element-only and mixed content cannot be told
/// apart, so the typed value of an element with complex content is always the untyped string value,
/// and the members of a union type are not known.
/// </summary>
public sealed class XdmSchemaType
{
    private static readonly XdmQName AnySimpleType = new XdmQName(XdmConstants.NsXs, "anySimpleType");

    /// <summary>
    /// The built-in atomic types, every type before all of its base types, so the first one a type
    /// derives from is the most specific one.
    /// </summary>
    private static readonly string[] BuiltinAtomicTypes = { "ID",
        "IDREF",
        "ENTITY",
        "NCName",
        "Name",
        "NMTOKEN",
        "language",
        "token",
        "normalizedString",
        "string",
        "byte",
        "short",
        "int",
        "long",
        "unsignedByte",
        "unsignedShort",
        "unsignedInt",
        "unsignedLong",
        "positiveInteger",
        "nonNegativeInteger",
        "negativeInteger",
        "nonPositiveInteger",
        "integer",
        "decimal",
        "double",
        "float",
        "boolean",
        "dateTimeStamp",
        "dateTime",
        "date",
        "time",
        "yearMonthDuration",
        "dayTimeDuration",
        "duration",
        "gYearMonth",
        "gYear",
        "gMonthDay",
        "gDay",
        "gMonth",
        "hexBinary",
        "base64Binary",
        "anyURI",
        "QName",
        "NOTATION" };

    private readonly IXdmTypeDefinition type;
    private readonly IXdmTypeDefinition valueType;
    private readonly XdmQName name;
    private readonly bool simple;
    private readonly bool list;
    private readonly XdmQName? atomicBase;

    /// <summary>
    /// Derive everything XPath asks for once. The name and the simple flag come from the node type,
    /// the rest from the value type: it is a list if its simple content type has list variety or if it
    /// is <c>xs:anySimpleType</c>. For a list the atomic base is the built-in type of the item
    /// type, and none for a complex type with list content; for anything else it is the most specific
    /// built-in atomic type the value type derives from (<c>FindBuiltinAtomicType</c>).
    /// </summary>
    private XdmSchemaType(IXdmTypeDefinition type, IXdmTypeDefinition valueType)
    {
        this.type = type;
        this.valueType = valueType;
        this.name = type.AnnotationName;
        this.simple = !type.IsComplex;
        // The typed value comes from the simple content of the value type; a
        // list is typed by its item type. As with the DOM TypeInfo derivation
        // checks of the validators: xs:anySimpleType counts as a list, and a
        // complex type with list content has no known built-in item type.
        var content = valueType.SimpleContentType;
        this.list = (content != null && content.Variety == XdmSimpleVariety.List) ||
            valueType.AnnotationName.Equals(AnySimpleType);
        if (this.list)
        {
            var item = content == null || valueType.IsComplex ? null : content.ItemType;
            this.atomicBase = item == null ? null : item.BuiltinAtomicType;
        }
        else
            this.atomicBase = FindBuiltinAtomicType(valueType.IsDerivedFrom)!;
    }

    /// <summary>Find the most specific built-in atomic type that a derivation check accepts.</summary>
    public static XdmQName? FindBuiltinAtomicType(Predicate<XdmQName> derivesFrom)
    {
        foreach (var builtin in BuiltinAtomicTypes)
        {
            var name = new XdmQName(XdmConstants.NsXs, builtin, "xs");
            if (derivesFrom(name))
                return name;
        }
        return null;
    }

    /// <summary>Create the annotation for a type definition.</summary>
    public static XdmSchemaType Of(IXdmTypeDefinition type, IXdmTypeDefinition valueType)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(valueType);
        return new XdmSchemaType(type, valueType);
    }

    /// <summary>Get the type definition of the node.</summary>
    public IXdmTypeDefinition TypeDefinition => this.type;

    /// <summary>Get the type definition the value was validated against.</summary>
    public IXdmTypeDefinition ValueTypeDefinition => this.valueType;

    /// <summary>Get the type definition of the node from a schema component model.</summary>
    public IXdmTypeDefinition? Definition => this.type.HasComponentModel ? type : null;

    /// <summary>Get the type definition the value was validated against from a schema component model.</summary>
    public IXdmTypeDefinition? ValueDefinition => this.valueType.HasComponentModel ? valueType : null;

    /// <summary>Get the name of the type.</summary>
    public XdmQName Name => this.name;

    /// <summary>Check whether the type is anonymous.</summary>
    public bool IsAnonymous => this.name.LocalName.StartsWith("#", StringComparison.Ordinal);

    /// <summary>Check whether the type is a simple type.</summary>
    public bool IsSimple => this.simple;

    /// <summary>Check whether the typed value is a list.</summary>
    public bool IsList => this.list;

    /// <summary>Get the built-in atomic type of the typed value.</summary>
    public XdmQName? AtomicBase => this.atomicBase;

    /// <summary>Check whether the typed value is a single value of exactly the given built-in atomic type.</summary>
    public bool HasAtomicBase(string atomicLocalName)
    {
        return !this.list && this.atomicBase != null && this.atomicBase.LocalName.Equals(atomicLocalName);
    }

    /// <summary>
    /// The schema derivation check: is this type the given type, or derived from it by restriction or
    /// extension? Union membership and list item types are not derivation steps here.
    /// </summary>
    public bool IsDerivedFrom(string @namespace, string localName)
    {
        if (@namespace.Equals(this.name.NamespaceUri) && localName.Equals(this.name.LocalName))
            return true;
        return this.type.IsDerivedFrom(new XdmQName(@namespace, localName));
    }

    public override string ToString()
    {
        return "XdmSchemaType[" + this.name + (this.list ? ", list of " : ", ") + this.atomicBase + "]";
    }
}
