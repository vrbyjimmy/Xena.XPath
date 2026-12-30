// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Parser;

namespace Xena.XPath.Tests.Parser;

/// <summary>Test class for XPathStaticAxes.</summary>
[TestClass]
public sealed class XPathStaticAxesTest
{
    private static StaticContext Ctx(bool staticTyping)
    {
        // The context item is a node, so that relative paths pass the type checks
        return new StaticContext().DeclareNamespace("p", "urn:p")
                                                              .SetContextItemStaticType(ItemType.Node(NodeTest.AnyNode))
                                                              .SetStaticTyping(staticTyping);
    }

    private static void ExpectEmpty(params string[] exprs)
    {
        foreach (var expr in exprs)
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
            // Without the feature the same expression compiles
            Assert.IsNotNull(XPathParser.Parse(expr, Ctx(false)));
        }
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
    public void TestDefaultOff()
    {
        Assert.IsFalse(new StaticContext().IsStaticTyping);
    }

    [TestMethod]
    public void TestQT3AxisCases()
    {
        // ST-Axes001 to ST-Axes015 and parse-xml-fragment-022-st
        ExpectEmpty("fn:count(//center/self::nowhere)", "fn:count(//center/@center-attr-2/self::*)", "fn:count(//center/@center-attr-3/self::center-attr-3)", "fn:count(//center/@center-attr-1/self::nowhere)", "fn:count(//center/text()/self::*)", "fn:count(//center/text()/self::center)", "fn:count(//center/@center-attr-1/descendant-or-self::*)", "fn:count(//center/@center-attr-2/descendant-or-self::far-south)", "fn:count(//center/@center-attr-2/descendant-or-self::center-attr-2)", "fn:count(//center/text()/descendant-or-self::*)", "fn:count(/attribute::*)", "fn:count(/@*)", "fn:count(/parent::*)", "fn:count(/..)", "fn:count(/self::*)", "parse-xml-fragment(\"<a/>\")/..");
    }

    [TestMethod]
    public void TestLeafKinds()
    {
        ExpectEmpty("a/@b/c", "a/@b/child::node()", "a/@b/descendant::x", "a/text()/node()", "a/comment()/@x", "a/processing-instruction()/x", "a/@b/@c", "/document-node()/self::element()", "a/@b/self::b", "a/@b/self::p:b");
    }

    [TestMethod]
    public void TestNested()
    {
        ExpectEmpty("for $x in 1 to 3 return a/@b/c", "a[@b/c]", "let $f := function () { /.. } return 1", "map { 'k' : a/text()/b }", "[1, /@x]", "if (1) then 2 else a/@b/self::c", "(1, 2) ! /self::x", "x/(/@y)");
    }

    [TestMethod]
    public void TestNotProvablyEmpty()
    {
        ExpectFine("a/b/c", "//center/self::center", "//center/@x/self::attribute()", "//center/@x/self::node()", "//center/@x/self::attribute(x)", "a/@b/descendant-or-self::node()", "a/@b/..", "a/@b/ancestor::x", "a/text()/following-sibling::x", "(.)/self::p:c/self::c", "a/self::*:b", "a/self::a/self::a", "/node()", "/self::node()", "/descendant-or-self::x", "(.)/..", "./..", "a/./..", "parse-xml-fragment('<a/>')/a/..", "parse-xml-fragment('<a/>')[1]/..", "a/root()/..", "1 + 2");
    }
}
