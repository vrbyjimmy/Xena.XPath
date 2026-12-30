// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Xml;
using Xena.XPath.Regex;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// Test of the tree builder's rarer events (namespace attributes, empty text, the base URI of an entity,
/// a tree changed while it is built), the namespace scopes of an XML 1.1 document, the bit set and the
/// class expressions of the general categories, and the errors of xml-to-json.
/// </summary>
[TestClass]
public sealed class BuilderAndScopesTest
{
    [TestMethod]
    public void TestBuilderSkipsNamespaceAttributesAndEmptyText()
    {
        var builder = new XdmTreeBuilder();
        builder.StartDocument("urn:doc");
        builder.StartPrefixMapping("p", "urn:p");
        builder.StartElement("", "a", "a", [
            new XdmTreeBuilderAttribute("", "xmlns", "xmlns", "urn:d"),
            new XdmTreeBuilderAttribute("http://www.w3.org/2000/xmlns/", "p", "xmlns:p", "urn:p"),
            new XdmTreeBuilderAttribute("", "x", "x", "1"),
        ]);
        builder.Characters(string.Empty);
        builder.StartElement("", "b", "b", [], "urn:entity");
        builder.Characters("t");
        builder.EndElement();
        builder.StartElement("", "c", "c", [], "urn:doc");
        builder.EndElement();
        builder.EndElement();
        builder.EndDocument();

        var a = builder.Document.GetChildAtIndex(0);
        Assert.AreEqual(1, a.AttributeCount);
        Assert.AreEqual("x", a.GetAttributeAtIndex(0).Name!.LocalName);
        var children = a.GetAllChildren();
        Assert.AreEqual(2, children.Count);
        Assert.AreEqual("urn:entity", children[0].BaseUri);
        // the system id of the document: no base URI of its own
        Assert.IsNull(children[1].BaseUri);
    }

    [TestMethod]
    public void TestATreeChangedWhileBuiltIsNumberedAtTheEnd()
    {
        var builder = new XdmTreeBuilder();
        builder.StartDocument();
        builder.StartElement("", "a", "a", []);
        builder.CurrentNode!.AppendChild(IXdmNode.CreateElement(new XdmQName("hand")));
        builder.StartElement("", "b", "b", []);
        builder.EndElement();
        builder.EndElement();
        builder.EndDocument();

        var doc = builder.Document;
        var nodes = new List<IXdmNode>();
        doc.ForEachDescendantOrSelf(false, nodes.Add);
        CollectionAssert.AreEqual(new[] { "", "a", "hand", "b" }, nodes.Select(n => n.Name?.LocalName ?? string.Empty).ToArray());
        for (var i = 1; i < nodes.Count; i++)
        {
            Assert.IsTrue(nodes[i - 1].Order < nodes[i].Order, "order of " + i);
        }
    }

    [TestMethod]
    public void TestNamespaceScopes()
    {
        var scopes = new NamespaceScopes('\uE000', 5);
        scopes.Push();
        scopes.Declare("", "urn:d");
        scopes.Declare("p", "urn:p");
        Assert.AreEqual(("urn:d", "a"), scopes.Resolve("a"));
        Assert.AreEqual(("urn:p", "a"), scopes.Resolve("p:a"));
        Assert.AreEqual((XdmConstants.NsXml, "lang"), scopes.Resolve("xml:lang"));
        scopes.Push();
        scopes.Declare("p", string.Empty);
        Assert.ThrowsExactly<XmlException>(() => scopes.Resolve("p:a"));
        scopes.Pop();
        Assert.AreEqual(("urn:p", "a"), scopes.Resolve("p:a"));
        Assert.ThrowsExactly<XmlException>(() => scopes.Resolve("q:a"));
        foreach (var name in new[] { "p:", ":a", "p:a:b" })
        {
            Assert.ThrowsExactly<XmlException>(() => scopes.Resolve(name), name);
        }

        Assert.ThrowsExactly<XmlException>(() => scopes.Declare("xmlns", "urn:x"));
        Assert.ThrowsExactly<XmlException>(() => scopes.Declare("xml", "urn:x"));
        Assert.ThrowsExactly<XmlException>(() => scopes.Declare("x", XdmConstants.NsXml));
        Assert.ThrowsExactly<XmlException>(() => scopes.Declare("x", "http://www.w3.org/2000/xmlns/"));
        scopes.Declare("xml", XdmConstants.NsXml);

        Assert.AreEqual("abc", scopes.Restore("abc"));
        Assert.ThrowsExactly<XmlException>(() => scopes.Restore("def"));
    }

    [TestMethod]
    public void TestBitSet()
    {
        var bits = new BitSet(10);
        Assert.IsTrue(bits.IsEmpty());
        bits.Set(3);
        bits.Set(200);
        Assert.IsTrue(bits.Get(3));
        Assert.IsTrue(bits.Get(200));
        bits.Clear(3);
        bits.Clear(100_000);
        Assert.IsFalse(bits.Get(3));
        Assert.IsFalse(bits.Get(100_000));
        bits.Clear(200);
        Assert.IsTrue(bits.IsEmpty());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => bits.Clear(-1));
    }

    [TestMethod]
    public void TestCategoryClassExpressions()
    {
        Assert.AreEqual("\\p{Lu}", UnicodeCategories.GetClassExpression("Lu", false));
        Assert.AreEqual("\\P{Nd}", UnicodeCategories.GetClassExpression("Nd", true));
        Assert.ThrowsExactly<ArgumentException>(() => UnicodeCategories.GetClassExpression("Xx", false));
        Assert.IsFalse(UnicodeCategories.ContainsDifference("plain ASCII"));
    }

    [TestMethod]
    public void TestXmlToJsonErrors()
    {
        const string Fn = "xmlns='http://www.w3.org/2005/xpath-functions'";
        AssertError("FOJS0006", "xml-to-json(parse-xml(\"<map " + Fn + "><string>a</string></map>\"))");
        AssertError("FOJS0006", "xml-to-json(parse-xml(\"<foo " + Fn + "/>\"))");
        Assert.AreEqual("\"\\b\\f\"", EvalString("xml-to-json(parse-xml(\"<?xml version='1.1'?><string " + Fn + ">&#8;&#12;</string>\"))"));
        Assert.AreEqual("\"\\b\\f\\n\"", EvalString("xml-to-json(parse-xml(\"<?xml version='1.1'?><string escaped='true' " + Fn + ">&#8;&#12;\\n</string>\"))"));
        AssertError("FOUT1170", "json-doc('http://[')");
    }
}
