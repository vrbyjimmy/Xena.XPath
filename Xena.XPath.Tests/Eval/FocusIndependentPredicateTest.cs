// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test class for the evaluation of focus-independent predicates once per step
/// or filter application in XPathEvaluator: the result must equal the
/// evaluation per candidate, which a predicate wrapped in
/// <c>if (exists(.)) then (P) else ()</c> still gets.
/// </summary>
[TestClass]
public sealed class FocusIndependentPredicateTest
{
    private const string Doc = "<r><x a='1'>p</x><x>q</x><x a='3'>r</x><y/><x a='5'>s</x></r>";

    // Predicates whose value does not depend on the focus
    private static readonly string[] FocusFree = { "2",
        "$two",
        "$two + 1",
        "max((1, $two * 3 idiv 2))",
        "$two * 1.5",
        "$two div 4",
        "xs:double($two)",
        "xs:float(3)",
        "1.0",
        "2.5",
        "0",
        "-1",
        "99",
        "xs:double('NaN')",
        "xs:double('INF')",
        "-4294967291.0",
        "4294967297",
        "true()",
        "false()",
        "$two = 2",
        "$two gt 5",
        "$empty",
        "($two, 3)[1]",
        "'a'",
        "''",
        "$nodes",
        "$nodes/@a",
        "$nodes/@missing",
        "count($nodes)",
        "count($nodes) idiv 2",
        "let $k := $two return $k + 1",
        "for $i in 1 to 2 return $i = 2",
        "some $i in 1 to 3 satisfies $i = $two",
        "if ($two eq 2) then 3 else 1",
        "string-length('abc')",
        "$two instance of xs:integer",
        "$two castable as xs:date",
        "exists($empty)",
        "map { 'k' : 4 }?k",
        "string($two) = '2'",
        "current-dateTime() = current-dateTime()",
        "math:pi() gt 3",
        "number('2')" };

    // Predicates that read the focus or are otherwise not decided once
    private static readonly string[] NotFocusFree = { ".",
        "@a",
        "position()",
        "last()",
        "position() = 2",
        "last() - 1",
        "string()",
        "name()",
        "string-length()",
        "number()",
        "data()",
        "normalize-space()",
        ". = 'q'",
        "/r",
        "self::x",
        "$nodes[. = 'q']",
        "$nodes[@a]",
        "$nodes ! .",
        "?k",
        "function-lookup(xs:QName('fn:true'), 0)()",
        "true#0()",
        "(function () { 2 })()",
        "$f(2)",
        "[1, 2]($two)",
        "trace(2, 'x')",
        "generate-id($nodes[1]) = ''",
        "random-number-generator()?number gt 2",
        "doc-available('x')" };

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static StaticContext CreateStaticContext()
    {
        var ret = new StaticContext();
        ret.DeclareNamespace("math", FunctionLibrary.NsMath);
        ret.DeclareVariable(new XdmQName("two"));
        return ret;
    }

    private static string EvalExpr(string expr, StaticContext? sc, IXdmNode doc)
    {
        var compiled = XPathCompiler.Compile(expr, sc!);
        var ctx = compiled.CreateDynamicContext().WithFocus(doc, 1, 1);
        var sb = new StringBuilder();
        foreach (var item in compiled.Evaluate(ctx))
        {
            if (sb.Length != 0)
                sb.Append(' ');
            sb.Append(FnAccessor.GetStringValue(item));
        }
        return sb.ToString();
    }

    private static string EvalOrError(string expr, IXdmNode doc)
    {
        try
        {
            return EvalExpr(expr, CreateStaticContext(), doc);
        }
        catch (XPathException ex)
        {
            return "error " + ex.Code;
        }
    }

    /// <summary>
    /// The bindings of the variables the predicates use, in front of the
    /// expression.
    /// </summary>
    private static string WithBindings(string expr)
    {
        return "let $two := 2, $empty := (), $nodes := /r/x, $f := function ($a) { $a } return " + expr;
    }

    private static void AssertEquivalent(string predicate, IXdmNode doc)
    {
        var reference = "[if (exists(.)) then (" + predicate + ") else ()]";
        var direct = "[" + predicate + "]";
        // Axis steps, filter expressions on nodes and on atomic values, early exit
        foreach (var template in new string[] { "/r/x#", "/r/*#", "(/r/x)#", "(10 to 15)#", "('a', 'b', 'c')#", "/r/x#/@a", "count(/r/x#)", "exists(/r/x#)", "empty((10 to 15)#)", "boolean(/r/x#)", "/r/x[@a]#", "/r/x#[2]", "//x#", "/r/x[1]#" })
        {
            var expected = EvalOrError(WithBindings(template.Replace("#", reference)), doc);
            var actual = EvalOrError(WithBindings(template.Replace("#", direct)), doc);
            Assert.AreEqual(expected, actual, template + " with " + predicate);
        }
    }

    [TestMethod]
    public void TestEquivalence()
    {
        var doc = ParseImpl(Doc);
        foreach (var predicate in FocusFree)
            AssertEquivalent(predicate, doc);
        foreach (var predicate in NotFocusFree)
            if (!predicate.Contains("random") && !predicate.Contains("trace"))
                AssertEquivalent(predicate, doc);
    }

    [TestMethod]
    public void TestClassification()
    {
        var sc = CreateStaticContext();
        sc.DeclareVariable(new XdmQName("empty"));
        sc.DeclareVariable(new XdmQName("nodes"));
        sc.DeclareVariable(new XdmQName("f"));
        foreach (var predicate in FocusFree)
            Assert.IsTrue(ExprWalker.IsFocusIndependent(XPathCompiler.Compile(predicate, sc).Expression, x => true), predicate);
        foreach (var predicate in NotFocusFree)
            Assert.IsFalse(ExprWalker.IsFocusIndependent(XPathCompiler.Compile(predicate, sc).Expression, x => true), predicate);
    }

    [TestMethod]
    public void TestEmptyInputRaisesNothing()
    {
        var doc = ParseImpl(Doc);
        Assert.AreEqual("", EvalOrError("()[1 div 0]", doc));
        Assert.AreEqual("", EvalOrError("/r/missing[error()]", doc));
        Assert.AreEqual("false", EvalOrError("exists(/r/missing[1 div 0])", doc));
        // One candidate: the predicate is evaluated as before
        Assert.AreEqual("error FOAR0001", EvalOrError("/r/y[1 div 0]", doc));
    }

    [TestMethod]
    public void TestErrors()
    {
        var doc = ParseImpl(Doc);
        Assert.AreEqual("error FOAR0001", EvalOrError("/r/x[1 div 0]", doc));
        Assert.AreEqual("error FOAR0001", EvalOrError("(1 to 5)[1 idiv 0]", doc));
        Assert.AreEqual("error FOAR0001", EvalOrError("exists((1 to 5)[1 idiv 0])", doc));
        // The effective boolean value of a sequence of two atomic values
        Assert.AreEqual("error FORG0006", EvalOrError("/r/x[(1, 2)]", doc));
        Assert.AreEqual("error FOER0000", EvalOrError("/r/x[error()]", doc));
        // A positional predicate before the focus-free one: positions count within its result
        Assert.AreEqual("s", EvalOrError("let $two := 2 return /r/x[position() gt 2][$two]", doc));
    }

    [TestMethod]
    public void TestHostFunctionUnderBuiltInName()
    {
        // A host library that replaces fn:abs with a function reading the focus:
        // the predicate must be evaluated per candidate
        var lib = FunctionLibrary.Default.CreateChild();
        lib.Register(XdmConstants.NsFn, "abs", "(xs:numeric?) as xs:numeric?", (ctx, args) => XdmSequence.Of(XdmAtomic.Integer(ctx.Position)), true);
        var sc = new StaticContext();
        sc.SetFunctionLibrary(lib);
        var doc = ParseImpl(Doc);
        Assert.AreEqual("p q r s", EvalExpr("/r/x[abs(1)]", sc, doc));
        Assert.AreEqual("12 13", EvalExpr("(10 to 15)[abs(1) = (3, 4)]", sc, doc));
    }

    [TestMethod]
    public void TestUnaffectedByOrderOfCandidates()
    {
        var doc = ParseImpl(Doc);
        // Reverse axis: the position counts in reverse document order
        Assert.AreEqual("q", EvalOrError("let $two := 2 return /r/y/preceding-sibling::x[$two]", doc));
        Assert.AreEqual("p", EvalOrError("let $two := 2 return /r/y/preceding-sibling::x[$two + 1]", doc));
    }

    [TestMethod]
    public void TestRejectsOtherNamespaces()
    {
        var sc = CreateStaticContext();
        sc.DeclareNamespace("map", FunctionLibrary.NsMap);
        // map: and array: functions are left out: several take function items
        Assert.IsFalse(ExprWalker.IsFocusIndependent(XPathCompiler.Compile("map:size(map{})", sc).Expression, x => true));
    }
}
