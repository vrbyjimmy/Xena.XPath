// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Eval.ExprTestHelper;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// The function conversion rules of String)
/// (XPath 3.1 section 3.1.5.2) for one item, no item and several items: results, unchanged
/// instances, error codes and messages. The expected outcomes were taken from the implementation
/// before the fast path for single items, so they also pin that the fast path changes nothing.
/// </summary>
[TestClass]
public sealed class SequenceTypeConvertTest
{
    private const string Code = "XTTE0780";

    private static SeqType T(AtomicType e, Occurrence occ)
    {
        return AtomicSeqType(e, occ);
    }

    private static SeqType T1(AtomicType e)
    {
        return AtomicSeqType(e, Occurrence.One);
    }

    private static string Describe(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            if (item is XdmAtomic atomic)
                sb.Append(atomic.ToString());
            else
                if (item is IXdmNode node)
                    sb.Append(JavaText.EnumName(node.Kind));
                else
                    sb.Append("other");
        }
        return sb.ToString();
    }


    private static string ConvertImpl(XdmSequence seq, SeqType type, DynamicContext ctx)
    {
        try
        {
            var ret = SequenceTypeMatcher.Convert(seq, type, ctx, Code);
            return (ret == seq ? "same " : "") + "[" + Describe(ret) + "]";
        }
        catch (XPathException ex)
        {
            return ex.Code + ": " + ex.Description;
        }
    }

    private static XdmSequence S(params IXdmItem[] a)
    {
        return XdmSequence.Of(a);
    }

    [TestMethod]
    public void TestSingleAtomic()
    {
        var ctx = new DynamicContext(new StaticContext());
        var @int = S(XdmAtomic.Integer(5));
        Assert.AreEqual("same [xs:integer(5)]", ConvertImpl(@int, T1(AtomicType.Integer), ctx));
        Assert.AreEqual("same [xs:integer(5)]", ConvertImpl(@int, T(AtomicType.Integer, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("same [xs:integer(5)]", ConvertImpl(@int, T1(AtomicType.Decimal), ctx));
        Assert.AreEqual("same [xs:integer(5)]", ConvertImpl(@int, T1(AtomicType.AnyAtomicType), ctx));
        Assert.AreEqual("same [xs:integer(5)]", ConvertImpl(@int, T1(AtomicType.Numeric), ctx));
        Assert.AreEqual("[xs:double(5)]", ConvertImpl(@int, T1(AtomicType.Double), ctx));
        Assert.AreEqual("[xs:float(5)]", ConvertImpl(@int, T1(AtomicType.Float), ctx));
        var @byte = S(XdmAtomic.Of(AtomicType.Byte, BigInteger.One));
        Assert.AreEqual("same [xs:byte(1)]", ConvertImpl(@byte, T1(AtomicType.Integer), ctx));
        Assert.AreEqual("[xs:double(1)]", ConvertImpl(@byte, T1(AtomicType.Double), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:float, but supplied was a value of type xs:double", ConvertImpl(S(XdmAtomic.Double(1)), T1(AtomicType.Float), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:integer, but supplied was a value of type xs:string", ConvertImpl(S(XdmAtomic.String("1")), T1(AtomicType.Integer), ctx));
        Assert.AreEqual("[xs:string(urn:x)]", ConvertImpl(S(XdmAtomic.AnyUri("urn:x")), T1(AtomicType.String), ctx));
        Assert.AreEqual("same [xs:anyURI(urn:x)]", ConvertImpl(S(XdmAtomic.AnyUri("urn:x")), T1(AtomicType.AnyUri), ctx));
        // xs:untypedAtomic
        var untyped = S(XdmAtomic.Untyped("12"));
        Assert.AreEqual("[xs:integer(12)]", ConvertImpl(untyped, T1(AtomicType.Integer), ctx));
        Assert.AreEqual("[xs:double(12)]", ConvertImpl(untyped, T1(AtomicType.Numeric), ctx));
        Assert.AreEqual("same [xs:untypedAtomic(12)]", ConvertImpl(untyped, T1(AtomicType.AnyAtomicType), ctx));
        Assert.AreEqual("same [xs:untypedAtomic(12)]", ConvertImpl(untyped, T1(AtomicType.UntypedAtomic), ctx));
        Assert.AreEqual("[xs:string(12)]", ConvertImpl(untyped, T(AtomicType.String, Occurrence.ZeroOrOne), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:error, but supplied was a value of type xs:untypedAtomic", ConvertImpl(untyped, T1(AtomicType.Error), ctx));
        Assert.AreEqual("FORG0001", ConvertImpl(S(XdmAtomic.Untyped("x")), T1(AtomicType.Integer), ctx)[0..8]);
        Assert.AreEqual("XPTY0117", ConvertImpl(untyped, T1(AtomicType.QName), ctx)[0..8]);
        // The cardinality of one item
        Assert.AreEqual("same [xs:integer(5)]", ConvertImpl(@int, T(AtomicType.Integer, Occurrence.OneOrMore), ctx));
    }

    [TestMethod]
    public void TestSingleNonAtomic()
    {
        var ctx = new DynamicContext(new StaticContext());
        var doc = Parse("<a x='3'>7</a>");
        var element = doc.GetChildAtIndex(0);
        var el = S(element);
        Assert.AreEqual("[xs:integer(7)]", ConvertImpl(el, T1(AtomicType.Integer), ctx));
        Assert.AreEqual("[xs:string(7)]", ConvertImpl(el, T(AtomicType.String, Occurrence.ZeroOrOne), ctx));
        Assert.AreEqual("[xs:untypedAtomic(7)]", ConvertImpl(el, T1(AtomicType.AnyAtomicType), ctx));
        Assert.AreEqual("[xs:double(7)]", ConvertImpl(el, T1(AtomicType.Double), ctx));
        Assert.AreEqual("[xs:integer(3)]", ConvertImpl(S(element.GetAttributeAtIndex(0)), T1(AtomicType.Integer), ctx));
        Assert.AreEqual("[xs:string(7)]", ConvertImpl(S(element.GetChildAtIndex(0)), T1(AtomicType.String), ctx));
        Assert.AreEqual("[xs:integer(7)]", ConvertImpl(S(doc), T1(AtomicType.Integer), ctx));
        Assert.AreEqual("FORG0001", ConvertImpl(S(Parse("<a>x</a>").GetChildAtIndex(0)), T1(AtomicType.Integer), ctx)[0..8]);
        Assert.AreEqual("XPTY0117", ConvertImpl(el, T1(AtomicType.QName), ctx)[0..8]);
        // Maps and functions cannot be atomised
        var map = S(XdmMap.Of(XdmAtomic.Integer(1), S(XdmAtomic.Integer(2))));
        Assert.AreEqual("FOTY0013", ConvertImpl(map, T1(AtomicType.String), ctx)[0..8]);
        // Arrays are atomised to their members
        var array2 = S(XdmArray.Of(S(XdmAtomic.Integer(1)), S(XdmAtomic.Untyped("2"))));
        Assert.AreEqual("XTTE0780: Required type is xs:integer, but supplied was a sequence of 2 items starting with a value of type xs:integer", ConvertImpl(array2, T1(AtomicType.Integer), ctx));
        Assert.AreEqual("[xs:integer(1) xs:integer(2)]", ConvertImpl(array2, T(AtomicType.Integer, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("[xs:double(1) xs:double(2)]", ConvertImpl(array2, T(AtomicType.Double, Occurrence.OneOrMore), ctx));
        var array1 = S(XdmArray.Of(S(XdmAtomic.Untyped("3"))));
        Assert.AreEqual("[xs:double(3)]", ConvertImpl(array1, T1(AtomicType.Double), ctx));
        var array0 = S(XdmArray.Of());
        Assert.AreEqual("[]", ConvertImpl(array0, T(AtomicType.Integer, Occurrence.ZeroOrOne), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:integer, but supplied was an empty sequence", ConvertImpl(array0, T1(AtomicType.Integer), ctx));
        var arrayStr = S(XdmArray.Of(S(XdmAtomic.String("1"))));
        Assert.AreEqual("XTTE0780: Required type is xs:integer, but supplied was a value of type xs:string", ConvertImpl(arrayStr, T1(AtomicType.Integer), ctx));
    }

    [TestMethod]
    public void TestOtherCounts()
    {
        var ctx = new DynamicContext(new StaticContext());
        Assert.AreEqual("same []", ConvertImpl(XdmSequence.Empty, T(AtomicType.String, Occurrence.ZeroOrOne), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:string, but supplied was an empty sequence", ConvertImpl(XdmSequence.Empty, T1(AtomicType.String), ctx));
        var two = S(XdmAtomic.Integer(1), XdmAtomic.Untyped("2"));
        Assert.AreEqual("XTTE0780: Required type is xs:integer?, but supplied was a sequence of 2 items starting with a value of type xs:integer", ConvertImpl(two, T(AtomicType.Integer, Occurrence.ZeroOrOne), ctx));
        Assert.AreEqual("[xs:integer(1) xs:integer(2)]", ConvertImpl(two, T(AtomicType.Integer, Occurrence.OneOrMore), ctx));
        var ints = S(XdmAtomic.Integer(1), XdmAtomic.Integer(2));
        Assert.AreEqual("same [xs:integer(1) xs:integer(2)]", ConvertImpl(ints, T(AtomicType.Decimal, Occurrence.ZeroOrMore), ctx));
    }

    /// <summary>
    /// Several items that already match need no conversion; anything else takes the conversion
    /// loop.
    /// </summary>
    [TestMethod]
    public void TestSeveralAlreadyMatching()
    {
        var ctx = new DynamicContext(new StaticContext());
        var mixed = S(XdmAtomic.Integer(1), XdmAtomic.Of(AtomicType.Byte, new BigInteger(2)), XdmAtomic.Decimal(BigDecimal.One));
        Assert.AreEqual("same [xs:integer(1) xs:byte(2) xs:decimal(1)]", ConvertImpl(mixed, T(AtomicType.Decimal, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("same [xs:integer(1) xs:byte(2) xs:decimal(1)]", ConvertImpl(mixed, T(AtomicType.AnyAtomicType, Occurrence.OneOrMore), ctx));
        Assert.AreEqual("[xs:double(1) xs:double(2) xs:double(1)]", ConvertImpl(mixed, T(AtomicType.Double, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:integer*, but supplied was a sequence of 3 items starting with a value of type xs:integer", ConvertImpl(mixed, T(AtomicType.Integer, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:decimal?, but supplied was a sequence of 3 items starting with a value of type xs:integer", ConvertImpl(mixed, T(AtomicType.Decimal, Occurrence.ZeroOrOne), ctx));
        var untyped = S(XdmAtomic.Untyped("1"), XdmAtomic.Untyped("2"));
        Assert.AreEqual("same [xs:untypedAtomic(1) xs:untypedAtomic(2)]", ConvertImpl(untyped, T(AtomicType.AnyAtomicType, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("same [xs:untypedAtomic(1) xs:untypedAtomic(2)]", ConvertImpl(untyped, T(AtomicType.UntypedAtomic, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("[xs:string(1) xs:string(2)]", ConvertImpl(untyped, T(AtomicType.String, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:error*, but supplied was a sequence of 2 items starting with a value of type xs:untypedAtomic", ConvertImpl(untyped, T(AtomicType.Error, Occurrence.ZeroOrMore), ctx));
        // A node among atomic values is atomised
        var element = Parse("<a>3</a>").GetChildAtIndex(0);
        Assert.AreEqual("[xs:integer(1) xs:integer(3)]", ConvertImpl(S(XdmAtomic.Integer(1), element), T(AtomicType.Integer, Occurrence.ZeroOrMore), ctx));
    }

    /// <summary>The typed value of single nodes of an untyped tree, per node kind.</summary>
    [TestMethod]
    public void TestSingleUntypedNodes()
    {
        var ctx = new DynamicContext(new StaticContext());
        var doc = Parse("<a x='1'><!--c--><?p d?>t</a>");
        var element = doc.GetChildAtIndex(0);
        Assert.AreEqual("[xs:untypedAtomic(t)]", ConvertImpl(S(element), T1(AtomicType.AnyAtomicType), ctx));
        Assert.AreEqual("[xs:untypedAtomic(1)]", ConvertImpl(S(element.GetAttributeAtIndex(0)), T1(AtomicType.UntypedAtomic), ctx));
        Assert.AreEqual("[xs:string(c)]", ConvertImpl(S(element.GetChildAtIndex(0)), T1(AtomicType.AnyAtomicType), ctx));
        Assert.AreEqual("[xs:string(d)]", ConvertImpl(S(element.GetChildAtIndex(1)), T1(AtomicType.AnyAtomicType), ctx));
        Assert.AreEqual("XTTE0780: Required type is xs:integer, but supplied was a value of type xs:string", ConvertImpl(S(element.GetChildAtIndex(0)), T1(AtomicType.Integer), ctx));
        Assert.AreEqual("[xs:double(1)]", ConvertImpl(S(element.GetAttributeAtIndex(0)), T1(AtomicType.Numeric), ctx));
    }

    [TestMethod]
    public void TestNodeTypes()
    {
        var ctx = new DynamicContext(new StaticContext());
        var doc = Parse("<a><b/>t</a>");
        var element = doc.GetChildAtIndex(0);
        var nodes = S(element.GetChildAtIndex(0), element.GetChildAtIndex(1));
        var nodeStar = SeqType.Of(ItemType.Node(NodeTest.OfKind(NodeTestKind.AnyNode)), Occurrence.ZeroOrMore);
        var elementOne = SeqType.Of(ItemType.Node(NodeTest.OfKind(NodeTestKind.Element)), Occurrence.One);
        // A node sequence that matches comes back with the same items, marked with the item type, so
        // that a conversion of it (or of a subsequence) checks no item again
        var converted = SequenceTypeMatcher.Convert(nodes, nodeStar, ctx, Code);
        Assert.AreSequenceEqual(nodes.GetAsList(), converted.GetAsList());
        Assert.AreEqual(nodeStar.ItemType, converted.ItemTypeMark);
        Assert.AreSame(converted, SequenceTypeMatcher.Convert(converted, nodeStar, ctx, Code));
        Assert.AreEqual("same [ELEMENT]", ConvertImpl(S(element), elementOne, ctx));
        Assert.AreEqual("XTTE0780: Required type is element(), but supplied was a text node", ConvertImpl(S(element.GetChildAtIndex(1)), elementOne, ctx));
        Assert.AreEqual("XTTE0780: Required type is element(), but supplied was a value of type xs:integer", ConvertImpl(S(XdmAtomic.Integer(1)), elementOne, ctx));
    }

    [TestMethod]
    public void TestXPath10Compatibility()
    {
        var ctx = new DynamicContext(new StaticContext().SetXPath10Compatibility(true));
        Assert.AreEqual("[xs:double(NaN)]", ConvertImpl(S(XdmAtomic.String("abc")), T1(AtomicType.Double), ctx));
        Assert.AreEqual("[xs:string(1)]", ConvertImpl(S(XdmAtomic.Integer(1), XdmAtomic.Integer(2)), T1(AtomicType.String), ctx));
        Assert.AreEqual("same [xs:double(1)]", ConvertImpl(S(XdmAtomic.Double(1)), T1(AtomicType.Double), ctx));
        // A value that already matches comes back unchanged without the conversions: subtypes, several items, nodes
        Assert.AreEqual("same [xs:integer(1)]", ConvertImpl(S(XdmAtomic.Integer(1)), T1(AtomicType.Decimal), ctx));
        Assert.AreEqual("same [xs:untypedAtomic(a)]", ConvertImpl(S(XdmAtomic.Untyped("a")), T1(AtomicType.AnyAtomicType), ctx));
        Assert.AreEqual("same [xs:string(a) xs:string(b)]", ConvertImpl(S(XdmAtomic.String("a"), XdmAtomic.String("b")), T(AtomicType.String, Occurrence.OneOrMore), ctx));
        var element = Parse("<a>1</a>").GetChildAtIndex(0);
        Assert.AreEqual("same [ELEMENT]", ConvertImpl(S(element), SeqType.Of(ItemType.Node(NodeTest.OfKind(NodeTestKind.Element)), Occurrence.ZeroOrOne), ctx));
        // A node that does not match is converted (atomised, cast)
        Assert.AreEqual("[xs:double(1)]", ConvertImpl(S(element), T1(AtomicType.Double), ctx));
        // A type that allows several items keeps all of them (the xs:string* of
        // fn:id, xpath-compat-0501)
        Assert.AreEqual("[xs:string(a) xs:string(b)]", ConvertImpl(S(XdmAtomic.Untyped("a"), XdmAtomic.Untyped("b")), T(AtomicType.String, Occurrence.ZeroOrMore), ctx));
        Assert.AreEqual("[xs:double(NaN)]", ConvertImpl(S(XdmAtomic.Untyped("x"), XdmAtomic.Untyped("2")), T(AtomicType.Double, Occurrence.ZeroOrOne), ctx));
    }

    [TestMethod]
    public void TestItemTypeMark()
    {
        var ctx = new DynamicContext(new StaticContext());
        var element = Parse("<a><b/><b/><b/><c/></a>").GetChildAtIndex(0);
        var bs = S(element.GetChildAtIndex(0), element.GetChildAtIndex(1), element.GetChildAtIndex(2));
        var b = ItemType.Node(new NodeTest(NodeTestKind.Element, false, false, false, new XdmQName("b"), null, false, null));
        var c = ItemType.Node(new NodeTest(NodeTestKind.Element, false, false, false, new XdmQName("c"), null, false, null));
        var marked = SequenceTypeMatcher.Convert(bs, SeqType.Of(b, Occurrence.ZeroOrMore), ctx, Code);
        Assert.AreEqual(b, marked.ItemTypeMark);
        // A subsequence keeps the mark and matches an equal item type without a check of its items
        var tail = marked.SubSequence(1, 3);
        Assert.AreEqual(b, tail.ItemTypeMark);
        Assert.AreSame(tail, SequenceTypeMatcher.Convert(tail, SeqType.Of(b, Occurrence.OneOrMore), ctx, Code));
        // The occurrence is still checked, and another item type looks at the items
        Assert.AreEqual("XTTE0780: Required type is element(b)?, but supplied was a sequence of 2 items starting with a element node", ConvertImpl(tail, SeqType.Of(b, Occurrence.ZeroOrOne), ctx));
        Assert.AreEqual("XTTE0780: Required type is element(c)*, but supplied was a sequence of 2 items starting with a element node", ConvertImpl(tail, SeqType.Of(c, Occurrence.ZeroOrMore), ctx));
        // A single item and the empty sequence keep no mark
        Assert.AreEqual(null, marked.SubSequence(0, 1).ItemTypeMark);
        Assert.AreSame(XdmSequence.Empty, XdmSequence.Empty.GetWithItemTypeMark(b));
        // An item type that depends on a type annotation leaves no mark
        var typed = ItemType.Node(new NodeTest(NodeTestKind.Element, false, false, false, new XdmQName("b"), new XdmQName(XdmConstants.NsXs, "untyped", "xs"), false, null));
        Assert.AreEqual(null, SequenceTypeMatcher.Convert(bs, SeqType.Of(typed, Occurrence.ZeroOrMore), ctx, Code).ItemTypeMark);
    }
}
