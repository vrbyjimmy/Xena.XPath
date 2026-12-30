// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ops;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Context;

/// <summary>
/// Test class for the step limit of DynamicContext and plain XPath on
/// the threads of LargeStackRunner.
/// </summary>
[TestClass]
public sealed class DynamicContextStepLimitTest
{
    private const string Recursion = "let $f := function ($f, $n) { if ($n = 0) then 'done' else $f ($f, $n - 1) } return $f ($f, 200)";

    private static void AssertStepLimit(CompiledXPath xPath, long maxSteps)
    {
        var ctx = xPath.CreateDynamicContext();
        ctx.SetMaxSteps(maxSteps);
        try
        {
            xPath.Evaluate(ctx);
            Assert.Fail("The step limit must stop " + xPath.Source);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPDY0130", ex.Code);
            Assert.IsTrue(ex.Message.Contains("step limit"), ex.Message);
        }
    }

    [TestMethod]
    public void TestUnlimitedByDefault()
    {
        var xPath = XPathCompiler.Compile("sum (for $i in 1 to 10000 return $i)", new StaticContext());
        var ctx = xPath.CreateDynamicContext();
        Assert.AreEqual(DynamicContext.UnlimitedSteps, ctx.MaxSteps);
        Assert.AreEqual("50005000", Atomizer.GetStringValue(xPath.Evaluate(ctx)[0]));
        Assert.IsTrue(ctx.StepCount >= 10000);
    }

    [TestMethod]
    public void TestLoopAndRecursionAreLimited()
    {
        AssertStepLimit(XPathCompiler.Compile("sum (for $i in 1 to 10000 return $i)", new StaticContext()), 1000);
        AssertStepLimit(XPathCompiler.Compile("every $i in 1 to 10000 satisfies $i gt 0", new StaticContext()), 1000);
        AssertStepLimit(XPathCompiler.Compile("count ((1 to 10000)[. mod 2 = 0])", new StaticContext()), 1000);
        var recursion = XPathCompiler.Compile(Recursion, new StaticContext());
        AssertStepLimit(recursion, 100);
        // Enough steps: the same expression succeeds
        var ctx = recursion.CreateDynamicContext();
        ctx.SetMaxSteps(100_000);
        Assert.AreEqual("done", Atomizer.GetStringValue(recursion.Evaluate(ctx)[0]));
    }

    [TestMethod]
    public void TestLimitIsSharedByDerivedContexts()
    {
        // No memoised call or filter: a built-in call with a focus-free argument and a filter without position() would be
        // evaluated once per run (CallMemo)
        var xPath = XPathCompiler.Compile("(1 to 600)[. mod 2 = 0 and position() le 600]", new StaticContext());
        var ctx = xPath.CreateDynamicContext();
        ctx.SetMaxSteps(1000);
        Assert.AreEqual(300, xPath.Evaluate(ctx).Count);
        Assert.IsTrue(ctx.StepCount >= 600);
        // The second evaluation with a derived context counts on
        try
        {
            xPath.Evaluate(ctx.WithFocus(null, 0, 0));
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPDY0130", ex.Code);
        }
    }
}
