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

/// <summary>Test class for class XPathEvaluator.</summary>
[TestClass]
public sealed class XPathEvaluatorTest
{
    private const string Xml = "<r><a id='1'><b>x</b><b>y</b></a><a id='2'><b>z</b><c/></a><d/></r>";

    private static IXdmNode Doc()
    {
        return Parse(Xml);
    }

    private static string Adaptive(string expr, bool compat10, IXdmNode? contextNode)
    {
        var xp = XPathCompiler.Compile(expr, new StaticContext().SetXPath10Compatibility(compat10));
        var ctx = xp.CreateDynamicContext();
        var result = xp.Evaluate(contextNode == null ? ctx : ctx.WithFocus(contextNode, 1, 1));
        var sb = new StringBuilder();
        foreach (var item in result)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(item is XdmAtomic atomic ? atomic.Lexical : item.ToString());
        }
        return sb.ToString();
    }

    private static void AssertCode(string code, string expr, bool compat10, IXdmNode? contextNode)
    {
        try
        {
            Adaptive(expr, compat10, contextNode);
            Assert.Fail("Expected " + code + " for " + expr);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code);
        }
    }

    [TestMethod]
    public void TestLiteralAndSequence()
    {
        Assert.AreSequenceEqual(Longs(1, 2, 3), Ints(EvalExpr(Seq(Lit(1), Seq(), Seq(Lit(2), Lit(3))))));
        Assert.IsTrue(EvalExpr(Seq()).IsEmpty);
        // Sequences of literals (kept as constants, also nested) and mixed with other items
        Assert.AreSequenceEqual(Longs(1, 2, 3, 4), Ints(EvalExpr(Seq(Lit(1), Seq(Lit(2), Lit(3)), Lit(4)))));
        Assert.AreSequenceEqual(Longs(1, 5, 2), Ints(EvalExpr(Seq(Lit(1), Dot(), Lit(2)), Ctx(XdmAtomic.Integer(5)))));
        Assert.AreSequenceEqual(Longs(5, 1, 2), Ints(EvalExpr(Seq(Dot(), Seq(Lit(1), Lit(2))), Ctx(XdmAtomic.Integer(5)))));
    }

    [TestMethod]
    public void TestRange()
    {
        Assert.AreSequenceEqual(Longs(2, 3, 4), Ints(EvalExpr(Range(Lit(2), Lit(4)))));
        Assert.IsTrue(EvalExpr(Range(Lit(4), Lit(2))).IsEmpty);
        Assert.IsTrue(EvalExpr(Range(Seq(), Lit(2))).IsEmpty);
        var big = new BigInteger(10).Pow(21);
        var res = EvalExpr(Range(Lit(big), Lit(big.Add(new BigInteger(2)))));
        Assert.AreEqual(3, res.Count);
        Assert.AreEqual(big.Add(BigInteger.One), ((XdmAtomic)res[1]).BigIntegerValue);
        AssertEvalError("XPDY0130", Range(Lit(1), Lit(100_000_000)));
        AssertEvalError("XPTY0004", Range(Dbl(1), Lit(3)));
        AssertEvalError("XPTY0004", Range(Seq(Lit(1), Lit(2)), Lit(3)));
    }

    [TestMethod]
    public void TestContextItem()
    {
        AssertEvalError("XPDY0002", Dot());
        Assert.AreSequenceEqual(Longs(5), Ints(EvalExpr(Dot(), Ctx(XdmAtomic.Integer(5)))));
        AssertEvalError("XPDY0002", var("undefined"));
    }

    [TestMethod]
    public void TestLetAndFor()
    {
        Assert.AreSequenceEqual(Longs(7), Ints(EvalExpr(Let("x", Lit(7), var("x")))));
        Assert.AreSequenceEqual(Longs(1, 1, 2, 2), Ints(EvalExpr(ForExpr("x", Range(Lit(1), Lit(2)), Seq(var("x"), var("x"))))));
        IExpr nested = new IExpr.ForExpr([new IExpr.Binding(Qn("a"), null, Range(Lit(1), Lit(2))), new IExpr.Binding(Qn("b"), null, Range(Lit(5), Lit(6)))], Seq(var("a"), var("b")));
        Assert.AreSequenceEqual(Longs(1, 5, 1, 6, 2, 5, 2, 6), Ints(EvalExpr(nested)));
    }

    [TestMethod]
    public void TestChildAndDescendant()
    {
        var doc = Doc();
        var ctx = Ctx(doc);
        Assert.AreEqual("r", Names(EvalExpr(Path(Child("r")), ctx)));
        Assert.AreEqual("a a", Names(EvalExpr(Path(Child("r"), Child("a")), ctx)));
        Assert.AreEqual("b b b", Names(EvalExpr(Path(Child("r"), Child("a"), Child("b")), ctx)));
        // //b
        Assert.AreEqual("b b b", Names(EvalExpr(AbsPath(DescOrSelf(), Child("b")), ctx)));
        Assert.AreEqual("a b b a b c d", Names(EvalExpr(Path(Step(Axis.Descendant, AnyName())), Ctx(doc.GetChildAtIndex(0)))));
        Assert.AreEqual("x y z", Names(EvalExpr(Path(Step(Axis.Descendant, NodeTest.OfKind(NodeTestKind.Text))), ctx)));
        // absolute root
        Assert.AreEqual("#doc", Names(EvalExpr(AbsPath(), Ctx(doc.GetChildAtIndex(0).GetChildAtIndex(0)))));
    }

    [TestMethod]
    public void TestPositionalPredicates()
    {
        var doc = Doc();
        var ctx = Ctx(doc);
        // //a/b[1] is the first b child of each a
        var firstB = EvalExpr(Path(Step(Axis.Descendant, NameTest("a")), Child("b", Lit(1))), ctx);
        Assert.AreEqual("x z", Texts(firstB));
        // (//b)[2]
        var second = EvalExpr(Filter(AbsPath(DescOrSelf(), Child("b")), Lit(2)), ctx);
        Assert.AreEqual("y", ((IXdmNode)second[0]).StringValue);
        Assert.IsTrue(EvalExpr(Filter(AbsPath(DescOrSelf(), Child("b")), Dbl(1.5)), ctx).IsEmpty);
        Assert.IsTrue(EvalExpr(Filter(AbsPath(DescOrSelf(), Child("b")), Lit(0)), ctx).IsEmpty);
        Assert.AreEqual(1, EvalExpr(Filter(AbsPath(DescOrSelf(), Child("b")), Lit(XdmAtomic.Decimal(BigDecimal.Parse("3.0")))), ctx).Count);
    }

    [TestMethod]
    public void TestReverseAxes()
    {
        var doc = Doc();
        var c = doc.GetChildAtIndex(0).GetChildAtIndex(1).GetChildAtIndex(1);
        Assert.AreEqual("c", c.Name!.LocalName);
        var ctx = Ctx(c);
        // ancestor::* in document order
        Assert.AreEqual("r a", Names(EvalExpr(Path(Step(Axis.Ancestor, AnyName())), ctx)));
        // ancestor::*[1] is the nearest
        Assert.AreEqual("a", Names(EvalExpr(Path(Step(Axis.Ancestor, AnyName(), Lit(1))), ctx)));
        Assert.AreEqual("r", Names(EvalExpr(Path(Step(Axis.Ancestor, AnyName(), Lit(2))), ctx)));
        // preceding-sibling::*[1] is the nearest sibling
        Assert.AreEqual("b", Names(EvalExpr(Path(Step(Axis.PrecedingSibling, AnyName(), Lit(1))), ctx)));
        // preceding::b in document order, preceding::b[1] is "z"
        var preceding = EvalExpr(Path(Step(Axis.Preceding, NameTest("b"))), ctx);
        Assert.AreEqual(3, preceding.Count);
        Assert.AreEqual("x", ((IXdmNode)preceding[0]).StringValue);
        Assert.AreEqual("z", ((IXdmNode)EvalExpr(Path(Step(Axis.Preceding, NameTest("b"), Lit(1))), ctx)[0]).StringValue);
        // preceding excludes ancestors
        Assert.IsTrue(EvalExpr(Path(Step(Axis.Preceding, NameTest("a"), Lit(1))), ctx).Count == 1);
        Assert.AreEqual("1", ((IXdmNode)EvalExpr(Path(Step(Axis.Preceding, NameTest("a")), Step(Axis.Attribute, NameTest("id"))), ctx)[0]).Value);
        // parent and ancestor-or-self
        Assert.AreEqual("a", Names(EvalExpr(Path(Step(Axis.Parent, NodeTest.AnyNode)), ctx)));
        Assert.AreEqual("#doc r a c", Names(EvalExpr(Path(Step(Axis.AncestorOrSelf, NodeTest.AnyNode)), ctx)));
    }

    [TestMethod]
    public void TestForwardAxes()
    {
        var doc = Doc();
        var a1 = doc.GetChildAtIndex(0).GetChildAtIndex(0);
        var ctx = Ctx(a1);
        Assert.AreEqual("a d", Names(EvalExpr(Path(Step(Axis.FollowingSibling, AnyName())), ctx)));
        // following excludes descendants
        Assert.AreEqual("a b c d", Names(EvalExpr(Path(Step(Axis.Following, AnyName())), ctx)));
        Assert.AreEqual("a", Names(EvalExpr(Path(Step(Axis.Self, AnyName())), ctx)));
        Assert.IsTrue(EvalExpr(Path(Step(Axis.Self, NameTest("b"))), ctx).IsEmpty);
        Assert.AreEqual("a b b", Names(EvalExpr(Path(Step(Axis.DescendantOrSelf, AnyName())), ctx)));
        // attribute axis and following from an attribute
        var id = a1.GetAttributeAtIndex(0);
        Assert.AreEqual("id", Names(EvalExpr(Path(Step(Axis.Attribute, AnyName())), ctx)));
        Assert.AreEqual("b b a b c d", Names(EvalExpr(Path(Step(Axis.Following, AnyName())), Ctx(id))));
        Assert.IsTrue(EvalExpr(Path(Step(Axis.Preceding, AnyName())), Ctx(id)).IsEmpty);
        Assert.IsTrue(EvalExpr(Path(Step(Axis.FollowingSibling, NodeTest.AnyNode)), Ctx(id)).IsEmpty);
        Assert.AreEqual("a", Names(EvalExpr(Path(Step(Axis.Parent, NodeTest.AnyNode)), Ctx(id))));
        // attribute() kind test on the child axis selects nothing
        Assert.IsTrue(EvalExpr(Path(Step(Axis.Child, NodeTest.OfKind(NodeTestKind.Attribute))), ctx).IsEmpty);
        Assert.AreEqual("id", Names(EvalExpr(Path(Step(Axis.Attribute, NodeTest.OfKind(NodeTestKind.Attribute))), ctx)));
    }

    [TestMethod]
    public void TestNamespaceAxis()
    {
        var doc = Parse("<a xmlns='urn:d' xmlns:p='urn:p' x='1'><b xmlns:q='urn:q'/></a>");
        var a = doc.GetChildAtIndex(0);
        var b = a.GetChildAtIndex(0);
        var nsAxis = Path(Step(Axis.Namespace, NodeTest.OfKind(NodeTestKind.NamespaceNode)));
        var nsA = EvalExpr(nsAxis, Ctx(a));
        // xml, default, p
        Assert.AreEqual(3, nsA.Count);
        var nsB = EvalExpr(nsAxis, Ctx(b));
        Assert.AreEqual(4, nsB.Count);
        // stable identity
        Assert.AreSame(nsB[0], EvalExpr(nsAxis, Ctx(b))[0]);
        // name test on the namespace axis matches the prefix
        var p = EvalExpr(Path(Step(Axis.Namespace, NameTest("p"))), Ctx(b));
        Assert.AreEqual(1, p.Count);
        Assert.AreEqual("urn:p", ((IXdmNode)p[0]).StringValue);
        Assert.AreSame(b, ((IXdmNode)p[0]).Parent);
        // document order: element < namespace nodes < attributes < children
        var ns = (IXdmNode)nsA[1];
        Assert.IsTrue(IXdmNode.CompareDocumentOrder(a, ns) < 0);
        Assert.IsTrue(IXdmNode.CompareDocumentOrder(ns, a.GetAttributeAtIndex(0)) < 0);
        Assert.IsTrue(IXdmNode.CompareDocumentOrder((IXdmNode)nsA[0], ns) < 0);
        Assert.IsTrue(IXdmNode.CompareDocumentOrder(ns, b) < 0);
        // namespace nodes are not on the following axis, but the following axis works from them
        Assert.AreEqual("b", Names(EvalExpr(Path(Step(Axis.Following, AnyName())), Ctx(ns))));
        // union keeps them in order without duplicates
        var union = EvalExpr(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, nsAxis, nsAxis), Ctx(a));
        Assert.AreEqual(3, union.Count);
    }

    [TestMethod]
    public void TestUnionIntersectExcept()
    {
        var doc = Doc();
        var ctx = Ctx(doc.GetChildAtIndex(0));
        var d = Path(Child("d"));
        var @as = Path(Child("a"));
        Assert.AreEqual("a a d", Names(EvalExpr(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, d, @as), ctx)));
        Assert.AreEqual("a a", Names(EvalExpr(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Intersect, Path(Step(Axis.Child, AnyName())), @as), ctx)));
        Assert.AreEqual("d", Names(EvalExpr(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Except, Path(Step(Axis.Child, AnyName())), @as), ctx)));
        AssertEvalError("XPTY0004", new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, Lit(1), @as), ctx);
    }

    [TestMethod]
    public void TestStepUnion()
    {
        var r = Parse("<r a='1' b='2'>t<x/><!--c--><?p d?><y/>u</r>").GetChildAtIndex(0);
        var names = "! (if (. instance of attribute()) then '@' || name() else if (. instance of comment()) then 'c' else name())";
        // One scan per axis: attributes first, then the children, in document order
        Assert.AreEqual("@a @b x c p y", Adaptive("(@*|*|comment()|processing-instruction())" + names, false, r));
        Assert.AreEqual(Adaptive("(@*, node()[not(self::text())])" + names, false, r), Adaptive("(processing-instruction()|comment()|*|@*)" + names, false, r));
        // A node that passes several tests is selected once
        Assert.AreEqual("x y", Adaptive("(*|*|x|node()[self::y])" + names, false, r));
        Assert.AreEqual("@b x", Adaptive("(x|attribute::b)" + names, false, r));
        // From an attribute or text node both axes are empty
        Assert.AreEqual("", Adaptive("@a ! (@*|*)", false, r));
        // The errors of the axis steps
        AssertCode("XPTY0020", "1 ! (*|comment())", false, r);
        AssertCode("XPDY0002", "*|comment()", false, null);

        var children = Path(Step(Axis.Child, AnyName()));
        var attributes = Path(Step(Axis.Attribute, AnyName()));
        var union = new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, children, attributes);
        Assert.AreEqual(1, union.StepUnion!.AttributeTests.Count);
        Assert.AreEqual(1, union.StepUnion.ChildTests.Count);
        Assert.AreEqual(2, new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, union, children).StepUnion!
            .ChildTests
            .Count);
        // Not for other operators, axes, predicates or longer paths
        Assert.IsNull(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Intersect, children, attributes).StepUnion);
        Assert.IsNull(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, children, Path(Step(Axis.Descendant, AnyName()))).StepUnion);
        Assert.IsNull(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, children, Path(Step(Axis.Child, AnyName(), Lit(1)))).StepUnion);
        Assert.IsNull(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, children, Path(Child("a"), Child("b"))).StepUnion);
        Assert.IsNull(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, children, AbsPath(Child("a"))).StepUnion);
        Assert.IsNull(new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, children, Dot()), children).StepUnion);
    }

    [TestMethod]
    public void TestPathErrors()
    {
        var doc = Doc();
        // axis step without focus
        AssertEvalError("XPDY0002", Path(Child("r")));
        AssertEvalError("XPDY0002", AbsPath());
        // axis step with an atomic focus
        AssertEvalError("XPTY0020", Path(Child("r")), Ctx(XdmAtomic.Integer(1)));
        AssertEvalError("XPTY0020", AbsPath(), Ctx(XdmAtomic.Integer(1)));
        // non-node before a further step
        AssertEvalError("XPTY0019", PathFrom(Seq(Lit(1), Lit(2)), Child("a")), Ctx(doc));
        // mixed last step
        AssertEvalError("XPTY0018", Path(Child("r"), Postfix(Seq(Dot(), Lit(1)))), Ctx(doc));
        // atomic last step keeps order and duplicates
        Assert.AreSequenceEqual(Longs(1, 1), Ints(EvalExpr(Path(Child("r"), Step(Axis.Child, AnyName(), Lit(1)), Postfix(Seq(Lit(1), Lit(1)))), Ctx(doc))));
        // '/' in a tree without document node
        var element = IXdmNode.CreateElement(new XdmQName("e"));
        AssertEvalError("XPDY0050", AbsPath(), Ctx(element));
        AssertEvalError("XPDY0050", AbsPath(Child("e")), Ctx(element));
    }

    [TestMethod]
    public void TestPostfixStepSortsNodes()
    {
        var doc = Doc();
        var r = doc.GetChildAtIndex(0);
        // r/(d, a) delivers a a d in document order
        Assert.AreEqual("a a d", Names(EvalExpr(Path(Child("r"), Postfix(Seq(Path(Child("d")), Path(Child("a"))))), Ctx(doc))));
        // a filter expression first step keeps its own order
        Assert.AreEqual("d a", Names(EvalExpr(Filter(Seq(Path(Child("d")), Path(Child("a", Lit(1))))), Ctx(r))));
    }

    [TestMethod]
    public void TestDocumentAndElementTests()
    {
        var doc = Doc();
        var elemR = new NodeTest(NodeTestKind.Element, false, false, false, Qn("r"), null, false, null);
        var docR = new NodeTest(NodeTestKind.Document, false, false, false, null, null, false, elemR);
        Assert.IsTrue(SequenceTypeMatcher.MatchesItem(doc, ItemType.Node(docR)));
        var elemX = new NodeTest(NodeTestKind.Element, false, false, false, Qn("x"), null, false, null);
        Assert.IsFalse(SequenceTypeMatcher.MatchesItem(doc, ItemType.Node(new NodeTest(NodeTestKind.Document, false, false, false, null, null, false, elemX))));
        var untyped = new XdmQName(XdmConstants.NsXs, "untyped");
        var @string = new XdmQName(XdmConstants.NsXs, "string");
        var anyType = new XdmQName(XdmConstants.NsXs, "anyType");
        var r = doc.GetChildAtIndex(0);
        Assert.IsTrue(NodeTestMatcher.MatchesKindTest(new NodeTest(NodeTestKind.Element, true, false, false, null, untyped, false, null), r));
        Assert.IsTrue(NodeTestMatcher.MatchesKindTest(new NodeTest(NodeTestKind.Element, true, false, false, null, anyType, false, null), r));
        Assert.IsFalse(NodeTestMatcher.MatchesKindTest(new NodeTest(NodeTestKind.Element, true, false, false, null, @string, false, null), r));
        var id = r.GetChildAtIndex(0).GetAttributeAtIndex(0);
        Assert.IsTrue(NodeTestMatcher.MatchesKindTest(new NodeTest(NodeTestKind.Attribute, false, false, false, Qn("id"), new XdmQName(XdmConstants.NsXs, "untypedAtomic"), false, null), id));
        Assert.IsFalse(NodeTestMatcher.MatchesKindTest(new NodeTest(NodeTestKind.Attribute, true, false, false, null, untyped, false, null), id));
        Assert.IsFalse(NodeTestMatcher.MatchesKindTest(new NodeTest(NodeTestKind.SchemaElement, false, false, false, Qn("r"), null, false, null), r));
    }

    [TestMethod]
    public void TestInstanceOfAndTreat()
    {
        var intPlus = AtomicSeqType(AtomicType.Integer, Occurrence.OneOrMore);
        Assert.IsTrue(BoolValue(EvalExpr(new IExpr.InstanceOfExpr(Seq(Lit(1), Lit(2)), intPlus))));
        Assert.IsFalse(BoolValue(EvalExpr(new IExpr.InstanceOfExpr(Seq(), intPlus))));
        Assert.IsTrue(BoolValue(EvalExpr(new IExpr.InstanceOfExpr(Seq(), SeqType.EmptySequence))));
        Assert.IsTrue(BoolValue(EvalExpr(new IExpr.InstanceOfExpr(Lit(1), AtomicSeqType(AtomicType.Decimal, Occurrence.One)))));
        Assert.IsFalse(BoolValue(EvalExpr(new IExpr.InstanceOfExpr(Lit(1), AtomicSeqType(AtomicType.String, Occurrence.One)))));
        Assert.AreSequenceEqual(Longs(3), Ints(EvalExpr(new IExpr.TreatExpr(Lit(3), AtomicSeqType(AtomicType.Numeric, Occurrence.One)))));
        AssertEvalError("XPDY0050", new IExpr.TreatExpr(Str("a"), AtomicSeqType(AtomicType.Integer, Occurrence.One)));
    }

    [TestMethod]
    public void TestIfAndLogic()
    {
        Assert.AreSequenceEqual(Longs(1), Ints(EvalExpr(new IExpr.IfExpr(Lit(5), Lit(1), Lit(2)))));
        Assert.AreSequenceEqual(Longs(2), Ints(EvalExpr(new IExpr.IfExpr(Seq(), Lit(1), Lit(2)))));
        Assert.IsTrue(BoolValue(EvalExpr(Bin(BinaryOp.Or, Lit(0), Str("x")))));
        Assert.IsFalse(BoolValue(EvalExpr(Bin(BinaryOp.And, Lit(1), Str("")))));
        // short circuit: the right operand would raise an error
        Assert.IsFalse(BoolValue(EvalExpr(Bin(BinaryOp.And, Lit(0), Dot()))));
        AssertEvalError("FORG0006", new IExpr.IfExpr(Seq(Lit(1), Lit(2)), Lit(1), Lit(2)));
    }

    [TestMethod]
    public void TestQuantified()
    {
        IExpr some = new IExpr.QuantifiedExpr(false, [new IExpr.Binding(Qn("x"), null, Range(Lit(1), Lit(5)))], Cmp(ComparisonOp.ValueGt, var("x"), Lit(4)));
        Assert.IsTrue(BoolValue(EvalExpr(some)));
        IExpr every = new IExpr.QuantifiedExpr(true, [new IExpr.Binding(Qn("x"), null, Range(Lit(1), Lit(5)))], Cmp(ComparisonOp.ValueGt, var("x"), Lit(4)));
        Assert.IsFalse(BoolValue(EvalExpr(every)));
        Assert.IsTrue(BoolValue(EvalExpr(new IExpr.QuantifiedExpr(true, [new IExpr.Binding(Qn("x"), null, Seq())], Lit(0)))));
    }

    [TestMethod]
    public void TestPredicates()
    {
        var doc = Doc();
        var ctx = Ctx(doc);
        // //a[c]
        var withC = EvalExpr(AbsPath(DescOrSelf(), Child("a", Path(Child("c")))), ctx);
        Assert.AreEqual(1, withC.Count);
        // (1 to 10)[. mod 3 = 0]
        Assert.AreSequenceEqual(Longs(3, 6, 9), Ints(EvalExpr(Filter(Range(Lit(1), Lit(10)), Cmp(ComparisonOp.ValueEq, Bin(BinaryOp.Modulo, Dot(), Lit(3)), Lit(0))))));
        // (5 to 10)[position() = 2] via a computed number
        Assert.AreSequenceEqual(Longs(6), Ints(EvalExpr(Filter(Range(Lit(5), Lit(10)), Bin(BinaryOp.Add, Lit(1), Lit(1))))));
        // last()
        Assert.AreSequenceEqual(Longs(10), Ints(EvalExpr(Filter(Range(Lit(5), Lit(10)), Call(FnName("last"))))));
    }

    [TestMethod]
    public void TestArithmetic()
    {
        Assert.AreSequenceEqual(Longs(5), Ints(EvalExpr(Bin(BinaryOp.Add, Lit(2), Lit(3)))));
        Assert.IsTrue(EvalExpr(Bin(BinaryOp.Add, Seq(), Lit(3))).IsEmpty);
        AssertEvalError("XPTY0004", Bin(BinaryOp.Add, Seq(Lit(1), Lit(2)), Lit(3)));
        // untypedAtomic becomes xs:double
        var doc = Parse("<a>4</a>");
        var res = EvalExpr(Bin(BinaryOp.Multiply, Path(Child("a")), Lit(2)), Ctx(doc));
        Assert.AreEqual(AtomicType.Double, ((XdmAtomic)res[0]).Type);
        Assert.AreEqual(8.0, ((XdmAtomic)res[0]).GetAsDouble(), 0);
        Assert.AreSequenceEqual(Longs(-3), Ints(EvalExpr(new IExpr.UnaryExpr(true, Lit(3)))));
        Assert.AreSequenceEqual(Longs(3), Ints(EvalExpr(new IExpr.UnaryExpr(false, Lit(3)))));
        AssertEvalError("XPTY0004", new IExpr.UnaryExpr(false, Str("a")));
    }

    [TestMethod]
    public void TestComparisons()
    {
        Assert.IsTrue(BoolValue(EvalExpr(Cmp(ComparisonOp.ValueLt, Lit(1), Lit(2)))));
        Assert.IsTrue(EvalExpr(Cmp(ComparisonOp.ValueLt, Seq(), Lit(2))).IsEmpty);
        AssertEvalError("XPTY0004", Cmp(ComparisonOp.ValueEq, Seq(Lit(1), Lit(2)), Lit(2)));
        Assert.IsTrue(BoolValue(EvalExpr(Cmp(ComparisonOp.GeneralEq, Seq(Lit(1), Lit(2)), Lit(2)))));
        Assert.IsFalse(BoolValue(EvalExpr(Cmp(ComparisonOp.GeneralEq, Seq(), Seq()))));
        // untypedAtomic in a value comparison is a string
        var doc = Parse("<a>abc</a>");
        Assert.IsTrue(BoolValue(EvalExpr(Cmp(ComparisonOp.ValueEq, Path(Child("a")), Str("abc")), Ctx(doc))));
    }

    [TestMethod]
    public void TestNodeComparisons()
    {
        var doc = Doc();
        var ctx = Ctx(doc.GetChildAtIndex(0));
        var d = Path(Child("d"));
        var a1 = Path(Child("a", Lit(1)));
        Assert.IsTrue(BoolValue(EvalExpr(Cmp(ComparisonOp.NodeIs, d, d), ctx)));
        Assert.IsFalse(BoolValue(EvalExpr(Cmp(ComparisonOp.NodeIs, d, a1), ctx)));
        Assert.IsTrue(BoolValue(EvalExpr(Cmp(ComparisonOp.NodePrecedes, a1, d), ctx)));
        Assert.IsTrue(BoolValue(EvalExpr(Cmp(ComparisonOp.NodeFollows, d, a1), ctx)));
        Assert.IsTrue(EvalExpr(Cmp(ComparisonOp.NodeIs, d, Path(Child("missing"))), ctx).IsEmpty);
        AssertEvalError("XPTY0004", Cmp(ComparisonOp.NodeIs, d, Lit(1)), ctx);
        AssertEvalError("XPTY0004", Cmp(ComparisonOp.NodeIs, Path(Child("a")), d), ctx);
    }

    [TestMethod]
    public void TestStringConcat()
    {
        Assert.AreEqual("ab12", StringValue(EvalExpr(new IExpr.StringConcatExpr([Str("a"), Str("b"), Seq(), Lit(12)]))));
        AssertEvalError("XPTY0004", new IExpr.StringConcatExpr([Str("a"), Seq(Lit(1), Lit(2))]));
    }

    [TestMethod]
    public void TestSimpleMap()
    {
        IExpr map = new IExpr.SimpleMapExpr([Range(Lit(1), Lit(3)), Bin(BinaryOp.Multiply, Dot(), Lit(2))]);
        Assert.AreSequenceEqual(Longs(2, 4, 6), Ints(EvalExpr(map)));
        IExpr pos = new IExpr.SimpleMapExpr([Seq(Str("a"), Str("b")), Call(FnName("position"))]);
        Assert.AreSequenceEqual(Longs(1, 2), Ints(EvalExpr(pos)));
    }

    [TestMethod]
    public void TestCast()
    {
        var @int = AtomicSeqType(AtomicType.Integer, Occurrence.One);
        var intOpt = AtomicSeqType(AtomicType.Integer, Occurrence.ZeroOrOne);
        Assert.AreSequenceEqual(Longs(12), Ints(EvalExpr(new IExpr.CastExpr(Str("12"), @int, false))));
        Assert.IsTrue(EvalExpr(new IExpr.CastExpr(Seq(), intOpt, false)).IsEmpty);
        AssertEvalError("XPTY0004", new IExpr.CastExpr(Seq(), @int, false));
        AssertEvalError("XPTY0004", new IExpr.CastExpr(Seq(Lit(1), Lit(2)), @int, false));
        AssertEvalError("FORG0001", new IExpr.CastExpr(Str("x"), @int, false));
        Assert.IsTrue(BoolValue(EvalExpr(new IExpr.CastExpr(Str("12"), @int, true))));
        Assert.IsFalse(BoolValue(EvalExpr(new IExpr.CastExpr(Str("x"), @int, true))));
        Assert.IsFalse(BoolValue(EvalExpr(new IExpr.CastExpr(Seq(), @int, true))));
        Assert.IsTrue(BoolValue(EvalExpr(new IExpr.CastExpr(Seq(), intOpt, true))));
        Assert.IsFalse(BoolValue(EvalExpr(new IExpr.CastExpr(Seq(Lit(1), Lit(2)), @int, true))));
        // list type
        var nMTokens = new SeqType(false, ItemType.Atomic(AtomicType.NmToken), Occurrence.One, true);
        Assert.AreEqual(3, EvalExpr(new IExpr.CastExpr(Str(" a b  c "), nMTokens, false)).Count);
        Assert.IsFalse(BoolValue(EvalExpr(new IExpr.CastExpr(Str("  "), nMTokens, true))));
        AssertEvalError("XPST0080", new IExpr.CastExpr(Str("1"), AtomicSeqType(AtomicType.AnyAtomicType, Occurrence.One), false));
    }

    [TestMethod]
    public void TestMapAndArrayConstructors()
    {
        var map = (XdmMap)EvalExpr(new IExpr.MapConstructorExpr([Str("a"), Lit(1)], [Lit(10), Seq(Lit(20), Lit(21))]))[0];
        Assert.AreEqual(2, map.Count);
        Assert.AreSequenceEqual(Longs(20, 21), Ints(map.Get(XdmAtomic.Integer(1))!));
        AssertEvalError("XQDY0137", new IExpr.MapConstructorExpr([Lit(1), Dbl(1.0)], [Lit(1), Lit(2)]));
        AssertEvalError("XPTY0004", new IExpr.MapConstructorExpr([Seq()], [Lit(1)]));

        var square = (XdmArray)EvalExpr(new IExpr.ArrayConstructorExpr([Lit(1), Seq(Lit(2), Lit(3)), Seq()], false))[0];
        Assert.AreEqual(3, square.Count);
        Assert.AreEqual(2, square.Get(1).Count);
        var curly = (XdmArray)EvalExpr(new IExpr.ArrayConstructorExpr([Seq(Lit(1), Seq(Lit(2), Lit(3)))], true))[0];
        Assert.AreEqual(3, curly.Count);
        Assert.AreEqual(0, ((XdmArray)EvalExpr(new IExpr.ArrayConstructorExpr([], true))[0]).Count);
    }

    [TestMethod]
    public void TestLookup()
    {
        IExpr map = new IExpr.MapConstructorExpr([Str("a"), Str("b")], [Lit(1), Lit(2)]);
        IExpr array = new IExpr.ArrayConstructorExpr([Lit(10), Lit(20), Lit(30)], false);
        Assert.AreSequenceEqual(Longs(1), Ints(EvalExpr(new IExpr.LookupExpr(map, Str("a")))));
        Assert.IsTrue(EvalExpr(new IExpr.LookupExpr(map, Str("x"))).IsEmpty);
        Assert.AreSequenceEqual(Longs(1, 2), Ints(EvalExpr(new IExpr.LookupExpr(map, null))));
        Assert.AreSequenceEqual(Longs(20), Ints(EvalExpr(new IExpr.LookupExpr(array, Lit(2)))));
        Assert.AreSequenceEqual(Longs(30, 10), Ints(EvalExpr(new IExpr.LookupExpr(array, Seq(Lit(3), Lit(1))))));
        Assert.AreSequenceEqual(Longs(10, 20, 30), Ints(EvalExpr(new IExpr.LookupExpr(array, null))));
        AssertEvalError("FOAY0001", new IExpr.LookupExpr(array, Lit(4)));
        AssertEvalError("XPTY0004", new IExpr.LookupExpr(array, Dbl(1)));
        AssertEvalError("XPTY0004", new IExpr.LookupExpr(Lit(1), Lit(1)));
        // unary lookup on the context item
        var arr = (XdmArray)EvalExpr(array)[0];
        Assert.AreSequenceEqual(Longs(30), Ints(EvalExpr(new IExpr.LookupExpr(null, Lit(3)), Ctx(arr))));
        AssertEvalError("XPDY0002", new IExpr.LookupExpr(null, Lit(3)));
    }

    [TestMethod]
    public void TestInlineFunctions()
    {
        // let $y := 10, $f := function($x) { $x + $y } return $f(5)
        var f = Inline(Bin(BinaryOp.Add, var("x"), var("y")), "x");
        Assert.AreSequenceEqual(Longs(15), Ints(EvalExpr(Let("y", Lit(10), Let("f", f, DynCall(var("f"), Lit(5)))))));
        // the closure keeps $y even when called where $y is rebound
        var rebound = Let("y", Lit(10), Let("f", f, Let("y", Lit(100), DynCall(var("f"), Lit(5)))));
        Assert.AreSequenceEqual(Longs(15), Ints(EvalExpr(rebound)));
        // the focus is absent in the body
        AssertEvalError("XPDY0002", DynCall(Inline(Dot())), Ctx(XdmAtomic.Integer(1)));
        // arity mismatch
        AssertEvalError("XPTY0004", DynCall(f, Lit(1), Lit(2)));
        // calling a non-function
        AssertEvalError("XPTY0004", DynCall(Lit(1), Lit(1)));
        AssertEvalError("XPTY0004", DynCall(Seq(f, f), Lit(1)));
        // declared parameter type converts the argument; declared return type is checked
        var typed = InlineTyped(var("x"), AtomicSeqType(AtomicType.Double, Occurrence.One), new IExpr.Param(Qn("x"), AtomicSeqType(AtomicType.Double, Occurrence.One)));
        var res = EvalExpr(DynCall(typed, Lit(3)));
        Assert.AreEqual(AtomicType.Double, ((XdmAtomic)res[0]).Type);
        AssertEvalError("XPTY0004", DynCall(typed, Str("x")));
        var badReturn = InlineTyped(Seq(), AtomicSeqType(AtomicType.Integer, Occurrence.One));
        AssertEvalError("XPTY0004", DynCall(badReturn));
        var func = (IXdmFunction)EvalExpr(f)[0];
        Assert.AreEqual(1, func.Arity);
        Assert.AreEqual(null, func.Name);
    }

    [TestMethod]
    public void TestPartialApplicationOfInline()
    {
        var sub = Inline(Bin(BinaryOp.Subtract, var("a"), var("b")), "a", "b");
        // $sub(?, 1)(10) = 9 and $sub(10, ?)(1) = 9
        Assert.AreSequenceEqual(Longs(9), Ints(EvalExpr(DynCall(DynCall(sub, Hole(), Lit(1)), Lit(10)))));
        Assert.AreSequenceEqual(Longs(9), Ints(EvalExpr(DynCall(DynCall(sub, Lit(10), Hole()), Lit(1)))));
        var partial = (IXdmFunction)EvalExpr(DynCall(sub, Hole(), Hole()))[0];
        Assert.AreEqual(2, partial.Arity);
        AssertEvalError("XPTY0004", DynCall(sub, Hole()));
    }

    [TestMethod]
    public void TestMapsAndArraysAsFunctions()
    {
        IExpr map = new IExpr.MapConstructorExpr([Str("a")], [Lit(1)]);
        IExpr array = new IExpr.ArrayConstructorExpr([Lit(10), Lit(20)], false);
        Assert.AreSequenceEqual(Longs(1), Ints(EvalExpr(DynCall(map, Str("a")))));
        Assert.IsTrue(EvalExpr(DynCall(map, Str("b"))).IsEmpty);
        Assert.AreSequenceEqual(Longs(20), Ints(EvalExpr(DynCall(array, Lit(2)))));
        AssertEvalError("FOAY0001", DynCall(array, Lit(3)));
        AssertEvalError("XPTY0004", DynCall(array, Str("x")));
        AssertEvalError("XPTY0004", DynCall(map, Seq()));
        AssertEvalError("XPTY0004", DynCall(map, Str("a"), Str("b")));
        // partial application of an array
        Assert.AreSequenceEqual(Longs(10), Ints(EvalExpr(DynCall(DynCall(array, Hole()), Lit(1)))));
    }

    [TestMethod]
    public void TestRecursionDepthIsLimited()
    {
        // let $f := function($f) { $f($f) } return $f($f)
        var self = Inline(DynCall(var("f"), var("f")), "f");
        AssertEvalError("XPDY0130", Let("f", self, DynCall(var("f"), var("f"))));
    }

    [TestMethod]
    public void TestStaticFunctionCalls()
    {
        Assert.IsTrue(BoolValue(EvalExpr(Call(FnName("not"), Seq()))));
        Assert.IsTrue(BoolValue(EvalExpr(Call(FnName("true")))));
        AssertEvalError("XPST0017", Call(FnName("no-such-function")));
        AssertEvalError("XPST0017", Call(FnName("true"), Lit(1)));
        // position() and last() in a predicate
        var last = EvalExpr(Filter(Range(Lit(1), Lit(4)), Cmp(ComparisonOp.ValueEq, Call(FnName("position")), Call(FnName("last")))));
        Assert.AreSequenceEqual(Longs(4), Ints(last));
    }

    [TestMethod]
    public void TestNamedFunctionRefAndPartialBuiltIn()
    {
        IExpr not = new IExpr.NamedFunctionRefExpr(FnName("not"), 1);
        var func = (IXdmFunction)EvalExpr(not)[0];
        Assert.AreEqual(FnName("not"), func.Name);
        Assert.AreEqual(1, func.Arity);
        Assert.IsTrue(BoolValue(EvalExpr(DynCall(not, Seq()))));
        AssertEvalError("XPST0017", new IExpr.NamedFunctionRefExpr(FnName("not"), 2));
        // position#0 captures the focus of the reference
        IExpr posRef = new IExpr.NamedFunctionRefExpr(FnName("position"), 0);
        var pos = EvalExpr(Filter(Range(Lit(1), Lit(3)), Lit(2)), Ctx());
        Assert.AreSequenceEqual(Longs(2), Ints(pos));
        var capture = Let("f", Filter(new IExpr.SimpleMapExpr([Range(Lit(1), Lit(3)), posRef]), Lit(2)), DynCall(var("f")));
        Assert.AreSequenceEqual(Longs(2), Ints(EvalExpr(capture)));
        // partial application of a built-in
        var partial = Call(FnName("for-each-pair"), Range(Lit(1), Lit(2)), Hole(), Inline(var("a"), "a", "b"));
        Assert.AreSequenceEqual(Longs(1, 2), Ints(EvalExpr(DynCall(partial, Seq(Str("x"), Str("y"))))));
    }

    [TestMethod]
    public void TestRangeComparisonWithoutMaterialising()
    {
        // RangeExpr-409c/d: far beyond the materialisation limit
        Assert.AreEqual("true", Adaptive("1000000000000000020001 = 1000000000000000000000 to 1000000000000010000003", false, null));
        Assert.AreEqual("true", Adaptive("1000000000000000020001 < 1000000000000000000000 to 1000000000000500000003", false, null));
        Assert.AreEqual("false", Adaptive("0 = 1 to 100000000000", false, null));
        Assert.AreEqual("true", Adaptive("1 to 100000000000 > 99999999999.5", false, null));
        Assert.AreEqual("false", Adaptive("1 to 100000000000 > 100000000000", false, null));
        Assert.AreEqual("false", Adaptive("2.5 = 1 to 100000000000", false, null));
        Assert.AreEqual("true", Adaptive("2.0 = 1 to 100000000000", false, null));
        Assert.AreEqual("true", Adaptive("(5, 6.5) != 5 to 5", false, null));
        Assert.AreEqual("false", Adaptive("5 != 5 to 5", false, null));
        Assert.AreEqual("false", Adaptive("xs:double('NaN') = 1 to 100000000000", false, null));
        Assert.AreEqual("true", Adaptive("xs:double('NaN') != 1 to 100000000000", false, null));
        Assert.AreEqual("true", Adaptive("xs:float('3') = 1 to 100000000000", false, null));
        Assert.AreEqual("false", Adaptive("() = 1 to 100000000000", false, null));
        Assert.AreEqual("false", Adaptive("1 = 5 to 1", false, null));
        // a non-numeric other operand takes the ordinary path
        Assert.AreEqual("true", Adaptive("'a' != (1 to 3) ! string(.)", false, null));
        AssertCode("XPTY0004", "'a' = 1 to 3", false, null);
        AssertCode("FORG0001", "('x' cast as xs:untypedAtomic) = 1 to 3", false, null);
    }

    [TestMethod]
    public void TestXPath10Compatibility()
    {
        var doc = Doc();
        // generate-id-018: the first item of a sequence for a single-item parameter
        Assert.AreEqual("true", Adaptive("generate-id(//a) eq generate-id((//a)[1])", true, doc));
        AssertCode("XPTY0004", "generate-id(//a)", false, doc);
        // xs:string? applies fn:string, xs:double applies fn:number
        Assert.AreEqual("1", Adaptive("string-length(1 + 0)", true, null));
        Assert.AreEqual("x", Adaptive("substring(//b, 1)", true, doc));
        Assert.AreEqual("2", Adaptive("math:sqrt('4')", true, null));
        Assert.AreEqual("NaN", Adaptive("math:sqrt(('x', 4))", true, null));
        Assert.AreEqual("NaN", Adaptive("math:sqrt(//b)", true, doc));
        AssertCode("XPTY0004", "math:sqrt('4')", false, null);
        // arithmetic: first item, empty is NaN, fn:number conversion
        Assert.AreEqual("2", Adaptive("(1, 2) + 1", true, null));
        Assert.AreEqual("NaN", Adaptive("() + 1", true, null));
        Assert.AreEqual("2", Adaptive("true() + 1", true, null));
        Assert.AreEqual("NaN", Adaptive("'x' + 1", true, null));
        Assert.AreEqual("1.5", Adaptive("'1.5' * 1", true, null));
        Assert.AreEqual("-2", Adaptive("-(2, 3)", true, null));
        Assert.AreEqual("NaN", Adaptive("-()", true, null));
        AssertCode("XPTY0004", "(1, 2) + 1", false, null);
    }

    [TestMethod]
    public void TestXPath10CompatibilityBooleanRuleAndRange()
    {
        var doc = Doc();
        // XPath 3.1 section 3.7.2 rule 1: the effective boolean value of the other
        // operand is taken before atomisation, so the empty element d is true
        Assert.AreEqual("true", Adaptive("//d = true()", true, doc));
        Assert.AreEqual("false", Adaptive("//x = true()", true, doc));
        Assert.AreEqual("true", Adaptive("true() = 'false'", true, null));
        Assert.AreEqual("true", Adaptive("false() != //b", true, doc));
        AssertCode("FORG0001", "//d = true()", false, doc);
        AssertCode("FORG0006", "true() = (1, 2)", true, null);
        // Section 3.4.1: a range operand is converted like an xs:integer? argument,
        // so only its first item counts in compatibility mode
        Assert.AreEqual("1 2 3", Adaptive("(1 to 5) to (3, 4)", true, null));
        AssertCode("XPTY0004", "(1 to 5) to (3, 4)", false, null);
    }

    [TestMethod]
    public void TestUnknownFunctionFallback()
    {
        var sc = new StaticContext().DeclareNamespace("ext", "urn:ext").SetUnknownFunctionErrorCode("XTDE1425");
        // Not evaluated: no error; evaluated: the fallback error
        var notCalled = XPathCompiler.Compile("if (false()) then ext:f(1) else 'x'", sc);
        Assert.AreEqual("x", ((XdmAtomic)notCalled.Evaluate(notCalled.CreateDynamicContext()).First).StringValue);
        var called = XPathCompiler.Compile("ext:f(1)", sc);
        try
        {
            called.Evaluate(called.CreateDynamicContext());
            Assert.Fail("want XTDE1425");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XTDE1425", ex.Code);
        }
        // The standard function namespace and named function references stay
        // static errors, and so does every unknown function without the code
        foreach (var expr in new string[] { "unknown-function(1)", "ext:f#1" })
            try
            {
                XPathCompiler.Compile(expr, sc);
                Assert.Fail("want XPST0017 for " + expr);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("XPST0017", ex.Code);
            }
        try
        {
            XPathCompiler.Compile("ext:f(1)", new StaticContext().DeclareNamespace("ext", "urn:ext"));
            Assert.Fail("want XPST0017");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPST0017", ex.Code);
        }
    }
}
