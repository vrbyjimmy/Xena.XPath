// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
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
}
