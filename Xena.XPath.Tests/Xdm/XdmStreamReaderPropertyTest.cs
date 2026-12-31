// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Tests.Property;
using Xena.XPath.Xdm;
using Event = Xena.XPath.Xdm.XdmStreamReader.Event;

namespace Xena.XPath.Tests.Xdm;

/// <summary>
/// Property based tests for <see cref="XdmStreamReader"/> with <see cref="XdmStreamReader.Drop"/> and
/// <see cref="XdmStreamReader.SkipSubtree"/>: a simulation of the same decisions on the tree of
/// <see cref="XdmParser"/> serves as model.
/// </summary>
[TestClass]
public sealed class XdmStreamReaderPropertyTest
{
    /// <summary>An entry of the simulated event walk over a parsed tree.</summary>
    private sealed record SimEntry(IXdmNode Node, bool Exit, int Depth);

    private static readonly string[] Names = ["a", "b", "p:c", "q:d", "e"];

    private static readonly string[] AttributeNames = ["x", "y", "p:z", "xml:lang"];

    private static readonly string[] Texts = ["t", "  ", "a&amp;b", "x<![CDATA[<y>]]>", "\u00e9\u4e2d", "&#x1F600;"];

    /// <summary>A generator of small well-formed documents with namespaces, attributes, text, comments and processing instructions.</summary>
    private static Generator<string> Documents() => choices =>
    {
        var sb = new StringBuilder();
        if (choices.Draw(1) == 1)
            sb.Append("<?xml version=\"1.0\"?>");
        if (choices.Draw(2) == 0)
            sb.Append("<!--c0-->");
        AppendElement(choices, sb, 0, true);
        if (choices.Draw(2) == 0)
            sb.Append("<?pi end?>");
        return sb.ToString();
    };

    private static void AppendElement(ChoiceSequence choices, StringBuilder sb, int depth, bool root)
    {
        var name = Names[choices.Draw(Names.Length - 1)];
        sb.Append('<').Append(name);
        if (root)
            sb.Append(" xmlns:p=\"urn:p\" xmlns:q=\"urn:q\"");
        else if (choices.Draw(4) == 0)
            sb.Append(" xmlns=\"urn:default").Append(depth).Append('"');
        var used = new HashSet<string>();
        var attributeCount = (int)choices.Draw(2);
        for (var i = 0; i < attributeCount; ++i)
        {
            var attributeName = AttributeNames[choices.Draw(AttributeNames.Length - 1)];
            if (used.Add(attributeName))
                sb.Append(' ').Append(attributeName).Append("=\"v").Append(choices.Draw(9)).Append('"');
        }
        var childCount = depth >= 4 ? 0 : (int)choices.Draw(4);
        if (childCount == 0 && choices.Draw(1) == 0)
        {
            sb.Append("/>");
            return;
        }
        sb.Append('>');
        for (var i = 0; i < childCount; ++i)
            switch (choices.Draw(4))
            {
                case 0:
                    sb.Append(Texts[choices.Draw(Texts.Length - 1)]);
                    break;
                case 1:
                    sb.Append("<!--c").Append(choices.Draw(9)).Append("-->");
                    break;
                case 2:
                    sb.Append("<?pi").Append(choices.Draw(9)).Append(" data?>");
                    break;
                default:
                    AppendElement(choices, sb, depth + 1, false);
                    break;
            }
        sb.Append("</").Append(name).Append('>');
    }

    private static bool IsSet(long mask, int eventIndex) => ((mask >>> (eventIndex & 63)) & 1) != 0;

    private static string DescribeEvent(Event e, IXdmNode node, int depth)
    {
        var sb = new StringBuilder().Append(e).Append(' ').Append(depth).Append(' ').Append(node.Kind).Append(' ');
        if (node.Name != null)
            sb.Append(node.Name.EQName).Append(' ');
        if (e == Event.Leaf)
            sb.Append('[').Append(node.Value).Append(']');
        if (e == Event.Enter)
            for (var i = 0; i < node.AttributeCount; ++i)
                sb.Append('@').Append(node.GetAttributeAtIndex(i).Name!.EQName).Append('=').Append(node.GetAttributeAtIndex(i).Value);
        return sb.ToString();
    }

    /// <summary>
    /// Describe the tree without the excluded nodes and their subtrees, one line per node in document
    /// order, optionally with the order numbers.
    /// </summary>
    private static List<string> DescribeRemaining(IXdmNode doc, HashSet<IXdmNode> excluded, bool withOrder)
    {
        var ret = new List<string>();
        var stack = new Stack<IXdmNode>();
        stack.Push(doc);
        while (stack.Count > 0)
        {
            var cur = stack.Pop();
            if (excluded.Contains(cur))
                continue;
            ret.Add(cur.Kind + " " + (cur.Name == null ? "" : cur.Name.EQName) + " [" + cur.Value + "]" + (withOrder ? " " + cur.Order : ""));
            for (var i = cur.ChildCount - 1; i >= 0; --i)
                stack.Push(cur.GetChildAtIndex(i));
        }
        return ret;
    }

    /// <summary>Simulate the events of a stream reader on a parsed tree, with the same drop and skip decisions.</summary>
    private static void Simulate(IXdmNode doc, long dropMask, long skipMask, List<string> events, HashSet<IXdmNode> excluded)
    {
        var stack = new Stack<SimEntry>();
        for (var i = doc.ChildCount - 1; i >= 0; --i)
            stack.Push(new SimEntry(doc.GetChildAtIndex(i), false, 1));
        var eventIndex = 0;
        while (stack.Count > 0)
        {
            var cur = stack.Pop();
            var node = cur.Node;
            if (cur.Exit)
            {
                events.Add(DescribeEvent(Event.Exit, node, cur.Depth));
                if (IsSet(dropMask, eventIndex++))
                    excluded.Add(node);
            }
            else if (node.IsElement)
            {
                events.Add(DescribeEvent(Event.Enter, node, cur.Depth));
                if (IsSet(skipMask, eventIndex++))
                    excluded.Add(node);
                else
                {
                    stack.Push(cur with { Exit = true });
                    for (var i = node.ChildCount - 1; i >= 0; --i)
                        stack.Push(new SimEntry(node.GetChildAtIndex(i), false, cur.Depth + 1));
                }
            }
            else
            {
                events.Add(DescribeEvent(Event.Leaf, node, cur.Depth));
                if (IsSet(dropMask, eventIndex++))
                    excluded.Add(node);
            }
        }
    }

    /// <summary>
    /// A stream reader that drops completed nodes and skips elements at random returns the events of
    /// the parsed tree without the skipped subtrees, creates nodes in increasing document order, and
    /// ends with the parsed tree minus the dropped and skipped nodes; without skipping, every node has
    /// the order number of the parsed tree.
    /// </summary>
    [TestMethod]
    public void TestDropAndSkip()
    {
        new PropertyChecker().SetTries(300).ForAll(Documents(), Generators.Longs(), Generators.Longs(), Generators.Booleans(), (xml, dropMask, skipMask, noSkip) =>
        {
            var bytes = Encoding.UTF8.GetBytes(xml);
            // Skip about one element in four
            var skipMaskCount = noSkip ? 0 : skipMask & long.RotateLeft(skipMask, 17);
            var parsed = XdmParser.Parse(new MemoryStream(bytes));
            var expectedEvents = new List<string>();
            var excluded = new HashSet<IXdmNode>(ReferenceEqualityComparer.Instance);
            Simulate(parsed, dropMask, skipMaskCount, expectedEvents, excluded);

            var events = new List<string>();
            using var reader = XdmStreamReader.Open(new MemoryStream(bytes));
            var eventCount = 0;
            var lastOrder = 0;
            Event eventType;
            while ((eventType = reader.Next()) != Event.End)
            {
                var node = reader.Node;
                events.Add(DescribeEvent(eventType, node, reader.Depth));
                var decision = IsSet(eventType == Event.Enter ? skipMaskCount : dropMask, eventCount++);
                if (eventType == Event.Exit)
                    Assert.IsGreaterThanOrEqualTo(node.Order, node.EndOrder, xml);
                else
                {
                    // Created in document order
                    Assert.IsGreaterThan(lastOrder, node.Order, xml);
                    lastOrder = node.Order;
                    if (node.AttributeCount > 0)
                        lastOrder = node.GetAttributeAtIndex(node.AttributeCount - 1).Order;
                }
                if (decision)
                {
                    if (eventType == Event.Enter)
                        reader.SkipSubtree();
                    else
                        reader.Drop(node);
                    Assert.IsNull(node.Parent, xml);
                }
            }
            CollectionAssert.AreEqual(expectedEvents, events, xml);
            CollectionAssert.AreEqual(
                DescribeRemaining(parsed, excluded, skipMaskCount == 0),
                DescribeRemaining(reader.Document, new HashSet<IXdmNode>(ReferenceEqualityComparer.Instance), skipMaskCount == 0),
                xml);
        });
    }
}
