// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Parser;

/// <summary>
/// Static typing of the less common expressions: common supertypes of alternatives of one item
/// kind, atomised node kinds, promotion to xs:float, empty-sequence() parameters, function
/// parameters of an unknown signature, numeric operands of type xs:numeric and calls of items whose
/// type is not known. The same expressions evaluate as without static typing.
/// </summary>
[TestClass]
public sealed class StaticTypingBranchTest
{
    private static StaticContext Ctx(bool staticTyping)
    {
        return new StaticContext().DeclareVariable(new XdmQName("x"))
            .DeclareVariable(new XdmQName("i"), SeqType.Of(ItemType.Atomic(AtomicType.Integer), Occurrence.One))
            .DeclareVariable(new XdmQName("anyMap"), SeqType.Of(new ItemType(ItemType.ItemKind.Map, null, null, true, null, null, null, null), Occurrence.One))
            .SetContextItemStaticType(ItemType.Node(NodeTest.OfKind(NodeTestKind.Document)))
            .SetStaticTyping(staticTyping);
    }

    private static string Infer(string expr)
    {
        var ctx = Ctx(true);
        return XPathStaticTyping.CheckTypes(XPathParser.Parse(expr, ctx), ctx).ToString();
    }

    private static string Eval(string expr, bool staticTyping)
    {
        var doc = XdmParser.Parse("<r><a b='1'>t<!--c--><?p d?></a></r>");
        var xp = XPathCompiler.Compile(expr, Ctx(staticTyping));
        var ctx = xp.CreateDynamicContext().WithFocus(doc, 1, 1)
            .WithVariable(new XdmQName("x"), XdmSequence.Of(XdmAtomic.Integer(1)))
            .WithVariable(new XdmQName("i"), XdmSequence.Of(XdmAtomic.Integer(1)))
            .WithVariable(new XdmQName("anyMap"), XPathTestEval.Eval("map{'k': 'v'}"));
        return string.Join(' ', xp.Evaluate(ctx).Select(x => x is XdmAtomic atomic ? atomic.Lexical : x.GetType().Name));
    }

    [TestMethod]
    [DataRow("if ($x) then //a else //@b", "(element() | attribute())*")]
    [DataRow("if ($x) then abs#1 else round#1", "function(xs:numeric?) as xs:numeric?")]
    [DataRow("if ($x) then map{1: 2} else map{'a': 'b'}", "map(*)")]
    [DataRow("if ($x) then [1] else ['a']", "array(*)")]
    [DataRow("if ($x) then 1 else //a", "(xs:integer | element())*")]
    [DataRow("(//comment(), //processing-instruction(), //a/namespace::*) ! data()", "xs:anyAtomicType*")]
    [DataRow("//a/attribute::node()", "attribute()*")]
    [DataRow("() + 1", "xs:anyAtomicType?")]
    [DataRow("abs($i) + 1", "xs:anyAtomicType?")]
    [DataRow("concat#3", "function(xs:anyAtomicType?, xs:anyAtomicType?, xs:anyAtomicType?) as xs:string")]
    [DataRow("abs(?)", "function(xs:numeric?) as xs:numeric?")]
    [DataRow("$anyMap('k')", "item()*")]
    [DataRow("(1, ())", "xs:integer")]
    [DataRow("(map{1: 1}, map{'a': 1}, map{1.5: 1}, map{true(): 1}, map{xs:date('2020-01-01'): 1}, map{1e0: 1}, map{xs:float(1): 1}, map{xs:anyURI('u'): 1}, map{xs:QName('a'): 1})", "map(*)+")]
    [DataRow("([1], ['a'], [1.5], [true()], [xs:date('2020-01-01')], [1e0], [xs:float(1)], [xs:anyURI('u')], [xs:QName('a')])", "array(*)+")]
    [DataRow("function($n as node()) { ($n/a, $n/@b) }", "function(node()) as node()*")]
    [DataRow("function() { (abs#1, round#2) }", "function() as function(*)+")]
    [DataRow("function() { (map{1: 1}, map{'a': 'b'}) }", "function() as map(*)+")]
    [DataRow("function() { ([1], ['a']) }", "function() as array(*)+")]
    [DataRow("function($n as node()) { (1, $n/a) }", "function(node()) as item()+")]
    [DataRow("function() { () }", "function() as empty-sequence()")]
    public void TheTypeIsInferred(string expr, string type)
    {
        Assert.AreEqual(type, Infer(expr), expr);
    }

    [TestMethod]
    [DataRow("function($x as xs:float) { $x }(1.5)", "1.5")]
    [DataRow("function($x as empty-sequence()) { 1 }(())", "1")]
    [DataRow("function($f as function(xs:integer) as xs:numeric?) { $f(2) }(abs#1)", "2")]
    [DataRow("data(//comment()) || data(//processing-instruction()) || count(//a/attribute::node())", "cd1")]
    [DataRow("count(() + 1)", "0")]
    [DataRow("abs($i) + 1", "2")]
    [DataRow("$anyMap('k')", "v")]
    public void TheValueIsTheSameWithStaticTyping(string expr, string value)
    {
        Assert.AreEqual(value, Eval(expr, false), expr);
        Assert.AreEqual(value, Eval(expr, true), expr + " (static typing)");
    }

    [TestMethod]
    [DataRow("function($f as function(xs:integer) as item()*) { 1 }(function($x, $y) { $x })")]
    [DataRow("function($x as empty-sequence()) { 1 }(1)")]
    [DataRow("$i(1)")]
    [DataRow("function($f as function(xs:integer) as xs:integer) { $f(2) }(function($x) { $x })")]
    public void AFunctionOfAnotherSignatureIsATypeError(string expr)
    {
        var error = Assert.ThrowsExactly<XPathException>(() => Eval(expr, true));
        Assert.AreEqual("XPTY0004", error.Code, expr);
    }

    [TestMethod]
    [DataRow("map{1: 'a'} instance of function(xs:anyAtomicType) as xs:integer", false)]
    [DataRow("map{1: 2} instance of function(xs:anyAtomicType) as xs:integer?", true)]
    [DataRow("['a'] instance of function(xs:integer) as xs:integer", false)]
    [DataRow("[1] instance of function(xs:integer) as xs:integer", true)]
    [DataRow("function($x as processing-instruction()) { 1 } instance of function(processing-instruction(a)) as item()*", true)]
    [DataRow("function($x as processing-instruction(a)) { 1 } instance of function(processing-instruction(b)) as item()*", false)]
    [DataRow("function($f as function(xs:anyAtomicType) as xs:integer*) { 1 } instance of function(map(xs:string, xs:integer+)) as item()*", true)]
    [DataRow("function($f as function(xs:anyAtomicType) as xs:integer?) { 1 } instance of function(map(xs:string, empty-sequence())) as item()*", true)]
    [DataRow("function($f as function(xs:anyAtomicType) as xs:integer) { 1 } instance of function(map(xs:string, xs:integer+)) as item()*", false)]
    public void FunctionTypesMatch(string expr, bool expected)
    {
        Assert.AreEqual(expected ? "true" : "false", Eval(expr, false), expr);
    }
}
