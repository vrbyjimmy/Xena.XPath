// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Xdm;
using Xena.XPath.Pattern;

namespace Xena.XPath.Tests.Pattern;

/// <summary>
/// The quick rejection of XsltPattern.canMatch(com.helger.phoxtrot.xdm.IXdmItem) and of the
/// path search changes no match result, and XsltPattern.getFinalNames() names every node a
/// pattern can match. The expected match lists were taken from the implementation before the
/// quick rejection.
/// </summary>
[TestClass]
public sealed class PatternQuickRejectTest
{
    private static readonly string Doc = "<r xmlns:p='urn:p' x='0'>" +
        "<a x='1'><b x='2'>t1</b><b><c/></b></a>" +
        "<b y='3'><c x='4'/><p:c/></b>" +
        "<a><a><c/></a></a>" +
        "<!--k--><?pi d?>t2" +
        "</r>";

    /// <summary>Pattern and the indexes of the matching nodes in ._collectNodes(IXdmNode).</summary>
    private static readonly string[][] Cases = [ [ "a", "3 15 16" ],
                                                                                            [ "b", "5 8 10" ],
                                                                                            [ "a/b", "5 8" ],
                                                                                            [ "//b", "5 8 10" ],
                                                                                            [ "/", "0" ],
                                                                                            [ "/r", "1" ],
                                                                                            [ "/r/b", "10" ],
                                                                                            [ "@x", "2 4 6 13" ],
                                                                                            [ "a/@x", "4" ],
                                                                                            [ "@*", "2 4 6 11 13" ],
                                                                                            [ "b | c", "5 8 9 10 12 17" ],
                                                                                            [ "a | @y", "3 11 15 16" ],
                                                                                            [ "b[1]", "5 10" ],
                                                                                            [ "b[last()]", "8 10" ],
                                                                                            [ "b[@x = '2']", "5" ],
                                                                                            [ "b[c][2]", "" ],
                                                                                            [ "*", "1 3 5 8 9 10 12 14 15 16 17" ],
                                                                                            [ "node()", "1 3 5 7 8 9 10 12 14 15 16 17 18 19 20" ],
                                                                                            [ "text()", "7 20" ],
                                                                                            [ "comment()", "18" ],
                                                                                            [ "processing-instruction()", "19" ],
                                                                                            [ "document-node()", "0" ],
                                                                                            [ "document-node(element(r))", "0" ],
                                                                                            [ "element(b)", "5 8 10" ],
                                                                                            [ "attribute(x)", "2 4 6 13" ],
                                                                                            [ "p:*", "14" ],
                                                                                            [ "*:c", "9 12 14 17" ],
                                                                                            [ "a//c", "9 17" ],
                                                                                            [ "(a | b)/c", "9 12 17" ],
                                                                                            [ "b except b[1]", "8" ],
                                                                                            [ "b intersect a/b", "" ],
                                                                                            [ "descendant::c", "9 12 17" ],
                                                                                            [ "r//a/a", "16" ],
                                                                                            [ "self::b", "5 8 10" ] ];

    /// <summary>All nodes in document order: the node, its namespace nodes, attributes, then children.</summary>
    private static List<IXdmNode> CollectNodes(IXdmNode root)
    {
        List<IXdmNode> ret = new();
        Stack<IXdmNode> stack = new();
        stack.Push(root);
        while (stack.Count != 0)
        {
            var node = stack.Pop();
            ret.Add(node);
            for (var i = 0; i < node.AttributeCount; ++i)
                ret.Add(node.GetAttributeAtIndex(i));
            for (var i = node.ChildCount - 1; i >= 0; --i)
                stack.Push(node.GetChildAtIndex(i));
        }
        return ret;
    }

    private static string MatchesImpl(XsltPattern pattern, List<IXdmNode> nodes, DynamicContext ctx)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < nodes.Count; ++i)
            if (pattern.Matches(nodes[i], ctx))
            {
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(i);
            }
        return sb.ToString();
    }

    [TestMethod]
    public void TestSameMatches()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        var sc = new StaticContext().DeclareNamespace("p", "urn:p");
        var ctx = new DynamicContext(sc);
        foreach (var @case in Cases)
        {
            var pattern = XsltPatternParser.Parse(@case[0], sc);
            Assert.AreEqual(@case[1], MatchesImpl(pattern, nodes, ctx), @case[0]);
        }
    }

    /// <summary>A node that canMatch rejects never matches.</summary>
    [TestMethod]
    public void TestRejectedNeverMatches()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        var sc = new StaticContext().DeclareNamespace("p", "urn:p");
        var ctx = new DynamicContext(sc);
        foreach (var @case in Cases)
        {
            var pattern = XsltPatternParser.Parse(@case[0], sc);
            foreach (var node in nodes)
                if (!pattern.CanMatch(node))
                    Assert.IsFalse(pattern.Matches(node, ctx), @case[0]);
        }
    }

    /// <summary>
    /// The final names are given only where every alternative ends in an exact element or attribute
    /// name, and every matching node has one of them.
    /// </summary>
    [TestMethod]
    public void TestFinalNames()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        var sc = new StaticContext().DeclareNamespace("p", "urn:p");
        var ctx = new DynamicContext(sc);
        var a = new XdmQName("a");
        var b = new XdmQName("b");
        var y = new XdmQName("y");
        var names = XsltPatternParser.Parse("a | b[1] | //b | x/@y | p:c", sc).FinalNames;
        Assert.IsNotNull(names);
        Assert.AreSequenceEqual([a, b, new XdmQName("urn:p", "c")], names.ElementNames);
        Assert.AreSequenceEqual([y], names.AttributeNames);
        foreach (var s in new string[] { "*", "p:*", "*:c", "node()", "text()", "element(b)", "attribute(x)", "/", "document-node()", "b except b[1]", "b intersect a/b", "(a | b)/c[1]/(d)", "(a | b)[1]", "(a | b)[position() = 1]", "(a | /)[@x]", "((a)/(b) | c)[@x]", "@*", "namespace::x" })
            Assert.IsNull(XsltPatternParser.Parse(s, sc).FinalNames, s);
        // Parenthesised unions with boolean predicates count as their paths
        var parenNames = XsltPatternParser.Parse("(a | (b[1] | x/@y)[@z = '1'])[c]", sc)
                                                                                                                      .FinalNames;
        Assert.IsNotNull(parenNames);
        Assert.AreSequenceEqual([a, b], parenNames.ElementNames);
        Assert.AreSequenceEqual([y], parenNames.AttributeNames);
        Assert.AreSequenceEqual([a, b], XsltPatternParser.Parse("(a | b)", sc).FinalNames!.ElementNames);
        foreach (var @case in Cases)
        {
            var pattern = XsltPatternParser.Parse(@case[0], sc);
            var final = pattern.FinalNames;
            if (final != null)
                foreach (var node in nodes)
                    if (pattern.Matches(node, ctx))
                        Assert.AreEqual(true, (node.IsElement ? final.ElementNames.Contains(node.Name!)
                                                                                                                            : final.AttributeNames.Contains(node.Name!)), @case[0]);
        }
    }

    /// <summary>
    /// The node kinds of a union pattern are those its last steps can select, <c>/</c> gives
    /// the document node, and every node a pattern matches has one of its kinds.
    /// </summary>
    /// <summary>The node kinds are a set (an EnumSet in Java): their order does not count.</summary>
    private static void AssertKinds(IEnumerable<XdmNodeKind> expected, HashSet<XdmNodeKind>? actual)
    {
        Assert.IsNotNull(actual);
        Assert.IsTrue(actual.SetEquals(expected), string.Join(",", actual));
    }

    [TestMethod]
    public void TestNodeKinds()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        var sc = new StaticContext().DeclareNamespace("p", "urn:p");
        var ctx = new DynamicContext(sc);
        HashSet<XdmNodeKind> childKinds = [XdmNodeKind.Element,
            XdmNodeKind.Text,
            XdmNodeKind.Comment,
            XdmNodeKind.ProcessingInstruction];
        AssertKinds([XdmNodeKind.Document], XsltPatternParser.Parse("/", sc).NodeKinds);
        AssertKinds([XdmNodeKind.Document], XsltPatternParser.Parse("document-node()", sc).NodeKinds);
        AssertKinds([XdmNodeKind.Text], XsltPatternParser.Parse("text()", sc).NodeKinds);
        AssertKinds([XdmNodeKind.Text], XsltPatternParser.Parse("//text()", sc).NodeKinds);
        AssertKinds([XdmNodeKind.Element], XsltPatternParser.Parse("*", sc).NodeKinds);
        AssertKinds([XdmNodeKind.Element], XsltPatternParser.Parse("a/p:b[1]", sc).NodeKinds);
        AssertKinds([XdmNodeKind.Attribute], XsltPatternParser.Parse("@*", sc).NodeKinds);
        AssertKinds(childKinds, XsltPatternParser.Parse("node()", sc).NodeKinds);
        var childAndAttr = new HashSet<XdmNodeKind>(childKinds);
        childAndAttr.Add(XdmNodeKind.Attribute);
        AssertKinds(childAndAttr, XsltPatternParser.Parse("@* | node()", sc).NodeKinds);
        AssertKinds([XdmNodeKind.Document, XdmNodeKind.Text], XsltPatternParser.Parse("/ | text()", sc).NodeKinds);
        // No union of paths, or a path ending in a parenthesised step
        foreach (var s in new string[] { ".", ".[. instance of text()]", "(a)/(b)", "b except b[1]", "(a | b)[1]" })
            Assert.IsNull(XsltPatternParser.Parse(s, sc).NodeKinds, s);
        foreach (var @case in Cases)
        {
            var pattern = XsltPatternParser.Parse(@case[0], sc);
            if (pattern.NodeKinds != null)
                foreach (var node in nodes)
                    if (pattern.Matches(node, ctx))
                        Assert.IsTrue(pattern.NodeKinds.Contains(node.Kind), @case[0]);
        }
    }

    /// <summary>
    /// The parent names are given only where every alternative ends in a child or attribute step after
    /// a child step with an exact name, and the parent of every matching node has one of them.
    /// </summary>
    [TestMethod]
    public void TestParentNames()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        var sc = new StaticContext().DeclareNamespace("p", "urn:p");
        var ctx = new DynamicContext(sc);
        var a = new XdmQName("a");
        var x = new XdmQName("x");
        Assert.AreSequenceEqual([a], XsltPatternParser.Parse("a/*", sc).ParentNames);
        Assert.AreSequenceEqual([a], XsltPatternParser.Parse("/r/a/@*", sc).ParentNames);
        Assert.AreSequenceEqual([a, x], XsltPatternParser.Parse("a/text() | //x/* | a[1]/b", sc).ParentNames);
        Assert.AreSequenceEqual([new XdmQName("urn:p", "c")], XsltPatternParser.Parse("p:c/node()", sc).ParentNames);
        foreach (var s in new string[] { "*", "a", "/a", "a//b", "a/descendant::b", "*/b", "p:*/b", "*:a/b", "a/(b)", "(a)/b", "a/self::b", "a | b/c", "/" })
            Assert.IsNull(XsltPatternParser.Parse(s, sc).ParentNames, s);
        foreach (var @case in Cases)
        {
            var pattern = XsltPatternParser.Parse(@case[0], sc);
            if (pattern.ParentNames != null)
                foreach (var node in nodes)
                    if (pattern.Matches(node, ctx))
                    {
                        var parent = node.Parent;
                        Assert.IsTrue(parent != null && parent.IsElement && pattern.ParentNames.Contains(parent.Name!), @case[0]);
                    }
        }
    }

    /// <summary>The union paths of a pattern from left to right, or an empty list for any other pattern.</summary>
    private static List<IExpr.PathExpr> GetUnionPaths(IExpr pattern)
    {
        List<IExpr.PathExpr> ret = new();
        Stack<IExpr> stack = new();
        stack.Push(pattern);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            if (cur is IExpr.SetExpr set && set.Op == IExpr.SetExpr.SetOp.Union)
            {
                stack.Push(set.Right);
                stack.Push(set.Left);
            }
            else
                if (cur is IExpr.PathExpr path)
                    ret.Add(path);
                else
                    return new();
        }
        return ret;
    }

    /// <summary>
    /// The last step computed once per path (canMatch and the union match) gives the same answer as
    /// computing it from the path for every node. A pattern that is one parenthesised union is opened
    /// into its paths when it is compiled, so its canMatch may reject more than the pre-test of the
    /// parenthesised path, never less.
    /// </summary>
    [TestMethod]
    public void TestPrecomputedLastStep()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        var sc = new StaticContext().DeclareNamespace("p", "urn:p");
        List<string> patterns = new();
        foreach (var @case in Cases)
            patterns.Add(@case[0]);
        patterns.AddRange("(a)", "a | (b)/c", "child::document-node()", "self::document-node()", "attribute::x | namespace::p", "descendant::node()", "descendant-or-self::*", "/descendant::b", "a/document-node()", "a/b/@x | /r/text()");
        foreach (var patternText in patterns)
        {
            var pattern = (CompiledXsltPattern)XsltPatternParser.Parse(patternText, sc);
            var paths = GetUnionPaths(pattern.PatternExpr);
            foreach (var node in nodes)
            {
                var any = paths.Count == 0;
                foreach (var path in paths)
                {
                    var old = PatternMatcher.CanLastStepSelect(path, node);
                    var last = PatternMatcher.GetLastStep(path);
                    Assert.AreEqual(old, last == null || last.CanSelect(node), patternText);
                    any |= old;
                }
                var parenthesised = paths.Count == 1 &&
                    paths.First().Steps.Count == 1 &&
                    paths.First().Steps.First().Postfix != null;
                if (parenthesised)
                {
                    if (pattern.CanMatch(node))
                        Assert.IsTrue(any, patternText);
                }
                else
                    Assert.AreEqual(any, pattern.CanMatch(node), patternText);
            }
        }
    }
}
