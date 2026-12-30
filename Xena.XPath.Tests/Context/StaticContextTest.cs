// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Context;

/// <summary>
/// Test class for the XML and XSD version settings of class
/// StaticContext.
/// </summary>
[TestClass]
public sealed class StaticContextTest
{
    private static string EvalExpr(StaticContext @static, string? expr)
    {
        var res = XPathCompiler.Compile(expr!, @static).Evaluate(new DynamicContext(@static));
        return ((XdmAtomic)res.First).Lexical;
    }

    private static void AssertError(StaticContext @static, string expr, string code)
    {
        try
        {
            EvalExpr(@static, expr);
            Assert.Fail(expr + " should fail with " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, expr);
        }
    }

    [TestMethod]
    public void TestDefaults()
    {
        var @static = new StaticContext();
        Assert.AreEqual(XmlVersion.V10, @static.XmlVersion);
        Assert.AreEqual(XsdVersion.V10, @static.XsdVersion);
    }

    [TestMethod]
    public void TestPlusInf()
    {
        var xsd10 = new StaticContext().SetXsdVersion(XsdVersion.V10);
        AssertError(xsd10, "xs:double('+INF')", "FORG0001");
        AssertError(xsd10, "xs:float('+INF')", "FORG0001");
        Assert.AreEqual("false", EvalExpr(xsd10, "'+INF' castable as xs:double"));
        Assert.AreEqual("INF", EvalExpr(xsd10, "string(xs:double('INF'))"));

        var xsd11 = new StaticContext().SetXsdVersion(XsdVersion.V11);
        Assert.AreEqual("INF", EvalExpr(xsd11, "string(xs:double('+INF'))"));
        Assert.AreEqual("INF", EvalExpr(xsd11, "string(xs:float(' +INF '))"));
    }

    [TestMethod]
    public void TestYearZero()
    {
        var xsd10 = new StaticContext().SetXsdVersion(XsdVersion.V10);
        AssertError(xsd10, "'0000' cast as xs:gYear", "FORG0001");
        AssertError(xsd10, "'-0000' cast as xs:gYear", "FORG0001");
        AssertError(xsd10, "'0000-05' cast as xs:gYearMonth", "FORG0001");
        Assert.AreEqual("0001", EvalExpr(xsd10, "string(xs:gYear('0001'))"));
        Assert.AreEqual("-0001-05", EvalExpr(xsd10, "string(xs:gYearMonth('-0001-05'))"));

        var xsd11 = new StaticContext().SetXsdVersion(XsdVersion.V11);
        Assert.AreEqual("0000", EvalExpr(xsd11, "string(xs:gYear('0000'))"));
        Assert.AreEqual("true", EvalExpr(xsd11, "xs:gYear('-0000') eq xs:gYear('0000')"));
        Assert.AreEqual("0000-05", EvalExpr(xsd11, "string(xs:gYearMonth('0000-05'))"));
    }

    [TestMethod]
    public void TestRegexCharClasses()
    {
        var xsd10 = new StaticContext().SetXsdVersion(XsdVersion.V10);
        AssertError(xsd10, "matches('a-x', '^[a-a-x-x]+$')", "FORX0002");
        AssertError(xsd10, "replace('a-x', '[a-a-x-x]', '')", "FORX0002");
        AssertError(xsd10, "tokenize('a-x', '[a-a-x-x]')", "FORX0002");

        var xsd11 = new StaticContext().SetXsdVersion(XsdVersion.V11);
        Assert.AreEqual("true", EvalExpr(xsd11, "matches('a-x', '^[a-a-x-x]+$')"));
        Assert.AreEqual("", EvalExpr(xsd11, "replace('a-x', '[a-a-x-x]', '')"));
    }

    [TestMethod]
    public void TestCodepointsToString()
    {
        var xml10 = new StaticContext().SetXmlVersion(XmlVersion.V10);
        AssertError(xml10, "codepoints-to-string(12)", "FOCH0001");
        AssertError(xml10, "codepoints-to-string(0)", "FOCH0001");
        Assert.AreEqual("9", EvalExpr(xml10, "string(string-to-codepoints(codepoints-to-string(9)))"));

        var xml11 = new StaticContext().SetXmlVersion(XmlVersion.V11);
        Assert.AreEqual("12", EvalExpr(xml11, "string(string-to-codepoints(codepoints-to-string(12)))"));
        Assert.AreEqual("1", EvalExpr(xml11, "string(string-to-codepoints(codepoints-to-string(1)))"));
        AssertError(xml11, "codepoints-to-string(0)", "FOCH0001");
        AssertError(xml11, "codepoints-to-string(55296)", "FOCH0001");
    }

    [TestMethod]
    public void TestResolvedDefaultCollation()
    {
        var @static = new StaticContext();
        Assert.AreSame(CollationRegistry.Codepoint, @static.ResolvedDefaultCollation);
        Assert.AreSame(CollationRegistry.Codepoint, @static.ResolveCollation(CollationRegistry.CodepointUri));

        // Setting the default collation drops the kept one
        @static.SetDefaultCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri);
        Assert.AreSame(CollationRegistry.HtmlAsciiCaseInsensitive, @static.ResolvedDefaultCollation);
        Assert.AreSame(CollationRegistry.HtmlAsciiCaseInsensitive, @static.ResolvedDefaultCollation);
        Assert.AreEqual("B", EvalExpr(@static, "string(max(('a', 'B')))"));
        Assert.AreEqual("true", EvalExpr(@static, "string(deep-equal('a', 'A'))"));

        // A relative default collation is resolved against the base URI, and setting the base URI drops the kept one
        @static.SetBaseUri("http://www.w3.org/2005/xpath-functions/collation/x");
        @static.SetDefaultCollation("html-ascii-case-insensitive");
        Assert.AreSame(CollationRegistry.HtmlAsciiCaseInsensitive, @static.ResolvedDefaultCollation);
        @static.SetBaseUri("http://example.org/");
        AssertError(@static, "max(('a', 'B'))", "FOCH0002");
        // A failure is not kept
        AssertError(@static, "max(('a', 'B'))", "FOCH0002");
        @static.SetBaseUri("http://www.w3.org/2005/xpath-functions/collation/");
        Assert.AreEqual("B", EvalExpr(@static, "string(max(('a', 'B')))"));

        AssertError(new StaticContext().SetDefaultCollation("http://example.org/unknown"), "max(('a', 'B'))", "FOCH0002");
        AssertError(new StaticContext().SetDefaultCollation(":invalid"), "max(('a', 'B'))", "FOCH0002");
    }

    [TestMethod]
    public void TestSharedVariables()
    {
        var a = new XdmQName("a");
        var b = new XdmQName("b");
        var c = new XdmQName("c");
        var sc = new StaticContext();
        sc.DeclareSharedVariables([a, b], b);
        Assert.IsTrue(sc.IsVariableDeclared(a));
        // Excluded from the shared set
        Assert.IsFalse(sc.IsVariableDeclared(b));
        Assert.IsFalse(sc.IsVariableDeclared(c));
        Assert.IsFalse(sc.IsVariableDeclared(null));
        AssertError(sc, "$b", "XPST0008");
        AssertError(sc, "$c", "XPST0008");
        // A variable declared on its own counts, also if it is the excluded one
        sc.DeclareVariable(b);
        Assert.IsTrue(sc.IsVariableDeclared(b));
        // A second shared set replaces the first
        sc.DeclareSharedVariables([c], null);
        Assert.IsFalse(sc.IsVariableDeclared(a));
        Assert.IsTrue(sc.IsVariableDeclared(b));
        Assert.IsTrue(sc.IsVariableDeclared(c));
    }
}
