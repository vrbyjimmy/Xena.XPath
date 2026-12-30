// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Xdm;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Context;

/// <summary>Test class for StaticContext.resolveQName(String).</summary>
[TestClass]
public sealed class StaticContextResolveQNameTest
{
    private static void AssertError(StaticContext sc, string lexical, string code)
    {
        try
        {
            sc.ResolveQName(lexical);
            Assert.Fail("'" + lexical + "' should fail with " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, "'" + lexical + "'");
        }
    }

    private static void AssertName(XdmQName expected, XdmQName actual)
    {
        Assert.AreEqual(expected.NamespaceUri, actual.NamespaceUri);
        Assert.AreEqual(expected.LocalName, actual.LocalName);
        Assert.AreEqual(expected.Prefix, actual.Prefix);
    }

    [TestMethod]
    public void TestLocal()
    {
        var sc = new StaticContext().SetDefaultElementNamespace("urn:elem")
                                                                                                    .SetDefaultFunctionNamespace("urn:func");
        // No namespace: neither the default element nor the default function namespace applies
        AssertName(new XdmQName("local"), sc.ResolveQName("local"));
        AssertName(new XdmQName("a-b.c_d"), sc.ResolveQName("a-b.c_d"));
        AssertName(new XdmQName("été"), sc.ResolveQName("été"));
    }

    [TestMethod]
    public void TestPrefixed()
    {
        var sc = new StaticContext().DeclareNamespace("p", "urn:p");
        AssertName(new XdmQName("urn:p", "local", "p"), sc.ResolveQName("p:local"));
        // Predeclared prefixes
        AssertName(new XdmQName(XdmConstants.NsXml, "lang", "xml"), sc.ResolveQName("xml:lang"));
        AssertName(new XdmQName(XdmConstants.NsXs, "string", "xs"), sc.ResolveQName("xs:string"));
        // xml stays declared when the others are removed
        sc.RemoveAllNamespacesExceptXml();
        AssertName(new XdmQName(XdmConstants.NsXml, "space", "xml"), sc.ResolveQName("xml:space"));
        AssertError(sc, "xs:string", "XPST0081");
        AssertError(sc, "p:local", "XPST0081");
    }

    [TestMethod]
    public void TestEQName()
    {
        var sc = new StaticContext();
        AssertName(new XdmQName("urn:x", "local"), sc.ResolveQName("Q{urn:x}local"));
        // No namespace
        AssertName(new XdmQName("local"), sc.ResolveQName("Q{}local"));
        // The URI is whitespace collapsed as by the lexer
        AssertName(new XdmQName("urn:a b", "local"), sc.ResolveQName("Q{ urn:a \t b\n}local"));
        // A colon in the URI is fine, a prefix is not needed
        AssertName(new XdmQName("http://example.org/a:b", "c"), sc.ResolveQName("Q{http://example.org/a:b}c"));
    }

    [TestMethod]
    public void TestSameAsVariableReference()
    {
        var sc = new StaticContext().DeclareNamespace("p", "urn:p").SetDefaultElementNamespace("urn:elem");
        sc.DeclareVariable(sc.ResolveQName("v"));
        sc.DeclareVariable(sc.ResolveQName("p:w"));
        sc.DeclareVariable(sc.ResolveQName("Q{ urn:q }x"));
        // The parser resolves the variable references to the same names
        XPathCompiler.Compile("$v, $Q{}v, $Q{urn:p}w, $p:w, $Q{urn:q}x", sc);
    }

    [TestMethod]
    public void TestUndeclaredPrefix()
    {
        var sc = new StaticContext();
        AssertError(sc, "p:local", "XPST0081");
        AssertError(sc, "xmlns:local", "XPST0081");
        // A prefix bound to the empty string counts as not bound, as in an expression
        sc.DeclareNamespace("e", "");
        AssertError(sc, "e:local", "XPST0081");
    }

    [TestMethod]
    public void TestLexicalErrors()
    {
        var sc = new StaticContext().DeclareNamespace("a", "urn:a");
        foreach (var s in new string[] { "", " ", " a", "a ", "a b", "a: b", "1abc", "-a", "a:", ":a", ":", "a:b:c", "a::b", "a:1b", "1a:b", "{urn:x}local", "Q{", "Q{urn:x", "Q{urn:x}", "Q{urn:x}1a", "Q{urn:x}a:b", "Q{urn:x} a", "Q{a{b}c", "Q{a}}b", " Q{urn:x}a" })
            AssertError(sc, s, "FOCA0002");
    }

    [TestMethod]
    public void TestLexicalBeforePrefix()
    {
        // An undeclared prefix of a name that is no QName is a lexical error
        AssertError(new StaticContext(), "p:1a", "FOCA0002");
    }
}
