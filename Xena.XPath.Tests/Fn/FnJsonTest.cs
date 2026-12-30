// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnJson.</summary>
[TestClass]
public sealed class FnJsonTest
{
    [TestMethod]
    public void TestParseJson()
    {
        Assert.AreEqual("map{\"a\":[1.0e0,\"x\",true(),(),map{}]}", Adaptive("parse-json('{\"a\":[1,\"x\",true,null,{}]}')"));
        Assert.AreEqual("", Adaptive("parse-json(())"));
        Assert.AreEqual("-0.0e0", Adaptive("parse-json(' -0 ')"));
        Assert.AreEqual("\"\uFEFF\"", Adaptive("parse-json('\"\uFEFF\"')"));
        AssertError("FOJS0001", "parse-json('[1,]')");
        AssertError("FOJS0001", "parse-json('[01]')");
        AssertError("FOJS0001", "parse-json('{\"a\":1} x')");
        AssertError("FOJS0001", "parse-json('\"\\q\"')");
    }

    [TestMethod]

    public void TestParseJsonOptions()
    {
        Assert.AreEqual("map{\"a\":1.0e0}", Adaptive("parse-json('{\"a\":1,\"a\":2}')"));
        Assert.AreEqual("map{\"a\":2.0e0}", Adaptive("parse-json('{\"a\":1,\"a\":2}', map{'duplicates':'use-last'})"));
        AssertError("FOJS0003", "parse-json('{\"a\":1,\"a\":2}', map{'duplicates':'reject'})");
        AssertError("FOJS0005", "parse-json('{}', map{'duplicates':'retain'})");
        AssertError("XPTY0004", "parse-json('{}', map{'liberal':'yes'})");
        // non-XML characters
        Assert.AreEqual("\"a\uFFFDb\"", Adaptive("parse-json('\"a\\u0000b\"')"));
        Assert.AreEqual("\"a\\u0000b\\\\\\n\"", Adaptive("parse-json('\"a\\u0000b\\\\\\n\"', map{'escape':true()})"));
        Assert.AreEqual("\"a[\\uDEAD]b\"", Adaptive("parse-json('\"a\\uDEADb\"', map{'fallback':function($s) { '[' || $s || ']' }})"));
        AssertError("FOJS0005", "parse-json('1', map{'escape':true(), 'fallback':function($s) { $s }})");
    }

    [TestMethod]

    public void TestJsonToXml()
    {
        Assert.AreEqual("<map xmlns=\"http://www.w3.org/2005/xpath-functions\"><array key=\"a\"><number>1</number>" +
            "<string>x</string><boolean>true</boolean><null/></array></map>", EvalString("serialize(json-to-xml('{\"a\":[1,\"x\",true,null]}'))"));
        Assert.AreEqual("<map xmlns=\"http://www.w3.org/2005/xpath-functions\"><number key=\"a\">1</number>" +
            "<number key=\"a\">2</number></map>", EvalString("serialize(json-to-xml('{\"a\":1,\"a\":2}'))"));
        Assert.AreEqual("<map xmlns=\"http://www.w3.org/2005/xpath-functions\"><number key=\"a\">1</number></map>", EvalString("serialize(json-to-xml('{\"a\":1,\"a\":2}', map{'duplicates':'use-first'}))"));
        AssertError("FOJS0003", "json-to-xml('{\"a\":1,\"a\":2}', map{'duplicates':'reject'})");
        AssertError("FOJS0005", "json-to-xml('{}', map{'duplicates':'use-last'})");
        Assert.AreEqual("<string xmlns=\"http://www.w3.org/2005/xpath-functions\" escaped=\"true\">a\\tb</string>", EvalString("serialize(json-to-xml('\"a\\tb\"', map{'escape':true()}))"));
    }

    [TestMethod]

    public void TestXmlToJson()
    {
        Assert.AreEqual("{\"a\":[1,\"x\\/y\",true,null,{}]}", EvalString("xml-to-json(json-to-xml('{\"a\":[1.0,\"x/y\",true,null,{}]}'))"));
        Assert.AreEqual("[\"a\\tb\"]", EvalString("xml-to-json(json-to-xml('[\"a\\tb\"]', map{'escape':true()}))"));
        AssertError("FOJS0006", "xml-to-json(parse-xml('<array xmlns=\"http://www.w3.org/2005/xpath-functions\">x</array>'))");
        AssertError("FOJS0006", "xml-to-json(parse-xml('<foo/>'))");
        AssertError("FOJS0006", "xml-to-json(parse-xml('<map xmlns=\"http://www.w3.org/2005/xpath-functions\"><null key=\"a\"/>" +
            "<null key=\"a\"/></map>'))");
        AssertError("FOJS0007", "xml-to-json(parse-xml('<string xmlns=\"http://www.w3.org/2005/xpath-functions\" escaped=\"true\">\\q</string>'))");
        Assert.AreEqual("{\n  \"a\": [\n    1\n  ]\n}", EvalString("xml-to-json(json-to-xml('{\"a\":[1]}'), map{'indent':true()})"));
    }

    [TestMethod]

    public void TestParseXml()
    {
        Assert.AreEqual("<a><b/>t</a>", EvalString("serialize(parse-xml('<a><b/>t</a>'))"));
        AssertError("FODC0006", "parse-xml('<a>')");
        AssertError("FODC0006", "parse-xml('<x:a/>')");
        Assert.AreEqual("t<a/>u", EvalString("serialize(parse-xml-fragment('t<a/>u'))"));
        Assert.AreEqual("<a/>", EvalString("serialize(parse-xml-fragment('<?xml version=\"1.0\" encoding=\"UTF-8\"?><a/>'))"));
        AssertError("FODC0006", "parse-xml-fragment('<?xml version=\"1.0\"?><a/>')");
        AssertError("FODC0006", "parse-xml-fragment('<!DOCTYPE a><a/>')");
        AssertError("FODC0006", "parse-xml-fragment('<a/><!DOCTYPE a>')");
        // Only markup is a DOCTYPE, not text in a comment or CDATA section
        Assert.AreEqual("<!-- <!DOCTYPE x> -->", EvalString("serialize(parse-xml-fragment('<!-- <!DOCTYPE x> -->'))"));
        Assert.AreEqual("<a>&lt;!DOCTYPE x&gt;</a>", EvalString("serialize(parse-xml-fragment('<a><![CDATA[<!DOCTYPE x>]]></a>'))"));
        Assert.AreEqual("", EvalString("serialize(parse-xml-fragment(''))"));
    }

    [TestMethod]

    public void TestResultBaseUri()
    {
        var @static = new StaticContext().SetBaseUri("http://example.org/base/");
        foreach (var call in new string[] { "parse-xml('<a/>')", "parse-xml-fragment('<a/>')", "json-to-xml('1')" })
        {
            var xp = XPathCompiler.Compile("string(base-uri(" + call + "))", @static);
            Assert.AreEqual("http://example.org/base/", ((XdmAtomic)xp.Evaluate(xp.CreateDynamicContext())[0]).StringValue, call);
        }
    }

    [TestMethod]
    public void TestParseXmlEntityResolver()
    {
        var @static = new StaticContext().SetBaseUri("http://example.org/base/doc.xml");
        var xp = XPathCompiler.Compile("string(parse-xml(\"<!DOCTYPE a [<!ENTITY e SYSTEM 'ent.txt'>]><a>&e;</a>\"))", @static);

        // Default: no resolver, the external entity is not read
        var ctx = xp.CreateDynamicContext();
        Assert.IsNull(ctx.ParseXmlEntityResolver);
        Assert.AreEqual(string.Empty, ((XdmAtomic)xp.Evaluate(ctx)[0]).StringValue);

        // With a resolver: the system ID is resolved against the static base URI
        var resolver = new TextResolver("from-resolver");
        ctx = xp.CreateDynamicContext();
        ctx.SetParseXmlEntityResolver(resolver);
        Assert.AreEqual("from-resolver", ((XdmAtomic)xp.Evaluate(ctx)[0]).StringValue);
        Assert.AreEqual("http://example.org/base/ent.txt", string.Join(", ", resolver.Calls));

        // What the resolver does not open is not read by the parser itself
        ctx = xp.CreateDynamicContext();
        ctx.SetParseXmlEntityResolver(new TextResolver(null));
        Assert.AreEqual("FODC0006", Assert.ThrowsExactly<XPathException>(() => xp.Evaluate(ctx)).Code);

        // Also of an XML 1.1 document
        var xp11 = XPathCompiler.Compile("string(parse-xml(\"<?xml version='1.1'?><!DOCTYPE a [<!ENTITY e SYSTEM 'ent.txt'>]><a>&e;</a>\"))", @static);
        ctx = xp11.CreateDynamicContext();
        ctx.SetParseXmlEntityResolver(new TextResolver("eleven"));
        Assert.AreEqual("eleven", ((XdmAtomic)xp11.Evaluate(ctx)[0]).StringValue);

        // parse-xml-fragment never uses it
        var fragment = XPathCompiler.Compile("parse-xml-fragment('&e;')", @static);
        ctx = fragment.CreateDynamicContext();
        ctx.SetParseXmlEntityResolver(resolver);
        Assert.AreEqual("FODC0006", Assert.ThrowsExactly<XPathException>(() => fragment.Evaluate(ctx)).Code);
    }

    /// <summary>Opens every entity as a text, or none (<c>null</c>), and keeps the URIs asked for.</summary>
    private sealed class TextResolver(string? text) : System.Xml.XmlResolver
    {
        public List<string> Calls { get; } = [];

        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            this.Calls.Add(absoluteUri.AbsoluteUri);
            return text == null ? null : new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        }
    }
}
