// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Eval;

/// <summary>
/// SequenceType matching (XPath 3.1 section 2.5.5), the subtype judgements
/// (section 2.5.6) and the function conversion rules (section 3.1.5.2).
/// Owner: evaluator workstream.
/// </summary>
public sealed class SequenceTypeMatcher
{
    /// <summary><c>xs:anyAtomicType</c>: the parameter type of a map as function.</summary>
    internal static readonly SeqType AnyAtomicOne = SeqType.Of(ItemType.Atomic(AtomicType.AnyAtomicType), Occurrence.One);
    /// <summary><c>xs:integer</c>: the parameter type of an array as function.</summary>
    internal static readonly SeqType IntegerOne = SeqType.Of(ItemType.Atomic(AtomicType.Integer), Occurrence.One);

    private static readonly SequenceTypeMatcher Instance = new SequenceTypeMatcher();

    private SequenceTypeMatcher()
    { }

    private static bool IsItemStar(SeqType type)
    {
        return !type.Empty &&
            type.Occurrence == Occurrence.ZeroOrMore &&
            type.ItemType!.Kind == ItemType.ItemKind.Item;
    }

    private static bool MatchesOccurrence(int count, Occurrence occ)
    {
        switch (occ)
        {
            case Occurrence.One:
                return count == 1;
            case Occurrence.ZeroOrOne:
                return count <= 1;
            case Occurrence.OneOrMore:
                return count >= 1;
            default:
                return true;
        }
    }

    private static int GetMinOccurs(Occurrence occ)
    {
        return occ == Occurrence.One || occ == Occurrence.OneOrMore ? 1 : 0;
    }

    private static bool IsUnboundedOccurs(Occurrence occ)
    {
        return occ.AllowsMany();
    }

    private static string GetOccurrenceSuffix(Occurrence occ)
    {
        switch (occ)
        {
            case Occurrence.ZeroOrOne:
                return "?";
            case Occurrence.ZeroOrMore:
                return "*";
            case Occurrence.OneOrMore:
                return "+";
            default:
                return "";
        }
    }

    /// <summary>
    /// The notation of a node test for messages, close to the XPath syntax:
    /// names as EQNames (<c>Q{uri}local</c>), <c>*</c> for a
    /// wildcard, the type annotation of <c>element(N, T)</c> and
    /// <c>attribute(N, T)</c> with <c>?</c> if nillable, and the
    /// inner test of <c>document-node(...)</c>.
    /// </summary>
    private static string GetNodeTestAsString(NodeTest test)
    {
        var name = test.AnyName ? "*" : test.Name == null ? "" : test.Name.EQName;
        switch (test.Kind)
        {
            case NodeTestKind.Name:
                return name;
            case NodeTestKind.AnyNode:
                return "node()";
            case NodeTestKind.Text:
                return "text()";
            case NodeTestKind.Comment:
                return "comment()";
            case NodeTestKind.ProcessingInstruction:
                return "processing-instruction(" + name + ")";
            case NodeTestKind.Element:
            case NodeTestKind.Attribute:
                {
                    var kind = test.Kind == NodeTestKind.Element ? "element(" : "attribute(";
                    if (test.TypeName != null)
                        return kind +
                            (name.Length == 0 ? "*" : name) +
                            ", " +
                            test.TypeName.EQName +
                            (test.Nillable ? "?" : "") +
                            ")";
                    return kind + name + ")";
                }
            case NodeTestKind.Document:
                return "document-node(" + (test.Inner == null ? "" : GetNodeTestAsString(test.Inner)) + ")";
            case NodeTestKind.NamespaceNode:
                return "namespace-node()";
            case NodeTestKind.SchemaElement:
                return "schema-element(" + name + ")";
            case NodeTestKind.SchemaAttribute:
                return "schema-attribute(" + name + ")";
            default:
                return test.Kind.ToString();
        }
    }

    /// <summary>Get the notation of an item type for messages.</summary>
    public static string GetItemTypeAsString(ItemType type)
    {
        switch (type.Kind)
        {
            case ItemType.ItemKind.Item:
                return "item()";
            case ItemType.ItemKind.Atomic:
                if (type.SchemaType != null)
                    return type.SchemaType.Name != null ? type.SchemaType.Name.EQName : "(anonymous type)";
                return type.AtomicType!.Value.QualifiedName;
            case ItemType.ItemKind.Node:
                return GetNodeTestAsString(type.NodeTest!);
            case ItemType.ItemKind.Function:
                {
                    if (type.Wildcard || type.ReturnType == null)
                        return "function(*)";
                    var sb = new StringBuilder("function(");
                    var @params = type.ParamTypes;
                    if (@params != null)
                        for (var i = 0; i < @params.Count; ++i)
                        {
                            if (i > 0)
                                sb.Append(", ");
                            sb.Append(GetAsString(@params[i]));
                        }
                    return sb.Append(") as ").Append(GetAsString(type.ReturnType)).ToString();
                }
            case ItemType.ItemKind.Map:
                if (type.Wildcard || type.ValueType == null)
                    return "map(*)";
                return "map(" +
                    type.MapKeyType!.Value.QualifiedName +
                    ", " +
                    GetAsString(type.ValueType) +
                    ")";
            case ItemType.ItemKind.Array:
                if (type.Wildcard || type.ValueType == null)
                    return "array(*)";
                return "array(" + GetAsString(type.ValueType) + ")";
            default:
                return type.Kind.ToString();
        }
    }

    /// <summary>Get the notation of a sequence type for messages.</summary>
    public static string GetAsString(SeqType type)
    {
        if (type.Empty)
            return "empty-sequence()";
        var item = GetItemTypeAsString(type.ItemType!);
        var suffix = GetOccurrenceSuffix(type.Occurrence);
        if (suffix.Length != 0 && type.ItemType!.Kind == ItemType.ItemKind.Function && item.IndexOf(" as ", StringComparison.Ordinal) > 0)
            return "(" + item + ")" + suffix;
        return item + suffix;
    }


    private static string DescribeItem(IXdmItem item)
    {
        if (item is XdmAtomic atomic)
            return "a value of type " + atomic.Type.QualifiedName;
        if (item is IXdmNode node)
            return "a " + (node.Kind == XdmNodeKind.ProcessingInstruction ? "processing_instruction" : node.Kind.ToString().ToLowerInvariant()) + " node";
        if (item is XdmMap)
            return "a map";
        if (item is XdmArray)
            return "an array";
        return "a function item";
    }


    private static string Describe(XdmSequence seq)
    {
        if (seq.IsEmpty)
            return "an empty sequence";
        if (seq.Count > 1)
            return "a sequence of " + seq.Count + " items starting with " + DescribeItem(seq[0]);
        return DescribeItem(seq[0]);
    }

    internal static bool IsFunctionItem(IXdmItem item)
    {
        return item is IXdmFunction || item is XdmMap || item is XdmArray;
    }

    /// <summary>
    /// Match an item against a function test (XPath 3.1 section 2.5.5.8).
    /// <c>function(*)</c> accepts every function item, maps and arrays
    /// included. For a typed test the arity must be equal, each parameter type
    /// of the test must be a subtype of the item's parameter type
    /// (contravariance) and the item's return type a subtype of the test's.
    /// A map counts as <c>function(xs:anyAtomicType) as item()*</c>, but
    /// its actual values (and the empty sequence, the result for an absent key)
    /// are checked against the return type; an array counts as
    /// <c>function(xs:integer) as item()*</c>, with its actual members
    /// checked against the return type.
    /// </summary>
    private static bool MatchesFunctionTest(ItemType type, IXdmItem item)
    {
        if (type.Wildcard || type.ReturnType == null)
            return IsFunctionItem(item);
        var testParams = type.ParamTypes;
        var testArity = testParams == null ? 0 : testParams.Count;
        if (item is XdmMap map)
        {
            // map(*) is function(xs:anyAtomicType) as item()*: contravariant
            // parameter, every value and the empty sequence must match the result
            if (testArity != 1 || !IsSubtype(testParams![0], AnyAtomicOne))
                return false;
            if (!Matches(XdmSequence.Empty, type.ReturnType))
                return false;
            foreach (var entry in map.Entries())
                if (!Matches(entry.Value, type.ReturnType))
                    return false;
            return true;
        }
        if (item is XdmArray array)
        {
            // array(*) is function(xs:integer) as item()*
            if (testArity != 1 || !IsSubtype(testParams![0], IntegerOne))
                return false;
            for (var i = 0; i < array.Count; ++i)
                if (!Matches(array.Get(i), type.ReturnType))
                    return false;
            return true;
        }
        if (item is IXdmFunction func)
        {
            if (func.Arity != testArity)
                return false;
            var actualParams = func.ParamTypes;
            for (var i = 0; i < testArity; ++i)
                if (!IsSubtype(testParams![i], actualParams[i]))
                    return false;
            return IsSubtype(func.ReturnType, type.ReturnType);
        }
        return false;
    }

    /// <summary>Check whether a value matches a sequence type.</summary>
    public static bool Matches(XdmSequence seq, SeqType type)
    {
        if (type.Empty)
            return seq.IsEmpty;
        if (!MatchesOccurrence(seq.Count, type.Occurrence))
            return false;
        var itemType = type.ItemType;
        if (itemType!.Kind == ItemType.ItemKind.Item)
            return true;
        // Optimisation: the items of the sequence (or of the sequence it is a subsequence of) were
        // already found to match an equal item type, as in a recursion over $seq[position() > 1]
        var mark = seq.ItemTypeMark;
        if (mark != null && itemType.Equals(mark))
            return true;
        // Optimisation for the most frequent value, one item (an argument or a typed variable): no loop
        if (seq.IsSingleton)
            return MatchesItem(seq.First, itemType);
        // An index loop, as every argument check runs here: the iterator was an allocation per check
        var size = seq.Count;
        for (var i = 0; i < size; ++i)
            if (!MatchesItem(seq[i], itemType))
                return false;
        return true;
    }

    private static bool MatchesMapKeyType(AtomicType actual, AtomicType? keyType)
    {
        return keyType == null || keyType == AtomicType.AnyAtomicType || actual.IsDerivedFrom(keyType.Value);
    }

    /// <summary>
    /// Test the value type of a map(K, V) or array(T) type on the summary of the
    /// values: every value is one atomic item of the uniform type.
    /// </summary>
    private static bool? MatchesUniformValues(AtomicType? uniform, SeqType valueType)
    {
        if (uniform == null || valueType.Empty)
            return null;
        var itemType = valueType.ItemType;
        if (itemType!.Kind != ItemType.ItemKind.Atomic || itemType.SchemaType != null)
            return null;
        // Every value is one atomic item, which every occurrence indicator but
        // the empty sequence allows
        var type = itemType.AtomicType;
        return (type != AtomicType.Error &&
            (type == AtomicType.AnyAtomicType || uniform.Value.IsDerivedFrom(type!.Value)));
    }

    /// <summary>Test a map(K, V) type on the map's summary of its entries.</summary>
    private static bool? MatchesUniformMap(XdmMap map, AtomicType? keyType, SeqType valueType)
    {
        var uniformKey = map.UniformKeyType;
        if (uniformKey == null)
            return null;
        var values = MatchesUniformValues(map.UniformValueType, valueType);
        if (values == null)
            return null;
        return (MatchesMapKeyType(uniformKey.Value, keyType) && values.Value);
    }

    /// <summary>Check whether an item matches an item type.</summary>
    public static bool MatchesItem(IXdmItem item, ItemType type)
    {
        switch (type.Kind)
        {
            case ItemType.ItemKind.Item:
                return true;
            case ItemType.ItemKind.Atomic:
                {
                    if (!(item is XdmAtomic atomic))
                        return false;
                    if (type.SchemaType != null)
                        return SchemaTypeOps.IsInstance(atomic, type.SchemaType);
                    var typeType = type.AtomicType;
                    if (typeType == AtomicType.Error)
                        return false;
                    return typeType == AtomicType.AnyAtomicType || atomic.Type.IsDerivedFrom(typeType!.Value);
                }
            case ItemType.ItemKind.Node:
                return item is IXdmNode node && NodeTestMatcher.MatchesKindTest(type.NodeTest!, node);
            case ItemType.ItemKind.Function:
                return MatchesFunctionTest(type, item);
            case ItemType.ItemKind.Map:
                {
                    if (!(item is XdmMap map))
                        return false;
                    if (type.Wildcard || type.ValueType == null)
                        return true;
                    var keyType = type.MapKeyType;
                    // A map(K, V) parameter of xsl:iterate is checked on every step
                    var fast = MatchesUniformMap(map, keyType, type.ValueType);
                    if (fast != null)
                        return fast.Value;
                    foreach (var entry in map.Entries())
                    {
                        if (!MatchesMapKeyType(entry.Key.Type, keyType))
                            return false;
                        if (!Matches(entry.Value, type.ValueType))
                            return false;
                    }
                    return true;
                }
            case ItemType.ItemKind.Array:
                {
                    if (!(item is XdmArray array))
                        return false;
                    if (type.Wildcard || type.ValueType == null)
                        return true;
                    // An array(T) parameter of xsl:iterate is checked on every step
                    var fast = MatchesUniformValues(array.UniformMemberType, type.ValueType);
                    if (fast != null)
                        return fast.Value;
                    for (var i = 0; i < array.Count; ++i)
                        if (!Matches(array.Get(i), type.ValueType))
                            return false;
                    return true;
                }
            default:
                return false;
        }
    }

    /// <summary>
    /// The subtype judgement on kind tests (XPath 3.1 section 2.5.6.2):
    /// <c>node()</c> is the supertype of every test, otherwise the kinds
    /// must be equal and
    /// <ul>
    /// <li><c>document-node(E)</c>: a test without inner test is the
    /// supertype of every document test, otherwise the inner tests are compared
    /// recursively;</li>
    /// <li><c>processing-instruction(N)</c>: no name in B, or the same
    /// name;</li>
    /// <li><c>element</c>/<c>attribute</c>: the name of B is a
    /// wildcard or equal to the name of A, and if B has a type annotation, the
    /// annotation of A (<c>xs:anyType</c> or
    /// <c>xs:anyAtomicType</c> if absent) must be derived from it; for
    /// elements a nillable A (or one without annotation) requires a nillable
    /// B;</li>
    /// <li><c>schema-element</c>: A's name is in the substitution group of
    /// B's declaration; <c>schema-attribute</c>: the same name;</li>
    /// <li>a name test: B's wildcard (<c>*</c>, <c>*:local</c>,
    /// <c>prefix:*</c>) must cover A's name or narrower wildcard;</li>
    /// <li>any other kind (<c>text()</c>, <c>comment()</c>,
    /// <c>namespace-node()</c>): equal kind suffices.</li>
    /// </ul>
    /// </summary>
    private static bool IsNodeTestSubtype(NodeTest a, NodeTest b)
    {
        if (b.Kind == NodeTestKind.AnyNode)
            return true;
        if (a.Kind != b.Kind)
            return false;
        switch (b.Kind)
        {
            case NodeTestKind.Document:
                if (b.Inner == null)
                    return true;
                return a.Inner != null && IsNodeTestSubtype(a.Inner, b.Inner);
            case NodeTestKind.ProcessingInstruction:
                return b.Name == null || (a.Name != null && a.Name.LocalName.Equals(b.Name.LocalName));
            case NodeTestKind.Element:
            case NodeTestKind.Attribute:
                {
                    var nameOK = b.AnyName ||
                        b.Name == null ||
                        (!a.AnyName && a.Name != null && a.Name.Equals(b.Name));
                    if (!nameOK)
                        return false;
                    if (b.TypeName == null)
                        return true;
                    // element(N) is element(N, xs:anyType?); attribute(N) is
                    // attribute(N, xs:anyAtomicType)
                    var element = b.Kind == NodeTestKind.Element;
                    var typeA = a.TypeName != null ? NodeTestMatcher.ResolveSchemaType(a.TypeName)
                                                                                                              : element ? "anyType" : AtomicType.AnyAtomicType;
                    var typeB = NodeTestMatcher.ResolveSchemaType(b.TypeName);
                    // A user-defined type of the in-scope schema: by its derivation
                    bool derived;
                    if (b.TypeDefinition != null)
                        derived = a.TypeDefinition != null && a.TypeDefinition.IsDerivedFrom(b.TypeDefinition);
                    else if (a.TypeDefinition != null)
                        derived = a.TypeDefinition.IsDerivedFrom(b.TypeName);
                    else
                        derived = NodeTestMatcher.IsSchemaTypeDerivedFrom(typeA, typeB);
                    if (!derived)
                        return false;
                    if (element)
                    {
                        var nillableA = a.TypeName == null || a.Nillable;
                        return !nillableA || b.Nillable;
                    }
                    return true;
                }
            case NodeTestKind.SchemaElement:
                // A member of the substitution group of B's declaration
                if (a.Name == null)
                    return false;
                return b.ElementDeclaration != null ? b.ElementDeclaration.GetSubstitutionMember(a.Name) != null : a.Name.Equals(b.Name);
            case NodeTestKind.SchemaAttribute:
                return a.Name != null && a.Name.Equals(b.Name);
            case NodeTestKind.Name:
                {
                    var nameB = b.Name;
                    if (b.AnyName)
                        return true;
                    if (a.AnyName || a.Name == null || nameB == null)
                        return false;
                    if (b.AnyNamespace)
                        return a.Name.LocalName.Equals(nameB.LocalName) && !a.AnyLocalName;
                    if (b.AnyLocalName)
                        return a.Name.NamespaceUri.Equals(nameB.NamespaceUri) && !a.AnyNamespace;
                    return !a.AnyNamespace && !a.AnyLocalName && a.Name.Equals(nameB);
                }
            default:
                return true;
        }
    }

    /// <summary>
    /// The function type of a map type (XPath 3.1 section 2.5.6.2):
    /// <c>map(K, V)</c> is <c>function(xs:anyAtomicType) as V'</c>,
    /// where <c>V'</c> is <c>V</c> with an occurrence that allows
    /// the empty sequence (<c>1</c> becomes <c>?</c>, <c>+</c>
    /// becomes <c>*</c>), because an absent key gives the empty sequence.
    /// <c>map(*)</c> is <c>function(xs:anyAtomicType) as
    /// item()*</c>.
    /// </summary>
    private static ItemType GetMapAsFunctionType(ItemType map)
    {
        var ret = SeqType.Any;
        if (!map.Wildcard && map.ValueType != null)
        {
            var value = map.ValueType;
            if (value.Empty)
                ret = value;
            else
            {
                var occ = value.Occurrence;
                if (occ == Occurrence.One)
                    occ = Occurrence.ZeroOrOne;
                else
                    if (occ == Occurrence.OneOrMore)
                        occ = Occurrence.ZeroOrMore;
                ret = new SeqType(false, value.ItemType, occ, false);
            }
        }
        return new ItemType(ItemType.ItemKind.Function, null, null, false, [AnyAtomicOne], ret, null, null);
    }

    /// <summary>
    /// The function type of an array type (XPath 3.1 section 2.5.6.2):
    /// <c>array(T)</c> is <c>function(xs:integer) as T</c>,
    /// <c>array(*)</c> is <c>function(xs:integer) as item()*</c>.
    /// </summary>
    private static ItemType GetArrayAsFunctionType(ItemType array)
    {
        var ret = !array.Wildcard && array.ValueType != null ? array.ValueType : SeqType.Any;
        return new ItemType(ItemType.ItemKind.Function, null, null, false, [IntegerOne], ret, null, null);
    }

    /// <summary>The subtype judgement on item types (XPath 3.1 section 2.5.6.2).</summary>
    public static bool IsItemSubtype(ItemType a, ItemType b)
    {
        switch (b.Kind)
        {
            case ItemType.ItemKind.Item:
                return true;
            case ItemType.ItemKind.Atomic:
                {
                    if (a.Kind != ItemType.ItemKind.Atomic)
                        return false;
                    if (b.SchemaType != null)
                        return a.SchemaType != null && a.SchemaType.IsDerivedFrom(b.SchemaType);
                    var aType = a.AtomicType!.Value;
                    var bType = b.AtomicType!.Value;
                    if (aType == AtomicType.Error)
                        return true;
                    if (bType == AtomicType.Error)
                        return false;
                    if (aType == AtomicType.Numeric)
                        return bType == AtomicType.Numeric || bType == AtomicType.AnyAtomicType;
                    return aType.IsDerivedFrom(bType);
                }
            case ItemType.ItemKind.Node:
                return a.Kind == ItemType.ItemKind.Node && IsNodeTestSubtype(a.NodeTest!, b.NodeTest!);
            case ItemType.ItemKind.Function:
                {
                    ItemType funcA;
                    switch (a.Kind)
                    {
                        case ItemType.ItemKind.Function:
                            funcA = a;
                            break;
                        case ItemType.ItemKind.Map:
                            funcA = GetMapAsFunctionType(a);
                            break;
                        case ItemType.ItemKind.Array:
                            funcA = GetArrayAsFunctionType(a);
                            break;
                        default:
                            return false;
                    }
                    if (b.Wildcard || b.ReturnType == null)
                        return true;
                    if (funcA.Wildcard || funcA.ReturnType == null)
                        return false;
                    var paramsA = funcA.ParamTypes == null ? [] : funcA.ParamTypes;
                    var paramsB = b.ParamTypes == null ? [] : b.ParamTypes;
                    if (paramsA.Count != paramsB.Count)
                        return false;
                    for (var i = 0; i < paramsA.Count; ++i)
                        if (!IsSubtype(paramsB[i], paramsA[i]))
                            return false;
                    return IsSubtype(funcA.ReturnType, b.ReturnType);
                }
            case ItemType.ItemKind.Map:
                {
                    if (a.Kind != ItemType.ItemKind.Map)
                        return false;
                    if (b.Wildcard || b.ValueType == null)
                        return true;
                    if (a.Wildcard || a.ValueType == null)
                        return b.MapKeyType == AtomicType.AnyAtomicType && IsSubtype(SeqType.Any, b.ValueType);
                    return a.MapKeyType!.Value.IsDerivedFrom(b.MapKeyType!.Value) && IsSubtype(a.ValueType, b.ValueType);
                }
            case ItemType.ItemKind.Array:
                {
                    if (a.Kind != ItemType.ItemKind.Array)
                        return false;
                    if (b.Wildcard || b.ValueType == null)
                        return true;
                    if (a.Wildcard || a.ValueType == null)
                        return IsSubtype(SeqType.Any, b.ValueType);
                    return IsSubtype(a.ValueType, b.ValueType);
                }
            default:
                return false;
        }
    }

    /// <summary>The subtype judgement on sequence types (XPath 3.1 section 2.5.6.1).</summary>
    public static bool IsSubtype(SeqType? a, SeqType? b)
    {
        var realA = a != null ? a : SeqType.Any;
        var realB = b != null ? b : SeqType.Any;
        if (realA.Empty)
            return realB.Empty || realB.Occurrence.AllowsEmpty();
        if (realA.ItemType!.Kind == ItemType.ItemKind.Atomic && realA.ItemType.AtomicType == AtomicType.Error)
        {
            // xs:error has no instances: xs:error? and xs:error* match only the
            // empty sequence, xs:error and xs:error+ match nothing at all
            if (!realA.Occurrence.AllowsEmpty())
                return true;
            return realB.Empty || realB.Occurrence.AllowsEmpty();
        }
        if (realB.Empty)
            return false;
        var aType = realA.Occurrence;
        var bType = realB.Occurrence;
        if (GetMinOccurs(aType) < GetMinOccurs(bType))
            return false;
        if (!IsUnboundedOccurs(bType) && IsUnboundedOccurs(aType))
            return false;
        return IsItemSubtype(realA.ItemType, realB.ItemType!);
    }


    private static ItemType GetFunctionItemType(IXdmItem item)
    {
        if (item is IXdmFunction func)
            return new ItemType(ItemType.ItemKind.Function, null, null, false, func.ParamTypes, func.ReturnType, null, null);
        if (item is XdmMap)
            return GetMapAsFunctionType(new ItemType(ItemType.ItemKind.Map, null, null, true, null, null, null, null));
        return GetArrayAsFunctionType(new ItemType(ItemType.ItemKind.Array, null, null, true, null, null, null, null));
    }

    /// <summary>
    /// The function conversion rules for an expected function type (XPath 3.1
    /// section 3.1.5.2): the occurrence is checked first, then every item must
    /// be a function item (maps and arrays included). An item that already
    /// matches the expected type, or any item for <c>function(*)</c>, is
    /// kept. Otherwise function coercion (section 3.1.5.3) applies: the arity
    /// must be the expected one, and the item is wrapped in a
    /// CoercedFunctionItem that checks arguments and result at call
    /// time, unless its own function type is a subtype of the expected one.
    /// </summary>
    private static XdmSequence ConvertFunctions(XdmSequence seq, SeqType type, string errorCode)
    {
        if (!MatchesOccurrence(seq.Count, type.Occurrence))
            throw XPathException.Of(errorCode, "Required type is " + GetAsString(type) + ", but supplied was " + Describe(seq));
        var expected = type.ItemType;
        var typed = !expected!.Wildcard && expected.ReturnType != null;
        var expectedArity = expected.ParamTypes == null ? 0 : expected.ParamTypes.Count;
        // Optimisation: the builder is only created at the first coerced item; until then the items stay as they are
        XdmSequence.Builder? builder = null;
        var size = seq.Count;
        for (var i = 0; i < size; ++i)
        {
            var item = seq[i];
            if (!IsFunctionItem(item))
                throw XPathException.Of(errorCode, "Required type is " + GetAsString(type) + ", but supplied was " + DescribeItem(item));
            if (!typed || MatchesItem(item, expected))
            {
                if (builder != null)
                    builder.Add(item);
                continue;
            }
            // Function coercion (section 3.1.5.3): same arity required, the type
            // checks of arguments and result are deferred to the call
            var arity = XPathEvaluator.GetFunctionArity(item);
            if (arity != expectedArity)
                throw XPathException.Of(errorCode, "Required type is " +
                    GetAsString(type) +
                    ", but supplied was a function of arity " +
                    arity);
            if (IsItemSubtype(GetFunctionItemType(item), expected))
            {
                if (builder != null)
                    builder.Add(item);
            }
            else
            {
                if (builder == null)
                {
                    // The first coerced item: the items before it are kept unchanged
                    builder = new XdmSequence.Builder();
                    for (var j = 0; j < i; ++j)
                        builder.Add(seq[j]);
                }
                builder.Add(new CoercedFunctionItem(item, expected));
            }
        }
        return builder != null ? builder.Build() : seq;
    }

    /// <summary>
    /// Convert one atomic value towards an expected atomic type (XPath 3.1
    /// section 3.1.5.2):
    /// <ul>
    /// <li><c>xs:untypedAtomic</c> is cast to the expected type
    /// (<c>xs:double</c> for the union <c>xs:numeric</c>); it stays
    /// as it is for <c>xs:anyAtomicType</c>, <c>xs:untypedAtomic</c>
    /// and <c>xs:error</c>;</li>
    /// <li>a value of the expected type or a subtype stays as it is;</li>
    /// <li>numeric promotion: <c>xs:float</c> and <c>xs:decimal</c>
    /// (with its subtypes) to <c>xs:double</c>, <c>xs:decimal</c>
    /// to <c>xs:float</c>;</li>
    /// <li>URI promotion: <c>xs:anyURI</c> to <c>xs:string</c>.</li>
    /// </ul>
    /// Any other value is returned unchanged; the caller's final match check
    /// then reports the mismatch.
    /// </summary>
    private static XdmAtomic ConvertAtomic(XdmAtomic value, AtomicType target, DynamicContext ctx)
    {
        var type = value.Type;
        if (type == AtomicType.UntypedAtomic)
        {
            if (target == AtomicType.AnyAtomicType || target == AtomicType.UntypedAtomic)
                return value;
            // xs:numeric is a union: an untyped value becomes xs:double
            var castTarget = target == AtomicType.Numeric ? AtomicType.Double : target;
            if (castTarget == AtomicType.Error)
                return value;
            if (castTarget.IsDerivedFrom(AtomicType.QName) || castTarget.IsDerivedFrom(AtomicType.Notation))
                throw XPathException.Of("XPTY0117", "An xs:untypedAtomic value cannot be converted to the namespace-sensitive type " +
                    castTarget.QualifiedName);
            return AtomicCaster.CastFromString(value.StringValue, castTarget, ctx.StaticContext);
        }
        // The exact type first, before the walk up the derivation chain
        if (type == target || target == AtomicType.AnyAtomicType || type.IsDerivedFrom(target))
            return value;
        // Numeric promotion
        if (target == AtomicType.Double && (type == AtomicType.Float || type.IsDerivedFrom(AtomicType.Decimal)))
            return AtomicCaster.Cast(value, AtomicType.Double, ctx.StaticContext);
        if (target == AtomicType.Float && type.IsDerivedFrom(AtomicType.Decimal))
            return AtomicCaster.Cast(value, AtomicType.Float, ctx.StaticContext);
        // URI promotion
        if (target == AtomicType.String && type == AtomicType.AnyUri)
            return XdmAtomic.String(value.StringValue);
        return value;
    }

    /// <summary>
    /// The conversion of String) for a
    /// sequence of exactly one item and a built-in target type: an atomic value is converted with
    /// DynamicContext) without a sequence builder;
    /// any other item is atomised and each of its values is converted. The match check against the
    /// whole sequence type is left to the caller.
    /// </summary>
    private static XdmSequence ConvertSingleAtomic(XdmSequence seq, AtomicType target, DynamicContext ctx)
    {
        var item = seq[0];
        if (item is XdmAtomic atomic)
        {
            var conv = ConvertAtomic(atomic, target, ctx);
            return conv == atomic ? seq : XdmSequence.Of(conv);
        }
        if (item is IXdmNode node)
        {
            // Optimisation for the common call with a node argument (normalize-space(@a)):
            // a node without schema type or annotation to xs:string: its string value, as the cast of
            // the xs:untypedAtomic value (or the xs:string value of a comment, PI or namespace node)
            // would give, without the intermediate value
            if (target == AtomicType.String && node.SchemaType == null && node.TypeAnnotation == null)
                return XdmSequence.Of(XdmAtomic.String(node.StringValue));
            // A node without schema type or annotation: one value, no sequence
            var untyped = Atomizer.GetUntypedValue(node);
            if (untyped != null)
                return XdmSequence.Of(ConvertAtomic(untyped, target, ctx));
        }
        // Atomisation
        var atoms = Atomizer.Atomize(seq);
        if (atoms.Count == 1)
            return XdmSequence.Of(ConvertAtomic((XdmAtomic)atoms[0], target, ctx));
        var builder = new XdmSequence.Builder();
        foreach (var atom in atoms)
            builder.Add(ConvertAtomic((XdmAtomic)atom, target, ctx));
        return builder.Build();
    }

    /// <summary>
    /// Does a sequence already match a built-in atomic sequence type without any conversion? Its
    /// size must satisfy the occurrence indicator and every item must be an atomic value whose type
    /// is the target type or derived from it. Such values are exactly the ones
    /// DynamicContext) returns unchanged (an
    /// xs:untypedAtomic value only for the targets xs:untypedAtomic and xs:anyAtomicType), and the
    /// final match check of the conversion would accept them.
    /// </summary>
    private static bool IsMatchingAtomics(XdmSequence seq, SeqType type)
    {
        if (!MatchesOccurrence(seq.Count, type.Occurrence))
            return false;
        var target = type.ItemType!.AtomicType;
        if (target == AtomicType.Error)
            return false;
        var size = seq.Count;
        for (var i = 0; i < size; ++i)
        {
            if (!(seq[i] is XdmAtomic atomic))
                return false;
            var typeType = atomic.Type;
            if (typeType != target && target != AtomicType.AnyAtomicType && !typeType.IsDerivedFrom(target!.Value))
                return false;
        }
        return true;
    }

    /// <summary>
    /// The function conversion rules for an expected atomic type (XPath 3.1
    /// section 3.1.5.2): non-atomic items are atomised, then each atomic value
    /// is converted with
    /// DynamicContext). For a
    /// user-defined (schema) target type only <c>xs:untypedAtomic</c>
    /// values are converted, by a cast to that type which may give several
    /// values for a list type; other values are kept. The result is finally
    /// matched against the whole sequence type, occurrence included.
    /// </summary>
    private static XdmSequence ConvertAtomics(XdmSequence seq, SeqType type, DynamicContext ctx, string errorCode)
    {
        var target = type.ItemType!.AtomicType;
        var schemaTarget = type.ItemType.SchemaType;
        if (schemaTarget == null && seq.Count == 1)
        {
            // One item, the most frequent case: no sequence builder
            var innerRet = ConvertSingleAtomic(seq, target!.Value, ctx);
            // One value of exactly the target type matches every occurrence
            // indicator but the empty sequence, which convert has handled
            if (innerRet.Count == 1 &&
                target != AtomicType.Error &&
                innerRet[0] is XdmAtomic result &&
                result.Type == target)
                return innerRet;
            if (!Matches(innerRet, type))
                throw XPathException.Of(errorCode, "Required type is " + GetAsString(type) + ", but supplied was " + Describe(innerRet));
            return innerRet;
        }
        if (schemaTarget == null && IsMatchingAtomics(seq, type))
        {
            // Every value is already of the target type or a subtype: the
            // conversion would keep each one as it is
            return seq;
        }
        var builder = new XdmSequence.Builder();
        var changed = false;
        foreach (var item in seq)
        {
            if (item is XdmAtomic atomic)
            {
                if (schemaTarget != null)
                {
                    // xs:untypedAtomic is cast to the user-defined type
                    if (atomic.Type == AtomicType.UntypedAtomic)
                    {
                        changed = true;
                        builder.AddAll(SchemaTypeOps.Cast(atomic, schemaTarget, ctx.StaticContext));
                    }
                    else
                        builder.Add(atomic);
                    continue;
                }
                var conv = ConvertAtomic(atomic, target!.Value, ctx);
                changed |= conv != atomic;
                builder.Add(conv);
            }
            else
            {
                // Atomisation
                changed = true;
                foreach (var atom in Atomizer.Atomize(XdmSequence.Of(item)))
                {
                    var innerAtomic = (XdmAtomic)atom;
                    if (schemaTarget != null)
                    {
                        if (innerAtomic.Type == AtomicType.UntypedAtomic)
                            builder.AddAll(SchemaTypeOps.Cast(innerAtomic, schemaTarget, ctx.StaticContext));
                        else
                            builder.Add(innerAtomic);
                    }
                    else
                        builder.Add(ConvertAtomic(innerAtomic, target!.Value, ctx));
                }
            }
        }
        var ret = changed ? builder.Build() : seq;
        if (!Matches(ret, type))
            throw XPathException.Of(errorCode, "Required type is " + GetAsString(type) + ", but supplied was " + Describe(ret));
        return ret;
    }

    private static bool IsMarkable(ItemType itemType)
    {
        if (itemType.Kind != ItemType.ItemKind.Node || itemType.SchemaType != null)
            return false;
        var test = itemType.NodeTest;
        return test != null &&
            test.TypeName == null &&
            test.Inner == null &&
            test.ElementDeclaration == null &&
            test.AttributeDeclaration == null &&
            test.TypeDefinition == null;
    }

    /// <summary>
    /// The function conversion rules without the XPath 1.0 compatibility
    /// conversions: the atomic conversions for an atomic item type, function
    /// coercion for a function item type, and a plain match check for every
    /// other item type (nodes, maps, arrays, <c>item()</c>).
    /// </summary>
    private static XdmSequence ConvertNoCompat(XdmSequence seq, SeqType type, DynamicContext ctx, string errorCode)
    {
        switch (type.ItemType!.Kind)
        {
            case ItemType.ItemKind.Atomic:
                return ConvertAtomics(seq, type, ctx, errorCode);
            case ItemType.ItemKind.Function:
                return ConvertFunctions(seq, type, errorCode);
            default:
                if (!Matches(seq, type))
                    throw XPathException.Of(errorCode, "Required type is " + GetAsString(type) + ", but supplied was " + Describe(seq));
                return IsMarkable(type.ItemType) ? seq.GetWithItemTypeMark(type.ItemType) : seq;
        }
    }

    /// <summary>
    /// The XPath 1.0 compatibility mode conversions (XPath 3.1 section 3.1.5.2),
    /// applied to a value that is not of the expected type: the first item for a
    /// single item type, then fn:string for xs:string or xs:string? and fn:number
    /// for xs:double or xs:double? (and xs:numeric, whose members include
    /// xs:double). A sequence type that allows several items (such as the
    /// xs:string* of fn:id) gets neither.
    /// </summary>
    private static XdmSequence ApplyXPath10Conversions(XdmSequence seq, SeqType type)
    {
        if (type.Occurrence.AllowsMany())
            return seq;
        var ret = seq;
        if (ret.Count > 1)
            ret = XdmSequence.Of(ret.First);
        if (type.ItemType!.Kind == ItemType.ItemKind.Atomic)
        {
            var target = type.ItemType.AtomicType;
            if (target == AtomicType.String)
                ret = XdmSequence.Of(XdmAtomic.String(ret.IsEmpty ? "" : Atomizer.GetStringValue(ret.First)));
            else
                if (target == AtomicType.Double || target == AtomicType.Numeric)
                {
                    var value = double.NaN;
                    var atoms = Atomizer.Atomize(ret);
                    if (atoms.Count == 1)
                        try
                        {
                            value = AtomicCaster.Cast((XdmAtomic)atoms.First, AtomicType.Double, null).GetAsDouble();
                        }
                        catch (XPathException)
                        {
                            // Not a number: NaN
                        }
                    ret = XdmSequence.Of(XdmAtomic.Double(value));
                }
        }
        return ret;
    }

    /// <summary>
    /// Apply the function conversion rules: atomisation where an atomic type is
    /// expected, xs:untypedAtomic cast to the expected type, numeric and URI
    /// promotion, function coercion for function types, then check the result.
    /// </summary>
    public static XdmSequence Convert(XdmSequence seq, SeqType type, DynamicContext ctx, string errorCode)
    {
        if (IsItemStar(type))
            return seq;
        if (type.Empty)
        {
            if (!seq.IsEmpty)
                throw XPathException.Of(errorCode, "Required type is empty-sequence(), but supplied was " + Describe(seq));
            return seq;
        }
        // XPath 3.1 section 3.1.5.2: in XPath 1.0 compatibility mode the extra
        // conversions come first, for every value not of the expected type
        if (ctx.StaticContext.IsXPath10Compatibility)
        {
            // Optimisation: a value that already matches is what the conversions without the compatibility rules return
            // unchanged (every atomic value of the target type or a subtype stays, a matching function item is not coerced,
            // other item types are only checked), so it is not checked a second time
            if (Matches(seq, type))
                return seq;
            return ConvertNoCompat(ApplyXPath10Conversions(seq, type), type, ctx, errorCode);
        }
        return ConvertNoCompat(seq, type, ctx, errorCode);
    }
}
