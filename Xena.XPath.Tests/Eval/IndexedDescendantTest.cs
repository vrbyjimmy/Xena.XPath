// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test class for the name index on the descendant axes
/// (AxisNavigator.collectNamedDescendants), the fusion of
/// <c>//name</c> into one descendant step, the attribute index for
/// <c>//@name</c> and the child elements by name.
/// </summary>
[TestClass]
public sealed class IndexedDescendantTest
{
    private static readonly string Invoice = "<Invoice>" +
        "<InvoiceLine id='1'><SubInvoiceLine id='1.1'><SubInvoiceLine id='1.1.1'/></SubInvoiceLine></InvoiceLine>" +
        "<InvoiceLine id='2'><Note><SubInvoiceLine id='2.1' flag='y'/></Note></InvoiceLine>" +
        "</Invoice>";

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static string EvalExpr(string expr, IXdmItem? context)
    {
        var compiled = XPathCompiler.Compile(expr, new StaticContext());
        var ctx = compiled.CreateDynamicContext().WithFocus(context, 1, 1);
        var sb = new StringBuilder();
        foreach (var item in compiled.Evaluate(ctx))
        {
            if (sb.Length != 0)
                sb.Append(' ');
            sb.Append(FnAccessor.GetStringValue(item));
        }
        return sb.ToString();
    }

    [TestMethod]
    public void TestFusion()
    {
        var sc = new StaticContext();
        string[] fused = { "//x", "//x[@a]", "a//x[@a = 1 and not(b)]", "//x[exists(y) or b | c]", "//*",
                                                                // The nested [1] counts among the y children of x
                                                                "//x[y[1]]" };
        foreach (var s in fused)
        {
            var path = (IExpr.PathExpr)XPathParser.Parse(s, sc);
            var fusedStep = path.Steps[path.Absolute ? 0 : 1].Fused;
            Assert.IsNotNull(fusedStep, s);
            Assert.AreEqual(Axis.Descendant, fusedStep.Axis);
        }
        // A position, something that may be a number, another axis, a postfix step
        string[] notFused = { "//x[1]", "//x[position() > 1]", "//x[last()]", "//x[@a][. = last()]", "//x[count(y)]",
            "//x[string(.)]", "//@a", "//(x|y)",
                                                                    // fn:function-lookup can return fn:position
                                                                    "//x[function-lookup(xs:QName('fn:position'), 0)() = 1]" };
        foreach (var s in notFused)
        {
            var path = (IExpr.PathExpr)XPathParser.Parse(s, sc);
            Assert.IsNull(path.Steps[0].Fused, s);
        }
    }

    [TestMethod]
    public void TestRecursiveStructures()
    {
        var doc = ParseImpl(Invoice);
        Assert.AreEqual("1.1 1.1.1 2.1", EvalExpr("//SubInvoiceLine/@id", doc));
        Assert.AreEqual("1.1.1", EvalExpr("//SubInvoiceLine//SubInvoiceLine/@id", doc));
        Assert.AreEqual("1.1 1.1.1 2.1", EvalExpr("//InvoiceLine//SubInvoiceLine/@id", doc));
        Assert.AreEqual("1.1 1.1.1 2.1", EvalExpr("//SubInvoiceLine/descendant-or-self::SubInvoiceLine/@id", doc));
        Assert.AreEqual("2.1", EvalExpr("//SubInvoiceLine[@flag]/@id", doc));
        Assert.AreEqual("3", EvalExpr("count(//SubInvoiceLine | //SubInvoiceLine//SubInvoiceLine)", doc));
        // Not fused: the first SubInvoiceLine child of each parent
        Assert.AreEqual("1.1 1.1.1 2.1", EvalExpr("//SubInvoiceLine[1]/@id", doc));
        Assert.AreEqual("1.1 1.1.1 2.1", EvalExpr("//SubInvoiceLine[function-lookup(xs:QName('fn:position'), 0)() = 1]/@id", doc));
        Assert.AreEqual("1 1.1 1.1.1 2 2.1", EvalExpr("//@id[function-lookup(xs:QName('fn:last'), 0)() = 1]", doc));
        // The first descendant overall, and per context node
        Assert.AreEqual("1.1", EvalExpr("descendant::SubInvoiceLine[1]/@id", doc));
        Assert.AreEqual("1.1 2.1", EvalExpr("//InvoiceLine/descendant::SubInvoiceLine[1]/@id", doc));
        Assert.AreEqual("1.1.1", EvalExpr("//SubInvoiceLine/descendant::SubInvoiceLine[last()]/@id", doc));
        // Context nodes not in document order
        Assert.AreEqual("1.1 1.1.1 2.1", EvalExpr("(//InvoiceLine[2], //InvoiceLine[1])//SubInvoiceLine/@id", doc));
        Assert.AreEqual("", EvalExpr("//Missing", doc));
    }

    [TestMethod]
    public void TestChangedTree()
    {
        var doc = ParseImpl(Invoice);
        Assert.AreEqual("3", EvalExpr("count(//SubInvoiceLine)", doc));
        var note = doc.GetChildAtIndex(0).GetChildAtIndex(1).GetChildAtIndex(0);
        var @new = IXdmNode.CreateElement(new XdmQName("SubInvoiceLine"));
        @new.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("id"), "2.2"));
        note.AppendChild(@new);
        // Unnumbered now: walks the tree
        Assert.AreEqual("1.1 1.1.1 2.1 2.2", EvalExpr("//SubInvoiceLine/@id", doc));
        doc.AssignDocumentOrder();
        Assert.AreEqual("1.1 1.1.1 2.1 2.2", EvalExpr("//SubInvoiceLine/@id", doc));
        note.RemoveChild(note.GetChildAtIndex(0));
        doc.AssignDocumentOrder();
        Assert.AreEqual("1.1 1.1.1 2.2", EvalExpr("//SubInvoiceLine/@id", doc));
    }

    [TestMethod]
    public void TestSubtreeAttributes()
    {
        var doc = ParseImpl(Invoice);
        Assert.AreEqual("1 1.1 1.1.1 2 2.1", EvalExpr("//@id", doc));
        Assert.AreEqual("2.1", EvalExpr("//@id[../@flag]", doc));
        Assert.AreEqual("1.1 1.1.1", EvalExpr("//@id[starts-with(., '1.')]", doc));
        Assert.AreEqual("1", EvalExpr("count(//@flag)", doc));
        Assert.AreEqual("1.1 1.1.1 2.1", EvalExpr("//InvoiceLine//@id[contains(., '.')]", doc));
        Assert.AreEqual("2.1", EvalExpr("//Note//@id", doc));
        Assert.AreEqual("1.1.1", EvalExpr("//SubInvoiceLine/SubInvoiceLine//@id", doc));
        // From attributes: their only descendant-or-self node is themselves
        Assert.AreEqual("", EvalExpr("//@id//@id", doc));
        // Positional predicates count per element, so they are not taken from the index
        Assert.AreEqual("1 1.1 1.1.1 2 2.1", EvalExpr("//@id[1]", doc));
        Assert.AreEqual("1 1.1 1.1.1 2 2.1", EvalExpr("//@id[last()]", doc));
        Assert.AreEqual("y", EvalExpr("//@*[name() = 'flag']", doc));
        // Context nodes not in document order
        Assert.AreEqual("1 1.1 1.1.1 2 2.1", EvalExpr("(//InvoiceLine[2], //InvoiceLine[1])//@id", doc));
        Assert.AreEqual("", EvalExpr("//@missing", doc));
        // An unnumbered tree walks
        var @new = IXdmNode.CreateElement(new XdmQName("SubInvoiceLine"));
        @new.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("id"), "3"));
        doc.GetChildAtIndex(0).AppendChild(@new);
        Assert.AreEqual("1 1.1 1.1.1 2 2.1 3", EvalExpr("//@id", doc));
        doc.AssignDocumentOrder();
        Assert.AreEqual("1 1.1 1.1.1 2 2.1 3", EvalExpr("//@id", doc));
    }

    [TestMethod]
    public void TestNamedChildren()
    {
        // More children than the index threshold, with the same names nested
        var sb = new StringBuilder("<r>");
        for (var i = 0; i < 100; ++i)
            if (i % 10 == 0)
                sb.Append("<a n='").Append(i).Append("'><a n='").Append(i).Append(".1'/></a>");
            else
                sb.Append("<b n='").Append(i).Append("'><a n='").Append(i).Append(".1'/></b>text");
        sb.Append("<c/></r>");
        var doc = ParseImpl(sb.ToString());
        Assert.AreEqual("0 10 20 30 40 50 60 70 80 90", EvalExpr("/r/a/@n", doc));
        Assert.AreEqual("90", EvalExpr("count(/r/b)", doc));
        Assert.AreEqual("1", EvalExpr("count(/r/c)", doc));
        Assert.AreEqual("0", EvalExpr("count(/r/d)", doc));
        Assert.AreEqual("100", EvalExpr("count(/r/*/a)", doc));
        Assert.AreEqual("10", EvalExpr("/r/a[2]/@n", doc));
        // Against a walk over the children, before and after a change
        var r = doc.GetChildAtIndex(0);
        for (var pass = 0; pass < 3; ++pass)
        {
            foreach (var nameText in new string[] { "a", "b", "c", "d" })
            {
                var name = new XdmQName(nameText);
                List<IXdmNode> expected = new();
                AxisNavigator.Collect(Axis.Child, r, x => x.IsElement && name.Equals(x.Name), expected);
                List<IXdmNode> actual = new();
                AxisNavigator.CollectNamedChildren(r, name, actual);
                Assert.AreSequenceEqual(expected, actual);
            }
            r.AppendChild(IXdmNode.CreateElement(new XdmQName("a")));
            if (pass == 1)
                doc.AssignDocumentOrder();
        }
    }

    [TestMethod]
    public void TestNamedIndexList()
    {
        var sb = new StringBuilder("<r>");
        for (var i = 0; i < 40; ++i)
            sb.Append("<a n='").Append(i).Append("'><b/></a>");
        sb.Append("</r>");
        var doc = ParseImpl(sb.ToString());
        var r = doc.GetChildAtIndex(0);
        var firstA = r.GetChildAtIndex(0);
        // The whole result of the step, in document order, as in the index
        foreach (var @case in new object[][] { [Axis.Descendant, doc, "a"], [Axis.Descendant, r, "b"], [Axis.DescendantOrSelf, r, "r"], [Axis.Child, r, "a"], [Axis.Descendant, doc, "x"] })
        {
            var axis = (Axis)@case[0];
            var node = (IXdmNode)@case[1];
            var name = new XdmQName((string)@case[2]);
            List<IXdmNode> expected = new();
            AxisNavigator.Collect(axis, node, x => x.IsElement && name.Equals(x.Name), expected);
            var list = AxisNavigator.GetNamedIndexList(axis, node, name);
            Assert.IsNotNull(list, axis + " " + name);
            Assert.AreSequenceEqual(expected, list);
            // The same list as long as the index stays
            Assert.AreSame(list, AxisNavigator.GetNamedIndexList(axis, node, name));
        }
        // Not the whole list, few children, another axis
        Assert.IsNull(AxisNavigator.GetNamedIndexList(Axis.Descendant, firstA, new XdmQName("b")));
        Assert.IsNull(AxisNavigator.GetNamedIndexList(Axis.Descendant, r, new XdmQName("r")));
        Assert.IsNull(AxisNavigator.GetNamedIndexList(Axis.Child, firstA, new XdmQName("b")));
        Assert.IsNull(AxisNavigator.GetNamedIndexList(Axis.Following, r, new XdmQName("a")));
        // After a change: a new list with the new node
        var before = AxisNavigator.GetNamedIndexList(Axis.Descendant, doc, new XdmQName("a"));
        r.AppendChild(IXdmNode.CreateElement(new XdmQName("a")));
        doc.AssignDocumentOrder();
        var after = AxisNavigator.GetNamedIndexList(Axis.Descendant, doc, new XdmQName("a"));
        Assert.AreEqual(41, after!.Count);
        Assert.AreEqual(40, before!.Count);
        Assert.AreEqual("41", EvalExpr("count(//a)", doc));
    }

    private static void AddRandomChildren(IXdmNode parent, Random random, int depth)
    {
        var count = depth > 5 ? 0 : random.Next(4);
        for (var i = 0; i < count; ++i)
        {
            IXdmNode child;
            if (random.Next(5) == 0)
                child = IXdmNode.CreateText("t");
            else
            {
                child = IXdmNode.CreateElement(new XdmQName(((char)('a' + random.Next(3))).ToString()));
                if ((random.Next(2) == 0))
                    child.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "1"));
                AddRandomChildren(child, random, depth + 1);
            }
            parent.AppendChild(child);
        }
    }

    [TestMethod]
    public void TestAgainstTraversal()
    {
        var random = new Random(7);
        for (var tree = 0; tree < 50; ++tree)
        {
            var doc = IXdmNode.CreateDocument();
            var root = IXdmNode.CreateElement(new XdmQName("a"));
            doc.AppendChild(root);
            AddRandomChildren(root, random, 0);
            List<IXdmNode> all = new();
            AxisNavigator.Collect(Axis.DescendantOrSelf, doc, null, all);
            List<IXdmNode> candidates = new(all);
            foreach (var node in all)
                candidates.AddRange(node.GetAllAttributes());

            // Not numbered yet
            Assert.IsFalse(AxisNavigator.CollectNamedDescendants(Axis.Descendant, [root], new XdmQName("a"), new List<IXdmNode>()));
            doc.AssignDocumentOrder();

            for (var run = 0; run < 20; ++run)
            {
                List<IXdmNode> context = new();
                foreach (var node in candidates)
                    if (random.Next(4) == 0)
                        context.Add(node);
                context.Sort((x, y) => x.Order.CompareTo(y.Order));
                foreach (var axis in new Axis[] { Axis.Descendant, Axis.DescendantOrSelf })
                    foreach (var nameText in new string[] { "a", "b", "c" })
                    {
                        var name = new XdmQName(nameText);
                        var test = new NodeTest(NodeTestKind.Name, false, false, false, name, null, false, null);
                        var expected = new XdmSequence.Builder();
                        foreach (var node in context)
                        {
                            List<IXdmNode> one = new();
                            AxisNavigator.Collect(axis, node, x => NodeTestMatcher.Matches(test, x, XdmNodeKind.Element), one);
                            foreach (var found in one)
                                expected.Add(found);
                        }
                        List<IXdmNode> actual = new();
                        Assert.IsTrue(AxisNavigator.CollectNamedDescendants(axis, context, name, actual));
                        CollectionAssert.AreEqual(NodeSorter.SortAndDeduplicate(expected.Build()).GetAsList(), actual);
                    }
            }
            // The attributes of the subtrees, and the children with a name
            for (var run = 0; run < 20; ++run)
            {
                List<IXdmNode> context = new();
                foreach (var node in candidates)
                    if (random.Next(4) == 0)
                        context.Add(node);
                context.Sort((x, y) => x.Order.CompareTo(y.Order));
                var attrName = new XdmQName("x");
                List<IXdmNode> expected = new();
                foreach (var node in context)
                {
                    List<IXdmNode> subtree = new();
                    AxisNavigator.Collect(Axis.DescendantOrSelf, node, null, subtree);
                    foreach (var sub in subtree)
                        AxisNavigator.Collect(Axis.Attribute, sub, x => attrName.Equals(x.Name), expected);
                }
                var expectedSeq = new XdmSequence.Builder();
                foreach (var found in expected)
                    expectedSeq.Add(found);
                List<IXdmNode> actual = new();
                Assert.IsTrue(AxisNavigator.CollectNamedSubtreeAttributes(context, attrName, actual));
                CollectionAssert.AreEqual(NodeSorter.SortAndDeduplicate(expectedSeq.Build()).GetAsList(), actual);
            }
            // Not in document order
            if (all.Count > 2)
                Assert.IsFalse(AxisNavigator.CollectNamedDescendants(Axis.Descendant, [all[2], all[1]], new XdmQName("a"), new List<IXdmNode>()));
        }
    }
}
