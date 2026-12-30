// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// What each kind of node of the tree refuses: a raw value of a document or an element, entities of anything but a document, children and
/// attributes of a leaf, namespaces of anything but an element; and what an element or a document built by the tree API holds.
/// </summary>
[TestClass]
public sealed class XdmNodeContractTest
{
    [TestMethod]
    public void ALeafHasNoChildrenAttributesNamespacesNorEntities()
    {
        foreach (var leaf in new[] { IXdmNode.CreateText("t"), IXdmNode.CreateComment("c"), IXdmNode.CreateProcessingInstruction("p", "d"), IXdmNode.CreateNamespace("p", "urn:p"), IXdmNode.CreateAttribute(new XdmQName("a"), "v") })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => leaf.GetChildAtIndex(0), leaf.Kind.ToString());
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => leaf.GetAttributeAtIndex(0), leaf.Kind.ToString());
            Assert.IsNull(leaf.GetAttribute(null, "a"));
            Assert.ThrowsExactly<InvalidOperationException>(() => leaf.DeclareNamespace("p", "urn:p"));
            Assert.ThrowsExactly<InvalidOperationException>(() => leaf.DeclareSharedNamespaces(new OrderedDictionary<string, string>()));
            Assert.ThrowsExactly<InvalidOperationException>(() => leaf.AddParsedEntityName("e"));
            Assert.IsNull(leaf.GetUnparsedEntity("e"));
            Assert.AreEqual(0, leaf.GetAllParsedEntityNames().Count);
            Assert.AreEqual(0, leaf.GetAllUnparsedEntityNames().Count);
            Assert.ThrowsExactly<ArgumentException>(() => leaf.RemoveChild(IXdmNode.CreateText("x")));
            Assert.IsNull(leaf.OwnerDocument, "A node of no document.");
        }
    }

    [TestMethod]
    public void ADocumentOrAnElementHasNoRawValue()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => IXdmNode.CreateDocument().SetValue("v"));
        Assert.ThrowsExactly<InvalidOperationException>(() => IXdmNode.CreateElement(new XdmQName("e")).SetValue("v"));
        Assert.IsNull(IXdmNode.CreateElement(new XdmQName("e")).Value);
    }

    [TestMethod]
    public void AnElementTakesAttributesChildrenAndNamespacesAndItsDocumentKeepsEntities()
    {
        var document = IXdmNode.CreateDocument();
        var element = IXdmNode.CreateElement(new XdmQName("e"), 3, 7);
        var child = IXdmNode.CreateText("t", 4, 1);

        document.AppendChild(element);
        element.AddAttributes([IXdmNode.CreateAttribute(new XdmQName("a"), "1"), IXdmNode.CreateAttribute(new XdmQName("urn:b", "b", "p"), "2")]);
        element.DeclareNamespace("p", "urn:b");
        element.AppendChild(child);
        document.AddParsedEntityName("ent");
        document.AddUnparsedEntity("pic", "pic.gif", "-//P//EN");
        document.AssignDocumentOrder();

        Assert.AreEqual("1", element.GetAttribute(null, "a")!.Value);
        Assert.AreEqual("2", element.GetAttribute("urn:b", "b")!.Value);
        Assert.AreEqual("2", element.GetAttributeAtIndex(1).Value);
        Assert.AreSame(child, element.GetChildAtIndex(0));
        Assert.AreSame(document, child.OwnerDocument);
        Assert.AreEqual(3, element.Line);
        Assert.AreEqual(7, element.Column);
        Assert.AreEqual("urn:b", element.LookupNamespaceUri("p"));
        CollectionAssert.AreEqual(new[] { "ent" }, document.GetAllParsedEntityNames());
        CollectionAssert.AreEqual(new[] { "pic" }, document.GetAllUnparsedEntityNames());
        CollectionAssert.AreEqual(new[] { "pic.gif", "-//P//EN" }, document.GetUnparsedEntity("pic"));

        element.RemoveChild(child);
        Assert.AreEqual(0, element.ChildCount);
        child.SetLocation(9, 9);
        Assert.AreEqual(9, child.Line);
    }
}
