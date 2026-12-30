// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Ops;

/// <summary>
/// Atomic values of user-defined simple types (schema-awareness): casting to
/// them, the typed value of a validated node, and the instance check.
/// </summary>
public sealed class SchemaTypeOps
{
    private static readonly SchemaTypeOps Instance = new SchemaTypeOps();

    private SchemaTypeOps()
    { }

    /// <summary>Check if a type definition is a built-in type.</summary>
    public static bool IsBuiltin(IXdmTypeDefinition type)
    {
        var name = type.Name;
        return name != null && XdmConstants.NsXs.Equals(name.NamespaceUri);
    }

    /// <summary>
    /// Turn validated tokens into atomic values, annotated with their
    /// user-defined type.
    /// </summary>
    public static XdmSequence ToAtomics(IEnumerable<XdmTypedToken> tokens, StaticContext? sc)
    {
        var builder = new XdmSequence.Builder();
        foreach (var token in tokens)
        {
            var type = AtomicTypes.GetFromLocalName(token.BuiltinType.LocalName);
            if (type == null)
                type = AtomicType.UntypedAtomic;
            XdmAtomic value;
            if (type == AtomicType.UntypedAtomic)
                value = XdmAtomic.Untyped(token.Lexical);
            else
                if (type == AtomicType.Notation)
                {
                    // xs:NOTATION is abstract, but a value of a type derived from it
                    // has the same value space as xs:QName
                    value = XdmAtomic.Of(AtomicType.Notation, AtomicCaster.CastFromString(token.Lexical, AtomicType.QName, sc).Value);
                }
                else
                    value = AtomicCaster.CastFromString(token.Lexical, type.Value, sc);
            builder.Add(IsBuiltin(token.Type) ? value : value.WithSchemaType(token.Type));
        }
        return builder.Build();
    }

    /// <summary>
    /// Cast an atomic value to a user-defined simple type (XPath 3.1 section
    /// 3.14.2 and the casting rules of F&amp;O 3.1 section 19.3).
    /// </summary>
    public static XdmSequence Cast(XdmAtomic value, IXdmTypeDefinition type, StaticContext sc)
    {
        string lexical;
        if (type.Variety == XdmSimpleVariety.Atomic)
        {
            var builtin = type.BuiltinAtomicType;
            var builtinType = builtin == null ? null : AtomicTypes.GetFromLocalName(builtin.LocalName);
            if (builtinType == null)
                throw XPathException.Type("Cannot cast to " + Describe(type));
            if ((builtinType.Value.IsDerivedFrom(AtomicType.QName) || builtinType.Value.IsDerivedFrom(AtomicType.Notation)) &&
                !value.Type.IsStringFamily &&
                value.Type != AtomicType.UntypedAtomic &&
                value.Type != AtomicType.QName &&
                value.Type != AtomicType.Notation)
                throw XPathException.Type("Cannot cast " + value.Type.QualifiedName + " to " + Describe(type));
            // Cast to the built-in base first: that gives the casting errors of
            // the primitive type and the canonical lexical form
            var @base = builtinType.Value.IsDerivedFrom(AtomicType.QName) || builtinType.Value.IsDerivedFrom(AtomicType.Notation)
                                                                                                                                                                                                                                              ? value
                                                                                                                                                                                                                                                  : AtomicCaster.Cast(value, builtinType.Value, sc);
            lexical = @base.Lexical;
        }
        else
        {
            if (type.Variety == XdmSimpleVariety.Union && !value.IsStringLike)
            {
                // A value that is not a string is cast to the member types in turn
                // (F&O 3.1 section 19.3.5)
                XPathException? last = null;
                foreach (var member in type.MemberTypes)
                    try
                    {
                        if (IsBuiltin(member))
                        {
                            var innerMember = AtomicTypes.GetFromLocalName(member.Name!.LocalName);
                            if (innerMember != null)
                                return XdmSequence.Of(AtomicCaster.Cast(value, innerMember.Value, sc));
                        }
                        else
                            return Cast(value, member, sc);
                    }
                    catch (XPathException ex)
                    {
                        last = ex;
                    }
                throw last != null ? last : XPathException.Type("Cannot cast to " + Describe(type));
            }
            if (type.Variety == XdmSimpleVariety.List && !value.IsStringLike)
                throw XPathException.Type("Cannot cast " + value.Type.QualifiedName + " to the list type " + Describe(type));
            lexical = value.Lexical;
        }
        // A QName (or NOTATION) value keeps its own namespace: its prefix is resolved by its binding, never
        // again by the namespaces of the expression
        if (value.Value is XdmQName qname && (value.Type == AtomicType.QName || value.Type == AtomicType.Notation))
            sc = qname.Prefix.Length == 0 ? new StaticContext().RemoveAllNamespacesExceptXml().SetDefaultElementNamespace(qname.NamespaceUri)
                : new StaticContext().RemoveAllNamespacesExceptXml().DeclareNamespace(qname.Prefix, qname.NamespaceUri);
        Func<string, string> resolver = prefix => prefix.Length == 0 ? sc.DefaultElementNamespace
            : sc.GetNamespaceUri(prefix)!;
        try
        {
            return ToAtomics(type.Validate(lexical, resolver), sc);
        }
        catch (XdmValidationException ex)
        {
            throw XPathException.Of("FORG0001", "Cannot cast '" + lexical + "' to " + Describe(type) + ": " + ex.Message);
        }
    }


    private static string Describe(IXdmTypeDefinition type)
    {
        var name = type.Name;
        return name != null ? name.EQName : "an anonymous type";
    }

    /// <summary>
    /// The instance check of an atomic value against a user-defined atomic or
    /// union type (or a built-in member of a union).
    /// </summary>
    public static bool IsInstance(XdmAtomic value, IXdmTypeDefinition type)
    {
        if (type.Variety == XdmSimpleVariety.Union)
        {
            foreach (var member in type.MemberTypes)
                if (IsInstance(value, member))
                    return true;
            return false;
        }
        var annotation = value.SchemaType;
        if (annotation != null)
            return annotation.IsDerivedFrom(type);
        if (!IsBuiltin(type))
            return false;
        var builtinType = AtomicTypes.GetFromLocalName(type.Name!.LocalName);
        return builtinType != null && value.Type.IsDerivedFrom(builtinType.Value);
    }
}
