// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Parser;

using ItemKind = Xena.XPath.Ast.ItemType.ItemKind;

namespace Xena.XPath.Tests.Parser;

/// <summary>
/// Test class for StaticContext)
/// and StaticContext).
/// </summary>
[TestClass]
public sealed class XPathParserSequenceTypeTest
{
    private static SeqType Parse(string s)
    {
        return XPathParser.ParseSequenceType(s, ParserTestHelper.CreateContext());
    }

    private static void Check(string? expected, string s)
    {
        Assert.AreEqual(expected, ParserTestHelper.SeqType(Parse(s)), s);
    }

    private static void ExpectError(string code, string s)
    {
        try
        {
            Parse(s);
            Assert.Fail("Expected " + code + " for " + s);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, s + " -> " + ex.Message);
        }
    }

    [TestMethod]
    public void TestAtomic()
    {
        var type = Parse("xs:string?");
        Assert.IsFalse(type.Empty);
        Assert.AreEqual(ItemKind.Atomic, type.ItemType!.Kind);
        Assert.AreEqual(AtomicType.String, type.ItemType.AtomicType);
        Assert.AreEqual(Occurrence.ZeroOrOne, type.Occurrence);
        Assert.IsFalse(type.ListCast);

        foreach (var e in Enum.GetValues<AtomicType>())
            Assert.AreEqual(e, Parse("xs:" + e.LocalName).ItemType!.AtomicType);
        Check("xs:integer", "xs:integer");
        Check("xs:integer*", "xs:integer*");
        Check("xs:integer+", "xs:integer +");
        Check("xs:anyAtomicType*", "xs:anyAtomicType*");
        Check("xs:numeric?", "xs:numeric?");
        Check("xs:integer", "Q{http://www.w3.org/2001/XMLSchema}integer");
        Check("xs:integer?", "(xs:integer)?");
    }

    [TestMethod]
    public void TestEmptyAndItem()
    {
        var empty = Parse("empty-sequence()");
        Assert.IsTrue(empty.Empty);
        Assert.IsNull(empty.ItemType);
        Assert.AreSame(SeqType.EmptySequence, empty);
        Check("item()", "item()");
        Check("item()*", "item( )*");
    }

    [TestMethod]
    public void TestKindTests()
    {
        Check("node()", "node()");
        Check("text()?", "text()?");
        Check("comment()", "comment()");
        Check("namespace-node()", "namespace-node()");
        Check("processing-instruction()", "processing-instruction()");
        Check("processing-instruction(x)", "processing-instruction(x)");
        Check("element()", "element()");
        Check("element(a)*", "element(a)*");
        Check("element(*,xs:string?)", "element(*, xs:string?)");
        Check("attribute(a,xs:integer)+", "attribute(a, xs:integer)+");
        Check("document-node()", "document-node()");
        Check("document-node(element(Q{urn:p}a))", "document-node(element(p:a))");

        var type = Parse("element(p:a, xs:string?)");
        Assert.AreEqual(NodeTestKind.Element, type.ItemType!.NodeTest!.Kind);
        Assert.AreEqual(new XdmQName("urn:p", "a"), type.ItemType.NodeTest.Name);
        Assert.AreEqual(new XdmQName("http://www.w3.org/2001/XMLSchema", "string"), type.ItemType.NodeTest.TypeName);
        Assert.IsTrue(type.ItemType.NodeTest.Nillable);
    }

    [TestMethod]
    public void TestFunctionMapArray()
    {
        Check("function(*)", "function(*)");
        Check("(function() as item()*)", "function() as item()*");
        // The occurrence indicator binds to the return type
        Check("(function(xs:string,node()*) as xs:boolean?)", "function(xs:string, node()*) as xs:boolean?");
        Check("(function(xs:string,node()*) as xs:boolean)?", "(function(xs:string, node()*) as xs:boolean)?");
        Check("(function((function(xs:integer) as xs:integer)) as item())", "function(function(xs:integer) as xs:integer) as item()");
        Check("map(*)", "map(*)");
        Check("map(xs:string,item()*)", "map(xs:string, item()*)");
        Check("array(*)+", "array(*)+");
        Check("array(map(*))", "array(map(*))");

        var map = Parse("map(xs:integer, xs:string?)");
        Assert.AreEqual(ItemKind.Map, map.ItemType!.Kind);
        Assert.IsFalse(map.ItemType.Wildcard);
        Assert.AreEqual(AtomicType.Integer, map.ItemType.MapKeyType);
        Assert.AreEqual(Occurrence.ZeroOrOne, map.ItemType.ValueType!.Occurrence);
    }

    [TestMethod]
    public void TestDefaultTypeNamespace()
    {
        var ctx = ParserTestHelper.CreateContext();
        ctx.SetDefaultElementNamespace("http://www.w3.org/2001/XMLSchema");
        Assert.AreEqual(AtomicType.Integer, XPathParser.ParseSequenceType("integer", ctx).ItemType!.AtomicType);
        ExpectError("XPST0051", "integer");
    }

    [TestMethod]
    public void TestErrors()
    {
        ExpectError("XPST0003", "");
        ExpectError("XPST0003", "xs:integer xs:string");
        ExpectError("XPST0003", "xs:integer**");
        ExpectError("XPST0003", "empty-sequence()*");
        ExpectError("XPST0003", "function(xs:string)");
        ExpectError("XPST0003", "map(xs:string)");
        ExpectError("XPST0003", "array()");
        ExpectError("XPST0003", "item(");
        ExpectError("XPST0003", "if()");
        ExpectError("XPST0051", "empty-sequence");
        ExpectError("XPST0051", "xs:doesNotExist");
        ExpectError("XPST0051", "xs:NMTOKENS");
        ExpectError("XPST0051", "xs:anyType");
        ExpectError("XPST0003", "none()");
        ExpectError("XPST0003", "xs:integer()");
        ExpectError("XPST0081", "nope:integer");
        ExpectError("XPST0008", "schema-element(a)");
        ExpectError("XPST0008", "element(a, xs:nope)");
    }

    [TestMethod]
    public void TestFunctionSignature()
    {
        var ctx = new StaticContext();
        var sig = XPathParser.ParseFunctionSignature("(xs:string?, item()*) as xs:boolean", ctx);
        Assert.AreEqual(2, sig.ParamTypes.Count);
        Assert.AreEqual("xs:string?", ParserTestHelper.SeqType(sig.ParamTypes[0]));
        Assert.AreEqual("item()*", ParserTestHelper.SeqType(sig.ParamTypes[1]));
        Assert.AreEqual("xs:boolean", ParserTestHelper.SeqType(sig.ReturnType));

        sig = XPathParser.ParseFunctionSignature("() as xs:integer", ctx);
        Assert.IsTrue(sig.ParamTypes.Count == 0);

        sig = XPathParser.ParseFunctionSignature("( ) as empty-sequence()", ctx);
        Assert.IsTrue(sig.ReturnType.Empty);

        sig = XPathParser.ParseFunctionSignature("(item()*, function(item(), item()) as xs:boolean) as item()*", ctx);
        Assert.AreEqual("(function(item(),item()) as xs:boolean)", ParserTestHelper.SeqType(sig.ParamTypes[1]));

        sig = XPathParser.ParseFunctionSignature("(map(*), xs:anyAtomicType) as item()*", ctx);
        Assert.AreEqual("map(*)", ParserTestHelper.SeqType(sig.ParamTypes[0]));

        sig = XPathParser.ParseFunctionSignature("(array(*), xs:integer) as item()*", ctx);
        Assert.AreEqual(2, sig.ParamTypes.Count);

        sig = XPathParser.ParseFunctionSignature("(xs:numeric?) as xs:numeric?", ctx);
        Assert.AreEqual(AtomicType.Numeric, sig.ReturnType.ItemType!.AtomicType);

        sig = XPathParser.ParseFunctionSignature("(node()?, element()*, document-node()) as attribute()*", ctx);
        Assert.AreEqual(3, sig.ParamTypes.Count);

        foreach (var s in new string[] { "(xs:string)", "xs:string as xs:string", "(xs:string,) as xs:string", "($a as xs:string) as xs:string", "(xs:string) as" })
            try
            {
                XPathParser.ParseFunctionSignature(s, ctx);
                Assert.Fail(s);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("XPST0003", ex.Code, s);
            }
    }
}
