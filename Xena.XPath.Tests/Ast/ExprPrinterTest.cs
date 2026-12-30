// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Ast;

/// <summary>
/// ExprPrinter writes a compiled expression back as XPath text of the same meaning (the explanation of CompiledXPath): every operator, sequence type,
/// node test and postfix expression of the language, abbreviated where the tree allows it, and the text it prints compiles to the same text again.
/// </summary>
[TestClass]
public class ExprPrinterTest
{
    private static StaticContext Context()
    {
        return new StaticContext().DeclareNamespace("p", "urn:p");
    }

    [TestMethod]
    [DataRow("1 * 2", "1 * 2")]
    [DataRow("7 div 2", "7 div 2")]
    [DataRow("7 idiv 2", "7 idiv 2")]
    [DataRow("7 mod 2", "7 mod 2")]
    [DataRow("1 <= 2", "1 <= 2")]
    [DataRow("1 >= 2", "1 >= 2")]
    [DataRow("1 ne 2", "1 ne 2")]
    [DataRow("1 le 2", "1 le 2")]
    [DataRow("1 gt 2", "1 gt 2")]
    [DataRow("1 ge 2", "1 ge 2")]
    [DataRow("-(1)", "-1")]
    [DataRow("+(1)", "+1")]
    [DataRow("1 to 3", "1 to 3")]
    [DataRow("'a' || 'b' || 'c'", "'a' || 'b' || 'c'")]
    [DataRow("(1,2)!(. + 1)", "(1, 2) ! (. + 1)")]
    [DataRow("(1,2) intersect (2)", "(1, 2) intersect 2")]
    [DataRow("(1,2) except (2)", "(1, 2) except 2")]
    [DataRow("every $x in (1,2), $y in (3) satisfies $x < $y", "every $x in (1, 2), $y in 3 satisfies ($x < $y)")]
    [DataRow("let $f := function($a as xs:integer, $b) as xs:integer { $a } return $f(1, 2)", "let $f := function($a as xs:integer, $b) as xs:integer { $a } return $f(1, 2)")]
    [DataRow("map{'a':1}?a", "map { 'a' : 1 }?a")]
    [DataRow("map{'a b':1}?('a b')", "map { 'a b' : 1 }?('a b')")]
    [DataRow("[1,2]?1", "[1, 2]?1")]
    [DataRow("[1,2]?*", "[1, 2]?*")]
    [DataRow("[1,2]?(1+0)", "[1, 2]?(1 + 0)")]
    [DataRow("[1,2][?1 = 1]", "[1, 2][?1 = 1]")]
    public void OperatorsAndPostfixExpressionsArePrintedAsXPath(string expr, string printed)
    {
        AssertPrinted(expr, printed);
    }

    [TestMethod]
    [DataRow("(1, 2) instance of xs:integer+", "(1, 2) instance of xs:integer+")]
    [DataRow("(1) treat as xs:integer?", "1 treat as xs:integer?")]
    [DataRow("'1' cast as xs:integer", "'1' cast as xs:integer")]
    [DataRow("'1' castable as xs:integer?", "'1' castable as xs:integer?")]
    [DataRow("() instance of empty-sequence()", "() instance of empty-sequence()")]
    [DataRow("1 instance of item()*", "1 instance of item()*")]
    [DataRow("1 instance of node()", "1 instance of node()")]
    [DataRow("1 instance of element()", "1 instance of element(*)")]
    [DataRow("1 instance of element(a)", "1 instance of element(a)")]
    [DataRow("1 instance of element(p:a)", "1 instance of element(p:a)")]
    [DataRow("1 instance of element(Q{u}a)", "1 instance of element(Q{u}a)")]
    [DataRow("1 instance of element(*, xs:untyped)", "1 instance of element(*, xs:untyped)")]
    [DataRow("1 instance of element(a, xs:untyped?)", "1 instance of element(a, xs:untyped?)")]
    [DataRow("1 instance of attribute(a, xs:untypedAtomic)", "1 instance of attribute(a, xs:untypedAtomic)")]
    [DataRow("1 instance of document-node()", "1 instance of document-node()")]
    [DataRow("1 instance of document-node(element(a))", "1 instance of document-node(element(a))")]
    [DataRow("1 instance of namespace-node()", "1 instance of namespace-node()")]
    [DataRow("1 instance of function(*)", "1 instance of function(*)")]
    [DataRow("1 instance of function(xs:integer, item()) as xs:string", "1 instance of function(xs:integer, item()) as xs:string")]
    [DataRow("1 instance of (function(xs:integer) as xs:integer)*", "1 instance of (function(xs:integer) as xs:integer)*")]
    [DataRow("1 instance of map(*)", "1 instance of map(*)")]
    [DataRow("1 instance of map(xs:string, xs:integer*)", "1 instance of map(xs:string, xs:integer*)")]
    [DataRow("1 instance of array(*)", "1 instance of array(*)")]
    [DataRow("1 instance of array(xs:integer)", "1 instance of array(xs:integer)")]
    [DataRow("1 instance of xs:anyAtomicType", "1 instance of xs:anyAtomicType")]
    public void SequenceTypesArePrintedAsXPath(string expr, string printed)
    {
        AssertPrinted(expr, printed);
    }

    [TestMethod]
    [DataRow("/*:a", "/*:a")]
    [DataRow("/p:*", "/p:*")]
    [DataRow("/Q{urn:u}*", "/Q{urn:u}*")]
    [DataRow("/node()", "/node()")]
    public void WildcardsArePrintedAsXPath(string expr, string printed)
    {
        AssertPrinted(expr, printed);
    }

    [TestMethod]
    public void ALongExpressionIsCutWithAnEllipsis()
    {
        var expr = XPathCompiler.Compile(string.Join(" + ", Enumerable.Range(1, 100)), Context()).Expression;
        var cut = ExprPrinter.GetAsString(expr, 20);

        Assert.IsTrue(cut.EndsWith("...", StringComparison.Ordinal), cut);
        Assert.IsTrue(cut.Length < 40, cut);
        Assert.AreEqual(ExprPrinter.GetAsString(expr, int.MaxValue).Substring(0, 10), cut.Substring(0, 10));
    }

    [TestMethod]
    public void NoSequenceTypeIsAnyItemsAndNoNodeTestAnyNode()
    {
        Assert.AreEqual("item()*", ExprPrinter.GetAsString((SeqType?)null));
        Assert.AreEqual("node()", ExprPrinter.GetAsString((NodeTest?)null));
    }

    private static void AssertPrinted(string expr, string printed)
    {
        var text = ExprPrinter.GetAsString(XPathCompiler.Compile(expr, Context()).Expression, int.MaxValue);

        Assert.AreEqual(printed, text, expr);
        Assert.AreEqual(printed, ExprPrinter.GetAsString(XPathCompiler.Compile(text, Context()).Expression, int.MaxValue), "The text printed compiles to itself: " + text);
    }
}
