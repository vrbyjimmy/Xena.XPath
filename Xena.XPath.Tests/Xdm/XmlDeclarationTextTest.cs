// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of the tests of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// The XML declaration as <see cref="XdmParser"/> reads it (phoxtrot XmlDeclaration): a version 1.x is read as 1.0, a version of
/// another form and an encoding name that is no EncName are refused, and the line and column of the nodes stay as in the document.
/// </summary>
[TestClass]
public sealed class XmlDeclarationTextTest
{
    private static readonly string[] Taken =
    [
        "",
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>",
        "<?xml\n version = '1.0'\tencoding = 'utf-8' standalone = 'no' ?>\n",
        "<?xml version=\"1.2\"?>",
        "<?xml version='1.10' standalone='yes'?>",
        "<?xml version=\"1.1\"?>",
        "<?xml version=\"1.999\" encoding='UTF-8'?>",
    ];

    private static readonly string[] Refused =
    [
        "<?xml version=\"1.0\" encoding=\"\"?>",
        "<?xml version=\"1.0\" encoding=\" UTF-8\"?>",
        "<?xml version=\"1.0\" encoding=\"8bit\"?>",
        "<?xml version=\"2.0\"?>",
        "<?xml version=\"1.\"?>",
    ];

    [TestMethod]
    public void TextsAreTakenOrRefused()
    {
        foreach (var decl in Taken)
        {
            Assert.AreEqual("x", XdmParser.Parse(decl + "<a>x</a>").GetChildAtIndex(0).StringValue, decl);
        }

        foreach (var decl in Refused)
        {
            Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse(decl + "<a>x</a>"), decl);
        }
    }

    [TestMethod]
    public void StreamsAreTakenOrRefused()
    {
        foreach (var encoding in new Encoding[] { new UTF8Encoding(true), new UTF8Encoding(false), Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            foreach (var decl in Taken)
            {
                var text = decl.Replace("UTF-8", encoding is UTF8Encoding ? "UTF-8" : "UTF-16", StringComparison.Ordinal)
                    .Replace("utf-8", encoding is UTF8Encoding ? "utf-8" : "utf-16", StringComparison.Ordinal);
                using var stream = new MemoryStream([.. encoding.GetPreamble(), .. encoding.GetBytes(text + "<a>x</a>")]);
                Assert.AreEqual("x", XdmParser.Parse(stream).GetChildAtIndex(0).StringValue, encoding.WebName + " " + decl);
            }

            foreach (var decl in Refused)
            {
                using var stream = new MemoryStream([.. encoding.GetPreamble(), .. encoding.GetBytes(decl + "<a>x</a>")]);
                Assert.ThrowsExactly<XmlException>(() => XdmParser.Parse(stream), encoding.WebName + " " + decl);
            }
        }
    }

    [TestMethod]
    public void LinesAndColumnsStay()
    {
        // 1.234' is written over as 1.0' and two spaces
        const string Body = "\n  <a b='1'/>";
        var read = XdmParser.Parse("<?xml version='1.234'?>" + Body, true).GetChildAtIndex(0);
        var same = XdmParser.Parse("<?xml version='1.0'  ?>" + Body, true).GetChildAtIndex(0);
        Assert.AreEqual(2, read.Line);
        Assert.AreEqual(same.Column, read.Column);
        Assert.AreEqual(same.GetAttributeAtIndex(0).Column, read.GetAttributeAtIndex(0).Column);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<?xml version='1.234'?><a b='1'/>"));
        using var sameStream = new MemoryStream(Encoding.UTF8.GetBytes("<?xml version='1.0'  ?><a b='1'/>"));
        Assert.AreEqual(
            XdmParser.Parse(sameStream, true).GetChildAtIndex(0).GetAttributeAtIndex(0).Column,
            XdmParser.Parse(stream, true).GetChildAtIndex(0).GetAttributeAtIndex(0).Column);
    }
}
