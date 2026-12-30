// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Pattern;

namespace Xena.XPath.Tests.Pattern;

/// <summary>
/// The direct matcher of simple path patterns and the predicates distributed over a parenthesised
/// union change no match result. The reference is the same pattern with an additional, always true
/// predicate <c>[position() ge 1]</c>, which keeps it on the general search.
/// </summary>
[TestClass]
public sealed class PatternDirectMatchTest
{
    private static readonly XdmQName VarN = new XdmQName("n");

    private static readonly string Doc = "<r x='0'>" +
        "<a x='1'><b x='2'>t</b><b/><c x='3'><b x='4'/></c></a>" +
        "<b x='5'><a/></b>" +
        "<d><a x='6'><b/><b x='7'/></a></d>" +
        "</r>";

    /// <summary>Pattern and its reference on the general search.</summary>
    private static readonly string[][] Cases = [ [ "b[@x]", "b[@x][position() ge 1]" ],
                                                                                            [ "a/b", "a/b[position() ge 1]" ],
                                                                                            [ "a/b[@x = '2']", "a/b[@x = '2'][position() ge 1]" ],
                                                                                            [ "a/b[1]", "a/b[1][position() ge 1]" ],
                                                                                            [ "a/b[$n]", "a/b[$n][position() ge 1]" ],
                                                                                            // Predicates on several steps, by their effective boolean value or by value
                                                                                            [ "a[b]/b[@x]", "a[b]/b[@x][position() ge 1]" ],
                                                                                            [ "/r/a[@x = '1']/c/b", "/r/a[@x = '1']/c/b[position() ge 1]" ],
                                                                                            [ "a[c][not(b/@x = '9')]/b", "a[c][not(b/@x = '9')]/b[position() ge 1]" ],
                                                                                            [ "a[b/@x = ('2', '4')][c]/c/b", "a[b/@x = ('2', '4')][c]/c/b[position() ge 1]" ],
                                                                                            [ "a['s']/b[@x]", "a['s']/b[@x][position() ge 1]" ],
                                                                                            [ "a[()]/b", "a[()]/b[position() ge 1]" ],
                                                                                            [ "/r/a/b", "/r/a/b[position() ge 1]" ],
                                                                                            [ "/r/b/a", "/r/b/a[position() ge 1]" ],
                                                                                            [ "/b", "/b[position() ge 1]" ],
                                                                                            [ "/r", "/r[position() ge 1]" ],
                                                                                            [ "r", "r[position() ge 1]" ],
                                                                                            [ "r/b", "r/b[position() ge 1]" ],
                                                                                            [ "a/@x", "a/@x[position() ge 1]" ],
                                                                                            [ "@x[. = '1']", "@x[. = '1'][position() ge 1]" ],
                                                                                            [ "a/b/text()", "a/b/text()[position() ge 1]" ],
                                                                                            [ "*/b[@x]", "*/b[@x][position() ge 1]" ],
                                                                                            [ "(a/b | c/b)[@x]", "(a/b | c/b)[@x][position() ge 1]" ],
                                                                                            [ "(/r/a/b | /r/d/a/b)[not(@x)]",
                                                                                                "(/r/a/b | /r/d/a/b)[not(@x)][position() ge 1]" ],
                                                                                            [ "(a | b)[@x][c or b]", "(a | b)[@x][c or b][position() ge 1]" ],
                                                                                            [ "((a | b)[@x] | d)[*]", "((a | b)[@x] | d)[*][position() ge 1]" ],
                                                                                            [ "(b)[@x = ('2', '5')]", "(b)[@x = ('2', '5')][position() ge 1]" ],
                                                                                            [ "(a/b[1] | c/b)[@x]", "(a/b[1] | c/b)[@x][position() ge 1]" ],
                                                                                            [ "(a//b | @x)[. != '1']", "(a//b | @x)[. != '1'][position() ge 1]" ],
                                                                                            [ "(a | b)", "(a | b)[position() ge 1]" ],
                                                                                            [ "(a/b | c/b)[$n]", "(a/b | c/b)[$n][position() ge 1]" ],
                                                                                            // A descendant step: the predicates of the last step are a pre-test
                                                                                            [ "a//b[@x]", "a//b[@x][position() ge 1]" ],
                                                                                            [ "//b[@x = '2']", "//b[@x = '2'][position() ge 1]" ],
                                                                                            [ "r//@x[. = '1']", "r//@x[. = '1'][position() ge 1]" ],
                                                                                            [ "a//b[$n]", "a//b[$n][position() ge 1]" ],
                                                                                            [ "d//a/b[not(@x)]", "d//a/b[not(@x)][position() ge 1]" ],
                                                                                            [ "r[a]//*[b]", "r[a]//*[b][position() ge 1]" ],
                                                                                            [ "r//*[@x =../@x]", "r//*[@x =../@x][position() ge 1]" ],
                                                                                            [ "r//*[b][@x]", "r//*[b][@x][position() ge 1]" ],
                                                                                            [ "r//*[b][$n]", "r//*[b][$n][position() ge 1]" ],
                                                                                            // "/" has a direct matcher, document-node() keeps the search
                                                                                            [ "/", "document-node()" ],
                                                                                            [ "/ | b[@x]", "document-node() | b[@x][position() ge 1]" ] ];

    /// <summary>All nodes in document order: the node, its attributes, then children.</summary>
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

    /// <summary>A document and a parentless element tree <c>&lt;r x='8'>&lt;b x='9'/>&lt;/r></c>.</summary>
    private static List<IXdmNode> AllNodes()
    {
        var ret = CollectNodes(XdmParser.Parse(Doc));
        var r = IXdmNode.CreateElement(new XdmQName("r"));
        r.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "8"));
        var b = IXdmNode.CreateElement(new XdmQName("b"));
        b.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "9"));
        r.AppendChild(b);
        ret.AddRange(CollectNodes(r));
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
    public void TestSameAsSearch()
    {
        var nodes = AllNodes();
        var sc = new StaticContext().DeclareVariable(VarN);
        foreach (var value in new long[] { 1, 2 })
        {
            var ctx = new DynamicContext(sc).WithVariable(VarN, XdmSequence.Of(XdmAtomic.Integer(value)));
            foreach (var @case in Cases)
            {
                var expected = MatchesImpl(XsltPatternParser.Parse(@case[1], sc), nodes, ctx);
                Assert.AreEqual(expected, MatchesImpl(XsltPatternParser.Parse(@case[0], sc), nodes, ctx), @case[0] + " with $n = " + value);
            }
        }
        // A boolean variable is decided by the direct matcher
        var boolCtx = new DynamicContext(sc).WithVariable(VarN, XdmSequence.Of(XdmAtomic.True));
        Assert.AreEqual(MatchesImpl(XsltPatternParser.Parse("a/b", sc), nodes, boolCtx), MatchesImpl(XsltPatternParser.Parse("a/b[$n]", sc), nodes, boolCtx));
    }

    private static IExpr.PathExpr Path(string pattern)
    {
        var sc = new StaticContext().DeclareVariable(VarN);
        return (IExpr.PathExpr)((CompiledXsltPattern)XsltPatternParser.Parse(pattern, sc)).PatternExpr;
    }

    [TestMethod]
    public void TestDirectPathShapes()
    {
        foreach (var s in new string[] { "a", "/", "a/b[@x]", "/r/a/@x", "@x", "a/b[1]", "a/b[$n]", "a/text()", "child::a/attribute::x" })
            Assert.IsNotNull(PatternMatcher.GetDirectPath(Path(s), null), s);
        foreach (var s in new string[] { "a//b", "//a", "descendant::a", "self::a", "a/b[position() = 1]", "a[last()]", "a[function-lookup(xs:QName('fn:true'), 0)()]", "a/(b)", "(a)", "$n/a", "document-node()", "document-node()/a" })
            Assert.IsNull(PatternMatcher.GetDirectPath(Path(s), null), s);
    }
}
