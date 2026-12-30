// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Test of rare paths of the parser, the comparisons, the ID functions on typed elements, large
/// inputs that are checked for a cancellation and the serialization parameters given as an element.
/// </summary>
[TestClass]
public sealed class RareFunctionPathsTest
{
    private const string Output = "http://www.w3.org/2010/xslt-xquery-serialization";

    private static readonly XdmQName VarDoc = new XdmQName("doc");

    private static string EvalWithDoc(string expr, IXdmNode doc)
    {
        var xp = XPathCompiler.Compile(expr, new StaticContext().DeclareVariable(VarDoc));
        var ctx = xp.CreateDynamicContext().WithVariable(VarDoc, XdmSequence.Of(doc));
        return string.Join(' ', xp.Evaluate(ctx).Select(x => x is XdmAtomic a ? a.Lexical : ((IXdmNode)x).Name?.LocalName ?? ""));
    }

    private static string Params(string children)
    {
        return "parse-xml('<output:serialization-parameters xmlns:output=\"" + Output + "\">" + children + "</output:serialization-parameters>')/*";
    }

    [TestMethod]
    [DataRow("1 cast as 2")]
    [DataRow("1 + )")]
    [DataRow(")")]
    [DataRow("foo::a")]
    public void TestSyntaxErrors(string expr)
    {
        AssertError("XPST0003", expr);
    }

    [TestMethod]
    public void TestDeepParse()
    {
        var depth = 200_000;
        var expr = new string('(', depth) + "1" + new string(')', depth);
        var error = Assert.ThrowsExactly<XPathException>(() => XPathCompiler.Compile(expr, new StaticContext()));
        Assert.AreEqual("XPDY0130", error.Code);
    }

    [TestMethod]
    public void TestComparisons()
    {
        AssertError("FORG0001", "xs:untypedAtomic('99999999999999999999-01-01') = xs:date('2000-01-01')");
        AssertError("FOTY0015", "deep-equal(abs#1, abs#1)");
        Assert.AreEqual("false", EvalString("(1 to 40) ! string(.) = (1 to 40) ! ('x' || .)"));
        var sc = new StaticContext().SetDefaultCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri);
        var xp = XPathCompiler.Compile("('B', xs:untypedAtomic('C')) > 'a', 'A' < xs:untypedAtomic('b')", sc);
        Assert.AreEqual("true true", string.Join(' ', xp.Evaluate(xp.CreateDynamicContext()).Select(x => ((XdmAtomic)x).Lexical)));
        Assert.AreEqual("1 2000", EvalString("index-of((1 to 2000) ! (. mod 1999), 1)"));
    }

    [TestMethod]
    public void TestIdsOfTypedElements()
    {
        // An element whose typed value is an ID, and one that refers to it
        var doc = XdmParser.Parse("<r><p><k>id1</k></p><q>id1 id2</q>" + string.Concat(Enumerable.Repeat("<x/>", 1100)) + "</r>");
        var r = doc.GetChildAtIndex(0);
        r.GetChildAtIndex(0).GetChildAtIndex(0).IdKind = XdmIdKind.Id;
        r.GetChildAtIndex(1).IdKind = XdmIdKind.IdRef;
        Assert.AreEqual("k", EvalWithDoc("id('id1', $doc)", doc));
        Assert.AreEqual("p", EvalWithDoc("element-with-id('id1', $doc)", doc));
        Assert.AreEqual("q", EvalWithDoc("idref('id1', $doc)", doc));
        Assert.AreEqual("", EvalWithDoc("idref('id3', $doc)", doc));
    }

    [TestMethod]
    public void TestSerializationParametersElement()
    {
        Assert.AreEqual("<a/>", EvalString("serialize(parse-xml('<a/>'), " + Params("<output:encoding value=\"UTF-8\"/><output:normalization-form value=\"NFC\"/><output:omit-xml-declaration value=\"yes\"/>") + ")"));
        AssertError("SEPM0017", "serialize(1, " + Params("x") + ")");
        AssertError("SEPM0017", "serialize(1, " + Params("<output:method value=\"xml\">x</output:method>") + ")");
        AssertError("SEPM0017", "serialize(1, " + Params("<output:method/>") + ")");
        Assert.AreEqual("1", EvalString("serialize(1, map{'use-character-maps': (), 'method': ()})"));
    }
}
