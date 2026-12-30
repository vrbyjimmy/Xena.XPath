// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Collections;
using Xena.XPath;
using Xena.XPath.Pattern;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Value;

/// <summary>
/// Test of the small helper types: the sequence builders, the explanation tree and the anchor sets
/// of the pattern search.
/// </summary>
[TestClass]
public sealed class SmallValueTypesTest
{
    private static XdmSequence Ints(params long[] values)
    {
        var builder = new XdmSequence.Builder();
        foreach (var value in values)
            builder.Add(XdmAtomic.Integer(value));
        return builder.Build();
    }

    private static string Text(IEnumerable<IXdmItem> items)
    {
        return string.Join(' ', items.Select(x => ((XdmAtomic)x).Lexical));
    }

    [TestMethod]
    public void TestListBuilder()
    {
        var list = new ListBuilder<XdmAtomic>();
        ICollection<XdmAtomic> collection = list;
        Assert.IsFalse(collection.IsReadOnly);
        list.Add(XdmAtomic.Integer(1));
        list.Add(XdmAtomic.Integer(2));
        Assert.IsTrue(collection.Contains(XdmAtomic.Integer(2)));
        Assert.IsFalse(collection.Contains(XdmAtomic.Integer(3)));
        Assert.ThrowsExactly<NotSupportedException>(() => collection.Clear());
        Assert.AreEqual("1 2", Text(list.Cast<IXdmItem>()));
        var plain = new List<object>();
        foreach (var item in (IEnumerable)list)
            plain.Add(item);
        Assert.AreEqual(2, plain.Count);
        // A sequence of the builder takes its items without a copy of the list
        Assert.AreEqual("1 2", Text(XdmSequence.Of<XdmAtomic>(list)));
    }

    [TestMethod]
    public void TestSequenceBuilderAndRanges()
    {
        var five = Ints(1, 2, 3, 4, 5);
        Assert.AreEqual("2", Text(five.SubSequence(1, 2)));
        Assert.AreEqual("4 5", Text(five.SubSequence(3, 5)));
        var plain = new List<object>();
        foreach (var item in (IEnumerable)five)
            plain.Add(item);
        Assert.AreEqual(5, plain.Count);
        // A builder sharing a sequence of several items, then one item more
        var builder = new XdmSequence.Builder();
        builder.AddAll(Ints(7, 8));
        Assert.AreEqual("8", ((XdmAtomic)builder[1]).Lexical);
        builder.AddAll(Ints(9));
        builder.AddAll(XdmSequence.Empty);
        Assert.AreEqual(3, builder.Count);
        Assert.AreEqual("7 8 9", Text(builder.Build()));
    }

    [TestMethod]
    public void TestExplainNode()
    {
        var root = new ExplainNode("root");
        var child = new ExplainNode("child").SetAttribute("v", "a\\b\r\n\tc\u0001");
        Assert.AreSame(root, root.AddChild(child));
        Assert.AreEqual(1, root.ChildCount);
        Assert.IsNull(root.FindFirst("missing"));
        Assert.AreSame(child, root.FindFirst("child"));
        Assert.AreEqual(root.AsText, root.ToString());
        Assert.IsTrue(root.AsText.Contains("a\\\\b\\r\\n\\tc"), root.AsText);
        var xml = root.AsXml;
        Assert.IsTrue(xml.Contains("a\\b&#xD;&#xA;&#x9;c\uFFFD"), xml);
    }

    [TestMethod]
    public void TestAnchorSets()
    {
        var a = IXdmNode.CreateElement(new XdmQName("a"));
        var b = IXdmNode.CreateElement(new XdmQName("b"));
        var c = IXdmNode.CreateElement(new XdmQName("c"));
        AnchorSet Finite(params IXdmNode[] nodes)
        {
            var ret = AnchorSet.CreateEmpty();
            foreach (var node in nodes)
                ret.Add(node);
            return ret;
        }
        AnchorSet Co(params IXdmNode[] nodes) => AnchorSet.CreateComplementOf([.. nodes]);
        string Show(AnchorSet set) => (set.IsComplement ? "co " : "") + string.Join(' ', set.Nodes.Select(x => x.Name!.LocalName).Order());

        // Adding to a complement takes the node out of the excluded ones
        var co = Co(a, b);
        co.Add(a);
        Assert.AreEqual("co b", Show(co));
        Assert.AreEqual("co b", Show(Co(a, b).GetUnion(Co(b, c))));
        Assert.AreEqual("co a", Show(Finite(b, c).GetUnion(Co(a, b))));
        Assert.AreEqual("co a", Show(Co(a, b).GetUnion(Finite(b, c))));
        Assert.AreEqual("co a b c", Show(Co(a, b).GetIntersection(Co(b, c))));
        Assert.AreEqual("c", Show(Finite(b, c).GetIntersection(Co(a, b))));
        Assert.AreEqual("c", Show(Co(a, b).GetIntersection(Finite(b, c))));
        Assert.AreEqual("b", Show(Finite(a, b).GetIntersection(Finite(b, c))));
        Assert.AreEqual("c", Show(Co(a, b).GetDifference(Co(b, c))));
        Assert.AreEqual("a", Show(Finite(a, b).GetDifference(Finite(b, c))));
        Assert.AreEqual("b", Show(Finite(a, b).GetDifference(Co(b, c))));
        Assert.AreEqual("co a b c", Show(Co(a, b).GetDifference(Finite(b, c))));
    }
}
