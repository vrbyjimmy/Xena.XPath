// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of the tests of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>Children, string values and namespaces of the nodes (phoxtrot XdmChildrenTest, XdmDeclaredNamespacesTest).</summary>
[TestClass]
public sealed class XdmTreeTests
{
    [TestMethod]
    public void AppendAndRemoveChildren()
    {
        var parent = IXdmNode.CreateElement(new XdmQName("p"));
        var expected = new List<IXdmNode>();

        AssertChildren(parent, expected);
        AssertIndexFails(parent, 0);
        AssertIndexFails(parent, -1);
        Assert.AreEqual(string.Empty, parent.StringValue);

        for (var i = 0; i < 40; i++)
        {
            var child = i % 3 == 0 ? IXdmNode.CreateText(i.ToString(System.Globalization.CultureInfo.InvariantCulture)) : IXdmNode.CreateElement(new XdmQName("c" + i));

            parent.AppendChild(child);
            expected.Add(child);
            AssertChildren(parent, expected);
            AssertIndexFails(parent, expected.Count);
        }

        foreach (var index in new[] { 0, 17, 37 })
        {
            var child = expected[index];

            expected.RemoveAt(index);
            parent.RemoveChild(child);
            Assert.IsNull(child.Parent);
            AssertChildren(parent, expected);
            AssertIndexFails(parent, expected.Count);
            Assert.ThrowsExactly<ArgumentException>(() => parent.RemoveChild(child));
        }

        while (expected.Count > 0)
        {
            parent.RemoveChild(expected[^1]);
            expected.RemoveAt(expected.Count - 1);
        }

        AssertChildren(parent, expected);
        AssertIndexFails(parent, 0);

        var text = IXdmNode.CreateText("t");

        parent.AppendChild(text);
        expected.Add(text);
        AssertChildren(parent, expected);
        Assert.AreEqual("t", parent.StringValue);
    }

    [TestMethod]
    public void WrongChildrenAreRefused()
    {
        var parent = IXdmNode.CreateElement(new XdmQName("p"));
        var child = IXdmNode.CreateElement(new XdmQName("c"));

        parent.AppendChild(child);
        Assert.ThrowsExactly<ArgumentException>(() => IXdmNode.CreateElement(new XdmQName("q")).AppendChild(child), "Of another parent.");
        Assert.ThrowsExactly<ArgumentException>(() => parent.AppendChild(parent), "Itself.");
        Assert.ThrowsExactly<ArgumentException>(() => parent.AppendChild(IXdmNode.CreateAttribute(new XdmQName("a"), "1")), "An attribute.");
        Assert.ThrowsExactly<ArgumentException>(() => parent.AppendChild(IXdmNode.CreateDocument()), "A document.");
        Assert.ThrowsExactly<InvalidOperationException>(() => IXdmNode.CreateText("t").AppendChild(IXdmNode.CreateText("u")), "A child of a text.");
        Assert.ThrowsExactly<InvalidOperationException>(() => IXdmNode.CreateDocument().AddAttribute(IXdmNode.CreateAttribute(new XdmQName("a"), "1")));
    }

    [TestMethod]
    public void DetachNumbered()
    {
        var doc = (XdmDocumentNode)IXdmNode.CreateDocument();
        var a = (XdmNode)IXdmNode.CreateElement(new XdmQName("a"));
        var b = (XdmNode)IXdmNode.CreateElement(new XdmQName("b"));
        var c = (XdmNode)IXdmNode.CreateElement(new XdmQName("c"));

        doc.AppendNumbered(a);
        doc.AppendNumbered(b);
        doc.AppendNumbered(c);
        Assert.IsTrue(doc.DetachNumbered(b));
        Assert.IsFalse(doc.DetachNumbered(b));
        Assert.IsNull(b.Parent);
        AssertChildren(doc, [a, c]);
        Assert.IsTrue(doc.DetachNumbered(c));
        Assert.IsTrue(doc.DetachNumbered(a));
        AssertChildren(doc, []);
    }

    [TestMethod]
    public void StringValue()
    {
        var doc = XdmParser.Parse("<r>a<x>b<!--c--><y>d</y></x>e<?p f?></r>");

        Assert.AreEqual("abde", doc.StringValue);
        Assert.AreEqual("bd", doc.GetChildAtIndex(0).GetChildAtIndex(1).StringValue);
        Assert.AreEqual("c", doc.GetChildAtIndex(0).GetChildAtIndex(1).GetChildAtIndex(1).StringValue);
        Assert.AreEqual("f", doc.GetChildAtIndex(0).GetChildAtIndex(3).StringValue);
        Assert.AreEqual("p", doc.GetChildAtIndex(0).GetChildAtIndex(3).Name!.LocalName);
    }

    [TestMethod]
    public void TextOfCDataAndEntitiesIsOneNode()
    {
        var r = XdmParser.Parse("<r>a<![CDATA[<b>]]>&amp;c&#x41;</r>").GetChildAtIndex(0);

        Assert.AreEqual(1, r.ChildCount);
        Assert.AreEqual("a<b>&cA", r.GetChildAtIndex(0).Value);
    }

    [TestMethod]
    public void TheEntitiesOfTheInternalSubsetAreExpanded()
    {
        var r = XdmParser.Parse("<!DOCTYPE r [<!ENTITY e 'ent'>]><r a='[&e;]'>&e;</r>").GetChildAtIndex(0);

        Assert.AreEqual("ent", r.StringValue, "An entity of the internal subset is expanded, as the SAX parser of phoxtrot does.");
        Assert.AreEqual("[ent]", r.GetAttribute(null, "a")!.Value, "In an attribute too.");
        Assert.AreEqual("<", XdmParser.Parse("<r a='&lt;'/>").GetChildAtIndex(0).GetAttribute(null, "a")!.Value);
    }

    [TestMethod]
    public void TheEntitiesExpandToAMillionCharactersAtMost()
    {
        var laughs = new System.Text.StringBuilder("<!DOCTYPE r [<!ENTITY l0 'llllllllll'>");
        for (var i = 1; i < 9; i++)
            laughs.Append("<!ENTITY l").Append(i).Append(" '").Append(string.Concat(Enumerable.Repeat("&l" + (i - 1) + ";", 10))).Append("'>");
        laughs.Append("]><r>&l8;</r>");

        Assert.ThrowsExactly<System.Xml.XmlException>(() => XdmParser.Parse(laughs.ToString()), "A billion laughs is refused.");
        Assert.AreEqual(string.Empty, XdmParser.Parse("<!DOCTYPE r [<!ENTITY e SYSTEM 'file:///etc/hostname'>]><r>&e;</r>").StringValue, "Nothing external is loaded.");
    }

    [TestMethod]
    public void AnEntityAReaderOfTheCallerLeavesIsResolved()
    {
        using var reader = new System.Xml.XmlTextReader(new StringReader("<!DOCTYPE r [<!ENTITY e 'ent'>]><r>a&e;b</r>"))
        {
            DtdProcessing = System.Xml.DtdProcessing.Parse,
            EntityHandling = System.Xml.EntityHandling.ExpandCharEntities,
            XmlResolver = null,
        };

        Assert.AreEqual("aentb", XdmParser.Parse(reader).StringValue);
    }

    [TestMethod]
    public void TheDefaultAttributesOfTheInternalSubsetAreAdded()
    {
        var r = XdmParser.Parse("<!DOCTYPE r [<!ATTLIST r x CDATA 'dflt' y CDATA 'y'>]><r y='own'/>").GetChildAtIndex(0);

        Assert.AreEqual("dflt", r.GetAttribute(null, "x")!.Value);
        Assert.AreEqual("own", r.GetAttribute(null, "y")!.Value);
    }

    [TestMethod]
    public void TheIdAttributesOfTheInternalSubsetAreRead()
    {
        var doc = XdmParser.Parse("<!DOCTYPE r [<!ATTLIST e id ID #IMPLIED ref IDREF #IMPLIED><!ATTLIST e id CDATA #IMPLIED>]><r><e id='a' ref='a' x='a'/></r>");
        var e = doc.GetChildAtIndex(0).GetChildAtIndex(0);

        Assert.AreEqual(XdmIdKind.Id, e.GetAttribute(null, "id")!.IdKind, "The first declaration of an attribute wins.");
        Assert.AreEqual(XdmIdKind.IdRef, e.GetAttribute(null, "ref")!.IdKind);
        Assert.AreEqual(XdmIdKind.None, e.GetAttribute(null, "x")!.IdKind);
    }

    [TestMethod]
    public void DeclaredNamespacesOfAParsedDocument()
    {
        var doc = XdmParser.Parse("<r xmlns='urn:d' xmlns:p='urn:p'><x/><y xmlns=''/><p:z xmlns:q='urn:q'>t</p:z></r>");
        var r = doc.GetChildAtIndex(0);

        Assert.IsFalse(doc.HasDeclaredNamespaces);
        Assert.IsTrue(r.HasDeclaredNamespaces);
        Assert.AreEqual("urn:d", r.GetDeclaredNamespaceUri(string.Empty));
        Assert.AreEqual("urn:p", r.GetDeclaredNamespaceUri("p"));
        Assert.IsNull(r.GetDeclaredNamespaceUri("q"));
        AssertConsistent(r, string.Empty, "p", "q", "xml");

        var x = r.GetChildAtIndex(0);

        Assert.IsFalse(x.HasDeclaredNamespaces);
        Assert.IsNull(x.GetDeclaredNamespaceUri("p"));
        Assert.AreEqual("urn:d", x.Name!.NamespaceUri);
        Assert.AreEqual("urn:p", x.LookupNamespaceUri("p"));
        AssertConsistent(x, string.Empty, "p");

        var y = r.GetChildAtIndex(1);

        Assert.IsTrue(y.HasDeclaredNamespaces);
        Assert.AreEqual(string.Empty, y.GetDeclaredNamespaceUri(string.Empty));
        Assert.AreEqual(string.Empty, y.Name!.NamespaceUri);
        Assert.IsNull(y.LookupNamespaceUri(string.Empty), "Undeclared.");
        Assert.AreEqual(XdmConstants.NsXml, y.LookupNamespaceUri("xml"));
        CollectionAssert.AreEqual(new[] { "xml", "p" }, y.GetInScopeNamespaces().Keys.ToArray());
        AssertConsistent(y, string.Empty, "p");
        AssertConsistent(r.GetChildAtIndex(2), string.Empty, "p", "q");

        var namespaceNodes = r.GetChildAtIndex(2).GetNamespaceNodes();

        CollectionAssert.AreEqual(new[] { "xml", string.Empty, "p", "q" }, namespaceNodes.Select(n => n.Name?.LocalName ?? string.Empty).ToArray());
        Assert.AreEqual("urn:q", namespaceNodes[3].Value);
        Assert.IsLessThan(0, IXdmNode.CompareDocumentOrder(namespaceNodes[1], namespaceNodes[2]), "In their order.");
        Assert.IsGreaterThan(0, IXdmNode.CompareDocumentOrder(namespaceNodes[0], r.GetChildAtIndex(2)), "After their element.");
        Assert.IsLessThan(0, IXdmNode.CompareDocumentOrder(namespaceNodes[3], r.GetChildAtIndex(2).GetChildAtIndex(0)), "Before its children.");

        var text = IXdmNode.CreateText("t");

        Assert.IsFalse(text.HasDeclaredNamespaces);
        Assert.IsNull(text.GetDeclaredNamespaceUri(string.Empty));
    }

    [TestMethod]
    public void SharedNamespaces()
    {
        var shared = new OrderedDictionary<string, string> { ["a"] = "urn:a", ["b"] = "urn:b" };
        var e1 = IXdmNode.CreateElement(new XdmQName("e"));
        var e2 = IXdmNode.CreateElement(new XdmQName("e"));

        e1.DeclareSharedNamespaces(shared);
        e2.DeclareSharedNamespaces(shared);
        Assert.IsTrue(e1.IsSharingDeclaredNamespaces(e2));
        CollectionAssert.AreEqual(shared.ToArray(), e1.GetDeclaredNamespaces().ToArray());
        AssertConsistent(e1, "a", "b", "c");

        // a change copies the shared map first
        e1.DeclareNamespace("c", "urn:c");
        e1.DeclareNamespace("a", "urn:a2");
        Assert.AreEqual("urn:a2", e1.GetDeclaredNamespaceUri("a"));
        Assert.AreEqual("urn:c", e1.GetDeclaredNamespaceUri("c"));
        Assert.HasCount(2, shared);
        Assert.AreEqual("urn:a", shared["a"]);
        Assert.IsFalse(e1.IsSharingDeclaredNamespaces(e2));
        CollectionAssert.AreEqual(shared.ToArray(), e2.GetDeclaredNamespaces().ToArray());
        Assert.HasCount(4, e1.GetNamespaceNodes());

        // declared before: the shared ones are added to them
        var e3 = IXdmNode.CreateElement(new XdmQName("e"));

        e3.DeclareNamespace("b", "urn:b0");
        e3.DeclareNamespace("d", "urn:d");
        e3.DeclareSharedNamespaces(shared);
        CollectionAssert.AreEqual(new[] { "b", "d", "a" }, e3.GetDeclaredNamespaces().Keys.ToArray());
        Assert.AreEqual("urn:b", e3.GetDeclaredNamespaceUri("b"));
        Assert.HasCount(2, shared);
    }

    [TestMethod]
    public void Details()
    {
        var element = IXdmNode.CreateElement(new XdmQName("e"), 3, 7);

        Assert.AreEqual(3, element.Line);
        Assert.AreEqual(7, element.Column);

        var attribute = IXdmNode.CreateAttribute(new XdmQName("a"), "v", 1, 2);

        Assert.AreEqual(1, attribute.Line);
        element.AddAttribute(attribute);
        Assert.AreEqual(3, attribute.Line, "An attribute is where its element is.");
        Assert.AreEqual(XdmIdKind.None, attribute.IdKind);
        attribute.IdKind = XdmIdKind.Id;
        Assert.AreEqual(XdmIdKind.Id, attribute.IdKind);
        Assert.ThrowsExactly<InvalidOperationException>(() => IXdmNode.CreateText("t").IdKind = XdmIdKind.Id);
        Assert.IsFalse(element.IsNilled);
        element.IsNilled = true;
        Assert.IsTrue(element.IsNilled);
        element.BaseUri = "urn:base";
        Assert.AreEqual("urn:base", element.BaseUri);
        Assert.IsNull(element.TypeAnnotation);

        var doc = IXdmNode.CreateDocument();

        doc.AddUnparsedEntity("u", "sys", null);
        doc.AddUnparsedEntity("u", "other", null);
        Assert.AreEqual("sys", doc.GetUnparsedEntity("u")![0], "The first declaration wins.");
        CollectionAssert.AreEqual(new[] { "u" }, doc.GetAllUnparsedEntityNames());
        Assert.ThrowsExactly<InvalidOperationException>(() => element.AddUnparsedEntity("u", "s", null));
    }

    [TestMethod]
    public void ParsedLocations()
    {
        var r = XdmParser.Parse("<r>\n  <x a='1'/>\n  <!--c-->\n</r>", recordLocations: true).GetChildAtIndex(0);

        Assert.AreEqual(1, r.Line);
        Assert.AreEqual(2, r.GetChildAtIndex(1).Line);
        Assert.AreEqual(2, r.GetChildAtIndex(1).GetAttributeAtIndex(0).Line);
        Assert.AreEqual(3, r.GetChildAtIndex(3).Line);
        Assert.AreEqual(0, XdmParser.Parse("<r/>").GetChildAtIndex(0).Line, "Not kept unless asked for.");
    }

    [TestMethod]
    public void DescendantOrSelfWalkIsInDocumentOrder()
    {
        var doc = XdmParser.Parse("<r a='1'><x b='2'><y/></x>t<z/></r>");
        var visited = new List<string>();

        doc.ForEachDescendantOrSelf(true, node => visited.Add(node.ToString()!));
        CollectionAssert.AreEqual(new[] { "Document", "Element r", "Attribute a", "Element x", "Attribute b", "Element y", "Text", "Element z" }, visited);

        var orders = new List<int>();

        doc.ForEachDescendantOrSelf(true, node => orders.Add(node.Order));
        CollectionAssert.AreEqual(Enumerable.Range(0, orders.Count).ToArray(), orders);

        var deep = new System.Text.StringBuilder();

        for (var i = 0; i < 5000; i++)
        {
            deep.Append("<n>");
        }

        for (var i = 0; i < 5000; i++)
        {
            deep.Append("</n>");
        }

        var count = 0;

        XdmParser.Parse(deep.ToString()).ForEachDescendantOrSelf(false, _ => count++);
        Assert.AreEqual(5001, count, "No recursion: a deep tree is walked.");
    }

    [TestMethod]
    public void ADocumentOfLinqToXml()
    {
        var source = System.Xml.Linq.XDocument.Parse("<r xmlns='urn:d' xmlns:p='urn:p' p:a='1'><x>t</x></r>");
        var r = XdmParser.Parse(source).GetChildAtIndex(0);

        Assert.AreEqual(new XdmQName("urn:d", "r"), r.Name);
        Assert.AreEqual("1", r.GetAttribute("urn:p", "a")!.Value);
        Assert.AreEqual("p", r.GetAttributeAtIndex(0).Name!.Prefix);
        Assert.AreEqual("urn:p", r.GetDeclaredNamespaceUri("p"));
        Assert.AreEqual("t", r.StringValue);
    }

    [TestMethod]
    public void WhitespaceOutsideTheDocumentElementIsNoNode()
    {
        var doc = XdmParser.Parse("<?xml version='1.0'?>\n<!--c-->\n<r> x </r>\n");

        Assert.AreEqual(2, doc.ChildCount, "The comment and the element, no text.");
        Assert.AreEqual(XdmNodeKind.Comment, doc.GetChildAtIndex(0).Kind);
        Assert.AreEqual(" x ", doc.StringValue);
    }

    [TestMethod]
    public void AReaderOnAnElementGivesThatElement()
    {
        using var reader = System.Xml.XmlReader.Create(new StringReader("<env><head/><Invoice a='1'><b>t</b></Invoice><tail/></env>"));

        reader.ReadToDescendant("Invoice");

        var doc = XdmParser.Parse(reader);

        Assert.AreEqual(1, doc.ChildCount);
        Assert.AreEqual("Invoice", doc.GetChildAtIndex(0).Name!.LocalName);
        Assert.AreEqual("t", doc.StringValue);
        Assert.AreEqual("tail", reader.Read() && reader.NodeType == System.Xml.XmlNodeType.Element ? reader.LocalName : reader.NodeType.ToString(), "The reader goes on after the element.");
    }

    [TestMethod]
    public void NamespaceNodesFollowTheirScope()
    {
        var parent = IXdmNode.CreateElement(new XdmQName("r"));
        var child = IXdmNode.CreateElement(new XdmQName("c"));

        parent.AppendChild(child);
        Assert.AreEqual(1, child.GetNamespaceNodes().Count, "Only xml.");

        parent.DeclareNamespace("p", "urn:p");
        Assert.AreEqual(2, child.GetNamespaceNodes().Count, "A declaration of an ancestor is in scope.");

        var other = IXdmNode.CreateElement(new XdmQName("o"));

        parent.RemoveChild(child);
        Assert.AreEqual(1, child.GetNamespaceNodes().Count, "Detached, the declaration of the old parent is gone.");

        other.DeclareNamespace("q", "urn:q");
        other.AppendChild(child);
        Assert.AreEqual("q", child.GetNamespaceNodes().Select(n => n.Name?.LocalName).Single(n => n != "xml"), "Under the new parent.");
    }

    private static void AssertChildren(IXdmNode parent, List<IXdmNode> expected)
    {
        Assert.AreEqual(expected.Count, parent.ChildCount);

        for (var i = 0; i < expected.Count; i++)
        {
            Assert.AreSame(expected[i], parent.GetChildAtIndex(i));
            Assert.AreSame(parent, expected[i].Parent);
        }

        var all = parent.GetAllChildren();

        CollectionAssert.AreEqual(expected, all);
        all.Clear();
        Assert.AreEqual(expected.Count, parent.ChildCount, "A copy.");
    }

    [TestMethod]
    public void ATreeBuiltFromItsLeavesUpTakesNoWalkOfEachSubtree()
    {
        // fn:json-to-xml appends each finished element to its parent: walking the subtree at each append made 50,000 levels take a minute
        var leaf = IXdmNode.CreateElement(new XdmQName("e"));
        var deepest = leaf;
        var watch = System.Diagnostics.Stopwatch.StartNew();

        for (var i = 0; i < 60_000; i++)
        {
            var parent = IXdmNode.CreateElement(new XdmQName("e"));

            parent.AppendChild(leaf);
            leaf = parent;
        }

        Assert.IsLessThan(10_000L, watch.ElapsedMilliseconds, "Linear in the depth.");

        // The namespace nodes made under a tree still follow a declaration of a new parent
        Assert.AreEqual(1, deepest.GetNamespaceNodes().Count, "Only xml.");
        var root = IXdmNode.CreateElement(new XdmQName("r"));

        root.DeclareNamespace("p", "urn:p");
        root.AppendChild(leaf);
        Assert.AreEqual(2, deepest.GetNamespaceNodes().Count, "The declaration of the new ancestor is in scope.");
    }

    [TestMethod]
    public void AnXml11DocumentIsRead()
    {
        // XML 1.1: the references of control characters, NEL and LS as line ends (in an attribute they become spaces)
        var doc = XdmParser.Parse("<?xml version=\"1.1\" encoding=\"UTF-8\"?><a x=\"1\u20282\">&#x1;\u0085b\r\u0085c\u2028</a>");
        var a = doc.GetChildAtIndex(0);

        Assert.AreEqual("\u0001\nb\nc\n", a.StringValue);
        Assert.AreEqual("1 2", a.GetAttribute(string.Empty, "x")!.Value);

        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<?xml version='1.1'?><a>&#x7f;\u2028</a>"));

        Assert.AreEqual("\u007f\n", XdmParser.Parse(stream).StringValue, "Of a stream.");
        var other = XdmParser.Parse("<?xml version=\"1.1\"?><!DOCTYPE a [<!ENTITY e \"&#2;\">]><a x=\"&#x1F;\t&e;\"><!--&#1;-->&e;\uE001<![CDATA[&#1;]]></a>").GetChildAtIndex(0);
        Assert.AreEqual("\u001f \u0002", other.GetAttribute(string.Empty, "x")!.Value, "In an attribute and an entity.");
        Assert.AreEqual("&#1;", other.GetChildAtIndex(0).StringValue, "A comment holds no reference.");
        Assert.AreEqual("\u0002\uE001&#1;", other.StringValue, "A character of the private use area stays.");
        Assert.AreEqual("\u2028", XdmParser.Parse("<?xml version=\"1.0\"?><a>\u2028</a>").StringValue, "XML 1.0 keeps LS.");
    }

    [TestMethod]
    public void AnXml11DocumentRefusesALiteralRestrictedCharacter()
    {
        Assert.ThrowsExactly<System.Xml.XmlException>(() => XdmParser.Parse("<?xml version=\"1.1\"?><a>\u0001</a>"));
        Assert.ThrowsExactly<System.Xml.XmlException>(() => XdmParser.Parse("<?xml version=\"1.1\"?><a>\u0090</a>"));
    }

    [TestMethod]
    public void AnXml11DocumentUndeclaresAPrefix()
    {
        // Namespaces in XML 1.1: xmlns:p="" takes the prefix out of scope (QT3 fn-in-scope-prefixes-29)
        var doc = XdmParser.Parse("<?xml version=\"1.1\"?><o xmlns=\"urn:o\" xmlns:one=\"urn:one\"><m xmlns:one=\"\" xmlns:t=\"urn:t\" t:x=\"1&#9;2\ty\"><one:z xmlns:one=\"urn:z\"/></m></o>");
        var o = doc.GetChildAtIndex(0);
        var m = o.GetChildAtIndex(0);

        Assert.AreEqual("urn:o", o.Name!.NamespaceUri);
        Assert.AreEqual("urn:o", m.Name!.NamespaceUri);
        CollectionAssert.AreEquivalent(new[] { string.Empty, "xml", "t" }, m.GetInScopeNamespaces().Keys.ToArray());
        Assert.AreEqual("1\t2 y", m.GetAttribute("urn:t", "x")!.Value, "A literal tab of an attribute is a space, a reference stays.");
        Assert.AreEqual("urn:z", m.GetChildAtIndex(0).Name!.NamespaceUri);
        Assert.ThrowsExactly<System.Xml.XmlException>(() => XdmParser.Parse("<?xml version=\"1.1\"?><o xmlns:one=\"urn:one\"><m xmlns:one=\"\"><one:z/></m></o>"), "An undeclared prefix.");
        Assert.ThrowsExactly<System.Xml.XmlException>(() => XdmParser.Parse("<?xml version=\"1.1\"?><o xmlns:a=\"urn:x\" xmlns:b=\"urn:x\" a:y=\"1\" b:y=\"2\"/>"), "One attribute twice.");
    }

    [TestMethod]
    public void AnXml11DocumentLimitsItsEntities()
    {
        var dtd = "<!ENTITY a \"" + new string('x', 2000) + "\">";
        var refs = "&a;";
        for (var i = 0; i < 3; i++)
        {
            dtd += "<!ENTITY " + (char)('b' + i) + " \"" + string.Concat(Enumerable.Repeat(refs, 10)) + "\">";
            refs = "&" + (char)('b' + i) + ";";
        }

        // 2,000,000 characters of entities: over the limit of 1,000,000 (the reader's own limit is 10,000,000)
        Assert.ThrowsExactly<System.Xml.XmlException>(() => XdmParser.Parse("<?xml version=\"1.1\"?><!DOCTYPE r [" + dtd + "]><r>" + refs + "</r>"));
    }

    private static void AssertIndexFails(IXdmNode parent, int index)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => parent.GetChildAtIndex(index));
    }

    private static void AssertConsistent(IXdmNode node, params string[] prefixes)
    {
        Assert.AreNotEqual(node.GetDeclaredNamespaces().Count == 0, node.HasDeclaredNamespaces);

        foreach (var prefix in prefixes)
        {
            Assert.AreEqual(node.GetDeclaredNamespaces().GetValueOrDefault(prefix), node.GetDeclaredNamespaceUri(prefix));
        }
    }
}
