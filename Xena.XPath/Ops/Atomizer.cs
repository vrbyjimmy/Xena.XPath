// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Ops;

/// <summary>
/// fn:data and effective boolean value. Owner: atomic-values workstream.
/// <para/>
/// Atomisation (XPath 3.1 section 2.4.2) with the typed value of nodes (dm:typed-value of XDM 3.1),
/// the effective boolean value (XPath 3.1 section 2.4.3) and the string value of fn:string.
/// </summary>
public sealed class Atomizer
{
    private static readonly Atomizer Instance = new Atomizer();

    private Atomizer()
    { }


    private static string Describe(IXdmItem item)
    {
        if (item is XdmMap)
            return "a map";
        if (item is XdmArray)
            return "an array";
        if (item is IXdmFunction)
            return "a function item";
        return item.GetType().Name;
    }

    /// <summary>The namespaces of a node, for typed values of type xs:QName and xs:NOTATION.</summary>
    private static StaticContext GetNamespaceContext(IXdmNode node)
    {
        var element = node.IsElement ? node : node.Parent;
        // Only the namespaces in scope on the node, not those a new static context declares (xs, fn...)
        var ret = new StaticContext().RemoveAllNamespacesExceptXml();
        if (element != null)
            foreach (var entry in element.GetInScopeNamespaces())
                if (entry.Key.Length == 0)
                    ret.SetDefaultElementNamespace(entry.Value);
                else
                    ret.DeclareNamespace(entry.Key, entry.Value);
        return ret;
    }

    /// <summary>Typed value of a node of a schema-validated tree (XDM 3.1 sections 6.2.4 and 6.3.4).</summary>
    private static void AddSchemaTypedValue(IXdmNode node, XdmSchemaType schemaType, XdmSequence.Builder builder)
    {
        if (node.IsNilled)
            return;
        var @base = schemaType.AtomicBase;
        var type = @base == null ? null : AtomicTypes.GetFromLocalName(@base.LocalName);
        if (type == null)
        {
            // Complex content (mixed or element-only cannot be told apart), or a
            // simple type whose built-in base is unknown
            builder.Add(XdmAtomic.Untyped(node.StringValue));
            return;
        }
        var namespaces = type == AtomicType.QName || type == AtomicType.Notation
            ? GetNamespaceContext(node)
                                                                                                                                                                                                    : null;
        var value = node.StringValue;
        if (schemaType.IsList)
        {
            foreach (var token in XsdLexical.CollapseWhitespace(value).Split(" "))
                if (token.Length != 0)
                    builder.Add(AtomicCaster.CastFromString(token, type.Value, namespaces));
        }
        else
            builder.Add(AtomicCaster.CastFromString(value, type.Value, namespaces));
    }

    /// <summary>
    /// Typed value of a node validated with the schema component model available (native validator):
    /// content types are known, and values of user-defined types, lists and unions are typed item by
    /// item.
    /// </summary>
    private static bool AddDefinitionTypedValue(IXdmNode node, IXdmTypeDefinition type, XdmSequence.Builder builder)
    {
        if (node.IsNilled)
            return true;
        switch (type.ContentType)
        {
            case XdmContentType.Empty:
                return true;
            case XdmContentType.ElementOnly:
                throw XPathException.Of("FOTY0012", "The element " +
                    node.Name!.EQName +
                    " has element-only content and therefore no typed value");
            case XdmContentType.Mixed:
                builder.Add(XdmAtomic.Untyped(node.StringValue));
                return true;
            default:
                break;
        }
        var simple = type.SimpleContentType;
        if (simple == null || simple.Variety == null)
        {
            builder.Add(XdmAtomic.Untyped(node.StringValue));
            return true;
        }
        var namespaces = simple.IsNamespaceSensitive ? GetNamespaceContext(node) : null;
        try
        {
            Func<string, string>? resolver = namespaces == null ? null
                : prefix => prefix.Length == 0 ? namespaces.DefaultElementNamespace : namespaces.GetNamespaceUri(prefix)!;
            builder.AddAll(SchemaTypeOps.ToAtomics(simple.Validate(node.StringValue, resolver), namespaces));
            return true;
        }
        catch (XdmValidationException)
        {
            // Not valid (e.g. changed after validation): fall back
            return false;
        }
    }

    /// <summary>
    /// Add the typed value of a node. For a node with a schema type, the schema component model is
    /// used if available (<c>AddDefinitionTypedValue</c>); if it is missing or the value no longer
    /// validates, the built-in atomic base of the schema type is used
    /// (<c>AddSchemaTypedValue</c>). Otherwise a node annotated with a built-in atomic type
    /// (<c>xs:*</c>) gets its string value cast to that type, without a namespace context.
    /// Every other node gets its string value, as xs:string for comments, processing instructions and
    /// namespace nodes and as xs:untypedAtomic for all other kinds.
    /// </summary>
    private static void AddTypedValue(IXdmNode node, XdmSequence.Builder builder)
    {
        var schemaType = node.SchemaType;
        if (schemaType != null)
        {
            var definition = schemaType.Definition;
            if (definition == null || !AddDefinitionTypedValue(node, definition, builder))
                AddSchemaTypedValue(node, schemaType, builder);
            return;
        }

        var annotation = node.TypeAnnotation;
        if (annotation != null && XdmConstants.NsXs.Equals(annotation.NamespaceUri))
        {
            // A node annotated with a built-in atomic type has a typed value of it
            var type = AtomicTypes.GetFromLocalName(annotation.LocalName);
            if (type != null)
            {
                builder.Add(AtomicCaster.CastFromString(node.StringValue, type.Value, null));
                return;
            }
        }
        builder.Add((node.Kind) switch
        {
            XdmNodeKind.Comment or XdmNodeKind.ProcessingInstruction or XdmNodeKind.Namespace => XdmAtomic.String(node.StringValue),
            _ => XdmAtomic.Untyped(node.StringValue),
        });
    }

    /// <summary>
    /// Add the atomised form of an item that is not an array: an atomic value itself, the typed value
    /// of a node.
    /// </summary>
    private static void AtomizeNonArray(IXdmItem item, XdmSequence.Builder builder)
    {
        if (item is XdmAtomic atomic)
            builder.Add(atomic);
        else
            if (item is IXdmNode node)
                AddTypedValue(node, builder);
            else
                throw XPathException.Of("FOTY0013", "Cannot atomize " + Describe(item));
    }

    /// <summary>Add the atomised form of one item; arrays are flattened without recursion.</summary>
    private static void AtomizeItem(IXdmItem item, XdmSequence.Builder builder)
    {
        if (!(item is XdmArray array))
        {
            AtomizeNonArray(item, builder);
            return;
        }
        // Explicit stack of member iterators: the nesting depth is input
        // controlled
        Deque<IEnumerator<IXdmItem>> stack = new();
        for (var i = array.Count - 1; i >= 0; --i)
            stack.Push(array.Get(i).GetEnumerator());
        while (stack.Count != 0)
        {
            var it = stack.Peek();
            if (!it!.MoveNext())
            {
                stack.Pop();
                continue;
            }
            var cur = it.Current;
            if (cur is XdmArray inner)
            {
                for (var i = inner.Count - 1; i >= 0; --i)
                    stack.Push(inner.Get(i).GetEnumerator());
            }
            else
                AtomizeNonArray(cur, builder);
        }
    }

    /// <summary>
    /// The typed value of a node of an untyped tree without building a sequence: for a node without
    /// schema type and without type annotation it is the one value
    /// <c>GetTypedValues</c> gives, xs:string of the string value for comments,
    /// processing instructions and namespace nodes and xs:untypedAtomic of it for all other kinds.
    /// </summary>
    public static XdmAtomic? GetUntypedValue(IXdmNode node)
    {
        if (node.SchemaType != null || node.TypeAnnotation != null)
            return null;
        return (node.Kind) switch
        {
            XdmNodeKind.Comment or XdmNodeKind.ProcessingInstruction or XdmNodeKind.Namespace => XdmAtomic.String(node.StringValue),
            _ => XdmAtomic.Untyped(node.StringValue),
        };
    }

    /// <summary>
    /// Atomise a sequence: nodes give their typed value (xs:untypedAtomic for documents, elements,
    /// attributes and text without schema; xs:string for comments, processing instructions and
    /// namespace nodes), arrays are flattened recursively, atomic values stay.
    /// </summary>
    public static XdmSequence Atomize(XdmSequence seq)
    {
        var size = seq.Count;
        var firstNonAtomic = 0;
        while (firstNonAtomic < size && seq[firstNonAtomic] is XdmAtomic)
            firstNonAtomic++;
        if (firstNonAtomic == size)
            return seq;
        var builder = new XdmSequence.Builder();
        for (var i = 0; i < firstNonAtomic; ++i)
            builder.Add(seq[i]);
        for (var i = firstNonAtomic; i < size; ++i)
            AtomizeItem(seq[i], builder);
        return builder.Build();
    }

    /// <summary>
    /// The typed value of a node: for a node of a schema-validated tree the value cast to the built-in
    /// base of its schema type (a sequence for list types, empty for nilled elements, the untyped
    /// string value for complex content); the value cast to the annotated type for a node annotated
    /// with a built-in atomic type; xs:string for comments, processing instructions and namespace
    /// nodes; otherwise xs:untypedAtomic of the string value.
    /// <para/>
    /// Without the schema component model (XdmSchemaType.getDefinition() is
    /// <c>null</c>) the JDK validator does not tell element-only from mixed content, so an
    /// element with element-only content has the untyped string value instead of raising FOTY0012.
    /// With the schema component model FOTY0012 is raised for element-only content.
    /// </summary>
    public static XdmSequence GetTypedValues(IXdmNode node)
    {
        var builder = new XdmSequence.Builder();
        AddTypedValue(node, builder);
        return builder.Build();
    }

    /// <summary>
    /// The typed value of a node whose typed value is a single atomic value, see
    /// <c>GetTypedValues</c>.
    /// </summary>
    public static XdmAtomic GetTypedValue(IXdmNode node)
    {
        var values = GetTypedValues(node);
        if (values.Count != 1)
            throw XPathException.Of("XPTY0004", "The typed value of the node consists of " + values.Count + " atomic values");
        return (XdmAtomic)values[0];
    }

    /// <summary>Compute the effective boolean value of a sequence.</summary>
    public static bool GetEffectiveBooleanValue(XdmSequence seq)
    {
        if (seq.IsEmpty)
            return false;
        var first = seq[0];
        if (first is IXdmNode)
            return true;
        if (seq.Count > 1)
            throw XPathException.Of("FORG0006", "The effective boolean value of a sequence of " +
                seq.Count +
                " items starting with an atomic value or function is not defined");
        if (first is XdmAtomic atomic)
        {
            var type = atomic.Type;
            if (type == AtomicType.Boolean)
                return atomic.BooleanValue;
            if (atomic.IsStringLike)
                return atomic.StringValue.Length != 0;
            if (type.IsNumeric)
            {
                var payload = atomic.Value;
                if (payload is BigInteger bi)
                    return bi.Signum != 0;
                if (payload is BigDecimal bd)
                    return bd.Signum != 0;
                var d = atomic.GetAsDouble();
                return d != 0 && !double.IsNaN(d);
            }
            throw XPathException.Of("FORG0006", "The effective boolean value of a value of type " +
                type.QualifiedName +
                " is not defined");
        }
        throw XPathException.Of("FORG0006", "The effective boolean value of " + Describe(first) + " is not defined");
    }

    /// <summary>Get the string value of an item.</summary>
    public static string GetStringValue(IXdmItem item)
    {
        if (item is XdmAtomic atomic)
            return atomic.Lexical;
        if (item is IXdmNode node)
            return node.StringValue;
        throw XPathException.Of("FOTY0014", "The string value of " + Describe(item) + " is not defined");
    }
}
