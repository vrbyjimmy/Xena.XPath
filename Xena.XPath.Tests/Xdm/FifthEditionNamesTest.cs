// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of the tests of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>Names of XML 1.0 fifth edition that the reader of System.Xml (fourth edition) refuses, as <c>ĳ</c> (U+0133).</summary>
[TestClass]
public sealed class FifthEditionNamesTest
{
    private const string Doc = "<?xml version=\"1.0\"?>\n<Dĳkstra vrĳtag=\"ĳs\" xmlns:ĳ=\"urn:ĳ\"><ĳ:x ĳ:a=\"1\">vrĳ 一</ĳ:x><!--ĳ--><?pĳ ĳ?></Dĳkstra>";

    [TestMethod]
    public void NamesOfTheFifthEditionAreRead()
    {
        AssertDocument(XdmParser.Parse(Doc, true));
    }

    [TestMethod]
    public void NamesOfTheFifthEditionAreReadOfAStream()
    {
        AssertDocument(XdmParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Doc)), true));
        var latin2 = Doc.Replace("version=\"1.0\"", "version=\"1.0\" encoding=\"UTF-16\"", StringComparison.Ordinal);
        AssertDocument(XdmParser.Parse(new MemoryStream(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(latin2)).ToArray()), true));
    }

    [TestMethod]
    public void NamesOfTheFifthEditionAreReadInXml11()
    {
        AssertDocument(XdmParser.Parse(Doc.Replace("1.0", "1.1", StringComparison.Ordinal), true));
    }

    [TestMethod]
    public void OtherErrorsStayErrors()
    {
        Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse("<Dĳkstra><a></Dĳkstra>"));
        Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes("<a><b></a>"))));
    }

    private static void AssertDocument(IXdmNode document)
    {
        var root = document.GetAllChildren().Single();
        Assert.AreEqual("Dĳkstra", root.Name!.LocalName);
        var attribute = root.GetAllAttributes().Single();
        Assert.AreEqual("vrĳtag", attribute.Name!.LocalName);
        Assert.AreEqual("ĳs", attribute.StringValue);
        var x = root.GetChildAtIndex(0);
        Assert.AreEqual("urn:ĳ", x.Name!.NamespaceUri);
        Assert.AreEqual("ĳ", x.Name.Prefix);
        Assert.AreEqual("urn:ĳ", x.GetAllAttributes().Single().Name!.NamespaceUri);
        Assert.AreEqual("vrĳ 一", x.StringValue);
        Assert.AreEqual("ĳ", root.GetChildAtIndex(1).StringValue);
        Assert.AreEqual("pĳ", root.GetChildAtIndex(2).Name!.LocalName);
        Assert.AreEqual("ĳ", root.GetChildAtIndex(2).StringValue);

        // one character stands for one: the lines and columns are those of the same document with names of the fourth edition
        var fourth = XdmParser.Parse(Doc.Replace('ĳ', 'y'), true).GetChildAtIndex(0);
        Assert.AreEqual(fourth.Line, root.Line);
        Assert.AreEqual(fourth.GetChildAtIndex(0).Line, x.Line);
        Assert.AreEqual(fourth.GetChildAtIndex(0).Column, x.Column);
        Assert.AreNotEqual(0, x.Column);
    }
}
