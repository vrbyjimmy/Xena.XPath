// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Pattern;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Pattern;

/// <summary>
/// The general search of PatternMatcher for patterns whose steps are parenthesised set
/// expressions (an <c>except</c> gives every node but some as the contexts of a step), rooted
/// patterns and numeric predicates of other types than xs:integer. Each pattern matches the same
/// nodes as a reference pattern written with predicates.
/// </summary>
[TestClass]
public sealed class PatternSearchBranchTest
{
    private static readonly XdmQName VarD = new XdmQName("d");

    private static readonly string Doc = "<r x='0'>" +
        "<a x='1'><b x='2'>t</b><b/><c x='3'><b x='4'/></c></a>" +
        "<b x='5'><a/></b>" +
        "<d><a x='6'><b/><b x='7'/></a></d>" +
        "</r>";

    /// <summary>Pattern and its reference.</summary>
    private static readonly string[][] Cases = [
        [ "(node() except a)/b", "b[not(parent::a)]" ],
        [ "(node() except a)//b", "b[ancestor::node()[not(self::a)]]" ],
        [ "(node() except (a | r))/b", "b[not(parent::a or parent::r)]" ],
        [ "(* except c)/b", "b[parent::*[not(self::c)]]" ],
        [ "(node() except a)/b/@x", "b[not(parent::a)]/@x" ],
        [ "(node() except node())/b", "b[false()]" ],
        [ "$d/(node() except a)/b", "$d/*/b" ],
        [ "$d//(node() except a)/b", "$d//b[not(parent::a)]" ],
        [ "$d/r/(node() except node())/b", "b[false()]" ],
        [ "/(node() except d)/a", "/*[not(self::d)]/a" ],
        [ "/(node() except r)/a", "/r/a[false()]" ],
        [ "@x except @x[. = '1']", "@x[. != '1']" ],
        [ "node() except (/ | /r)", "node()[not(self::document-node()) and not(self::r[parent::document-node()])]" ],
        [ "b[1.0]", "b[1]" ],
        [ "b[1e0]", "b[1]" ],
        [ "b[xs:decimal('2')]", "b[2]" ],
        [ "a/b[false()]", "b[false()]" ],
        [ "(a | b) intersect (b | c)", "b" ],
        [ "(a | b) except b", "a" ],
    ];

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
    public void TestSameAsReference()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        // A parentless tree too: no document node for "/" and "$d"
        var r = IXdmNode.CreateElement(new XdmQName("r"));
        var b = IXdmNode.CreateElement(new XdmQName("b"));
        b.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "9"));
        r.AppendChild(b);
        nodes.AddRange(CollectNodes(r));
        var sc = new StaticContext().DeclareVariable(VarD);
        var ctx = new DynamicContext(sc).WithVariable(VarD, XdmSequence.Of(doc));
        foreach (var @case in Cases)
        {
            var expected = MatchesImpl(XsltPatternParser.Parse(@case[1], sc), nodes, ctx);
            Assert.AreEqual(expected, MatchesImpl(XsltPatternParser.Parse(@case[0], sc), nodes, ctx), @case[0]);
        }
    }

    /// <summary>Patterns of absolute and rooted paths in parenthesised steps: their contexts are all nodes or all but some.</summary>
    private static readonly string[] Patterns = [
        "(/r/a)/b",
        "(/r/a except c)/b",
        "(/r/a except a)/b",
        "(/r/a except /r/a)/b",
        "(/r/a | c)/b",
        "(/r/* except /r/b)//b",
        "(/r/* except /r/b)/a/b",
        "($d/r/a except c)/b",
        "($d/r/a except $d/r/a)/b",
        "($d/r/* except $d/r/b)/b",
        "($d/r/a except $d/r/a)//b",
        "(/r/a except /r/a)//b",
        "(/r/a except /r/a)//@x",
        "(/r/a except c)//@x",
        "(/r/a except c)[@x]/b",
        "(/r/a except c)[@x = '9']/b",
        "(/r/a except c)/b/c/b",
        "/r/(a except c)/b",
        "$d/(r except r)/a",
        "$d//(a except b)/b",
        "(/r/a except r/a)/b",
        "(/r/a except (r/a | a))/b",
        "/(/r/a except a)/b",
        "/(/r/a except r/a)/b",
        "/(/r except r)/a",
        "$d/(/r/a except a)/b",
        "$d/(/r/a except r/a)/b",
        "$d/(/r except r)/a",
        "(/r/a except r/a)/b/@x",
        "(/r/a except a)/node()",
        "(//a except a)/b",
        "(//b except b)/@x",
        "(//@x except @x)",
        "c/(/r/a except a)/b",
        "c//(/r/a except a)/b",
        "(a except c) | b",
        "b | (a except d/a)",
        "(a except d/a) | (b except c/b)",
        "a/b[string(@x)]",
        "a/b[@x][string(@x)]",
        "/r/a/b[string(@x)]",
    ];

    /// <summary>
    /// The reference: a node matches a pattern if the pattern, evaluated as an expression from the root
    /// of the node's tree or one of its descendants, selects it.
    /// </summary>
    private static bool Reference(string pattern, IXdmNode node, StaticContext sc, IXdmNode doc)
    {
        var n = new XdmQName("n");
        var xsc = new StaticContext().DeclareVariable(VarD).DeclareVariable(n);
        var xp = XPathCompiler.Compile("exists($n intersect (root($n)/descendant-or-self::node() ! (" + pattern + ")))", xsc);
        var ctx = xp.CreateDynamicContext().WithVariable(VarD, XdmSequence.Of(doc)).WithVariable(n, XdmSequence.Of(node));
        try
        {
            return xp.EvaluateEffectiveBooleanValue(ctx);
        }
        catch (XPathException ex) when (ex.Code == "XPDY0050")
        {
            // "/" in a tree without a document node
            return false;
        }
    }

    [TestMethod]
    public void TestParenthesisedPathsSameAsExpressions()
    {
        var doc = XdmParser.Parse(Doc);
        var nodes = CollectNodes(doc);
        var r = IXdmNode.CreateElement(new XdmQName("r"));
        var a = IXdmNode.CreateElement(new XdmQName("a"));
        var b = IXdmNode.CreateElement(new XdmQName("b"));
        b.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "9"));
        r.AppendChild(a);
        a.AppendChild(b);
        nodes.AddRange(CollectNodes(r));
        var sc = new StaticContext().DeclareVariable(VarD);
        var ctx = new DynamicContext(sc).WithVariable(VarD, XdmSequence.Of(doc));
        foreach (var pattern in Patterns)
        {
            var compiled = XsltPatternParser.Parse(pattern, sc);
            var expected = new StringBuilder();
            var actual = new StringBuilder();
            for (var i = 0; i < nodes.Count; ++i)
            {
                if (Reference(pattern, nodes[i], sc, doc))
                    expected.Append(i).Append(' ');
                if (compiled.Matches(nodes[i], ctx))
                    actual.Append(i).Append(' ');
            }
            Assert.AreEqual(expected.ToString(), actual.ToString(), pattern);
        }
    }

    [TestMethod]
    public void TestMatchedNodesOfExcept()
    {
        var doc = XdmParser.Parse(Doc);
        var sc = new StaticContext();
        var ctx = new DynamicContext(sc);
        var pattern = XsltPatternParser.Parse("(node() except a)/b", sc);
        var b2 = doc.GetChildAtIndex(0).GetChildAtIndex(1);
        Assert.AreEqual("5", b2.GetAttribute(null, "x")!.StringValue);
        Assert.IsTrue(pattern.Matches(b2, ctx));
        Assert.IsFalse(pattern.Matches(doc.GetChildAtIndex(0).GetChildAtIndex(0).GetChildAtIndex(0), ctx));
    }
}
