// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Parser;

/// <summary>
/// Static typing (XPath 3.1 section 2.2.5): the type inferred of sequences of several item kinds - kept apart up to eight alternatives,
/// then their common supertype -, of dynamic calls, lookups, arithmetic promotion; operands that can not fit are XPTY0004 at compile time.
/// </summary>
[TestClass]
public sealed class StaticTypeInferenceTest
{
    private static StaticContext Ctx()
    {
        return new StaticContext().DeclareVariable(new XdmQName("x"))
            .DeclareVariable(new XdmQName("f"), SeqType.Of(new ItemType(ItemType.ItemKind.Function, null, null, false, [SeqType.Of(ItemType.Atomic(AtomicType.Integer), Occurrence.One)], SeqType.Of(ItemType.Atomic(AtomicType.String), Occurrence.One), null, null), Occurrence.One))
            .DeclareVariable(new XdmQName("m"), SeqType.Of(new ItemType(ItemType.ItemKind.Map, null, null, false, null, null, AtomicType.String, SeqType.Of(ItemType.Atomic(AtomicType.Integer), Occurrence.One)), Occurrence.One))
            .DeclareVariable(new XdmQName("a"), SeqType.Of(new ItemType(ItemType.ItemKind.Array, null, null, false, null, null, null, SeqType.Of(ItemType.Atomic(AtomicType.Date), Occurrence.ZeroOrMore)), Occurrence.One))
            .SetContextItemStaticType(ItemType.Node(NodeTest.OfKind(NodeTestKind.Document)))
            .SetStaticTyping(true);
    }

    [TestMethod]
    [DataRow("(1, 'a', 1.5, true(), xs:date('2020-01-01'), xs:time('10:00:00'), 2e0, xs:anyURI('u'), xs:QName('a'))", "(xs:string | xs:decimal | xs:boolean | xs:date | xs:time | xs:double | xs:anyURI | xs:QName)+")]
    [DataRow("(1, 2.5)", "xs:decimal+")]
    [DataRow("('a', 1.5, true(), xs:date('2020-01-01'), xs:time('10:00:00'), 2e0, xs:anyURI('u'), xs:QName('a'), xs:hexBinary('00'))", "xs:anyAtomicType+")]
    [DataRow("('a', 1.5, true(), xs:date('2020-01-01'), xs:time('10:00:00'), 2e0, xs:anyURI('u'), xs:QName('a'), /)", "item()+")]
    [DataRow("(1, 2e0, xs:float(1), 1.5, 'a', true(), xs:date('2020-01-01'), xs:time('10:00:00'), xs:duration('P1D'))", "(xs:double | xs:float | xs:decimal | xs:string | xs:boolean | xs:date | xs:time | xs:duration)+")]
    [DataRow("(/, //a, //@b, //text(), //comment(), //processing-instruction(), //node()/namespace::*, (//a)[1]/.., //a/..)", "node()+")]
    [DataRow("($f, map{}, [], $f(?), $m, $a, function() {1}, map{1:1}, [1])", "function(*)+")]
    [DataRow("(map{}, $m, map{1:1}, map{'a':1}, map{1.5:1}, map{true():1}, map{xs:date('2020-01-01'):1}, map{2e0:1}, map{xs:QName('a'):1})", "map(*)+")]
    [DataRow("(xs:float(1), 2)", "(xs:float | xs:integer)+")]
    [DataRow("(1, 2e0)", "(xs:integer | xs:double)+")]
    [DataRow("(1, 'a')", "(xs:integer | xs:string)+")]
    [DataRow("(1, /)", "(xs:integer | document-node())+")]
    [DataRow("(/, //a)", "(document-node() | element())+")]
    [DataRow("(map{}, [])", "(map(*) | array(*))+")]
    [DataRow("(map{}, map{1:2})", "map(*)+")]
    [DataRow("([1], [2])", "array(*)+")]
    [DataRow("($f, $f)", "function(xs:integer) as xs:string+")]
    [DataRow("if ($x) then 1 else ()", "xs:integer?")]
    [DataRow("$f(1)", "xs:string")]
    [DataRow("$f(?)", "function(*)")]
    [DataRow("$m('a')", "xs:integer?")]
    [DataRow("$m?a", "item()*")]
    [DataRow("$m?*", "item()*")]
    [DataRow("$a(1)", "xs:date*")]
    [DataRow("$a?1", "item()*")]
    [DataRow("$a?*", "item()*")]
    [DataRow("//@a", "attribute()*")]
    [DataRow("data(//@a)", "xs:anyAtomicType*")]
    [DataRow("xs:float(1) + 1.5", "xs:float?")]
    [DataRow("1.5 + xs:float(1)", "xs:float?")]
    [DataRow("xs:float(1) + 1", "xs:float?")]
    [DataRow("-xs:float(1)", "xs:float?")]
    [DataRow("(1, 'a', 1.5, true(), xs:date('2020-01-01'), xs:time('10:00:00'))[1]", "(xs:string | xs:decimal | xs:boolean | xs:date | xs:time)?")]
    [DataRow("//a | //b", "element()*")]
    [DataRow("(//a)[1] is (//b)[1]", "xs:boolean?")]
    [DataRow("//a intersect //b", "element()*")]
    [DataRow("//a except //@b", "element()*")]
    [DataRow("some $i in (1, 2) satisfies $i = 1", "xs:boolean")]
    [DataRow("1 instance of xs:integer", "xs:boolean")]
    [DataRow("$x treat as xs:string+", "xs:string+")]
    [DataRow("$x castable as xs:integer", "xs:boolean")]
    [DataRow("(1, 2) ! string()", "xs:string+")]
    [DataRow("for $i in (1, 2) return $i * 2", "xs:integer+")]
    [DataRow("let $i := 1 return $i", "xs:integer")]
    [DataRow("1 to 3", "xs:integer*")]
    [DataRow("$x = 1", "xs:boolean")]
    [DataRow("not($x)", "xs:boolean")]
    [DataRow("1 idiv 2", "xs:integer")]
    [DataRow("xs:date('2020-01-01') - xs:date('2020-01-01')", "xs:anyAtomicType?")]
    [DataRow("xs:untypedAtomic('1') + 1", "xs:double?")]
    [DataRow("(//a, //@b, //text())", "(element() | attribute() | text())*")]
    [DataRow("(1, 2)[. > 1]", "xs:integer*")]
    [DataRow("function($a) { $a }", "function(item()*) as item()*")]
    [DataRow("[1, 2]", "array(*)")]
    [DataRow("map { 1: 2 }", "map(*)")]
    [DataRow("$x || 'a'", "xs:string")]
    [DataRow("()", "empty-sequence()")]
    [DataRow("(1, map{}, [])", "(xs:integer | map(*) | array(*))+")]
    [DataRow("(xs:float(1), xs:double(1), 1, 1.5)", "(xs:float | xs:double | xs:decimal)+")]
    public void TheStaticTypeOfAnExpressionIsInferred(string expr, string type)
    {
        var ctx = Ctx();

        Assert.AreEqual(type, XPathStaticTyping.CheckTypes(XPathParser.Parse(expr, ctx), ctx).ToString(), expr);
    }

    [TestMethod]
    [DataRow("$x + 1")]
    [DataRow("-$x")]
    [DataRow("//a/@b + 1")]
    [DataRow("string(//a) = 'x'")]
    [DataRow("$f('a')")]
    [DataRow("(1)(1)")]
    [DataRow("$x cast as xs:integer?")]
    [DataRow("$x eq 1")]
    [DataRow("//a is //b")]
    [DataRow("//a << //b")]
    public void AnOperandOfATypeThatCanNotFitIsAStaticTypeError(string expr)
    {
        var ctx = Ctx();
        var error = Assert.ThrowsExactly<XPathException>(() => XPathStaticTyping.CheckTypes(XPathParser.Parse(expr, ctx), ctx));

        Assert.AreEqual("XPTY0004", error.Code, expr);
    }
}
