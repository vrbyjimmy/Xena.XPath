// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// The parameters of fn:serialize as a map and as an element output:serialization-parameters: byte order mark, URI escaping, doctype, media
/// type, html-version, normalization form, the method as a string or QName, character maps; the errors of values the serializer refuses.
/// </summary>
[TestClass]
public sealed class SerializationParamsFormsTest
{
    private const string P = "<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\">";
    private const string Doc = "parse-xml('<html><body><a href=\"č\">x</a></body></html>')";

    [TestMethod]
    [DataRow("serialize(" + Doc + ", map{'method':'html','byte-order-mark':true(),'escape-uri-attributes':false(),'doctype-public':'-//P//EN','doctype-system':'s','media-type':'text/x','normalization-form':'NFC'})", "\uFEFF<!DOCTYPE html PUBLIC \"-//P//EN\" \"s\"><html><body><a href=\"č\">x</a></body></html>")]
    [DataRow("serialize(" + Doc + ", map{'method':'xml','normalization-form':'none'})", "<html><body><a href=\"č\">x</a></body></html>")]
    [DataRow("serialize(" + Doc + ", map{'method':xs:QName('xml')})", "<html><body><a href=\"č\">x</a></body></html>")]
    [DataRow("serialize(" + Doc + ", parse-xml('" + P + "<output:method value=\"html\"/><output:byte-order-mark value=\"no\"/><output:escape-uri-attributes value=\"yes\"/><output:html-version value=\"5.0\"/><output:doctype-public value=\"-//P//EN\"/><output:doctype-system value=\"s\"/><output:media-type value=\"text/html\"/></output:serialization-parameters>')/*)", "<!DOCTYPE html PUBLIC \"-//P//EN\" \"s\"><html><body><a href=\"%C4%8D\">x</a></body></html>")]
    [DataRow("serialize(" + Doc + ", parse-xml('" + P + "<output:use-character-maps><!--c--><output:character-map character=\"x\" map-string=\"y\"/></output:use-character-maps></output:serialization-parameters>')/*)", "<html><body><a href=\"č\">y</a></body></html>")]
    public void TheParametersAreTaken(string expr, string serialized)
    {
        Assert.AreEqual(serialized, XPathTestEval.EvalString(expr), expr);
    }

    [TestMethod]
    [DataRow("serialize(" + Doc + ", map{'method':'xml','normalization-form':'fully-normalized'})", "SESU0011")]
    [DataRow("serialize(" + Doc + ", map{'method':'xml','normalization-form':'NFX'})", "SEPM0016")]
    [DataRow("serialize(" + Doc + ", map{'method':QName('urn:u','u:m')})", "SEPM0016")]
    [DataRow("serialize(" + Doc + ", map{'method':1})", "XPTY0004")]
    [DataRow("serialize(" + Doc + ", parse-xml('" + P + "<output:html-version value=\"x\"/></output:serialization-parameters>')/*)", "SEPM0017")]
    [DataRow("serialize(" + Doc + ", parse-xml('" + P + "<output:method value=\"Q{urn:u}m\"/></output:serialization-parameters>')/*)", "SEPM0016")]
    [DataRow("serialize(" + Doc + ", parse-xml('" + P + "<output:method value=\"Q{\"/></output:serialization-parameters>')/*)", "SEPM0017")]
    [DataRow("serialize(" + Doc + ", parse-xml('" + P + "<output:method value=\"a:b:c\"/></output:serialization-parameters>')/*)", "SEPM0017")]
    [DataRow("serialize(" + Doc + ", parse-xml('" + P + "<output:use-character-maps>text</output:use-character-maps></output:serialization-parameters>')/*)", "SEPM0017")]
    [DataRow("serialize(" + Doc + ", map { 'version': '1.2' })", "SESU0013")]
    [DataRow("serialize(" + Doc + ", map { 'version': '1.1', 'omit-xml-declaration': true(), 'doctype-system': 's' })", "SEPM0009")]
    [DataRow("serialize(" + Doc + ", map { 'omit-xml-declaration': true(), 'standalone': true() })", "SEPM0009")]
    [DataRow("serialize(" + Doc + ", map { 'undeclare-prefixes': true() })", "SEPM0010")]
    public void AParameterRefusedIsAnError(string expr, string code)
    {
        XPathTestEval.AssertError(code, expr);
    }
}
