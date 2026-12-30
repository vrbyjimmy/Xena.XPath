// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Xdm;

using static Xena.XPath.Tests.Conformance.JUnitAssert;

namespace Xena.XPath.Tests.Conformance;

/// <summary>Test class for classes QT3XmlCompare and QT3XmlSerializer.</summary>
[TestClass]
public sealed class QT3XmlCompareTest
{
    [TestMethod]
    public void TestEqual()
    {
        AssertTrue(QT3XmlCompare.IsXmlEqual("<a/>", "<a></a>", false));
        AssertTrue(QT3XmlCompare.IsXmlEqual("<?xml version=\"1.0\"?>\n<a/>", "<a/>", false));
        // Attributes are a set
        AssertTrue(QT3XmlCompare.IsXmlEqual("<a x='1' y='2'/>", "<a y=\"2\" x=\"1\"/>", false));
        // Fragments and top-level text
        AssertTrue(QT3XmlCompare.IsXmlEqual("<a/><b/>text", "<a/><b/>text", false));
        AssertTrue(QT3XmlCompare.IsXmlEqual("plain", "plain", false));
        AssertTrue(QT3XmlCompare.IsXmlEqual("<a><!--c--><?pi data?></a>", "<a><!--c--><?pi data?></a>", false));
        // Namespace declarations are not compared, only the names
        AssertTrue(QT3XmlCompare.IsXmlEqual("<a xmlns:p='urn:p'/>", "<a/>", false));
    }

    [TestMethod]
    public void TestNotEqual()
    {
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a/>", "<b/>", false));
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a x='1'/>", "<a x='2'/>", false));
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a x='1'/>", "<a x='1' y='1'/>", false));
        // Whitespace-only text is significant
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a> <b/></a>", "<a><b/></a>", false));
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a><!--c--></a>", "<a><!--d--></a>", false));
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a><?p x?></a>", "<a><?q x?></a>", false));
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a>", "<a/>", false));
        // Namespace URI matters
        AssertFalse(QT3XmlCompare.IsXmlEqual("<a xmlns='urn:x'/>", "<a/>", true));
    }

    [TestMethod]
    public void TestPrefixes()
    {
        var left = "<p:a xmlns:p='urn:x' p:at='1'/>";
        var right = "<q:a xmlns:q='urn:x' q:at='1'/>";
        AssertFalse(QT3XmlCompare.IsXmlEqual(left, right, false));
        AssertTrue(QT3XmlCompare.IsXmlEqual(left, right, true));
    }

    [TestMethod]
    public void TestDeepTreeIsIterative()
    {
        var depth = 5_000;
        var sb = new StringBuilder();
        for (var i = 0; i < depth; ++i)
            sb.Append("<e>");
        for (var i = 0; i < depth; ++i)
            sb.Append("</e>");
        var s = sb.ToString();
        AssertTrue(QT3XmlCompare.IsXmlEqual(s, s, false));
        var doc = QT3XmlCompare.ParseFragment(s);
        AssertNotNull(doc);
        AssertEquals("<_x_>" + s.Replace("<e></e>", "<e/>") + "</_x_>", QT3XmlSerializer.Serialize(doc!));
    }

    [TestMethod]
    public void TestParseFragment()
    {
        AssertNull(QT3XmlCompare.ParseFragment("<a"));
        var doc = QT3XmlCompare.ParseFragment("<a x='&lt;'>t&amp;</a>");
        AssertNotNull(doc);
        AssertEquals("<_x_><a x=\"&lt;\">t&amp;</a></_x_>", QT3XmlSerializer.Serialize(doc!));
    }
}
