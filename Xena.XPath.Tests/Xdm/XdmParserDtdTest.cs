// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// What <see cref="XdmParser"/> takes from the DTD that XmlReader does not report: unparsed entities, the declarations of the external
/// subset, element content whitespace and the base URIs of nodes of external entities.
/// </summary>
[TestClass]
public sealed class XdmParserDtdTest
{
    private string dir = string.Empty;

    [TestInitialize]
    public void CreateFiles()
    {
        this.dir = Path.Combine(Path.GetTempPath(), "xena-dtd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(this.dir, "sub"));
        File.WriteAllText(Path.Combine(this.dir, "ext.dtd"), """
            <!-- <!ENTITY commented SYSTEM "no.gif" NDATA gif> -->
            <!NOTATION gif SYSTEM "viewer">
            <!ENTITY pic SYSTEM "images\first.gif" NDATA gif>
            <!ENTITY pic SYSTEM "second.gif" NDATA gif>
            <!ENTITY other PUBLIC "-//Pub//EN" "../other.gif" NDATA gif>
            <!ENTITY part SYSTEM "sub/part.xml">
            <!ELEMENT r (e*, p?)>
            <!ELEMENT e EMPTY>
            <!ELEMENT p (#PCDATA)>
            <!ATTLIST e key ID #IMPLIED ref IDREF #IMPLIED>
            """);
        File.WriteAllText(Path.Combine(this.dir, "sub", "part.xml"), "<e key='in-part'/><?pi in part?>");
        File.WriteAllText(Path.Combine(this.dir, "doc.xml"), """
            <!DOCTYPE r SYSTEM "ext.dtd" [<!ATTLIST e ref ID #IMPLIED>]>
            <r>
              <e key="k1" ref="k2"/>
              &part;
              <p> </p>
            </r>
            """);
    }

    [TestCleanup]
    public void DeleteFiles() => Directory.Delete(this.dir, true);

    private IXdmNode ParseWithResolver()
    {
        var path = Path.Combine(this.dir, "doc.xml");
        var resolver = new XmlUrlResolver();
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = resolver });
        return XdmParser.Parse(reader, false, new Uri(path).AbsoluteUri, resolver);
    }

    [TestMethod]
    public void UnparsedEntitiesOfTheExternalSubsetAreResolvedAgainstIt()
    {
        var doc = this.ParseWithResolver();
        var dirUri = new Uri(this.dir + "/").AbsoluteUri;

        // the first declaration is binding; the system identifier stays as written, only made absolute
        var pic = doc.GetUnparsedEntity("pic")!;
        Assert.AreEqual(dirUri + "images\\first.gif", pic[0]);
        Assert.IsNull(pic[1]);
        var other = doc.GetUnparsedEntity("other")!;
        Assert.AreEqual("-//Pub//EN", other[1]);
        Assert.EndsWith("/other.gif", other[0]!);
        Assert.IsNull(doc.GetUnparsedEntity("commented"));
        Assert.IsNull(doc.GetUnparsedEntity("part"));
    }

    [TestMethod]
    public void IdTypesOfTheExternalSubsetCountAfterThoseOfTheInternalOne()
    {
        var doc = this.ParseWithResolver();
        var r = doc.GetChildAtIndex(0);
        var e = r.GetChildAtIndex(0);
        Assert.AreEqual(XdmIdKind.Id, e.GetAttribute(null, "key")!.IdKind);

        // declared ID in the internal subset first, IDREF in the external one
        Assert.AreEqual(XdmIdKind.Id, e.GetAttribute(null, "ref")!.IdKind);
    }

    [TestMethod]
    public void WhitespaceOfElementContentIsNoTextNode()
    {
        var doc = this.ParseWithResolver();
        var r = doc.GetChildAtIndex(0);
        var kinds = new List<XdmNodeKind>();
        for (var i = 0; i < r.ChildCount; i++)
        {
            kinds.Add(r.GetChildAtIndex(i).Kind);
        }

        // e, the e and the processing instruction of the entity, p: no whitespace text between them
        CollectionAssert.AreEqual(new[] { XdmNodeKind.Element, XdmNodeKind.Element, XdmNodeKind.ProcessingInstruction, XdmNodeKind.Element }, kinds);

        // mixed content keeps its whitespace
        Assert.AreEqual(" ", r.GetChildAtIndex(3).StringValue);
    }

    [TestMethod]
    public void NodesOfAnExternalEntityHaveItsBaseUri()
    {
        var doc = this.ParseWithResolver();
        var r = doc.GetChildAtIndex(0);
        var partUri = new Uri(Path.Combine(this.dir, "sub", "part.xml")).AbsoluteUri;
        // a node of the document entity sets no base URI of its own
        Assert.IsNull(r.BaseUri);
        Assert.IsNull(r.GetChildAtIndex(0).BaseUri);
        Assert.AreEqual(partUri, r.GetChildAtIndex(1).BaseUri);
        Assert.AreEqual(partUri, r.GetChildAtIndex(2).BaseUri);
        Assert.IsNull(r.GetChildAtIndex(3).BaseUri);
    }

    [TestMethod]
    public void WithoutAResolverOnlyTheInternalSubsetIsRead()
    {
        var doc = XdmParser.Parse("""
            <!DOCTYPE r SYSTEM "missing.dtd" [
              <!NOTATION gif SYSTEM "viewer">
              <!ENTITY pic SYSTEM "pic.gif" NDATA gif>
              <!ENTITY % pe "x">
              <!ELEMENT r (a)>
            ]>
            <r>
              <a/>
            </r>
            """, false, "http://example.com/dir/doc.xml");
        Assert.AreEqual("http://example.com/dir/pic.gif", doc.GetUnparsedEntity("pic")![0]);
        Assert.AreEqual(1, doc.GetChildAtIndex(0).ChildCount);
    }
    private IXdmNode ParseFile(string name, string text, string? dtd = null, Encoding? dtdEncoding = null)
    {
        if (dtd != null)
        {
            File.WriteAllText(Path.Combine(this.dir, name + ".dtd"), dtd, dtdEncoding ?? new UTF8Encoding(false));
        }

        var path = Path.Combine(this.dir, name + ".xml");
        File.WriteAllText(path, text);
        var resolver = new XmlUrlResolver();
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = resolver });
        return XdmParser.Parse(reader, false, new Uri(path).AbsoluteUri, resolver);
    }

    [TestMethod]
    public void AParsedEntityBindsItsNameToo()
    {
        var doc = this.ParseFile("parsed", "<!DOCTYPE r SYSTEM 'parsed.dtd' [<!ENTITY pic 'text'><!ENTITY pic2 SYSTEM 'sub/part.xml'>]><r/>", """
            <!NOTATION gif SYSTEM "viewer">
            <!ENTITY pic SYSTEM "x.gif" NDATA gif>
            <!ENTITY pic2 SYSTEM "y.gif" NDATA gif>
            <!ENTITY pic3 SYSTEM "z.gif" NDATA gif>
            """);
        Assert.IsNull(doc.GetUnparsedEntity("pic"));
        Assert.IsNull(doc.GetUnparsedEntity("pic2"));
        Assert.IsNotNull(doc.GetUnparsedEntity("pic3"));
    }

    [TestMethod]
    public void DeclarationsOfIgnoredSectionsAndLiteralsAreNotTaken()
    {
        var doc = this.ParseFile("sections", "<!DOCTYPE p SYSTEM 'sections.dtd'><p> <e k='a'/> <q> <e/> </q></p>", """
            <!ENTITY % maybe "INCLUDE">
            <!NOTATION gif SYSTEM "viewer">
            <![IGNORE[ <!ELEMENT p (e)> <!ENTITY u SYSTEM 'ign.gif' NDATA gif> <![INCLUDE[ <!ATTLIST e k ID #IMPLIED> ]]> ]]>
            <!ENTITY % x '<!ELEMENT p (e)*>'>
            <![%maybe;[ <!ELEMENT q (e)*> <!ENTITY v SYSTEM 'maybe.gif' NDATA gif> ]]>
            <![INCLUDE[ <!ENTITY w SYSTEM 'w.gif' NDATA gif> ]]>
            <!ELEMENT p (#PCDATA|e|q)*>
            <!ELEMENT e EMPTY>
            <!ATTLIST e k CDATA #IMPLIED>
            """);
        var p = doc.GetChildAtIndex(0);

        // p has mixed content and q is unknown (a section that may be ignored): both keep their whitespace
        Assert.AreEqual(4, p.ChildCount);
        Assert.AreEqual(3, p.GetChildAtIndex(3).ChildCount);
        Assert.AreEqual(XdmIdKind.None, p.GetChildAtIndex(1).GetAttribute(null, "k")!.IdKind);
        Assert.IsNull(doc.GetUnparsedEntity("u"));
        Assert.IsNull(doc.GetUnparsedEntity("v"));
        Assert.IsNotNull(doc.GetUnparsedEntity("w"));
    }

    [TestMethod]
    public void TheExternalSubsetIsReadInItsEncoding()
    {
        var doc = this.ParseFile("latin", "<!DOCTYPE r SYSTEM 'latin.dtd'><r/>", "<?xml version='1.0' encoding='ISO-8859-1'?>\n<!NOTATION gif SYSTEM 'v'>\n<!ENTITY pic SYSTEM 'caf\u00E9.gif' NDATA gif>\n", Encoding.Latin1);
        Assert.EndsWith("/caf\u00E9.gif", doc.GetUnparsedEntity("pic")![0]!);
    }

    [TestMethod]
    public void NodesOfAnExternalEntityOfAnXml11DocumentHaveItsBaseUri()
    {
        var path = Path.Combine(this.dir, "doc11.xml");
        File.WriteAllText(path, "<?xml version='1.1'?><!DOCTYPE r [<!ENTITY part SYSTEM 'sub/part.xml'>]><r>&part;</r>");
        var resolver = new XmlUrlResolver();
        var doc = XdmParser.Parse(File.ReadAllText(path), false, new Uri(path).AbsoluteUri, resolver);
        var r = doc.GetChildAtIndex(0);
        Assert.AreEqual(new Uri(Path.Combine(this.dir, "sub", "part.xml")).AbsoluteUri, r.GetChildAtIndex(0).BaseUri);
    }
}
