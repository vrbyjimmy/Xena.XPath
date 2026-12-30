// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Eval.ExprTestHelper;
using Xena.XPath.Eval;

using ItemKind = Xena.XPath.Ast.ItemType.ItemKind;

namespace Xena.XPath.Tests.Eval;

/// <summary>Test class for class SequenceTypeMatcher.</summary>
[TestClass]
public sealed class SequenceTypeMatcherTest
{
    private static readonly SeqType Integer = AtomicSeqType(AtomicType.Integer, Occurrence.One);
    private static readonly SeqType Decimal = AtomicSeqType(AtomicType.Decimal, Occurrence.One);
    private static readonly SeqType Double = AtomicSeqType(AtomicType.Double, Occurrence.One);
    private static readonly SeqType Float = AtomicSeqType(AtomicType.Float, Occurrence.One);
    private static readonly SeqType String = AtomicSeqType(AtomicType.String, Occurrence.One);
    private static readonly SeqType StringOpt = AtomicSeqType(AtomicType.String, Occurrence.ZeroOrOne);
    private static readonly SeqType IntegerOpt = AtomicSeqType(AtomicType.Integer, Occurrence.ZeroOrOne);
    private static readonly SeqType Item = SeqType.Of(ItemType.Item, Occurrence.One);

    private static NodeTest ElementImpl(string? name, string? type, bool nillable)
    {
        return new NodeTest(NodeTestKind.Element, name == null, false, false, name == null ? null : Qn(name), type == null ? null : new XdmQName(XdmConstants.NsXs, type), nillable, null);
    }

    private static SeqType NodeImpl(NodeTest test)
    {
        return SeqType.Of(ItemType.Node(test), Occurrence.One);
    }

    [TestMethod]
    public void TestMatchesOccurrence()
    {
        var two = XdmSequence.Of(XdmAtomic.Integer(1), XdmAtomic.Integer(2));
        Assert.IsFalse(SequenceTypeMatcher.Matches(two, Integer));
        Assert.IsFalse(SequenceTypeMatcher.Matches(two, IntegerOpt));
        Assert.IsTrue(SequenceTypeMatcher.Matches(two, AtomicSeqType(AtomicType.Integer, Occurrence.OneOrMore)));
        Assert.IsTrue(SequenceTypeMatcher.Matches(XdmSequence.Empty, IntegerOpt));
        Assert.IsFalse(SequenceTypeMatcher.Matches(XdmSequence.Empty, Integer));
        Assert.IsTrue(SequenceTypeMatcher.Matches(XdmSequence.Empty, SeqType.EmptySequence));
        Assert.IsFalse(SequenceTypeMatcher.Matches(two, SeqType.EmptySequence));
        Assert.IsTrue(SequenceTypeMatcher.Matches(two, SeqType.Any));
    }

    [TestMethod]
    public void TestMatchesAtomic()
    {
        var @byte = XdmAtomic.Of(AtomicType.Byte, BigInteger.One);
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(@byte, ItemType.Atomic(AtomicType.Integer)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(@byte, ItemType.Atomic(AtomicType.Numeric)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(@byte, ItemType.Atomic(AtomicType.AnyAtomicType)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(@byte, ItemType.Atomic(AtomicType.UnsignedByte)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(@byte, ItemType.Atomic(AtomicType.Error)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(XdmAtomic.String("a"), ItemType.Atomic(AtomicType.Numeric)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(Parse("<a/>"), ItemType.Atomic(AtomicType.AnyAtomicType)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(Parse("<a/>"), ItemType.Item));
    }

    [TestMethod]
    public void TestMatchesNodes()
    {
        var doc = Parse("<a x='1'>t<!--c--></a>");
        var a = doc.GetChildAtIndex(0);
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(a, ItemType.Node(ElementImpl("a", null, false))));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(a, ItemType.Node(ElementImpl("b", null, false))));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(a, ItemType.Node(ElementImpl(null, null, false))));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(a.GetChildAtIndex(0), ItemType.Node(NodeTest.OfKind(NodeTestKind.Text))));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(a.GetChildAtIndex(1), ItemType.Node(NodeTest.OfKind(NodeTestKind.Comment))));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(a.GetAttributeAtIndex(0), ItemType.Node(NodeTest.OfKind(NodeTestKind.Attribute))));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(a, ItemType.Node(NodeTest.OfKind(NodeTestKind.Attribute))));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(doc, ItemType.Node(NodeTest.OfKind(NodeTestKind.Document))));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(XdmAtomic.Integer(1), ItemType.Node(NodeTest.AnyNode)));
    }

    [TestMethod]
    public void TestNodeSubtypes()
    {
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(NodeImpl(ElementImpl("a", null, false)), NodeImpl(ElementImpl(null, null, false))));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(NodeImpl(ElementImpl("a", null, false)), NodeImpl(NodeTest.AnyNode)));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(NodeImpl(ElementImpl(null, null, false)), NodeImpl(ElementImpl("a", null, false))));
        // element(a) is element(a, xs:anyType?), which is not element(*, xs:anyType)
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(NodeImpl(ElementImpl("a", null, false)), NodeImpl(ElementImpl(null, "anyType", false))));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(NodeImpl(ElementImpl("a", null, false)), NodeImpl(ElementImpl(null, "anyType", true))));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(NodeImpl(ElementImpl("a", "untyped", false)), NodeImpl(ElementImpl(null, "anyType", false))));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(NodeImpl(ElementImpl("a", "anyType", false)), NodeImpl(ElementImpl(null, "untyped", false))));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(NodeImpl(NodeTest.OfKind(NodeTestKind.Text)), NodeImpl(ElementImpl(null, null, false))));
    }

    [TestMethod]
    public void TestSequenceSubtypes()
    {
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(Integer, Decimal));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(Decimal, Integer));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(Integer, IntegerOpt));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(IntegerOpt, Integer));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(AtomicSeqType(AtomicType.Integer, Occurrence.ZeroOrMore), IntegerOpt));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(SeqType.EmptySequence, IntegerOpt));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(SeqType.EmptySequence, Integer));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(AtomicSeqType(AtomicType.Error, Occurrence.One), String));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(Double, AtomicSeqType(AtomicType.Numeric, Occurrence.One)));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(AtomicSeqType(AtomicType.Numeric, Occurrence.One), Double));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(null, SeqType.Any));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(null, Item));
    }

    [TestMethod]
    public void TestFunctionSubtypes()
    {
        var intToString = SeqType.Of(FuncType(String, Integer), Occurrence.One);
        var intToAny = SeqType.Of(FuncType(SeqType.Any, Integer), Occurrence.One);
        var decToString = SeqType.Of(FuncType(String, Decimal), Occurrence.One);
        var anyFunc = SeqType.Of(new ItemType(ItemKind.Function, null, null, true, null, null, null, null), Occurrence.One);
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(intToString, intToAny));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(intToAny, intToString));
        // contravariant parameters
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(decToString, intToString));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(intToString, decToString));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(intToString, anyFunc));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(anyFunc, intToString));

        // map(xs:string, xs:integer) is function(xs:anyAtomicType) as xs:integer?
        var map = SeqType.Of(MapType(AtomicType.String, Integer), Occurrence.One);
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(map, SeqType.Of(FuncType(IntegerOpt, String), Occurrence.One)));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(map, SeqType.Of(FuncType(Integer, String), Occurrence.One)));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(map, SeqType.Of(MapType(AtomicType.AnyAtomicType, Decimal), Occurrence.One)));
        // array(xs:integer) is function(xs:integer) as xs:integer
        var array = SeqType.Of(ArrayType(Integer), Occurrence.One);
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(array, SeqType.Of(FuncType(Integer, Integer), Occurrence.One)));
        Assert.IsFalse(SequenceTypeMatcher.IsSubtype(array, SeqType.Of(FuncType(Integer, String), Occurrence.One)));
        Assert.IsTrue(SequenceTypeMatcher.IsSubtype(array, SeqType.Of(ArrayType(Decimal), Occurrence.One)));
    }

    [TestMethod]
    public void TestMatchesMapsArraysFunctions()
    {
        var map = XdmMap.Empty.Put(XdmAtomic.String("a"), XdmSequence.Of(XdmAtomic.Integer(1)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, Integer)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.Integer, Integer)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, String)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(map, FuncType(IntegerOpt, String)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(map, FuncType(Integer, String)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(map, ArrayType(Integer)));

        var array = XdmArray.Of(XdmSequence.Of(XdmAtomic.Integer(1)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(array, ArrayType(Integer)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(array, FuncType(Decimal, Integer)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(array, FuncType(Decimal, String)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(array, MapType(AtomicType.String, Integer)));

        var func = (IXdmFunction)EvalExpr(InlineTyped(var("x"), Integer, new IExpr.Param(Qn("x"), Decimal)))[0];
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(func, FuncType(Decimal, Integer)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(func, FuncType(Integer, SeqType.Any)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(func, FuncType(Integer, Integer, Integer)));
    }

    [TestMethod]
    public void TestConvertAtomic()
    {
        var ctx = Ctx();
        var untyped = XdmSequence.Of(XdmAtomic.Untyped("12"));
        Assert.AreEqual(AtomicType.Integer, ((XdmAtomic)SequenceTypeMatcher.Convert(untyped, Integer, ctx, "XPTY0004")[0]).Type);
        Assert.AreEqual(AtomicType.Double, ((XdmAtomic)SequenceTypeMatcher.Convert(untyped, AtomicSeqType(AtomicType.Numeric, Occurrence.One), ctx, "XPTY0004")[0]).Type);
        Assert.AreSame(untyped, SequenceTypeMatcher.Convert(untyped, AtomicSeqType(AtomicType.AnyAtomicType, Occurrence.One), ctx, "XPTY0004"));
        // numeric promotion
        var @int = XdmSequence.Of(XdmAtomic.Integer(3));
        Assert.AreEqual(AtomicType.Double, ((XdmAtomic)SequenceTypeMatcher.Convert(@int, Double, ctx, "XPTY0004")[0]).Type);
        Assert.AreEqual(AtomicType.Float, ((XdmAtomic)SequenceTypeMatcher.Convert(@int, Float, ctx, "XPTY0004")[0]).Type);
        Assert.AreSame(@int, SequenceTypeMatcher.Convert(@int, Decimal, ctx, "XPTY0004"));
        AssertError("XPTY0004", () => SequenceTypeMatcher.Convert(XdmSequence.Of(XdmAtomic.Double(1)), Float, ctx, "XPTY0004"));
        // URI promotion
        Assert.AreEqual(AtomicType.String, ((XdmAtomic)SequenceTypeMatcher.Convert(XdmSequence.Of(XdmAtomic.AnyUri("urn:x")), String, ctx, "XPTY0004")[0]).Type);
        // atomisation of a node
        var doc = Parse("<a>7</a>");
        var conv = SequenceTypeMatcher.Convert(XdmSequence.Of(doc), IntegerOpt, ctx, "XPTY0004");
        Assert.AreEqual(7, ((XdmAtomic)conv[0]).BigIntegerValue.IntValue());
        // cardinality with a custom code
        AssertError("XTTE0780", () => SequenceTypeMatcher.Convert(XdmSequence.Empty, String, ctx, "XTTE0780"));
        AssertError("XPTY0004", () => SequenceTypeMatcher.Convert(@int, StringOpt, ctx, "XPTY0004"));
        AssertError("XPTY0004", () => SequenceTypeMatcher.Convert(@int, SeqType.EmptySequence, ctx, "XPTY0004"));
        // cast failure of an untyped value
        AssertError("FORG0001", () => SequenceTypeMatcher.Convert(XdmSequence.Of(XdmAtomic.Untyped("x")), Integer, ctx, "XPTY0004"));
        // item()* passes everything unchanged
        Assert.AreSame(untyped, SequenceTypeMatcher.Convert(untyped, SeqType.Any, ctx, "XPTY0004"));
    }

    [TestMethod]
    public void TestFunctionCoercion()
    {
        var ctx = Ctx();
        // function($x) { $x + 1 } coerced to function(xs:integer) as xs:string
        var func = EvalExpr(Inline(Bin(BinaryOp.Add, var("x"), Lit(1)), "x"));
        var expected = SeqType.Of(FuncType(String, Integer), Occurrence.One);
        var coerced = SequenceTypeMatcher.Convert(func, expected, ctx, "XPTY0004");
        Assert.IsTrue(coerced[0] is CoercedFunctionItem);
        Assert.IsTrue(SequenceTypeMatcher.Matches(coerced, expected));
        // the deferred return type check fails at call time
        AssertError("XPTY0004", () => XPathEvaluator.CallFunction(ctx, coerced[0], [XdmSequence.Of(XdmAtomic.Integer(1))]));
        // a parameter type check also happens at call time
        AssertError("XPTY0004", () => XPathEvaluator.CallFunction(ctx, coerced[0], [XdmSequence.Of(XdmAtomic.String("a"))]));
        // the arity must match immediately
        AssertError("XPTY0004", () => SequenceTypeMatcher.Convert(func, SeqType.Of(FuncType(String, Integer, Integer), Occurrence.One), ctx, "XPTY0004"));
        // a function that is already a subtype is passed unchanged
        var typed = EvalExpr(InlineTyped(var("x"), String, new IExpr.Param(Qn("x"), SeqType.Any)));
        Assert.AreSame(typed, SequenceTypeMatcher.Convert(typed, expected, ctx, "XPTY0004"));
        // in a sequence, the items before the first coerced one are kept as they are, in order
        var expectedStar = SeqType.Of(FuncType(String, Integer), Occurrence.ZeroOrMore);
        var mixed = XdmSequence.Of(typed[0], typed[0], func[0], typed[0]);
        var mixedConv = SequenceTypeMatcher.Convert(mixed, expectedStar, ctx, "XPTY0004");
        Assert.AreEqual(4, mixedConv.Count);
        Assert.AreSame(typed[0], mixedConv[0]);
        Assert.AreSame(typed[0], mixedConv[1]);
        Assert.IsTrue(mixedConv[2] is CoercedFunctionItem);
        Assert.AreSame(typed[0], mixedConv[3]);
        var allTyped = XdmSequence.Of(typed[0], typed[0]);
        Assert.AreSame(allTyped, SequenceTypeMatcher.Convert(allTyped, expectedStar, ctx, "XPTY0004"));
        // a non-function is no function
        AssertError("XPTY0004", () => SequenceTypeMatcher.Convert(XdmSequence.Of(XdmAtomic.Integer(1)), expected, ctx, "XPTY0004"));
        // a map coerced to a typed function
        var map = XdmMap.Empty.Put(XdmAtomic.String("a"), XdmSequence.Of(XdmAtomic.Integer(1)));
        var coercedMap = SequenceTypeMatcher.Convert(XdmSequence.Of(map), SeqType.Of(FuncType(Double, String), Occurrence.One), ctx, "XPTY0004");
        var res = XPathEvaluator.CallFunction(ctx, coercedMap[0], [XdmSequence.Of(XdmAtomic.String("a"))]);
        Assert.AreEqual(AtomicType.Double, ((XdmAtomic)res[0]).Type);
    }

    [TestMethod]
    public void TestGetAsString()
    {
        Assert.AreEqual("xs:integer?", SequenceTypeMatcher.GetAsString(IntegerOpt));
        Assert.AreEqual("empty-sequence()", SequenceTypeMatcher.GetAsString(SeqType.EmptySequence));
        Assert.AreEqual("item()*", SequenceTypeMatcher.GetAsString(SeqType.Any));
        Assert.AreEqual("(function(xs:integer) as xs:string)*", SequenceTypeMatcher.GetAsString(SeqType.Of(FuncType(String, Integer), Occurrence.ZeroOrMore)));
        Assert.AreEqual("element(a)", SequenceTypeMatcher.GetAsString(NodeImpl(ElementImpl("a", null, false))));
        Assert.AreEqual("map(xs:string, xs:integer)", SequenceTypeMatcher.GetAsString(SeqType.Of(MapType(AtomicType.String, Integer), Occurrence.One)));
    }

    private static string EvalCompat(string expr, bool compat)
    {
        var @static = new StaticContext().SetXPath10Compatibility(compat);
        var res = XPathCompiler.Compile(expr, @static).Evaluate(new DynamicContext(@static));
        return ((XdmAtomic)res.First).Lexical;
    }

    [TestMethod]
    public void TestXPath10CompatibilityConversion()
    {
        // fn:number for xs:double/xs:numeric, fn:string for xs:string, the first
        // item for a single item type
        Assert.AreEqual("NaN", EvalCompat("format-number('foo', '#')", true));
        Assert.AreEqual("12", EvalCompat("format-number('12', '#')", true));
        Assert.AreEqual("3", EvalCompat("string(string-length((123, 4)))", true));
        Assert.AreEqual("3", EvalCompat("string(abs('-3'))", true));
        try
        {
            EvalCompat("format-number('foo', '#')", false);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPTY0004", ex.Code);
        }
    }

    [TestMethod]
    public void TestMatchesUniformMap()
    {
        var map = XdmMap.Of(XdmAtomic.String("a"), XdmSequence.Of(XdmAtomic.Integer(1)))
                                                            .Put(XdmAtomic.String("b"), XdmSequence.Of(XdmAtomic.Integer(2)));
        Assert.IsNotNull(map.UniformKeyType);
        Assert.IsNotNull(map.UniformValueType);
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, Integer)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.AnyAtomicType, Decimal)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, IntegerOpt)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, AtomicSeqType(AtomicType.AnyAtomicType, Occurrence.One))));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, Item)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.Integer, Integer)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, String)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(map, MapType(AtomicType.String, SeqType.EmptySequence)));
    }

    [TestMethod]
    public void TestMatchesUniformArray()
    {
        var array = XdmArray.Empty;
        for (var i = 0; i < 5; ++i)
            array = array.Append(XdmSequence.Of(XdmAtomic.Integer(i)));
        Assert.IsNotNull(array.UniformMemberType);
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(array, ArrayType(Integer)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(array, ArrayType(Decimal)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(array, ArrayType(IntegerOpt)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(array, ArrayType(String)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(array, ArrayType(SeqType.EmptySequence)));
        // Mixed members fall back to the loop
        var mixed = array.Append(XdmSequence.Of(XdmAtomic.Decimal(BigDecimal.One)));
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(mixed, ArrayType(Decimal)));
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(mixed, ArrayType(Integer)));
    }
}
