// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Eval.ExprTestHelper;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>Test class for class NodeSorter.</summary>
[TestClass]
public sealed class NodeSorterTest
{
    [TestMethod]
    public void TestSort()
    {
        var doc = Parse("<r><a/><b/><c/></r>");
        var r = doc.GetChildAtIndex(0);
        var a = r.GetChildAtIndex(0);
        var b = r.GetChildAtIndex(1);
        var c = r.GetChildAtIndex(2);
        Assert.AreEqual("r a b c", Names(NodeSorter.SortAndDeduplicate(XdmSequence.Of(c, a, r, b, c, a))));
        var sorted = XdmSequence.Of(a, b);
        Assert.AreSame(sorted, NodeSorter.SortAndDeduplicate(sorted));
        Assert.AreSame(XdmSequence.Empty, NodeSorter.SortAndDeduplicate(XdmSequence.Empty));
        Assert.AreEqual("a", Names(NodeSorter.SortAndDeduplicate(XdmSequence.Of(a, a))));
        AssertError("XPTY0004", () => NodeSorter.SortAndDeduplicate(XdmSequence.Of(a, XdmAtomic.Integer(1))));
    }

    [TestMethod]
    public void TestSortAcrossTrees()
    {
        var doc1 = Parse("<a/>");
        var doc2 = Parse("<b/>");
        var res = NodeSorter.SortAndDeduplicate(XdmSequence.Of(doc2.GetChildAtIndex(0), doc1.GetChildAtIndex(0), doc2.GetChildAtIndex(0)));
        Assert.AreEqual(2, res.Count);
        // stable: the same order again
        Assert.AreEqual(Names(res), Names(NodeSorter.SortAndDeduplicate(XdmSequence.Of(doc1.GetChildAtIndex(0), doc2.GetChildAtIndex(0)))));
    }
}
