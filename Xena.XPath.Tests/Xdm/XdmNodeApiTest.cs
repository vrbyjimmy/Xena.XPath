// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// Test of the node API of the tree: locations, ID kinds, adding attributes and the numbering of
/// the document order.
/// </summary>
[TestClass]
public sealed class XdmNodeApiTest
{
    [TestMethod]
    public void TestLocations()
    {
        var doc = XdmParser.Parse("<r>\n  <?pi d?><!--c--><a x='1'/></r>", true);
        var r = doc.GetChildAtIndex(0);
        var pi = r.GetChildAtIndex(1);
        Assert.AreEqual(XdmNodeKind.ProcessingInstruction, pi.Kind);
        Assert.AreEqual(2, pi.Line);
        Assert.IsTrue(pi.Column > 0);
        pi.SetLocation(5, 6);
        Assert.AreEqual(5, pi.Line);
        Assert.AreEqual(6, pi.Column);
        var element = IXdmNode.CreateElement(new XdmQName("e"), 3, 4);
        Assert.AreEqual(4, element.Column);
        element.SetLocation(7, 8);
        Assert.AreEqual(7, element.Line);
        Assert.AreEqual(8, element.Column);
        // A node without a location, and a parentless attribute with its own
        Assert.AreEqual(0, IXdmNode.CreateComment("c").Column);
        Assert.AreEqual(9, IXdmNode.CreateAttribute(new XdmQName("x"), "1", 2, 9).Column);
        Assert.AreEqual(0, IXdmNode.CreateText("t").Column);
    }

    [TestMethod]
    public void TestIdKinds()
    {
        var text = IXdmNode.CreateText("t");
        Assert.AreEqual(XdmIdKind.None, text.IdKind);
        text.IdKind = XdmIdKind.None;
        Assert.ThrowsExactly<InvalidOperationException>(() => text.IdKind = XdmIdKind.Id);
        var element = IXdmNode.CreateElement(new XdmQName("e"));
        element.IdKind = XdmIdKind.Id;
        Assert.AreEqual(XdmIdKind.Id, element.IdKind);
    }

    [TestMethod]
    public void TestAddAttributes()
    {
        var element = IXdmNode.CreateElement(new XdmQName("e"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => element.GetAttributeAtIndex(0));
        element.AddAttributes([]);
        Assert.AreEqual(0, element.AttributeCount);
        element.AddAttributes([IXdmNode.CreateAttribute(new XdmQName("a"), "1"), IXdmNode.CreateAttribute(new XdmQName("b"), "2")]);
        element.AddAttributes([IXdmNode.CreateAttribute(new XdmQName("c"), "3")]);
        Assert.AreEqual(3, element.AttributeCount);
        Assert.AreEqual("c", element.GetAttributeAtIndex(2).Name!.LocalName);
        Assert.AreEqual("2", element.GetAttribute(null, "b")!.StringValue);
        // Only attributes without a parent, all checked before any is added
        var owned = element.GetAttributeAtIndex(0);
        var other = IXdmNode.CreateElement(new XdmQName("o"));
        Assert.ThrowsExactly<ArgumentException>(() => other.AddAttribute(IXdmNode.CreateText("t")));
        Assert.ThrowsExactly<ArgumentException>(() => other.AddAttribute(owned));
        Assert.ThrowsExactly<ArgumentException>(() => other.AddAttributes([IXdmNode.CreateAttribute(new XdmQName("a"), "1"), IXdmNode.CreateText("t")]));
        Assert.ThrowsExactly<ArgumentException>(() => other.AddAttributes([owned]));
        Assert.AreEqual(0, other.AttributeCount);
        // A node of another kind takes attributes one by one and refuses them
        var document = IXdmNode.CreateDocument();
        document.AddAttributes([]);
        Assert.ThrowsExactly<InvalidOperationException>(() => document.AddAttributes([IXdmNode.CreateAttribute(new XdmQName("a"), "1")]));
    }

    [TestMethod]
    public void TestDocumentOrder()
    {
        // A tree of nested elements and a flat one: the visitor sees every element in document order
        var nested = XdmParser.Parse("<r><a x='1'><b/></a><c/></r>");
        var names = new List<string>();
        nested.AssignDocumentOrder(e => names.Add(e.Name!.LocalName));
        Assert.AreEqual("r a b c", string.Join(' ', names));
        var flat = IXdmNode.CreateElement(new XdmQName("f"));
        flat.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "1"));
        flat.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("y"), "2"));
        flat.AppendChild(IXdmNode.CreateText("t"));
        names.Clear();
        flat.AssignDocumentOrder(e => names.Add(e.Name!.LocalName));
        Assert.AreEqual("f", string.Join(' ', names));
        Assert.IsTrue(flat.GetAttributeAtIndex(0).Order < flat.GetAttributeAtIndex(1).Order);
        Assert.IsTrue(flat.GetAttributeAtIndex(1).Order < flat.GetChildAtIndex(0).Order);
        ((IXdmNode)flat).AssignDocumentOrder();
        Assert.AreEqual(0, flat.Order);
        // Two trees not yet numbered compare in a stable order
        var left = IXdmNode.CreateElement(new XdmQName("l"));
        var right = IXdmNode.CreateElement(new XdmQName("r"));
        var cmp = XdmNode.CompareDocumentOrder((XdmNode)left, (XdmNode)right);
        Assert.AreNotEqual(0, cmp);
        Assert.AreEqual(-cmp, XdmNode.CompareDocumentOrder((XdmNode)right, (XdmNode)left));
    }

    [TestMethod]
    public void TestForEachDescendantOrSelfOfLeaf()
    {
        var text = IXdmNode.CreateText("t");
        var seen = new List<IXdmNode>();
        text.ForEachDescendantOrSelf(true, seen.Add);
        Assert.AreEqual(1, seen.Count);
        Assert.AreSame(text, seen[0]);
        var empty = IXdmNode.CreateElement(new XdmQName("e"));
        empty.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "1"));
        seen.Clear();
        empty.ForEachDescendantOrSelf(true, seen.Add);
        Assert.AreEqual(2, seen.Count);
    }
}
