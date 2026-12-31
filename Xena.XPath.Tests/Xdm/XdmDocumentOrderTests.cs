// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of the tests of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>The document order of the nodes and the indexes of a document by name (phoxtrot XdmDocumentOrderTest, XdmTreeBuilderNumberingTest).</summary>
[TestClass]
public sealed class XdmDocumentOrderTests
{
    private static readonly XdmQName X = new("x");

    [TestMethod]
    public void OrderBetweenTrees()
    {
        var first = Parse("<a><b/></a>");
        var second = Parse("<a><b/></a>");
        var firstB = first.GetChildAtIndex(0).GetChildAtIndex(0);
        var secondA = second.GetChildAtIndex(0);

        Assert.AreEqual(firstB.Order, secondA.Order + 1);
        Assert.IsLessThan(0, IXdmNode.CompareDocumentOrder(firstB, secondA));
        Assert.IsGreaterThan(0, IXdmNode.CompareDocumentOrder(secondA, firstB));
        Assert.IsLessThan(0, IXdmNode.CompareDocumentOrder(first, second));
        Assert.AreSame(first.Tree, firstB.Tree);

        // numbered again: now the later tree
        first.AssignDocumentOrder();
        Assert.IsGreaterThan(0, IXdmNode.CompareDocumentOrder(firstB, secondA));
        Assert.IsLessThan(0, IXdmNode.CompareDocumentOrder(first.GetChildAtIndex(0), firstB));
    }

    [TestMethod]
    public void DocumentOrderAssigned()
    {
        var doc = Parse("<r xmlns:p='urn:p' a='1'><x/></r>");
        IXdmNode r = doc.GetChildAtIndex(0);
        Assert.IsTrue(doc.IsDocumentOrderAssigned);
        Assert.IsTrue(r.IsDocumentOrderAssigned);
        Assert.IsTrue(r.GetAttributeAtIndex(0).IsDocumentOrderAssigned);
        Assert.IsFalse(IXdmNode.CreateElement(X).IsDocumentOrderAssigned);

        // a structural change takes the numbering away until it is assigned again
        r.AppendChild(IXdmNode.CreateElement(X));
        Assert.IsFalse(r.IsDocumentOrderAssigned);
        Assert.IsFalse(r.GetChildAtIndex(1).IsDocumentOrderAssigned);
        doc.AssignDocumentOrder();
        Assert.IsTrue(r.GetChildAtIndex(1).IsDocumentOrderAssigned);
    }

    [TestMethod]
    public void EndOrder()
    {
        var doc = Parse("<r a='1'><x b='2'><y/></x><x c='3'/>t<z/></r>");
        IXdmNode r = doc.GetChildAtIndex(0);
        var x1 = r.GetChildAtIndex(0);
        var x2 = r.GetChildAtIndex(1);

        Assert.AreEqual(0, doc.Order);
        Assert.AreEqual(9, doc.EndOrder);
        Assert.AreEqual(1, r.Order);
        Assert.AreEqual(9, r.EndOrder);
        Assert.AreEqual(2, r.GetAttributeAtIndex(0).Order);
        Assert.AreEqual(3, x1.Order);
        Assert.AreEqual(5, x1.EndOrder);
        Assert.AreEqual(6, x2.Order);
        Assert.AreEqual(7, x2.EndOrder);
        Assert.AreEqual(8, r.GetChildAtIndex(2).EndOrder);
        Assert.AreEqual(7, x2.GetAttributeAtIndex(0).EndOrder);
        Assert.AreEqual(9, r.GetChildAtIndex(3).Order);
        Assert.AreEqual(9, r.GetChildAtIndex(3).EndOrder);
    }

    [TestMethod]
    public void TheBuilderNumbersAsASecondPassDoes()
    {
        AssertSameAsSecondPass("<r/>");
        AssertSameAsSecondPass("<r a='1' b='2'/>");
        AssertSameAsSecondPass("<?pi before?><!-- c0 --><r xmlns='urn:d' xmlns:p='urn:p' p:a='1' a='2'>"
                               + "text<p:x b='3'><y xmlns=''>in<!-- c1 --><?pi in?></y>tail</p:x>"
                               + "<![CDATA[<cdata>]]>more<z/>\n  </r><!-- c2 --><?pi after?>");
        AssertSameAsSecondPass("<r>  <a>  </a>\n<b/>\t</r>");

        var deep = new System.Text.StringBuilder();

        for (var i = 0; i < 300; i++)
        {
            deep.Append("<n a='").Append(i).Append("'>t");
        }

        for (var i = 0; i < 300; i++)
        {
            deep.Append("</n>");
        }

        AssertSameAsSecondPass(deep.ToString());
    }

    [TestMethod]
    public void MaxElementDepth()
    {
        Assert.AreEqual(1, Parse("<r/>").MaxElementDepth);
        Assert.AreEqual(1, Parse("<!-- c --><r a='1'>t<?p?></r><!-- d -->").MaxElementDepth);
        Assert.AreEqual(4, Parse("<a>t<b/>u<c><d>v</d></c><e><f><g/></f></e><h/></a>").MaxElementDepth);

        var doc = Parse("<r><x/></r>");

        Assert.AreEqual(2, doc.MaxElementDepth);
        doc.GetChildAtIndex(0).AppendChild(IXdmNode.CreateText("t"));
        Assert.AreEqual(-1, doc.MaxElementDepth);

        var renumbered = Parse("<r><x/></r>");

        renumbered.AssignDocumentOrder();
        Assert.AreEqual(-1, renumbered.MaxElementDepth);
    }

    [TestMethod]
    public void NameIndex()
    {
        var doc = Parse("<r xmlns:p='urn:p'><x><x/></x><p:x/><y><x/></y></r>");
        var xs = doc.GetElementsByName(X);

        Assert.IsNotNull(xs);
        Assert.HasCount(3, xs);

        for (var i = 1; i < xs.Count; i++)
        {
            Assert.IsLessThan(xs[i].Order, xs[i - 1].Order);
        }

        Assert.HasCount(1, doc.GetElementsByName(new XdmQName("urn:p", "x"))!);
        Assert.IsEmpty(doc.GetElementsByName(new XdmQName("none"))!);
        Assert.AreSame(xs, doc.GetElementsByName(X));
    }

    [TestMethod]
    public void NameIndexWhenRepeated()
    {
        var doc = Parse("<r><x/><x/><x/><x/><x/><x/><x/><x/><x/><x/><x/></r>");

        Assert.AreEqual(12, doc.EndOrder);
        Assert.IsNull(doc.GetElementsByNameWhenRepeated(X));
        Assert.IsNull(doc.GetElementsByNameWhenRepeated(X));

        var xs = doc.GetElementsByNameWhenRepeated(X);

        Assert.IsNotNull(xs);
        Assert.HasCount(11, xs);
        Assert.AreSame(xs, doc.GetElementsByName(X));
        Assert.IsEmpty(doc.GetElementsByNameWhenRepeated(new XdmQName("none"))!);

        doc.GetChildAtIndex(0).AppendChild(IXdmNode.CreateElement(X));
        doc.AssignDocumentOrder();
        Assert.IsNull(doc.GetElementsByNameWhenRepeated(X));
        Assert.HasCount(12, doc.GetElementsByName(X)!);
        Assert.HasCount(12, doc.GetElementsByNameWhenRepeated(X)!);

        var unnumbered = (XdmDocumentNode)IXdmNode.CreateDocument();

        unnumbered.AppendChild(IXdmNode.CreateElement(X));

        for (var i = 0; i < 5; i++)
        {
            Assert.IsNull(unnumbered.GetElementsByNameWhenRepeated(X));
        }
    }

    [TestMethod]
    public void DescendantAttributeNamespaces()
    {
        var doc = Parse("<r xmlns:p='urn:p' xmlns:q='urn:q' p:a='1'><x q:b='2' c='3'><y q:d='4'/></x></r>");

        Assert.IsFalse(doc.HasDescendantAttributeNamespace("urn:p"));
        Assert.IsTrue(doc.HasDescendantAttributeNamespace("urn:q"));
        Assert.IsFalse(doc.HasDescendantAttributeNamespace("urn:none"));
        doc.GetChildAtIndex(0).AppendChild(IXdmNode.CreateElement(X));
        doc.AssignDocumentOrder();
        Assert.IsNull(doc.HasDescendantAttributeNamespace("urn:p"));
    }

    [TestMethod]
    public void AChangeRemovesTheNumbering()
    {
        var doc = Parse("<r><x/><y><x/></y></r>");
        var r = doc.GetChildAtIndex(0);

        Assert.HasCount(2, doc.GetElementsByName(X)!);
        r.AppendChild(IXdmNode.CreateElement(X));
        Assert.IsNull(doc.GetElementsByName(X));
        doc.AssignDocumentOrder();
        Assert.HasCount(3, doc.GetElementsByName(X)!);
        Assert.AreEqual(r.GetChildAtIndex(2).Order, r.EndOrder);

        var y = r.GetChildAtIndex(1);

        r.RemoveChild(y);
        Assert.IsNull(doc.GetElementsByName(X));

        var other = (XdmDocumentNode)IXdmNode.CreateDocument();

        other.AppendChild(y);
        other.AssignDocumentOrder();
        doc.AssignDocumentOrder();
        Assert.HasCount(2, doc.GetElementsByName(X)!);
        Assert.HasCount(1, other.GetElementsByName(X)!);

        r.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("a"), "1"));
        Assert.IsNull(doc.GetElementsByName(X));
        doc.AssignDocumentOrder();
        Assert.AreEqual(2, r.GetAttributeAtIndex(0).Order);
    }

    [TestMethod]
    public void AppendANumberedSubtree()
    {
        var sub = (XdmNode)IXdmNode.CreateElement(X);

        sub.AppendChild(IXdmNode.CreateElement(X));
        sub.AssignDocumentOrder();
        Assert.IsNotNull(sub.GetChildAtIndex(0).Tree);

        var doc = IXdmNode.CreateDocument();

        doc.AppendChild(sub);
        Assert.IsNull(sub.Tree);
        Assert.IsNull(sub.GetChildAtIndex(0).Tree);
        doc.AssignDocumentOrder();
        Assert.AreEqual(1, sub.Order);
        Assert.AreEqual(2, sub.GetChildAtIndex(0).Order);

        var attribute = (XdmNode)IXdmNode.CreateAttribute(new XdmQName("a"), "1");

        attribute.AssignDocumentOrder();
        Assert.IsNotNull(attribute.Tree);
        IXdmNode.CreateElement(X).AddAttribute(attribute);
        Assert.IsNull(attribute.Tree);
    }

    [TestMethod]
    public void AttributeIndex()
    {
        var a = new XdmQName("a");
        var doc = Parse("<r a='1'><x a='2' b='3'><y a='4'/></x><x xmlns:p='urn:p' p:a='5'/></r>");
        var attributes = doc.GetAttributesByName(a);

        Assert.IsNotNull(attributes);
        Assert.HasCount(3, attributes);
        Assert.AreEqual("1", attributes[0].StringValue);
        Assert.AreEqual("2", attributes[1].StringValue);
        Assert.AreEqual("4", attributes[2].StringValue);
        Assert.HasCount(1, doc.GetAttributesByName(new XdmQName("urn:p", "a"))!);
        Assert.IsEmpty(doc.GetAttributesByName(X)!);
        Assert.AreSame(attributes, doc.GetAttributesByName(a));

        doc.GetChildAtIndex(0).GetChildAtIndex(1).AddAttribute(IXdmNode.CreateAttribute(a, "6"));
        Assert.IsNull(doc.GetAttributesByName(a));
        doc.AssignDocumentOrder();
        Assert.HasCount(4, doc.GetAttributesByName(a)!);
    }

    [TestMethod]
    public void ChildElementIndex()
    {
        var doc = Parse("<r><x n='1'><x n='1.1'/></x><y><x n='2.1'/></y><x n='3'/></r>");
        var r = doc.GetChildAtIndex(0);
        var xs = doc.GetChildElementsByName(r, X);

        Assert.IsNotNull(xs);
        Assert.HasCount(2, xs);
        Assert.AreEqual("1", xs[0].GetAttributeAtIndex(0).StringValue);
        Assert.AreEqual("3", xs[1].GetAttributeAtIndex(0).StringValue);
        Assert.AreSame(xs, doc.GetChildElementsByName(r, X));
        Assert.HasCount(1, doc.GetChildElementsByName(r, new XdmQName("y"))!);
        Assert.IsEmpty(doc.GetChildElementsByName(r, new XdmQName("none"))!);
        Assert.HasCount(1, doc.GetChildElementsByName(xs[0], X)!);

        r.AppendChild(IXdmNode.CreateElement(X));
        Assert.IsNull(doc.GetChildElementsByName(r, X));
        doc.AssignDocumentOrder();
        Assert.HasCount(3, doc.GetChildElementsByName(r, X)!);

        // the same of the index of the names
        var doc2 = Parse("<r><x n='1'><x n='1.1'/></x><y><x n='2.1'/></y><x n='3'/></r>");

        Assert.HasCount(4, doc2.GetElementsByName(X)!);

        var r2 = doc2.GetChildAtIndex(0);

        Assert.HasCount(2, doc2.GetChildElementsByName(r2, X)!);
        Assert.HasCount(1, doc2.GetChildElementsByName(r2.GetChildAtIndex(1), X)!);
        Assert.IsEmpty(doc2.GetChildElementsByName(r2, new XdmQName("none"))!);
    }

    [TestMethod]
    public void TextAppendValue()
    {
        var element = IXdmNode.CreateElement(X);
        var text = (XdmTextNode)IXdmNode.CreateText("a");

        element.AppendChild(text);
        text.AppendValue("b");
        text.AppendValue(string.Empty);
        text.AppendValue("c");
        Assert.AreEqual("abc", text.Value);
        Assert.AreEqual("abc", element.StringValue);
        text.AppendValue("d");
        Assert.AreEqual("abcd", text.StringValue);
        text.AppendValue("e");
        text.SetValue("x");
        Assert.AreEqual("x", text.Value);

        var expected = new System.Text.StringBuilder("x");

        for (var i = 0; i < 100_000; i++)
        {
            text.AppendValue("y");
            expected.Append('y');
        }

        Assert.AreEqual(expected.ToString(), text.Value);
    }

    [TestMethod]
    public async Task TextAppendedIsReadByManyThreadsAtOnce()
    {
        for (var round = 0; round < 200; round++)
        {
            var text = (XdmTextNode)IXdmNode.CreateText("a");

            for (var i = 0; i < 50; i++)
            {
                text.AppendValue("b");
            }

            var expected = "a" + new string('b', 50);
            var reads = Enumerable.Range(0, 8).Select(_ => Task.Run(() => text.Value)).ToArray();

            foreach (var read in await Task.WhenAll(reads))
            {
                Assert.AreEqual(expected, read);
            }
        }
    }

    private static XdmDocumentNode Parse(string xml)
    {
        return (XdmDocumentNode)XdmParser.Parse(xml);
    }

    private static List<string> Numbering(IXdmNode root)
    {
        var result = new List<string>();
        var stack = new Deque<IXdmNode>();

        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            result.Add(current + " " + current.Order + "-" + current.EndOrder);

            for (var i = 0; i < current.AttributeCount; i++)
            {
                var attribute = current.GetAttributeAtIndex(i);

                result.Add(attribute + " " + attribute.Order + "-" + attribute.EndOrder);
            }

            for (var i = current.ChildCount - 1; i >= 0; i--)
            {
                stack.Push(current.GetChildAtIndex(i));
            }
        }

        return result;
    }

    private static void AssertSameAsSecondPass(string xml)
    {
        var doc = Parse(xml);
        var tree = doc.Tree;

        Assert.IsNotNull(tree);

        var built = Numbering(doc);

        doc.AssignDocumentOrder();
        Assert.AreNotSame(tree, doc.Tree);
        CollectionAssert.AreEqual(built, Numbering(doc));
    }
}
