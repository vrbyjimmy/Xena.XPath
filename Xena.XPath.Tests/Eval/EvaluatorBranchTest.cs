// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Eval.ExprTestHelper;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test of the less common branches of XPathEvaluator: the optimised paths falling back to the
/// generic evaluation, the errors of the context item and of function items, and the explanation
/// of the evaluation strategies.
/// </summary>
[TestClass]
public sealed class EvaluatorBranchTest
{
    private const string Xml = "<r><a id='1'><b>x</b><b>y</b>t<?pi v?><!--c--></a><a id='2'><b>z</b><c/></a><d/></r>";

    private static string Run(string expr, StaticContext sc, IXdmItem? context)
    {
        var xp = XPathCompiler.Compile(expr, sc);
        var ctx = xp.CreateDynamicContext();
        var result = xp.Evaluate(context == null ? ctx : ctx.WithFocus(context, 1, 1));
        var sb = new StringBuilder();
        foreach (var item in result)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(item is XdmAtomic atomic ? atomic.Lexical : item is IXdmNode node ? node.Name?.LocalName ?? node.StringValue : item.ToString());
        }
        return sb.ToString();
    }

    private static string Run(string expr)
    {
        return Run(expr, new StaticContext(), Parse(Xml));
    }

    private static string RunError(string expr, StaticContext sc, IXdmItem? context)
    {
        try
        {
            Run(expr, sc, context);
            Assert.Fail("Expected an error for " + expr);
            return "";
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    private static ExplainNode Explain(string expr, StaticContext sc)
    {
        return XPathCompiler.Compile(expr, sc).Explain();
    }

    [TestMethod]
    public void TestCandidatePredicatesUnderAnotherDefaultCollation()
    {
        // A default collation other than the codepoint one compares by the collation, not by the index of the strings
        var sc = new StaticContext().SetDefaultCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri);
        Assert.AreEqual("a", Run("//a[@id = ('2', 'X')]/b/../@id/..", sc, Parse(Xml)));
        Assert.AreEqual("B", Run("upper-case(//b[. = 'Y']/../b[1])", sc, Parse(Xml)).Replace("X", "B"));
        Assert.AreEqual("2", Run("count(//b[generate-id(.) = generate-id(../b[1])])", sc, Parse(Xml)));
        Assert.AreEqual("2", Run("count(//b[generate-id(.) = generate-id(../b[1])])"));
    }

    [TestMethod]
    public void TestCandidatePredicateWithNonAtomicLiteral()
    {
        // A comparison with a sequence of mixed items is evaluated generically
        Assert.AreEqual("1", Run("count(//a[@id = ('1', 7)])"));
        Assert.AreEqual("2", Run("count(//a[b = ('x', 'z')])"));
    }

    [TestMethod]
    public void TestContextItemErrors()
    {
        var sc = new StaticContext();
        var atomic = XdmAtomic.String("x");
        Assert.AreEqual("XPTY0020", RunError("/a", sc, atomic));
        Assert.AreEqual("XPTY0020", RunError("a", sc, atomic));
        Assert.AreEqual("XPTY0020", RunError("@a", sc, atomic));
        Assert.AreEqual("XPDY0002", RunError("/", sc, null));
    }

    [TestMethod]
    public void TestSequenceOfOneExpression()
    {
        var doc = Parse(Xml);
        var one = Seq(Path(Child("r")));
        Assert.AreEqual("r", Names(EvalExpr(one, Ctx(doc))));
        Assert.IsTrue(BoolValue(EvalExpr(Call(FnName("exists"), one), Ctx(doc))));
        Assert.IsFalse(BoolValue(EvalExpr(Call(FnName("exists"), Seq(Path(Child("x")))), Ctx(doc))));
    }

    [TestMethod]
    public void TestPlaceholderOutsideCall()
    {
        AssertError("XPST0003", () => EvalExpr(Hole()));
    }

    [TestMethod]
    public void TestExistenceCalls()
    {
        Assert.AreEqual("1", Run("count(//a[not(c) or not(b)])"));
        Assert.AreEqual("yes", Run("if (not(//x)) then 'yes' else 'no'"));
        Assert.AreEqual("FORG0006", RunError("if (exists#1) then 1 else 2", new StaticContext(), null));
        Assert.AreEqual("true", Run("exists(?)(1)"));
        Assert.AreEqual("FORG0006", RunError("//a[exists(?)]", new StaticContext(), Parse(Xml)));
        var node = Explain("exists(?)", new StaticContext());
        Assert.IsTrue(node.AsText.Contains("partial application"), node.AsText);
    }

    [TestMethod]
    public void TestTypedBindings()
    {
        // The parser makes no typed bindings (XPath 3.1); an AST of a host language can
        var integer = AtomicSeqType(AtomicType.Integer, Occurrence.One);
        var let = new IExpr.LetExpr([new IExpr.Binding(Qn("x"), integer, Lit(1))], Bin(BinaryOp.Add, var("x"), Lit(2)));
        Assert.AreSequenceEqual(Longs(3), Ints(EvalExpr(let)));
        var untyped = new IExpr.LetExpr([new IExpr.Binding(Qn("x"), integer, Lit(XdmAtomic.Untyped("4")))], var("x"));
        Assert.AreSequenceEqual(Longs(4), Ints(EvalExpr(untyped)));
        var wrong = new IExpr.LetExpr([new IExpr.Binding(Qn("x"), integer, Str("a"))], var("x"));
        AssertError("XPTY0004", () => EvalExpr(wrong));
        var @for = new IExpr.ForExpr([new IExpr.Binding(Qn("x"), integer, Seq(Lit(1), Lit(2)))], Bin(BinaryOp.Multiply, var("x"), Lit(2)));
        Assert.AreSequenceEqual(Longs(2, 4), Ints(EvalExpr(@for)));
        var node = new ExplainNode("root");
        XPathEvaluator.Explain(XPathEvaluator.Compile(let, new StaticContext()), new StaticContext(), node);
        Assert.IsTrue(node.AsText.Contains("xs:integer"), node.AsText);
    }

    [TestMethod]
    public void TestStepUnionKinds()
    {
        var doc = Parse(Xml);
        var sc = new StaticContext();
        // The xml namespace node of the element and its two b children
        Assert.AreEqual("3", Run("count(//a[1]/(namespace-node() | b))", sc, doc));
        Assert.AreEqual("2", Run("count(//a[1]/(document-node() | b))", sc, doc));
        Assert.AreEqual("2", Run("count(//a[1]/(document-node(element(b)) | b))", sc, doc));
        Assert.AreEqual("3", Run("count(//a[1]/(element(b) | text()))", sc, doc));
        Assert.AreEqual("3", Run("count(//a[1]/(processing-instruction() | b))", sc, doc));
        Assert.AreEqual("1", Run("count(//a[1]/(@id | attribute(id)))", sc, doc));
    }

    [TestMethod]
    public void TestRangeComparisonFallback()
    {
        Assert.AreEqual("true", Run("(1 to 3) = xs:untypedAtomic('2')"));
        Assert.AreEqual("false", Run("(1 to 3) = 2.5"));
        Assert.AreEqual("true", Run("(1 to 3) = 2.0e0"));
        Assert.AreEqual("true", Run("(1 to 3) != 2"));
    }

    [TestMethod]
    public void TestNameGuards()
    {
        Assert.AreEqual("3", Run("count(//*[((self::a)) or (self::d)])"));
        Assert.AreEqual("3", Run("count(//*[(self::a and @id) or self::d])"));
    }

    [TestMethod]
    public void TestExplainStrategies()
    {
        var sc = new StaticContext();
        Assert.IsTrue(Explain("following::node()", sc).AsText.Contains("first node of the axis") ||
            Explain("exists(following::node())", sc).AsText.Contains("first node"));
        var literals = string.Join(", ", Enumerable.Range(1, XPathOperators.EqualityIndexMinSize).Select(i => "'" + i + "'"));
        var text = Explain("@id = (" + literals + ")", sc).AsText;
        Assert.IsTrue(text.Contains("hash set"), text);
    }

    [TestMethod]
    public void TestPublicEntryPoints()
    {
        var ctx = Ctx(Parse(Xml));
        Assert.IsTrue(XPathEvaluator.EvaluateEffectiveBooleanValue(Path(Child("r")), ctx));
        Assert.IsFalse(XPathEvaluator.EvaluateEffectiveBooleanValue(Path(Child("x")), ctx));
        AssertError("XPTY0004", () => XPathEvaluator.AsFunction(XdmAtomic.String("f")));
        AssertError("XPTY0004", () => XPathEvaluator.CallFunction(ctx, XdmAtomic.String("f"), new List<XdmSequence>()));
        var func = XPathEvaluator.AsFunction(XPathTestEval.Eval("upper-case#1").First);
        AssertError("XPTY0004", () => XPathEvaluator.CallFunction(ctx, func, new List<XdmSequence>()));
        Assert.AreEqual("A", StringValue(XPathEvaluator.CallFunction(ctx, func, new List<XdmSequence> { XdmSequence.Of(XdmAtomic.String("a")) })));
    }

    [TestMethod]
    public void TestCompiledExistsWithFrame()
    {
        var xp = XPathCompiler.Compile("let $x := //b return $x", new StaticContext());
        var ctx = xp.CreateDynamicContext().WithFocus(Parse(Xml), 1, 1);
        Assert.IsTrue(xp.EvaluateEffectiveBooleanValue(ctx));
        Assert.IsTrue(XPathEvaluator.Compile(Let("x", Path(Child("r")), var("x")), new StaticContext()).Exists(ctx));
    }

    [TestMethod]
    public void TestContextItemsThatAreNoNodes()
    {
        Assert.AreEqual("XPTY0020", RunError("1 ! /r", new StaticContext(), null));
        Assert.AreEqual("XPTY0004", RunError("1 ! (generate-id() = generate-id(.))", new StaticContext(), null));
        var sc = new StaticContext().DeclareVariable(new XdmQName("v"));
        Assert.AreEqual("XPDY0002", RunError("$v", sc, null));
    }

    [TestMethod]
    public void TestAnInlineFunctionOfSeveralCapturesIsExplained()
    {
        var text = Explain("let $a := 1, $b := 2 return function() { $a + $b }", new StaticContext()).AsText;
        StringAssert.Contains(text, "captures=\"$a $b\"");
    }
}
