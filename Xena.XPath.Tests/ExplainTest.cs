// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests;

/// <summary>
/// Test class for CompiledXPath.explain() and ExplainNode: each decision of the
/// compilation that the explanation shows.
/// </summary>
[TestClass]
public sealed class ExplainTest
{
    private static ExplainNode ExplainImpl(string expr)
    {
        var sc = new StaticContext();
        sc.DeclareVariable(new XdmQName("list"));
        return XPathCompiler.Compile(expr, sc).Explain();
    }

    private static string Attr(ExplainNode root, string nodeText, string attr)
    {
        var node = root.FindFirst(nodeText);
        Assert.IsNotNull(node, nodeText + " in\n" + root.AsText);
        return node.GetAttribute(attr)!;
    }

    [TestMethod]
    public void TestRoot()
    {
        var root = ExplainImpl("1 + 2");
        Assert.AreEqual("xpath", root.Name);
        Assert.AreEqual("1 + 2", root.GetAttribute("source"));
        Assert.AreEqual(1, root.ChildCount);
        Assert.AreEqual("binary", root.AllChildren.First().Name);
    }

    [TestMethod]
    public void TestPaths()
    {
        Assert.AreEqual("depth-first walk, attributes directly", Attr(ExplainImpl("exists(a/b/@c)"), "path", "exists"));
        Assert.AreEqual("from the context node, children directly", Attr(ExplainImpl("exists(b)"), "path", "exists"));
        Assert.AreEqual("from the context node, first node", Attr(ExplainImpl("exists(preceding::x)"), "path", "exists"));
        Assert.AreEqual("full evaluation (attribute index)", Attr(ExplainImpl("//@x"), "path", "exists"));
        Assert.AreEqual("x", Attr(ExplainImpl("preceding::x"), "step", "name-index"));
        Assert.AreEqual("b", Attr(ExplainImpl("a//b"), "path", "empty-by-name-index"));
        Assert.AreEqual("a//b", Attr(ExplainImpl("a//b"), "path", "expr"));
    }

    [TestMethod]
    public void TestSelfAndParentSteps()
    {
        Assert.AreEqual("from the context node, context node directly", Attr(ExplainImpl("exists(self::a)"), "path", "exists"));
        Assert.AreEqual("from the context node, parent directly", Attr(ExplainImpl("exists(parent::a[@x])"), "path", "exists"));
    }

    [TestMethod]
    public void TestLogical()
    {
        var and = ExplainImpl("@a and @b and (@c and @d)");
        Assert.AreEqual("and", Attr(and, "logical", "operator"));
        // The chain is one node with all four operands
        Assert.AreEqual(4, and.FindFirst("logical")!.ChildCount);
        Assert.IsNull(Attr(and, "logical", "dispatch"));

        var or = ExplainImpl("(self::a and parent::r[not(parent::*)]) or (self::b and parent::a) or self::c or" +
            " parent::d[@x] or @y = 1");
        Assert.AreEqual("or", Attr(or, "logical", "operator"));
        Assert.AreEqual("by name: 3 self names, 1 parent names, 1 other operands", Attr(or, "logical", "dispatch"));
        // Fewer than four operands with a name test: no dispatch
        Assert.IsNull(Attr(ExplainImpl("self::a or self::b or self::c or @y"), "logical", "dispatch"));
    }

    [TestMethod]
    public void TestPredicates()
    {
        var root = ExplainImpl("//line[@id = 'x'][position() > 1][1][@y][$list][count(*) > 2]");
        var sb = new StringBuilder();
        foreach (var step in root.FindFirst("path")!.AllChildren)
            foreach (var predicate in step.AllChildren)
                if ("predicate".Equals(predicate.GetAttribute("role")))
                    sb.Append(predicate.GetAttribute("evaluation")).Append('|');
        Assert.AreEqual("candidate comparison|position range|position literal|attribute or child test|once for all items|per item|", sb.ToString());
    }

    [TestMethod]
    public void TestCalls()
    {
        var exists = ExplainImpl("exists(//a)");
        Assert.AreEqual("built-in", Attr(exists, "function-call", "function"));
        Assert.AreEqual("early exit", Attr(exists, "function-call", "evaluation"));
        Assert.AreEqual("per run", Attr(ExplainImpl("count($list[. = 1])"), "function-call", "memo"));
        Assert.AreEqual("function item", Attr(ExplainImpl("abs#1"), "named-function-ref", "kept"));
    }

    [TestMethod]
    public void TestLiteralStringComparison()
    {
        var fast = "string comparison with literals (strings, untyped values; codepoint collation)";
        Assert.AreEqual(fast, Attr(ExplainImpl("normalize-space(@x) = 'a'"), "comparison", "evaluation"));
        Assert.AreEqual(fast, Attr(ExplainImpl("('a', 'b') != a"), "comparison", "evaluation"));
        Assert.IsNull(Attr(ExplainImpl("@x = 1"), "comparison", "evaluation"));
        Assert.IsNull(Attr(ExplainImpl("@x eq 'a'"), "comparison", "evaluation"));
        Assert.AreEqual("string comparison if one operand is one string or untyped value (strings, untyped values; codepoint collation)", Attr(ExplainImpl("@x = @y"), "comparison", "evaluation"));
        Assert.IsNull(Attr(ExplainImpl("@x < @y"), "comparison", "evaluation"));
    }

    [TestMethod]
    public void TestConstantsAndVariables()
    {
        Assert.AreEqual("built once", Attr(ExplainImpl("('info', 'warning')"), "sequence", "constant"));
        Assert.AreEqual("built once", Attr(ExplainImpl("map { 'a' : 1 }"), "map-constructor", "constant"));
        Assert.IsNull(Attr(ExplainImpl("map { 'a' : $list }"), "map-constructor", "constant"));
        Assert.AreEqual("by name", Attr(ExplainImpl("$list"), "var-ref", "lookup"));
        var let = ExplainImpl("let $a := 1 return $a + 1");
        Assert.AreEqual("1", Attr(let, "local-frame", "frame-size"));
        Assert.AreEqual("expression frame slot 0", Attr(let, "local-var-ref", "lookup"));
        Assert.AreEqual("$a", Attr(let, "binding", "name"));
    }

    [TestMethod]
    public void TestOtherShapes()
    {
        Assert.AreEqual("one general comparison", Attr(ExplainImpl("some $c in $list satisfies $c = @code"), "quantified", "evaluation"));
        Assert.IsNull(Attr(ExplainImpl("some $c in $list satisfies $c = $c"), "quantified", "evaluation"));
        Assert.AreEqual("one pass per axis, tests by node kind", Attr(ExplainImpl("@*|node()"), "set", "evaluation"));
        Assert.AreEqual("one pass per axis", Attr(ExplainImpl("@x|a"), "set", "evaluation"));
        Assert.AreEqual("node identity (generate-id)", Attr(ExplainImpl("generate-id(.) = generate-id(..)"), "comparison", "evaluation"));
        Assert.AreEqual("first passing item", Attr(ExplainImpl("$list[. > 1]"), "filter", "exists"));
        Assert.AreEqual("$a", Attr(ExplainImpl("let $a := 1 return function () { $a }"), "inline-function", "captures"));
    }

    [TestMethod]
    public void TestDepthLimit()
    {
        var sb = new StringBuilder("1");
        for (var i = 0; i < 300; ++i)
            sb.Append(" + 1");
        var root = ExplainImpl(sb.ToString());
        Assert.IsNotNull(root.FindFirst("binary"), root.AsText);
        var truncated = false;
        var node = root;
        while (node.ChildCount > 0)
        {
            node = node.AllChildren.FirstOrDefault();
            if ("true".Equals(node!.GetAttribute("truncated")))
                truncated = true;
        }
        Assert.IsTrue(truncated);
    }

    [TestMethod]
    public void TestWriters()
    {
        var root = new ExplainNode("a");
        root.SetAttribute("x", "1 \"q\" <&>\n");
        root.AddChild("b").SetAttribute("y", "2");
        root.AddChild("c");
        Assert.AreEqual("a x=\"1 \\\"q\\\" <&>\\n\"\n  b y=\"2\"\n  c\n", root.AsText);
        Assert.AreEqual("<a x=\"1 &quot;q&quot; &lt;&amp;&gt;&#xA;\">\n  <b y=\"2\"/>\n  <c/>\n</a>\n", root.AsXml);
        root.SetAttribute("x", null);
        Assert.IsNull(root.GetAttribute("x"));
        Assert.AreEqual(2, root.ChildCount);
    }
}
