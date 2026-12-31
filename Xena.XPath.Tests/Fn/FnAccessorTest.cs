// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnNodeTestHelper;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Ops;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnAccessor.</summary>
[TestClass]
public sealed class FnAccessorTest
{
    private const string Xml = "<?pi data?><r xmlns:p='urn:p' a='1'><p:e p:b='2'>x<!--c--></p:e><e/>t<e>y</e></r>";

    [TestMethod]
    public void TestStringAndData()
    {
        var doc = Parse(Xml);
        Assert.AreEqual("xty", Str("string()", doc));
        Assert.AreEqual("1", Str("string(/r/@a)", doc));
        Assert.AreEqual("", Str("string(())"));
        Assert.AreEqual("1.5", Str("string(1.5)"));
        AssertError("XPDY0002", "string()");
        AssertError("FOTY0014", "string(string#1)");
        AssertError("XPTY0004", "string((1, 2))");

        var data = EvalExpr("data(/r/@a)", doc);
        Assert.AreEqual(AtomicType.UntypedAtomic, ((XdmAtomic)data[0]).Type);
        Assert.AreEqual("1 2", Str("data((1, 2))"));
        Assert.AreEqual("xty", Str("data()", doc));
        AssertError("XPDY0002", "data()");
        AssertError("FOTY0013", "data(string#1)");
    }

    [TestMethod]
    public void TestNames()
    {
        var doc = Parse(Xml);
        Assert.AreEqual("p:e", Str("name(/r/*[1])", doc));
        Assert.AreEqual("e", Str("local-name(/r/*[1])", doc));
        Assert.AreEqual("urn:p", Str("namespace-uri(/r/*[1])", doc));
        Assert.AreEqual("p:b", Str("name(/r/*[1]/@*)", doc));
        Assert.AreEqual("pi", Str("name(/processing-instruction())", doc));
        Assert.AreEqual("", Str("name(/r/text())", doc));
        Assert.AreEqual("", Str("name(())"));
        Assert.AreEqual("r", Str("/r/name()", doc));
        Assert.AreEqual("p", Str("name(/r/namespace::p)", doc));
        Assert.AreEqual("", Str("namespace-uri(/r/namespace::p)", doc));
        AssertError("XPTY0004", "name()", XdmAtomic.Integer(1));
        AssertError("XPDY0002", "local-name()");

        var nodeName = EvalExpr("node-name(/r/*[1])", doc);
        Assert.AreEqual(new XdmQName("urn:p", "e"), ((XdmAtomic)nodeName[0]).Value);
        Assert.IsTrue(EvalExpr("node-name(/)", doc).IsEmpty);
        Assert.IsTrue(EvalExpr("node-name(/r/text())", doc).IsEmpty);
        Assert.IsTrue(EvalExpr("node-name(())").IsEmpty);
    }

    [TestMethod]
    public void TestNilledRootHasChildren()
    {
        var doc = Parse(Xml);
        Assert.AreEqual("false", Str("nilled(/r)", doc));
        Assert.IsTrue(EvalExpr("nilled(/r/@a)", doc).IsEmpty);
        Assert.AreEqual("true", Str("root(/r/e[1]) is /", doc));
        Assert.AreEqual("true", Str("has-children(/r)", doc));
        Assert.AreEqual("false", Str("has-children(/r/e[1])", doc));
        Assert.AreEqual("false", Str("has-children(())"));
        Assert.AreEqual("true", Str("has-children()", doc));
    }

    [TestMethod]
    public void TestPath()
    {
        var doc = Parse(Xml);
        Assert.AreEqual("/", Str("path(/)", doc));
        Assert.AreEqual("/Q{}r[1]/Q{urn:p}e[1]", Str("path(/r/*[1])", doc));
        Assert.AreEqual("/Q{}r[1]/Q{}e[2]", Str("path(/r/e[2])", doc));
        Assert.AreEqual("/Q{}r[1]/@a", Str("path(/r/@a)", doc));
        Assert.AreEqual("/Q{}r[1]/Q{urn:p}e[1]/@Q{urn:p}b", Str("path(/r/*[1]/@*)", doc));
        Assert.AreEqual("/Q{}r[1]/text()[1]", Str("path(/r/text())", doc));
        Assert.AreEqual("/Q{}r[1]/Q{urn:p}e[1]/comment()[1]", Str("path(//comment())", doc));
        Assert.AreEqual("/processing-instruction(pi)[1]", Str("path(/processing-instruction())", doc));
        Assert.AreEqual("/Q{}r[1]/namespace::p", Str("path(/r/namespace::p)", doc));
        Assert.IsTrue(EvalExpr("path(())").IsEmpty);

        // A tree that is not rooted in a document node
        var element = IXdmNode.CreateElement(new XdmQName("a"));
        var child = IXdmNode.CreateElement(new XdmQName("b"));
        element.AppendChild(child);
        Assert.AreEqual("Q{http://www.w3.org/2005/xpath-functions}root()", FnAccessor.GetPath(element));
        Assert.AreEqual("Q{http://www.w3.org/2005/xpath-functions}root()/Q{}b[1]", FnAccessor.GetPath(child));
    }

    [TestMethod]
    public void TestPathOfManySiblings()
    {
        // More children than the cache threshold, of every kind and with same local names in two namespaces
        var sb = new StringBuilder("<r xmlns:p='urn:p' xmlns:q='urn:p' xmlns='urn:d' a='1'>");
        for (var i = 0; i < 12; ++i)
            sb.Append("<e/><p:e b='2'/>t<q:e/><x:e xmlns:x='urn:x'/><!--c--><?e pi?><f/>");
        sb.Append("</r>");
        var doc = Parse(sb.ToString());
        var nodesText = "(//node() | //@*), //namespace::*";
        var nodes = EvalExpr(nodesText, doc);
        var expected = new StringBuilder();
        foreach (var node in nodes)
        {
            if (expected.Length != 0)
                expected.Append(' ');
            expected.Append(FnAccessor.GetPath((IXdmNode)node));
        }
        // One run: the positions are counted once per parent
        Assert.AreEqual(expected.ToString(), Str("for $n in (" + nodesText + ") return path($n)", doc));
        Assert.AreEqual("/Q{urn:d}r[1]/Q{urn:d}e[12]", Str("path(/*/*[last() - 4])", doc));
        // p:e and q:e are the same step
        Assert.AreEqual("/Q{urn:d}r[1]/Q{urn:p}e[24]", Str("path(/*/*[last() - 2])", doc));

        // A tree that is not rooted in a document node
        var element = IXdmNode.CreateElement(new XdmQName("a"));
        for (var i = 0; i < 20; ++i)
            element.AppendChild(IXdmNode.CreateElement(new XdmQName(i % 2 == 0 ? "b" : "c")));
        Assert.AreEqual("Q{http://www.w3.org/2005/xpath-functions}root()/Q{}b[10] " +
            "Q{http://www.w3.org/2005/xpath-functions}root()/Q{}c[10]", Str("*[position() ge 19]!path()", element));
    }

    [TestMethod]
    public void TestGenerateId()
    {
        var doc = Parse(Xml);
        Assert.AreEqual("", Str("generate-id(())"));
        Assert.AreEqual("true", Str("generate-id(/r) = generate-id(/r)", doc));
        Assert.AreEqual("false", Str("generate-id(/r) = generate-id(/r/e[1])", doc));
        var id = Str("generate-id(/r/@a)", doc);
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z][A-Za-z0-9]*\\z"), id);
        Assert.AreNotEqual("", Str("generate-id(/r)", doc));
    }

    /// <summary>
    /// A comparison of two calls compares the nodes and gives out no identifier: the call after it
    /// in the same evaluation gets the first identifier of the run.
    /// </summary>
    [TestMethod]
    public void TestGenerateIdComparisonCreatesNoIdentifier()
    {
        var doc = Parse(Xml);
        Assert.AreEqual("true false true true false d1n1", Str("(generate-id(/r) = generate-id(/r/self::r)," +
            " generate-id(/r) eq generate-id(/r/e[1])," +
            " generate-id(()) = generate-id(/r/zz)," +
            " generate-id(/r/@a) ne generate-id(/r)," +
            " generate-id() != generate-id(/)," +
            " generate-id(/r/e[1]))", doc));
        AssertError("XPTY0004", "generate-id(/r/e) = generate-id(/r)", doc);
        AssertError("XPTY0004", "generate-id(/r) = generate-id(1)", doc);
        AssertError("XPDY0002", "generate-id() = generate-id(())");
    }

    [TestMethod]
    public void TestBaseAndDocumentUri()
    {
        var doc = Parse("<r xml:base='http://example.org/dir/'><a xml:base='sub/'><b/></a><c xml:base='http://other.org/x'/></r>");
        Assert.IsTrue(EvalExpr("base-uri(/)", doc).IsEmpty);
        Assert.AreEqual("http://example.org/dir/", Str("base-uri(/r)", doc));
        Assert.AreEqual("http://example.org/dir/sub/", Str("base-uri(//b)", doc));
        Assert.AreEqual("http://other.org/x", Str("base-uri(//c)", doc));
        Assert.AreEqual("http://example.org/dir/", Str("base-uri(/r/@xml:base)", doc));
        Assert.IsTrue(EvalExpr("base-uri(/r/namespace::xml)", doc).IsEmpty);
        Assert.IsTrue(EvalExpr("document-uri(/)", doc).IsEmpty);

        doc.DocumentUri = "http://example.org/doc.xml";
        var doc2 = Parse("<r><a xml:base='x/'/></r>");
        doc2.DocumentUri = "http://example.org/base/doc.xml";
        Assert.AreEqual("http://example.org/doc.xml", Str("document-uri(/)", doc));
        Assert.IsTrue(EvalExpr("document-uri(/r)", doc).IsEmpty);
        Assert.AreEqual("http://example.org/base/doc.xml", Str("base-uri()", doc2));
        Assert.AreEqual("http://example.org/base/x/", Str("base-uri(//a)", doc2));

        // A parentless attribute has no base URI
        Assert.AreEqual(null, FnAccessor.GetBaseUri(IXdmNode.CreateAttribute(new XdmQName("a"), "v")));
        AssertError("XPTY0004", "base-uri()", XdmAtomic.Integer(1));
    }

    /// <summary>
    /// The identifiers fn:generate-id gave in a run hold their nodes weakly (a WeakHashMap upstream): a node, and its tree,
    /// that the run no longer references (a streamed record) can be collected while the run goes on, and fn:path's cached
    /// sibling positions do not keep them either.
    /// </summary>
    [TestMethod]
    public void TestGeneratedIdsDoNotKeepNodes()
    {
        var ctx = new DynamicContext(new StaticContext());
        var weak = GenerateIdsOfDroppedTree(ctx);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(weak.TryGetTarget(out _), "the identifier table keeps the tree alive");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference<IXdmNode> GenerateIdsOfDroppedTree(DynamicContext ctx)
    {
        var children = new StringBuilder("<r>");
        for (var i = 0; i < 20; ++i)
        {
            children.Append("<e/>");
        }

        var doc = Parse(children.Append("</r>").ToString());
        var focus = ctx.WithFocus(doc.GetChildAtIndex(0).GetChildAtIndex(3), 1, 1);
        var xPath = XPathCompiler.Compile("generate-id(), generate-id(), generate-id(..), path()", new StaticContext());
        var result = xPath.Evaluate(focus);
        Assert.AreEqual("d1n1 d1n1 d1n2 /Q{}r[1]/Q{}e[4]", string.Join(" ", result.Select(Atomizer.GetStringValue)));
        return new WeakReference<IXdmNode>(doc);
    }
}
