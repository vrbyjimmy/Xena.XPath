// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of the tests of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>Names of the XDM (phoxtrot XdmQNameTest): equal whatever their prefixes, their lexical forms.</summary>
[TestClass]
public sealed class XdmQNameTests
{
    [TestMethod]
    public void ThePrefixIsIgnoredForEquality()
    {
        var a = new XdmQName("urn:x", "a", "p");
        var b = new XdmQName("urn:x", "a", "q");

        Assert.AreEqual(a, b);
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        Assert.AreNotEqual(a, new XdmQName("urn:y", "a"));
        Assert.AreNotEqual(a, new XdmQName("urn:x", "b"));
    }

    [TestMethod]
    public void LexicalForms()
    {
        Assert.AreEqual("p:a", new XdmQName("urn:x", "a", "p").LexicalName);
        Assert.AreEqual("a", new XdmQName("a").LexicalName);
        Assert.AreEqual("Q{urn:x}a", new XdmQName("urn:x", "a", "p").EQName);
        Assert.AreEqual("a", new XdmQName("a").EQName);
        Assert.AreEqual("{urn:x}a", new XdmQName("urn:x", "a", "p").ClarkName);
        Assert.AreEqual("a", new XdmQName("a").ClarkName);
        Assert.IsTrue(new XdmQName("urn:x", "a").HasNamespace);
        Assert.IsFalse(new XdmQName("a").HasNamespace);
    }

    [TestMethod]
    public void IsSameName()
    {
        var a = new XdmQName("a");

        Assert.IsTrue(a.IsSameName(null, "a"));
        Assert.IsTrue(a.IsSameName(string.Empty, "a"));
        Assert.IsFalse(a.IsSameName("urn:x", "a"));
    }

    [TestMethod]
    public void TheNamesOfAParsedDocumentAreShared()
    {
        var root = XdmParser.Parse("<p:r xmlns:p='urn:x:parsed' a='1'><p:c p:b='2'/><p:c/></p:r>").GetChildAtIndex(0);

        Assert.AreSame(root.GetChildAtIndex(0).Name, root.GetChildAtIndex(1).Name);
        Assert.AreEqual("urn:x:parsed", root.GetChildAtIndex(0).GetAttributeAtIndex(0).Name!.NamespaceUri);
        Assert.AreEqual("p", root.Name!.Prefix);
    }

    [TestMethod]
    public void AnEmptyLocalNameIsRefused()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new XdmQName(string.Empty));
    }

    [TestMethod]
    public void XmlNames()
    {
        Assert.IsTrue(global::Xena.XPath.Xdm.XmlNames.IsNCName("a-b.c_d"));
        Assert.IsFalse(global::Xena.XPath.Xdm.XmlNames.IsNCName("a:b"));
        Assert.IsTrue(global::Xena.XPath.Xdm.XmlNames.IsName("a:b"));
        Assert.IsFalse(global::Xena.XPath.Xdm.XmlNames.IsNCName("1a"));
        Assert.IsFalse(global::Xena.XPath.Xdm.XmlNames.IsNCName(string.Empty));
        Assert.IsFalse(global::Xena.XPath.Xdm.XmlNames.IsNCName(null));
        Assert.IsTrue(global::Xena.XPath.Xdm.XmlNames.IsNCName("\u00e1\u00b7"));
        Assert.IsTrue(global::Xena.XPath.Xdm.XmlNames.IsNCName("\ud800\udc00"), "A character beyond the BMP.");
        Assert.IsFalse(global::Xena.XPath.Xdm.XmlNames.IsNCName("\ud800"), "A lone surrogate.");
    }
}
