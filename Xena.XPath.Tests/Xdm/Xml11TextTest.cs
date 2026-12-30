// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// Which texts <see cref="Xml11Text"/> takes for an XML 1.1 document (the declaration after a byte order mark, quotes, spaces, an
/// encoding of a name XML allows) and which references of characters it turns into placeholders.
/// </summary>
[TestClass]
public sealed class Xml11TextTest
{
    [TestMethod]
    [DataRow("<?xml version=\"1.1\"?><a/>", true)]
    [DataRow("\uFEFF<?xml version='1.1' encoding='UTF-8'?><a/>", true)]
    [DataRow("<?xml  version = \"1.1\"   encoding = \"windows-1250\" ?><a/>", true)]
    [DataRow("<?xml version=\"1.1\" encoding=\"9bad\"?><a/>", true)]
    [DataRow("<?xml version=\"1.1\" standalone=\"yes\"?><a/>", true)]
    [DataRow("<?xml version=\"1.0\"?><a/>", false)]
    [DataRow("<?xml version=\"1.10\"?><a/>", false)]
    [DataRow("<?xml version=\"2.0\"?><a/>", false)]
    [DataRow("<?xml version=\"1.1'?><a/>", true)]
    [DataRow("<?xml version=1.1?><a/>", false)]
    [DataRow("<?xmlversion=\"1.1\"?><a/>", false)]
    [DataRow(" <?xml version=\"1.1\"?><a/>", false)]
    [DataRow("<a/><?xml version=\"1.1\"?>", false)]
    [DataRow("<a/>", false)]
    [DataRow("", false)]
    public void TheDeclarationOfXml11IsFound(string xml, bool xml11)
    {
        Assert.AreEqual(xml11, Xml11Text.IsXml11(xml), xml);
    }

    [TestMethod]
    [DataRow("<a>&#1;</a>", "<a>\uE001</a>")]
    [DataRow("<a>&#x1f;&#X1F;</a>", "<a>\uE01F&#X1F;</a>")]
    [DataRow("<a>&#9;&#10;&#13;&#x20;&#0;&#32;</a>", "<a>&#9;&#10;&#13;&#x20;&#0;&#32;</a>")]
    [DataRow("<a>&#99999999999;&#x123456789;&#xG;&#;&#1</a>", "<a>&#99999999999;&#x123456789;&#xG;&#;&#1</a>")]
    [DataRow("<a>&amp;#1;&lt;</a>", "<a>&amp;#1;&lt;</a>")]
    [DataRow("<!--&#1;--><?p &#1;?><a><![CDATA[&#1;]]>&#2;</a>", "<!--&#1;--><?p &#1;?><a><![CDATA[&#1;]]>\uE002</a>")]
    [DataRow("<a>&#1;<!--&#1;", "<a>\uE001<!--&#1;")]
    public void TheReferencesOfControlCharactersBecomePlaceholders(string body, string read)
    {
        var text = Xml11Text.ToXml10("<?xml version=\"1.1\"?>" + body, out var placeholders);

        Assert.AreEqual('\uE000', placeholders);
        Assert.AreEqual("<?xml version=\"1.0\"?>" + read, text);
    }

    [TestMethod]
    public void ThePlaceholdersAreCharactersTheDocumentDoesNotHold()
    {
        var text = Xml11Text.ToXml10("<?xml version=\"1.1\"?><a>\uE005&#2;</a>", out var placeholders);

        Assert.AreEqual('\uE020', placeholders);
        Assert.AreEqual("<?xml version=\"1.0\"?><a>\uE005\uE022</a>", text);
        Assert.AreEqual("\uE005\u0002", Xml11Text.Restore("\uE005\uE022", placeholders));
    }

    [TestMethod]
    public void ADocumentOfTheWholePrivateUseAreaIsRefused()
    {
        var sb = new StringBuilder("<?xml version=\"1.1\"?><a>");
        for (var c = '\uE000'; c < '\uF8E0'; c = (char)(c + 32))
        {
            sb.Append(c);
        }

        Assert.ThrowsExactly<XmlException>(() => Xml11Text.ToXml10(sb.Append("</a>").ToString(), out _));
    }

    [TestMethod]
    public void AStreamOfAnUnknownEncodingIsRefused()
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes("<?xml version=\"1.1\" encoding=\"no-such-encoding\"?><a/>"));

        Assert.ThrowsExactly<XmlException>(() => Xml11Text.ReadXml11(stream, out _));
    }

    [TestMethod]
    public void AStreamOfXml10IsLeftToBeReadAgain()
    {
        var xml = Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><a/>");
        using var stream = new MemoryStream(xml);

        Assert.IsNull(Xml11Text.ReadXml11(stream, out var bytes));
        CollectionAssert.AreEqual(xml, bytes);
    }
}
