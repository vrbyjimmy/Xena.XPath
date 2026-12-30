// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// How the messages of a type error write a sequence type (SequenceTypeMatcher.GetAsString): names as EQNames (a name of no namespace as it is), an element or attribute test of any name as *, wildcards, the type of an element or an
/// attribute test with its nillable mark, the inner test of a document node, function, map and array types, and the occurrence after a function type in
/// parentheses.
/// </summary>
[TestClass]
public sealed class SequenceTypeNotationTest
{
    [TestMethod]
    [DataRow("empty-sequence()", "empty-sequence()")]
    [DataRow("item()+", "item()+")]
    [DataRow("xs:integer?", "xs:integer?")]
    [DataRow("node()*", "node()*")]
    [DataRow("text()", "text()")]
    [DataRow("comment()", "comment()")]
    [DataRow("processing-instruction()", "processing-instruction(*)")]
    [DataRow("processing-instruction(go)", "processing-instruction(go)")]
    [DataRow("element()", "element(*)")]
    [DataRow("element(*)", "element(*)")]
    [DataRow("element(p:a)", "element(Q{urn:p}a)")]
    [DataRow("element(p:a, xs:untyped)", "element(Q{urn:p}a, Q{http://www.w3.org/2001/XMLSchema}untyped)")]
    [DataRow("element(*, xs:anyType?)", "element(*, Q{http://www.w3.org/2001/XMLSchema}anyType?)")]
    [DataRow("attribute(a, xs:untypedAtomic)", "attribute(a, Q{http://www.w3.org/2001/XMLSchema}untypedAtomic)")]
    [DataRow("attribute()", "attribute(*)")]
    [DataRow("document-node()", "document-node()")]
    [DataRow("document-node(element(p:a))", "document-node(element(Q{urn:p}a))")]
    [DataRow("namespace-node()", "namespace-node()")]
    [DataRow("function(*)", "function(*)")]
    [DataRow("function(xs:string, item()*) as xs:boolean", "function(xs:string, item()*) as xs:boolean")]
    [DataRow("(function() as node())?", "(function() as node())?")]
    [DataRow("map(*)", "map(*)")]
    [DataRow("map(xs:string, xs:integer+)", "map(xs:string, xs:integer+)")]
    [DataRow("array(*)", "array(*)")]
    [DataRow("array(xs:double)*", "array(xs:double)*")]
    public void ATypeIsWrittenForTheMessages(string type, string written)
    {
        var compiled = XPathCompiler.Compile("() instance of " + type, new StaticContext().DeclareNamespace("p", "urn:p"));
        var instanceOf = (IExpr.InstanceOfExpr)compiled.Expression;

        Assert.AreEqual(written, SequenceTypeMatcher.GetAsString(instanceOf.Type));
    }

    [TestMethod]
    public void AValueOfTheWrongTypeIsRefused()
    {
        XPathTestEval.AssertError("XPTY0004", "function($f as function(xs:string) as xs:integer) { $f('a') }(function($s as xs:string) as xs:string { $s })");
        XPathTestEval.AssertError("XPDY0050", "(1, 2) treat as xs:integer");
        XPathTestEval.AssertError("XPDY0050", "parse-xml('<a/>') treat as element()");
    }
}
