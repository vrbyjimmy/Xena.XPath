// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Serialize;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Serialize;

/// <summary>Test class for class XdmSerializer.</summary>
[TestClass]
public sealed class XdmSerializerTest
{
    [TestMethod]
    public void TestSequenceNormalisation()
    {
        Assert.AreEqual("", EvalString("serialize(())"));
        Assert.AreEqual("1 2<a/>3 4", EvalString("serialize((1, 2, parse-xml('<a/>'), 3, 4))"));
        Assert.AreEqual("1|2|<a/>|3", EvalString("serialize((1, 2, parse-xml('<a/>'), 3), map{'item-separator':'|'})"));
        Assert.AreEqual("1 2 3", EvalString("serialize([1, [2, 3]])"));
        AssertError("SENR0001", "serialize(map{})");
        AssertError("SENR0001", "serialize(map:size#1)");
        AssertError("SENR0001", "serialize(parse-xml('<a x=\"1\"/>')/a/@x)");
    }

    [TestMethod]

    public void TestXml()
    {
        Assert.AreEqual("<a xmlns=\"u\"><b x=\"&lt;&amp;&#34;\">&lt;&amp;&gt;</b><!--c--><?p d?><c xmlns=\"\"/></a>", EvalString("serialize(parse-xml('<a xmlns=\"u\"><b x=\"&lt;&amp;&quot;\">&lt;&amp;&gt;</b><!--c--><?p d?><c xmlns=\"\"/></a>'))"));
        Assert.AreEqual("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><a/>", EvalString("serialize(parse-xml('<a/>'), map{'omit-xml-declaration':false(), 'standalone':true()})"));
        Assert.AreEqual("<!DOCTYPE a SYSTEM \"a.dtd\"><a/>", EvalString("serialize(parse-xml('<a/>'), map{'doctype-system':'a.dtd'})"));
        Assert.AreEqual("<a>\n  <b>x</b>\n  <c>\n    <d/>\n  </c>\n</a>", EvalString("serialize(parse-xml('<a><b>x</b><c><d/></c></a>'), map{'indent':true()})"));
        Assert.AreEqual("<a><![CDATA[x<y]]></a>", EvalString("serialize(parse-xml('<a>x&lt;y</a>'), parse-xml('<output:serialization-parameters " +
            "xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\">" +
            "<output:cdata-section-elements value=\"a\"/></output:serialization-parameters>')/*)"));
        Assert.AreEqual("<a>&#233;</a>", EvalString("serialize(parse-xml('<a>&#233;</a>'), map{'encoding':'US-ASCII'})"));
        Assert.AreEqual("<a>£1</a>", EvalString("serialize(parse-xml('<a>$1</a>'), map{'use-character-maps':map{'$':'£'}})"));
        AssertError("SEPM0009", "serialize(parse-xml('<a/>'), map{'standalone':true()})");
        AssertError("SESU0007", "serialize(parse-xml('<a/>'), map{'encoding':'no-such-encoding'})");
    }

    [TestMethod]
    public void ACodePageEncodingWritesAsItsCharset()
    {
        // windows-1250 comes of CodePagesEncodingProvider, which the engine does not register: the strict encoder must come of it too
        Assert.AreEqual("<a>\u010d\u20acx&#26085;</a>", EvalString("serialize(parse-xml('<a>&#269;&#8364;x&#26085;</a>'), map{'encoding':'windows-1250'})"));
        Assert.AreEqual("<a>&#269;</a>", EvalString("serialize(parse-xml('<a>&#269;</a>'), map{'encoding':'ISO-8859-1'})"));
    }

    [TestMethod]
    public void AJsonNodeOutputMethodOfJsonOrAdaptiveIsRefused()
    {
        // a node of the method json would be serialized by the method json again, without end
        AssertError("SEPM0016", "serialize(parse-xml('<a/>'), map{'method':'json', 'json-node-output-method':'json'})");
        AssertError("SEPM0016", "serialize(parse-xml('<a/>'), map{'method':'json', 'json-node-output-method':'adaptive'})");
        AssertError("SEPM0016", "serialize(parse-xml('<a/>'), parse-xml('<output:serialization-parameters " +
            "xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\"><output:method value=\"json\"/>" +
            "<output:json-node-output-method value=\"json\"/></output:serialization-parameters>')/*)");
        Assert.AreEqual("\"<a\\/>\"", EvalString("serialize(parse-xml('<a/>'), map{'method':'json', 'json-node-output-method':'xml'})"));
    }

    [TestMethod]

    public void TestHtmlXhtml()
    {
        Assert.AreEqual("<!DOCTYPE html><html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\">" +
            "</head><body><br><p></p><input checked></body></html>", EvalString("serialize(parse-xml('<html><head/><body><br/><p/><input checked=\"checked\"/></body></html>'), " +
            "map{'method':'html', 'html-version':5})"));
        Assert.AreEqual("<html xmlns=\"http://www.w3.org/1999/xhtml\"><body><br /><p></p></body></html>", EvalString("serialize(parse-xml('<html xmlns=\"http://www.w3.org/1999/xhtml\"><body><br/><p/></body></html>'), " +
            "map{'method':'xhtml'})"));
    }

    [TestMethod]

    public void TestText()
    {
        Assert.AreEqual("xy1 2", EvalString("serialize((parse-xml('<a>x<b>y</b><!--c--></a>'), 1, 2), map{'method':'text'})"));
    }

    [TestMethod]

    public void TestJson()
    {
        Assert.AreEqual("null", EvalString("serialize((), map{'method':'json'})"));
        Assert.AreEqual("{\"a\":[1,2.5,\"x\\/\\\"\",true,null]}", EvalString("serialize(map{'a':[1, 2.5, 'x/\"', true(), ()]}, map{'method':'json'})"));
        Assert.AreEqual("\"<a\\/>\"", EvalString("serialize(parse-xml('<a/>'), map{'method':'json'})"));
        AssertError("SERE0023", "serialize((1, 2), map{'method':'json'})");
        AssertError("SERE0020", "serialize(0e0 div 0e0, map{'method':'json'})");
        AssertError("SERE0022", "serialize(map{'1':1, 1:2}, map{'method':'json'})");
        Assert.AreEqual("{\"1\":1,\"1\":2}", EvalString("serialize(map{'1':1, 1:2}, map{'method':'json', 'allow-duplicate-names':true()})"));
        AssertError("SERE0021", "serialize(map:size#1, map{'method':'json'})");
    }

    [TestMethod]

    public void TestAdaptive()
    {
        Assert.AreEqual("1;\"a\"\"b\";true();1.5e6;Q{http://www.w3.org/2005/xpath-functions/map}size;map:size#1;" +
            "(anonymous-function)#1;[1,(2,3),()];map{\"k\":<a/>}", EvalString("serialize((1, 'a\"b', true(), 1.5e6, function-name(map:size#1), map:size#1, function($x) { $x }, " +
            "[1, (2, 3), ()], map{'k':parse-xml('<a/>')}), map{'method':'adaptive', 'item-separator':';'})"));
        Assert.AreEqual("x=\"1\"", EvalString("serialize(parse-xml('<a x=\"1\"/>')/a/@x, map{'method':'adaptive'})"));
    }

    [TestMethod]

    public void TestParams()
    {
        Assert.AreEqual("<a>\n  <b/>\n</a>", EvalString("serialize(parse-xml('<a><b/></a>'), parse-xml('<output:serialization-parameters " +
            "xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\"><output:indent value=\"yes\"/>" +
            "</output:serialization-parameters>')/*)"));
        AssertError("SEPM0017", "serialize(1, parse-xml('<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\">" +
            "<output:indent value=\"maybe\"/></output:serialization-parameters>')/*)");
        AssertError("SEPM0019", "serialize(1, parse-xml('<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\">" +
            "<output:indent value=\"yes\"/><output:indent value=\"yes\"/></output:serialization-parameters>')/*)");
        AssertError("XPTY0004", "serialize(1, parse-xml('<a/>')/*)");
        AssertError("XPTY0004", "serialize(1, map{'indent':'yes'})");
        AssertError("SEPM0016", "serialize(1, map{'method':'nonsense'})");
        AssertError("SEPM0016", "serialize(1, map{'use-character-maps':map{'ab':'c'}})");
    }

    [TestMethod]

    public void TestParamsDefaultNamespace()
    {
        // Serialization 3.1 section 3.1: the element names of
        // cdata-section-elements are xs:QName values, the method is not affected
        // by the default namespace
        Assert.AreEqual("<a xmlns=\"urn:x\"><b><![CDATA[t]]></b><c>u</c></a>", EvalString("serialize(parse-xml('<a xmlns=\"urn:x\"><b>t</b><c>u</c></a>'), parse-xml('<output:serialization-parameters " +
            "xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\" xmlns=\"urn:x\"><output:method value=\"xml\"/>" +
            "<output:cdata-section-elements value=\"b\"/></output:serialization-parameters>')/*)"));
        Assert.AreEqual("<a><b>t</b></a>", EvalString("serialize(parse-xml('<a><b>t</b></a>'), parse-xml('<output:serialization-parameters " +
            "xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\" xmlns=\"urn:x\">" +
            "<output:cdata-section-elements value=\"b\"/></output:serialization-parameters>')/*)"));
    }

    [TestMethod]

    public void TestDoctypeSystemWithBothQuotes()
    {
        Assert.AreEqual("<!DOCTYPE a SYSTEM 'a\"b'><a/>", EvalString("serialize(parse-xml('<a/>'), map{'doctype-system':'a\"b'})"));
        // Serialization 3.1 section 3: no literal can hold both quote characters
        AssertError("SEPM0016", "serialize(parse-xml('<a/>'), map{'doctype-system':'a\"b''c'})");
    }

    [TestMethod]

    public void TestEscapingRuns()
    {
        // Characters written as they are are appended in runs between the escaped ones: runs at the start, in the middle
        // and at the end, escapes next to each other, non-ASCII and a supplementary character
        Assert.AreEqual("<a x=\"1&amp;2&lt;3&gt;4&#34;5&#9;6&#10;7&#13;8\u00e99\">1&amp;2&lt;3&gt;4\t5\n6&#13;7\u00e98\uD800\uDC009</a>", EvalString("serialize(parse-xml('<a x=\"1&amp;2&lt;3&gt;4&quot;5&#9;6&#10;7&#13;8\u00e99\">1&amp;2&lt;3&gt;4&#9;5&#10;6&#13;7\u00e98\uD800\uDC009</a>'))"));
        Assert.AreEqual("<a x=\"&amp;&amp;\">&lt;&lt;</a><b>plain</b><c x=\"\"/>", EvalString("serialize((parse-xml('<a x=\"&amp;&amp;\">&lt;&lt;</a>'), parse-xml('<b>plain</b>'), parse-xml('<c x=\"\"/>')), map{'item-separator':''})"));
        // HTML: '<' and an ampersand before '{' stay in attribute values, CR stays in text
        Assert.AreEqual("<p title=\"a<b&amp;c&{d}\">x&amp;y&#13;z</p>".Replace("&#13;", "\r"), EvalString("serialize(parse-xml('<p title=\"a&lt;b&amp;c&amp;{d}\">x&amp;y&#13;z</p>'), map{'method':'html'})"));
        // Outside the encoding: references within a run
        Assert.AreEqual("<a x=\"a&#233;b\">a&#233;b</a>", EvalString("serialize(parse-xml('<a x=\"a\u00e9b\">a\u00e9b</a>'), map{'encoding':'us-ascii'})"));
    }

    [TestMethod]

    public void TestCharactersOutsideTheEncoding()
    {
        // Character references in text and attributes
        Assert.AreEqual("<a x=\"&#233;\">&#233;</a>", EvalString("serialize(parse-xml('<a x=\"\u00e9\">\u00e9</a>'), map{'encoding':'us-ascii'})"));
        // No character references in HTML script and style elements
        // (Serialization 3.1 section 7.1)
        AssertError("SERE0008", "serialize(parse-xml('<html><script>\u00e9</script></html>'), map{'encoding':'us-ascii', 'method':'html'})");
        Assert.AreEqual("<html><script>e</script></html>", EvalString("serialize(parse-xml('<html><script>e</script></html>'), map{'encoding':'us-ascii', 'method':'html'})"));
    }

    [TestMethod]

    public void TestDisableOutputEscapingOutsideTheEncoding()
    {
        var doc = XdmParser.Parse("<a>&lt;b/&gt;\u00e9</a>");
        var text = doc.GetChildAtIndex(0).GetChildAtIndex(0);
        text.DisableOutputEscaping = true;
        // XSLT 3.0 section 26.2: the request is ignored for a character the
        // encoding cannot represent
        Assert.AreEqual("<a><b/>&#233;</a>", XdmSerializer.Serialize(XdmSequence.Of(doc), new SerializationParams().SetEncoding("US-ASCII").SetOmitXmlDeclaration(true)));
    }
}
