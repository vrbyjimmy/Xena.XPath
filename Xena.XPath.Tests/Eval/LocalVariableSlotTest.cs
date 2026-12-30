// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test the variables an expression binds itself (<c>for</c>, <c>let</c>, quantifiers,
/// inline function parameters), which are bound by slot in a frame that is changed in place: the
/// cases where that could show a wrong binding.
/// </summary>
[TestClass]
public sealed class LocalVariableSlotTest
{
    private static string EvalExpr(string expr)
    {
        var sc = new StaticContext().DeclareVariable(new XdmQName("ext"));
        var dc = new DynamicContext(sc).WithVariable(new XdmQName("ext"), XdmSequence.Of(XdmAtomic.Integer(5)));
        var sb = new StringBuilder();
        foreach (var item in XPathCompiler.Compile(expr, sc).Evaluate(dc))
        {
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(Atomizer.GetStringValue(item));
        }
        return sb.ToString();
    }

    [TestMethod]
    public void TestShadowing()
    {
        Assert.AreEqual("3 4 3 4", EvalExpr("for $a in (1, 2) return for $a in (3, 4) return $a"));
        Assert.AreEqual("11 12 21 22", EvalExpr("for $a in (1, 2) return (for $b in (1, 2) return $a * 10 + $b)"));
        Assert.AreEqual("2 1", EvalExpr("let $x := 1 return (let $x := 2 return $x, $x)"));
        Assert.AreEqual("7 5", EvalExpr("(let $ext := 7 return $ext), $ext"));
        Assert.AreEqual("3", EvalExpr("let $x := 1 return function ($x) { $x } (2) + $x"));
        Assert.AreEqual("2", EvalExpr("let $a := 1, $b := $a + 1 return $b"));
    }

    [TestMethod]
    public void TestQuantified()
    {
        Assert.AreEqual("true", EvalExpr("some $x in (1, 2), $y in (3, 4) satisfies $x + $y = 6"));
        Assert.AreEqual("false", EvalExpr("every $x in (1, 2), $y in (3, 4) satisfies $x + $y lt 6"));
        Assert.AreEqual("true", EvalExpr("every $x in (1, 2) satisfies some $x in ($x, 9) satisfies $x = 9"));
        Assert.AreEqual("1 2", EvalExpr("for $i in (1, 2, 3) return $i[some $j in (1, 2) satisfies $j = $i]"));
    }

    [TestMethod]
    public void TestClosuresKeepTheirIteration()
    {
        Assert.AreEqual("10 20 30", EvalExpr("let $fs := for $i in 1 to 3 return function () { $i * 10 } return $fs ! .()"));
        Assert.AreEqual("111 112", EvalExpr("for $a in (1, 2) return function ($b) { function ($c) { $a + $b + $c } } (10) (100)"));
        // A variable of a function body captured by a function created in it
        Assert.AreEqual("9", EvalExpr("function ($x) { let $y := $x * 2 return function () { $y + $x } } (3) ()"));
        // Two levels out, through the closure of the enclosing function
        Assert.AreEqual("1 2", EvalExpr("for $a in (1, 2) return function () { function () { $a } } () ()"));
        Assert.AreEqual("3 2 1", EvalExpr("let $neg := -1 return sort ((3, 1, 2), (), function ($v) { $v * $neg })"));
    }

    [TestMethod]
    public void TestRecursiveFunctionItems()
    {
        // Every call has its own frame: the outer call's $n and $i are unchanged after the inner one
        Assert.AreEqual("10", EvalExpr("let $f := function ($f, $n) { if ($n = 0) then 0 else $n + $f ($f, $n - 1) } return $f ($f, 4)"));
        Assert.AreEqual("21", EvalExpr("let $s := function ($s, $n) { sum (for $i in 1 to 2 return if ($n = 0) then 0 else $s ($s, $n - 1) + $i) }" +
            " return $s ($s, 3)"));
    }

    [TestMethod]
    public void TestMemoisedCallPerBinding()
    {
        Assert.AreEqual("a aa aaa", EvalExpr("for $i in 1 to 3 return string-join ((1 to $i) ! 'a')"));
        Assert.AreEqual("A A AA AA", EvalExpr("for $s in ('a', 'aa') return for $j in 1 to 2 return upper-case ($s)"));
    }
}
