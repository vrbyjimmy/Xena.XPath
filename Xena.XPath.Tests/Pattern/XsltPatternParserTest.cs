// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Pattern;

namespace Xena.XPath.Tests.Pattern;

/// <summary>Test class for XsltPatternParser and CompiledXsltPattern.</summary>
[TestClass]
public sealed class XsltPatternParserTest
{
    private const string NsP = "urn:p";
    private static readonly XdmQName VarV = new XdmQName("v");

    private static readonly string Doc = "<doc xmlns:p='urn:p'>" +
        "<olist><entry n='1'/><entry n='2'/></olist>" +
        "<appendix><sect><para id='a1'>x</para></sect></appendix>" +
        "<para class='c' n='1'>e1</para>" +
        "<para n='2'>x2</para>" +
        "<bullet n='1'/><bullet n='2'/><bullet n='3'/><bullet n='4'/>" +
        "<a n='o'><a n='i1'/><b><a n='i2'/></b></a>" +
        "<p:x n='px'/>" +
        "<item xml:id='W33' k='kv'/>" +
        "<!--c--><?pi data?>" +
        "</doc>";

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static StaticContext CreateStaticContext()
    {
        var lib = FunctionLibrary.CreateDefault();
        // Stand-ins for the XSLT functions the engine registers
        lib.Register(XdmConstants.NsFn, "current", "() as item()", (ctx, args) => XdmSequence.Of(ctx.CurrentItem!));
        lib.Register(XdmConstants.NsFn, "key", "(xs:string, xs:anyAtomicType*) as node()*", (ctx, args) =>
        {
            var root = ((IXdmNode)ctx.ContextItem!).Root;
            var value = Convert.ToString(((XdmAtomic)args[1][0]).Value, CultureInfo.InvariantCulture);
            return XPathCompiler.Compile("//*[@k = '" + value + "']", new StaticContext())
                                                    .Evaluate(new DynamicContext(new StaticContext()).WithFocus(root, 1, 1));
        }, true);
        var ret = new StaticContext();
        ret.SetFunctionLibrary(lib);
        ret.DeclareNamespace("p", NsP);
        ret.DeclareVariable(VarV);
        return ret;
    }

    private static XsltPattern Pattern(string pattern)
    {
        return XsltPatternParser.Parse(pattern, CreateStaticContext());
    }

    private static List<IXdmNode> Select(IXdmNode doc, string expr)
    {
        var sc = CreateStaticContext();
        var seq = XPathCompiler.Compile(expr, sc)
                                                                                    .Evaluate(new DynamicContext(sc).WithFocus(doc, 1, 1)
                                                                                                                                                          .WithVariable(VarV, XdmSequence.Empty));
        List<IXdmNode> ret = new();
        foreach (var item in seq)
            ret.Add((IXdmNode)item);
        return ret;
    }

    /// <summary>All nodes of the tree, including attributes and namespace nodes.</summary>
    private static List<IXdmNode> AllNodes(IXdmNode doc)
    {
        List<IXdmNode> ret = new();
        ret.Add(doc);
        ret.AddRange(Select(doc, "//node() | //@* | //namespace-node()"));
        return ret;
    }

    private static DynamicContext Ctx(XdmSequence varValue)
    {
        return new DynamicContext(CreateStaticContext()).WithVariable(VarV, varValue);
    }

    /// <summary>
    /// Check that exactly the nodes of the selection expression match the pattern, among all nodes of
    /// the document.
    /// </summary>
    private static void Check(string? pattern, string expected)
    {
        Check(Doc, pattern!, expected, XdmSequence.Empty);
    }

    private static void Check(string? xml, string patternText, string expectedText, XdmSequence var)
    {
        Check(ParseImpl(xml!), patternText, expectedText, var);
    }

    private static void Check(IXdmNode? doc, string patternText, string expectedText, XdmSequence var)
    {
        var pattern = Pattern(patternText);
        var expected = Select(doc!, expectedText);
        var ctx = Ctx(var);
        foreach (var node in AllNodes(doc!))
        {
            var expectedFlag = expected.Contains(node);
            Assert.AreEqual(expectedFlag, pattern.Matches(node, ctx), "Pattern '" + patternText + "' on " + node);
        }
    }

    private static void CheckError(string pattern, string code)
    {
        try
        {
            Pattern(pattern);
            Assert.Fail("Pattern '" + pattern + "' should fail with " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, "Pattern '" + pattern + "': " + ex.Message);
        }
    }

    private static void CheckPriority(string pattern, double expected)
    {
        Assert.AreEqual(expected, Pattern(pattern).DefaultPriority, 0, pattern);
    }

    [TestMethod]
    public void TestBasicPaths()
    {
        Check("para", "//para");
        Check("child::para", "//para");
        Check("*", "//*");
        Check("olist/entry", "//olist/entry");
        Check("appendix//para", "//appendix//para");
        Check("doc/para", "/doc/para");
        Check("/", "/");
        Check("/doc", "/doc");
        Check("//para", "//para");
        Check("/doc//a", "//a");
        Check("/doc/a/b/a", "//b/a");
        Check("doc//sect/para", "//sect/para");
        Check("p:x", "//p:x");
        Check("p:*", "//p:*");
        Check("*:x", "//p:x");
        Check("Q{urn:p}*", "//p:x");
        Check("text()", "//text()");
        Check("comment()", "//comment()");
        Check("processing-instruction()", "//processing-instruction()");
        Check("processing-instruction('pi')", "//processing-instruction()");
        Check("processing-instruction(other)", "()");
        Check("node()", "//node()");
        Check("element()", "//*");
        Check("element(para)", "//para");
        Check("descendant::a", "//a");
        Check("a/descendant::a", "//a//a");
        Check("self::a", "//a");
        Check("descendant-or-self::a", "//a");
        Check("a//a", "//a//a");
        Check("doc/descendant-or-self::node()/a", "//a");
    }

    [TestMethod]
    public void TestAttributesAndNamespaces()
    {
        Check("@n", "//@n");
        Check("@*", "//@*");
        Check("attribute::n", "//@n");
        Check("attribute(n)", "//@n");
        Check("attribute()", "//@*");
        Check("entry/@n", "//entry/@n");
        Check("olist//@n", "//olist//@n");
        Check("para[@class]", "//para[@class]");
        Check("namespace-node()", "//namespace-node()");
        Check("namespace::p", "//namespace::p");
        // Kind tests on axes that cannot select such nodes
        Check("attribute::element()", "()");
        Check("attribute::text()", "()");
        Check("child::attribute()", "()");
    }

    [TestMethod]
    public void TestDocumentNode()
    {
        Check("document-node()", "/");
        Check("document-node(element(doc))", "/");
        Check("document-node(element(other))", "()");
        Check("child::document-node()", "()");
        Check("self::node()", "/ | //node()");
        Check("node()", "//node()");
    }

    [TestMethod]
    public void TestPositional()
    {
        Check("para[1]", "//para[1]");
        Check("bullet[position() mod 2 = 0]", "//bullet[@n = (2, 4)]");
        Check("bullet[last()]", "//bullet[@n = 4]");
        Check("bullet[2]", "//bullet[@n = 2]");
        Check("bullet[@n > 1][2]", "//bullet[@n = 3]");
        Check("bullet[(position() mod 2) = 1][position() > 1]", "//bullet[@n = 3]");
        Check("*[3]", "//*[3]");
        Check("@*[1]", "//@*[1]");
        Check("a[1]", "//a[1]");
        Check("descendant::a[2]", "//a[@n = ('i1', 'i2')]");
        Check("doc/descendant::a[1]", "//a[@n = 'o']");
        Check("a[if (@n = 'o') then 1 else true()]", "//a");
    }

    [TestMethod]
    public void TestParentlessTrees()
    {
        var ctx = Ctx(XdmSequence.Empty);
        var element = IXdmNode.CreateElement(new XdmQName("para"));
        Assert.IsTrue(Pattern("para").Matches(element, ctx));
        Assert.IsTrue(Pattern("para[1]").Matches(element, ctx));
        Assert.IsTrue(Pattern("node()").Matches(element, ctx));
        Assert.IsTrue(Pattern("*").Matches(element, ctx));
        Assert.IsFalse(Pattern("//para").Matches(element, ctx));
        Assert.IsFalse(Pattern("/para").Matches(element, ctx));
        Assert.IsFalse(Pattern("x/para").Matches(element, ctx));
        Assert.IsTrue(Pattern("root()/self::para").Matches(element, ctx));
        Assert.IsTrue(Pattern("root(.)/self::para").Matches(element, ctx));

        var child = IXdmNode.CreateElement(new XdmQName("child"));
        element.AppendChild(child);
        Assert.IsTrue(Pattern("child").Matches(child, ctx));
        Assert.IsTrue(Pattern("para/child").Matches(child, ctx));
        Assert.IsFalse(Pattern("root()/self::child").Matches(child, ctx));

        var attr = IXdmNode.CreateAttribute(new XdmQName("width"), "1");
        Assert.IsTrue(Pattern("@width").Matches(attr, ctx));
        Assert.IsTrue(Pattern("@*").Matches(attr, ctx));
        Assert.IsFalse(Pattern("node()").Matches(attr, ctx));
        Assert.IsFalse(Pattern("x/@width").Matches(attr, ctx));

        // In a parentless tree only an a two levels below another node matches
        var a1 = IXdmNode.CreateElement(new XdmQName("a"));
        var a2 = IXdmNode.CreateElement(new XdmQName("a"));
        var b = IXdmNode.CreateElement(new XdmQName("b"));
        var a3 = IXdmNode.CreateElement(new XdmQName("a"));
        a1.AppendChild(a2);
        a1.AppendChild(b);
        b.AppendChild(a3);
        var except = Pattern("descendant::a except child::a");
        Assert.IsFalse(except.Matches(a1, ctx));
        Assert.IsFalse(except.Matches(a2, ctx));
        Assert.IsTrue(except.Matches(a3, ctx));

        var text = IXdmNode.CreateText("t");
        Assert.IsTrue(Pattern("text()").Matches(text, ctx));
    }

    [TestMethod]
    public void TestPredicatePatterns()
    {
        var ctx = Ctx(XdmSequence.Empty);
        var @int = XdmAtomic.Integer(new BigInteger(5));
        Assert.IsTrue(Pattern(".").Matches(@int, ctx));
        Assert.IsTrue(Pattern(".[. instance of xs:integer]").Matches(@int, ctx));
        Assert.IsFalse(Pattern(".[. instance of xs:string]").Matches(@int, ctx));
        Assert.IsTrue(Pattern(".[. gt 3][. lt 6]").Matches(@int, ctx));
        Assert.IsTrue(Pattern(".[1]").Matches(@int, ctx));
        Assert.IsFalse(Pattern(".[2]").Matches(@int, ctx));
        Assert.IsTrue(Pattern(".[starts-with(., 'e')]").Matches(XdmAtomic.String("eins"), ctx));
        // Selection patterns never match atomic values
        Assert.IsFalse(Pattern("node()").Matches(@int, ctx));
        // Predicate patterns also match nodes, including attributes and documents
        Check(".[. instance of node()]", "/ | //node() | //@* | //namespace-node()");
        Check(".[self::para]", "//para");
        Check(".[starts-with(., 'e')]", "//para[@class] | //para[@class]/text()");
        Assert.AreEqual(1, Pattern(".[a]").Alternatives.Count);
    }

    [TestMethod]
    public void TestRooted()
    {
        var doc = ParseImpl(Doc);
        var paras = XdmSequence.Of(Select(doc, "/doc/para").Cast<IXdmItem>().ToList());
        Check(doc, "$v", "/doc/para", paras);
        Check(doc, "$v[1]", "/doc/para[1]", paras);
        Check(doc, "$v/@n", "/doc/para/@n", paras);
        Check(doc, "$v//node()", "/doc/para/text()", paras);
        Check(doc, "$v | entry", "/doc/para | //entry", paras);
        Check(doc, "$v except $v[@class]", "/doc/para[2]", paras);
        Check(doc, "doc/($v)", "/doc/para", paras);
        Check(doc, "($v)/text()", "/doc/para/text()", paras);
        Check(doc, "$v/self::*", "()", XdmSequence.Of(XdmAtomic.String("x")));
        Check("id('W33')", "//item");
        Check("id('W33')/@k", "//item/@k");
        Check("element-with-id('W33')", "//item");
        Check("fn:id('W33')", "//item");
        Check("Q{http://www.w3.org/2005/xpath-functions}id('W33')", "//item");
        Check("key('k', 'kv')", "//item");
        Check("key('k', 'kv')/@n", "()");
        Check("key('k', 'kv')//node()", "()");
        Check("root()", "/");
        Check("root()/doc", "/doc");
        Check("root()//para", "//para");
    }

    [TestMethod]
    public void TestUnionIntersectExcept()
    {
        Check("entry | bullet", "//entry | //bullet");
        Check("entry union bullet", "//entry | //bullet");
        Check("(entry | bullet)", "//entry | //bullet");
        Check("(entry | bullet)/@n", "//entry/@n | //bullet/@n");
        Check("doc/(olist | appendix)", "/doc/olist | /doc/appendix");
        Check("doc/(olist | appendix)/*", "/doc/olist/* | /doc/appendix/*");
        Check("(entry | bullet)[1]", "//entry[1] | //bullet[1]");
        Check("(bullet | entry)[last()]", "//entry[2] | //bullet[4]");
        Check("a except a[@n = 'o']", "//a[@n != 'o']");
        Check("* intersect a", "//a");
        Check("bullet except bullet[1]", "//bullet[position() > 1]");
        // The formal semantics with anchors: from the document node every a is a
        // descendant and none a child
        Check("descendant::a except child::a", "//a");
        Check("a/descendant::a except a/child::a", "//b/a");
        Check("(a/descendant::a except a/child::a) | entry", "//b/a | //entry");
        Check("para except //sect/para", "/doc/para");
        Check("(/) except /doc", "/");
        Check("(/doc | /doc/para) except /doc", "/doc/para");
        Check("$v | entry", "//entry");
    }

    [TestMethod]
    public void TestCurrent()
    {
        Check("a[current() is .]", "//a");
        Check("a[*[current()/@n = 'o']]", "//a[@n = 'o']");
        Check("a[b/a[current()/@n = 'o']]", "//a[@n = 'o']");
        Check("entry[current()/@n = 2]", "//entry[2]");
    }

    [TestMethod]
    public void TestDynamicErrorsDoNotMatch()
    {
        Check("para[error()]", "()");
        Check("para[1 idiv 0]", "()");
        Check("para | bullet[error()]", "//para");
        Check(".[xs:integer(.) = 1]", "//entry[1]/@n | /doc/para[1]/@n | //bullet[1]/@n");
    }

    [TestMethod]
    public void TestAlternatives()
    {
        var pattern = Pattern("a | @b | (c | d[1]) | /e");
        var alts = pattern.Alternatives;
        Assert.AreEqual(5, alts.Count);
        Assert.AreEqual("a", alts[0].Source);
        Assert.AreEqual("@b", alts[1].Source);
        Assert.AreEqual("c", alts[2].Source);
        Assert.AreEqual("d[1]", alts[3].Source);
        Assert.AreEqual("/e", alts[4].Source);
        Assert.AreEqual(0, alts[0].DefaultPriority, 0);
        Assert.AreEqual(0, alts[1].DefaultPriority, 0);
        Assert.AreEqual(0, alts[2].DefaultPriority, 0);
        Assert.AreEqual(0.5, alts[3].DefaultPriority, 0);
        Assert.AreEqual(0.5, alts[4].DefaultPriority, 0);
        Assert.AreEqual(0.5, pattern.DefaultPriority, 0);

        pattern = Pattern("((a | b))");
        alts = pattern.Alternatives;
        Assert.AreEqual(2, alts.Count);
        Assert.AreEqual("a", alts[0].Source);
        Assert.AreEqual("b", alts[1].Source);
        Assert.AreEqual(0, pattern.DefaultPriority, 0);

        pattern = Pattern("a except b");
        Assert.AreEqual(1, pattern.Alternatives.Count);
        Assert.IsTrue(pattern.Alternatives[0] == pattern);

        // "union" after a lone "/" is an element name
        pattern = Pattern("/ union /*");
        Assert.AreEqual(1, pattern.Alternatives.Count);
        Check("<union><x/></union>", "/ union /*", "/union/*", XdmSequence.Empty);
        Assert.AreEqual(2, Pattern("(/) union (/*)").Alternatives.Count);
        Assert.AreEqual(2, Pattern("(: c :) a | (: d :) b").Alternatives.Count);
    }

    [TestMethod]
    public void TestDefaultPriorities()
    {
        CheckPriority("a", 0);
        CheckPriority("child::a", 0);
        CheckPriority("descendant::a", 0);
        CheckPriority("@a", 0);
        CheckPriority("attribute::a", 0);
        CheckPriority("p:a", 0);
        CheckPriority("Q{urn:p}a", 0);
        CheckPriority("*", -0.5);
        CheckPriority("@*", -0.5);
        CheckPriority("p:*", -0.25);
        CheckPriority("*:a", -0.25);
        CheckPriority("@p:*", -0.25);
        CheckPriority("Q{urn:p}*", -0.25);
        CheckPriority("node()", -0.5);
        CheckPriority("text()", -0.5);
        CheckPriority("comment()", -0.5);
        CheckPriority("namespace-node()", -0.5);
        CheckPriority("processing-instruction()", -0.5);
        CheckPriority("processing-instruction('x')", 0);
        CheckPriority("processing-instruction(x)", 0);
        CheckPriority("element()", -0.5);
        CheckPriority("element(*)", -0.5);
        CheckPriority("element(a)", 0);
        CheckPriority("element(*, xs:untyped)", 0);
        CheckPriority("element(a, xs:untyped)", 0.25);
        CheckPriority("element(a, xs:untyped?)", 0.25);
        CheckPriority("attribute()", -0.5);
        CheckPriority("attribute(*)", -0.5);
        CheckPriority("attribute(a)", 0);
        CheckPriority("attribute(*, xs:date)", 0);
        CheckPriority("attribute(a, xs:date)", 0.25);
        CheckPriority("document-node()", -0.5);
        CheckPriority("document-node(element(a))", 0);
        CheckPriority("document-node(element(a, xs:untyped))", 0.25);
        CheckPriority("document-node(element())", -0.5);
        CheckPriority("/", -0.5);
        CheckPriority("//a", 0.5);
        CheckPriority("/a", 0.5);
        CheckPriority("a/b", 0.5);
        CheckPriority("a//b", 0.5);
        CheckPriority("a[1]", 0.5);
        CheckPriority("*[@x]", 0.5);
        CheckPriority("node()[self::*]", 0.5);
        CheckPriority(".", -1);
        CheckPriority(".[1]", 1);
        CheckPriority(".[a][b]", 1);
        CheckPriority("$v", 0.5);
        CheckPriority("id('x')", 0.5);
        CheckPriority("key('k', 'v')/a", 0.5);
        CheckPriority("(a)", 0);
        CheckPriority("(a)[1]", 0.5);
        CheckPriority("(a|b)[1]", 0.5);
        CheckPriority("a except b", 0);
        CheckPriority("* except a", -0.5);
        CheckPriority("(/) intersect a", 0.5);
        CheckPriority("(a|b) except c", 0.5);
        CheckPriority("a | *", 0);
    }

    [TestMethod]
    public void TestSyntaxErrors()
    {
        foreach (var s in new string[] { "", "..", "a/..", "parent::a", "ancestor::a", "following-sibling::a", "a/preceding::b", "name/1223", "2+2", "'a'", "1", "/[doc]", "./a", ". | a", "a | .[x]", "(.[x])", "(.)", "a/.", "a/$v", "/$v", "a/id('x')", "/key('k', 42)//a", "key('k', 40+2)//a", "id(@x)", "concat('a', 'b')", "string(.)", "root($v)", "root('x')", "$v => count()", "a, b", "a[", "a]", "for $x in a return $x", "a | ", "@", "a[1] b", "()", "(a", "a!b", "a/(1)", "a/[1, 2]", "map{}", "child::", "a[1 +]", "/ intersect a" })
            CheckError(s, "XTSE0340");
    }

    [TestMethod]
    public void TestOtherStaticErrors()
    {
        CheckError("$undeclared", "XPST0008");
        CheckError("a[$undeclared]", "XPST0008");
        CheckError("q:a", "XPST0081");
        CheckError("a[unknown-function()]", "XPST0017");
        CheckError("id()", "XPST0017");
    }

    [TestMethod]
    public void TestDeepTree()
    {
        var sb = new StringBuilder();
        var depth = 2000;
        for (var i = 0; i < depth; ++i)
            sb.Append("<a>");
        sb.Append("<c/>");
        for (var i = 0; i < depth; ++i)
            sb.Append("</a>");
        var doc = ParseImpl(sb.ToString());
        var leaf = Select(doc, "//c").First();
        var ctx = Ctx(XdmSequence.Empty);
        // Without the memo this is cubic in the depth
        Assert.IsFalse(Pattern("b//a//a//c").Matches(leaf, ctx));
        Assert.IsTrue(Pattern("a//a//a//c").Matches(leaf, ctx));
        Assert.IsTrue(Pattern("/a//a//a//c").Matches(leaf, ctx));
        Assert.IsFalse(Pattern("(a//a//b//c) except c").Matches(leaf, ctx));
    }

    [TestMethod]
    public void TestSources()
    {
        var pattern = Pattern("  a | b  ");
        Assert.AreEqual("  a | b  ", pattern.Source);
        Assert.IsTrue(pattern is CompiledXsltPattern);
        Assert.IsFalse(((CompiledXsltPattern)pattern).IsPredicatePattern);
        Assert.IsTrue(((CompiledXsltPattern)Pattern(".[1]")).IsPredicatePattern);
        var compiled = (CompiledXsltPattern)Pattern("a[current()/b]");
        Assert.IsTrue(compiled.ContainsFunction(x => x.LocalName.Equals("current")));
        Assert.IsFalse(compiled.ContainsFunction(x => x.LocalName.Equals("current-group")));
    }
}
