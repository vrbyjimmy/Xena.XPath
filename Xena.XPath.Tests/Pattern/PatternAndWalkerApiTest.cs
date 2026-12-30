// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Pattern;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Pattern;

/// <summary>
/// Test of the public API of compiled patterns (their properties, text and explanation of the parts
/// in parentheses) and of the expression walker (children, functions referred to by name, the focus
/// an expression depends on).
/// </summary>
[TestClass]
public sealed class PatternAndWalkerApiTest
{
    private static IExpr Expr(string expr)
    {
        return XPathCompiler.Compile(expr, new StaticContext()).Expression;
    }

    [TestMethod]
    public void TestPatternProperties()
    {
        var sc = new StaticContext();
        var union = (CompiledXsltPattern)XsltPatternParser.Parse("a | b/c", sc);
        Assert.AreEqual("a | b/c", union.ToString());
        Assert.IsTrue(union.IsCanMatchTestedByMatches);
        var kind = (CompiledXsltPattern)XsltPatternParser.Parse("text()", sc);
        Assert.IsTrue(kind.IsMatchedByNodeKind);
        var named = (CompiledXsltPattern)XsltPatternParser.Parse("a", sc);
        Assert.IsFalse(named.IsMatchedByNodeKind);
        var predicate = (CompiledXsltPattern)XsltPatternParser.Parse(".[. instance of xs:integer]", sc);
        Assert.IsFalse(predicate.IsCanMatchTestedByMatches);
    }

    [TestMethod]
    public void TestExplainedParts()
    {
        var sc = new StaticContext();
        var names = XsltPatternParser.Parse("a | b | c", sc).Explain(new ExplainNode("root"));
        Assert.IsTrue(names.AsText.Contains("a b c"), names.AsText);
        var parts = XsltPatternParser.Parse("(a[@x = 1] except b[@y = 2])/c[@z = 3]", sc).Explain(new ExplainNode("root"));
        var text = parts.AsText;
        Assert.IsTrue(text.Contains("@x = 1") && text.Contains("@y = 2") && text.Contains("@z = 3"), text);
        Assert.IsTrue(text.IndexOf("@x = 1", StringComparison.Ordinal) < text.IndexOf("@z = 3", StringComparison.Ordinal), text);
    }

    [TestMethod]
    public void TestWalker()
    {
        var children = ExprWalker.GetAllChildren(Expr("1 + abs(2)"));
        Assert.AreEqual(2, children.Count);
        Assert.IsTrue(ExprWalker.ContainsFunction(Expr("map{'k': upper-case#1}"), n => n.LocalName == "upper-case"));
        Assert.IsFalse(ExprWalker.ContainsFunction(Expr("map{'k': upper-case#1}"), n => n.LocalName == "lower-case"));
        Assert.IsTrue(ExprWalker.IsOuterFocusIndependent(Expr("1 + 2"), c => true));
        Assert.IsFalse(ExprWalker.IsOuterFocusIndependent(Expr("@a"), c => true));
        // An expression of the context item alone, not of its position or other items
        Assert.IsTrue(ExprWalker.IsDeterminedByContextItem(Expr("@a = 1"), c => true));
        Assert.IsTrue(ExprWalker.IsDeterminedByContextItem(Expr("a[@b]/c[d]"), c => true));
        Assert.IsTrue(ExprWalker.IsDeterminedByContextItem(Expr("(a, b)[@c]"), c => true));
        Assert.IsFalse(ExprWalker.IsDeterminedByContextItem(Expr("a[position() = 1]"), c => c.Name.LocalName != "position"));
        Assert.IsFalse(ExprWalker.IsDeterminedByContextItem(Expr("a/(b[last()])"), c => c.Name.LocalName != "last"));
        Assert.IsFalse(ExprWalker.IsDeterminedByContextItem(Expr("(a, b)[last()]"), c => c.Name.LocalName != "last"));
        Assert.IsFalse(ExprWalker.IsDeterminedByContextItem(Expr("name#1"), c => true));
        Assert.IsFalse(ExprWalker.IsDeterminedByContextItem(Expr("function() { . }"), c => true));
        Assert.IsFalse(ExprWalker.IsDeterminedByContextItem(Expr("substring(?, 1)"), c => true));
    }
}
