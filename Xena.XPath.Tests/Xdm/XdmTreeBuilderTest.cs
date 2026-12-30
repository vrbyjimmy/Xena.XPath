// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// The tree builder driven by a host's parser (the SAX events of phoxtrot): the node being built and
/// the entity declarations of the DTD, which unparsed-entity-uri and the like read.
/// </summary>
[TestClass]
public sealed class XdmTreeBuilderTest
{
    [TestMethod]
    public void TheBuilderFollowsTheEventsOfAParser()
    {
        var builder = new XdmTreeBuilder();
        Assert.IsNull(builder.CurrentNode);
        Assert.ThrowsExactly<InvalidOperationException>(() => builder.Document);
        // Declarations before the document are ignored
        builder.EntityDecl("early");
        builder.UnparsedEntityDecl("early", null, "early.gif");

        builder.StartDocument("urn:doc");
        Assert.IsTrue(builder.CurrentNode!.IsDocument);
        builder.EntityDecl("copy");
        builder.EntityDecl("%param");
        builder.EntityDecl(null);
        builder.UnparsedEntityDecl("logo", "-//LOGO", "logo.gif");
        builder.UnparsedEntityDecl("nosystem", null, null);
        builder.UnparsedEntityDecl(null, null, "x.gif");
        builder.StartElement("", "a", "a", []);
        Assert.AreEqual("a", builder.CurrentNode!.Name!.LocalName);
        builder.Characters("text");
        builder.EndElement();
        builder.EndDocument();

        var doc = builder.Document;
        CollectionAssert.AreEqual(new[] { "copy" }, doc.GetAllParsedEntityNames());
        CollectionAssert.AreEqual(new[] { "logo" }, doc.GetAllUnparsedEntityNames());
        CollectionAssert.AreEqual(new[] { "logo.gif", "-//LOGO" }, doc.GetUnparsedEntity("logo"));
        Assert.AreEqual("text", doc.StringValue);
    }
}
