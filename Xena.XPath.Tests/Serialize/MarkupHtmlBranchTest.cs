// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Serialize;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// Test of the markup output of the html and xhtml methods of HTML5 (prefixes of the HTML namespaces
/// normalised, the doctype, formatted elements kept unindented, the Content-Type meta element) and of
/// the errors of a character no XML version allows in an attribute.
/// </summary>
[TestClass]
public sealed class MarkupHtmlBranchTest
{
    private const string Xhtml = "http://www.w3.org/1999/xhtml";

    private static string Serialize(string xml, SerializationParams @params)
    {
        return XdmSerializer.Serialize(XdmSequence.Of(XdmParser.Parse(xml)), @params);
    }

    private static SerializationParams Html5(string method)
    {
        return new SerializationParams().SetMethod(method).SetHtmlVersion(BigDecimal.ValueOf(5)).SetOmitXmlDeclaration(true);
    }

    [TestMethod]
    public void TestPrefixedXhtmlNormalised()
    {
        var text = Serialize("<h:html xmlns:h='" + Xhtml + "'><h:body><h:p>x</h:p></h:body></h:html>", Html5(SerializationParams.MethodXhtml).SetIncludeContentType(false));
        Assert.IsTrue(text.Contains("<html xmlns=\"" + Xhtml + "\"><body><p>x</p></body></html>"), text);
        Assert.IsFalse(text.Contains("h:"), text);
        Assert.IsTrue(text.StartsWith("<!DOCTYPE html>", StringComparison.Ordinal), text);
    }

    [TestMethod]
    public void TestFormattedElementNotIndented()
    {
        var text = Serialize("<html xmlns='" + Xhtml + "'><body><pre><b>x</b><i>y</i></pre><div><b>x</b></div></body></html>",
            Html5(SerializationParams.MethodXhtml).SetIndent(true).SetIncludeContentType(false));
        Assert.IsTrue(text.Contains("<pre><b>x</b><i>y</i></pre>"), text);
        Assert.IsTrue(text.Contains("\n  <body>\n    <pre>"), text);
    }

    [TestMethod]
    public void TestOtherMetaKept()
    {
        var text = Serialize("<html><head><meta name='a' content='b'/><title>t</title></head></html>", Html5(SerializationParams.MethodHtml));
        Assert.IsTrue(text.Contains("<meta name=\"a\" content=\"b\">"), text);
        Assert.IsTrue(text.Contains("charset="), text);
    }

    [TestMethod]
    public void TestXmlPrefixDeclarationLeftOut()
    {
        var @params = new SerializationParams().SetMethod(SerializationParams.MethodXml).SetOmitXmlDeclaration(true);
        Assert.AreEqual("<r><a>x</a></r>", Serialize("<r><a xmlns:xml='http://www.w3.org/XML/1998/namespace'>x</a></r>", @params));
    }

    [TestMethod]
    public void TestInvalidCharacterInAttribute()
    {
        var element = IXdmNode.CreateElement(new XdmQName("r"));
        element.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("a"), "x\uFFFEy"));
        var @params = new SerializationParams().SetMethod(SerializationParams.MethodXml).SetOmitXmlDeclaration(true);
        try
        {
            XdmSerializer.Serialize(XdmSequence.Of(element), @params);
            Assert.Fail("A non-character must be refused");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("SERE0006", ex.Code);
        }
    }
}
