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
        // the error of the text as written, not of the substitutes
        var ex = Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse("<Dĳkstra><a></Dĳkstra>"));
        Assert.Contains("ĳ", ex.Message);
        Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes("<a><b></a>"))));
        ex = Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes("<Dĳkstra><a></Dĳkstra>"))));
        Assert.Contains("ĳ", ex.Message);
    }

    [TestMethod]
    public void CharacterReferencesOfIdeographsStay()
    {
        var document = XdmParser.Parse("<a ĳ=\"&#19968;\">&#x4E00;&#x4e01;</a>");

        Assert.AreEqual("一丁", document.GetChildAtIndex(0).StringValue);
        Assert.AreEqual("一", document.GetChildAtIndex(0).GetAllAttributes().Single().StringValue);
    }

    [TestMethod]
    public void CharactersOnlyTheFifthEditionAllowsFirstAreRead()
    {
        // U+0660 (Arabic-Indic digit zero) and U+0E31 may follow in a name of the fourth edition, not start one
        Assert.AreEqual("\u0660a", XdmParser.Parse("<\u0660a/>").GetChildAtIndex(0).Name!.LocalName);
        Assert.AreEqual("\u0E31a", XdmParser.Parse("<\u0E31a \u0660=\"1\"/>").GetChildAtIndex(0).Name!.LocalName);
    }

    [TestMethod]
    public void AnUtf16StreamWithoutByteOrderMarkIsRead()
    {
        var bytes = Encoding.BigEndianUnicode.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-16\"?><ĳ/>");

        Assert.AreEqual("ĳ", XdmParser.Parse(new MemoryStream(bytes)).GetChildAtIndex(0).Name!.LocalName);
        Assert.AreEqual("ĳ", XdmParser.Parse(new MemoryStream(Encoding.Unicode.GetBytes("<ĳ>x</ĳ>"))).GetChildAtIndex(0).Name!.LocalName);
    }

    [TestMethod]
    public void AReferenceWrittenInTwoStepsIsNoSubstitute()
    {
        // the entity's replacement text forms the reference of the first ideograph, which the text does not show: no retry
        Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse("<!DOCTYPE a [<!ENTITY e '&#38;#x4E00;'>]><a ĳ='1'>&e;</a>"));
    }

    [TestMethod]
    public void NotWithAResolver()
    {
        // what a resolver loads is not substituted: the name stays refused
        Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse("<ĳ/>", false, null, new XmlUrlResolver()));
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
