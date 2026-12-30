// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Parser;

namespace Xena.XPath.Tests.Parser;

/// <summary>Test class for XPathStaticTyping.</summary>
[TestClass]
public sealed class XPathStaticTypingTest
{
    /// <summary>Always true at run time, but not statically.</summary>
    private const string Cond = "current-dateTime() eq dateTime(current-date(), current-time())";

    private static StaticContext Ctx(bool staticTyping)
    {
        return new StaticContext().DeclareVariable(new XdmQName("x"))
                                                              .DeclareVariable(new XdmQName("i"), SeqType.Of(ItemType.Atomic(AtomicType.Integer), Occurrence.One))
                                                              .SetContextItemStaticType(ItemType.Node(NodeTest.OfKind(NodeTestKind.Document)))
                                                              .SetStaticTyping(staticTyping);
    }

    private static string Infer(string expr)
    {
        var ctx = Ctx(true);
        return XPathStaticTyping.CheckTypes(XPathParser.Parse(expr, ctx), ctx).ToString();
    }

    private static void ExpectError(string code, params string[] exprs)
    {
        foreach (var expr in exprs)
        {
            try
            {
                XPathParser.Parse(expr, Ctx(true));
                Assert.Fail("Expected " + code + " for: " + expr);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual(code, ex.Code, expr + " -> " + ex.Message);
            }
            // Without the feature the same expression compiles
            Assert.IsNotNull(XPathParser.Parse(expr, Ctx(false)));
        }
    }

    private static void ExpectTypeError(params string[] exprs)
    {
        ExpectError("XPTY0004", exprs);
    }

    private static void ExpectFine(params string[] exprs)
    {
        foreach (var expr in exprs)
            try
            {
                Assert.IsNotNull(XPathParser.Parse(expr, Ctx(true)), expr);
            }
            catch (XPathException ex)
            {
                Assert.Fail(expr + " -> " + ex.Message);
            }
    }

    [TestMethod]
    public void TestInference()
    {
        Assert.AreEqual("xs:integer", Infer("1"));
        Assert.AreEqual("empty-sequence()", Infer("()"));
        Assert.AreEqual("(xs:integer | xs:string)+", Infer("(1, 'a')"));
        Assert.AreEqual("xs:integer?", Infer("if (" + Cond + ") then 1 else ()"));
        Assert.AreEqual("(xs:string | xs:integer)", Infer("if (" + Cond + ") then 'a' else 1"));
        // An alternative that another one subsumes is dropped
        Assert.AreEqual("xs:decimal", Infer("if (" + Cond + ") then 1 else 1.5"));
        Assert.AreEqual("xs:integer*", Infer("1 to 3"));
        Assert.AreEqual("xs:double", Infer("1 + 2e0"));
        Assert.AreEqual("xs:decimal", Infer("1 div 2"));
        Assert.AreEqual("xs:integer", Infer("1 idiv 2"));
        Assert.AreEqual("xs:boolean", Infer("1 = (1, 2)"));
        Assert.AreEqual("xs:string", Infer("'a' || 1"));
        Assert.AreEqual("xs:string+", Infer("for $x in (1, 2) return string($x)"));
        Assert.AreEqual("xs:string*", Infer("for $x in (1, 2)[. gt 1] return string($x)"));
        Assert.AreEqual("xs:integer+", Infer("let $x := (1, 2) return $x"));
        // A variable of the static context without a declared type
        Assert.AreEqual("item()*", Infer("$x"));
        Assert.AreEqual("document-node()", Infer("."));
        Assert.AreEqual("xs:integer", Infer("$i"));
        Assert.AreEqual("element()*", Infer("a/b"));
        Assert.AreEqual("attribute()*", Infer("@a"));
        // A numeric predicate keeps at most one item
        Assert.AreEqual("element()?", Infer("(a/b)[1]"));
        Assert.AreEqual("function(item()*) as xs:boolean", Infer("exists#1"));
        Assert.AreEqual("function(item()*) as xs:boolean?", Infer("function ($a) { if ($a) then true() else () }"));
        Assert.AreEqual("function(xs:string?) as xs:integer", Infer("string-length(?)"));
    }

    [TestMethod]
    public void TestEmptyType()
    {
        foreach (var expr in new string[] { "()[1]", "if (" + Cond + ") then () else ()", "for $a in () return 1", "count(() ! 1)" })
        {
            try
            {
                XPathParser.Parse(expr, Ctx(true));
                Assert.Fail("Expected XPST0005 for: " + expr);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("XPST0005", ex.Code, expr + " -> " + ex.Message);
            }
            Assert.IsNotNull(XPathParser.Parse(expr, Ctx(false)));
        }
        // The exempt forms
        ExpectFine("()", "(())", "data(())", "count(())", "if (" + Cond + ") then () else 1");
    }

    [TestMethod]
    public void TestDefaultOff()
    {
        // The static checks only run with the feature
        Assert.IsNotNull(XPathParser.Parse("string-length(1)", Ctx(false)));
    }

    [TestMethod]
    public void TestArguments()
    {
        ExpectTypeError("string-length(1)", "function-arity(if (" + Cond + ") then dateTime#2 else 1)",
                                            // The empty branch violates the occurrence
                                            "function-arity(if (" + Cond + ") then dateTime#2 else ())", "has-children(if (" + Cond + ") then . else 1)", "unparsed-text('a.txt', if (" + Cond + ") then 'utf-8' else 1)", "filter((), true())",
                                            // An undeclared variable is item()*
                                            "string-length($x)",
                                            // Atomising a function item fails
                                            "abs(exists#1)");
        ExpectFine("string-length('abc')", "string-length(())", "abs(1 + 2)", "concat('a', 1, ())", "function-arity(if (" + Cond + ") then dateTime#2 else concat#3)",
                                  // Promotion and xs:untypedAtomic
                                  "math:sqrt(4)", "math:sqrt(xs:float(4))", "starts-with(xs:anyURI('urn:a'), 'urn')", "math:sqrt(xs:untypedAtomic('4'))",
                                  // Nodes of untyped data atomise to xs:untypedAtomic
                                  "string-length((a/b)[1])", "count(a/b)", "fn:for-each-pair((1, 2), (3, 4), function ($a, $b) { ($a, $b) })");
    }

    [TestMethod]
    public void TestFunctionTypes()
    {
        ExpectTypeError("filter(1 to 10, function ($a) { if ($a eq 100) then () else true() })", "filter(1 to 10, function ($a) { if ($a eq 100) then 0 else true() })", "filter(1 to 10, function ($a) { if ($a eq 100) then (true(), false()) else true() })",
                                            // The parameter type is narrower than the required one
                                            "filter(('1', '2'), function ($a as xs:integer) as xs:boolean { $a eq 100 })", "filter((), if (" + Cond + ") then exists#1 else 1)");
        ExpectFine("filter(1 to 10, function ($a) { exists($a) })", "filter(1 to 10, exists#1)", "filter(1 to 10, function ($a as item()) as xs:boolean { true() })", "sort((3, 1, 2), (), function ($a) { $a })");
        ExpectError("XPTY0019", "(1, 'x')/a", "a/string()/b");
    }

    [TestMethod]
    public void TestOperands()
    {
        ExpectTypeError("$x + 1", "(1, 2) + 1", "'a' + 1", "-'a'", "$x eq 1", "(1, 2) eq 1", "1 is a", "(1, 2) cast as xs:string", "() cast as xs:string", "'a' to 3", "function ($a) as xs:integer { 'x' }", "$x(1)", "(1, 2)?1", "concat#3('a')");
        ExpectFine("$i + 1", "$i * 2.5 div 3", "-$i", "(a/@b)[1] + 1", "xs:date('2020-01-01') - xs:date('2019-01-01')", "$i eq 1", "(1, 2) = 1", "() cast as xs:string?", "(a/b)[1] cast as xs:string?", "1 to $i", "/a", "a/b/string()", "function ($a) as xs:integer { 1 }", "map { 'a' : 1 }?a", "[1, 2]?1", "concat#3('a', 'b', 'c')", "sort((3, 1, 2), (), function ($a) { $a })");
    }

    [TestMethod]
    public void TestUndeclaredContextItem()
    {
        // Without a declaration the context item is item(), so axis steps fail
        var ctx = new StaticContext().SetStaticTyping(true);
        foreach (var expr in new string[] { "a", "/a", "@b", "1 ! a" })
            try
            {
                XPathParser.Parse(expr, ctx);
                Assert.Fail("Expected XPTY0020 for: " + expr);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("XPTY0020", ex.Code, expr + " -> " + ex.Message);
            }
        Assert.IsNotNull(XPathParser.Parse("a", new StaticContext()));
    }

    [TestMethod]
    public void TestContextArgument()
    {
        // The zero-argument form checks the context item
        ExpectTypeError("(if (" + Cond + ") then . else 1) ! has-children()", "1 ! name()");
        ExpectFine("a ! has-children()", "a/name()", "(1, 2) ! string()");
    }
}
