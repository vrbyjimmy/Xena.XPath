// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Fn.FnTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnMath.</summary>
[TestClass]
public sealed class FnMathTest
{
    [TestMethod]
    public void TestBasics()
    {
        AssertTyped("double:3.141592653589793", "math:pi()");
        AssertTyped("", "math:exp(())");
        AssertTyped("double:1", "math:exp(0)");
        AssertTyped("double:23.140692632779267", "math:exp(math:pi())");
        AssertTyped("double:1.0E-10", "math:exp10(-10)");
        AssertTyped("double:-INF", "math:log(0)");
        AssertTyped("double:NaN", "math:log(-1)");
        AssertTyped("double:3", "math:log10(1e3)");
        AssertTyped("double:-0", "math:sqrt(-0.0e0)");
        AssertTyped("double:NaN", "math:sqrt(-1)");
        AssertTyped("double:0", "math:sin(0)");
        AssertTyped("double:1", "math:cos(0)");
        AssertTyped("double:NaN", "math:asin(2)");
        AssertTyped("double:3.141592653589793", "math:acos(-1)");
        AssertTyped("double:0.7853981633974483", "math:atan(1)");
        AssertTyped("double:-3.141592653589793", "math:atan2(-0.0e0, -1)");
        AssertXPathError("XPTY0004", "math:atan2((), 1)");
    }

    [TestMethod]
    public void TestPow()
    {
        AssertTyped("", "math:pow((), 93.7)");
        AssertTyped("double:8", "math:pow(2, 3)");
        AssertTyped("double:-8", "math:pow(-2, 3)");
        AssertTyped("double:0.125", "math:pow(2, -3)");
        AssertTyped("double:INF", "math:pow(0, -3)");
        AssertTyped("double:-INF", "math:pow(-0e0, -3)");
        AssertTyped("double:1", "math:pow(xs:double('NaN'), 0)");
        AssertTyped("double:1", "math:pow(1, xs:double('NaN'))");
        AssertTyped("double:1", "math:pow(-1, xs:double('INF'))");
        AssertTyped("double:1", "math:pow(-1, xs:double('-INF'))");
        AssertTyped("double:NaN", "math:pow(-2.5e0, 2.00000001e0)");
        AssertTyped("double:0", "math:pow(0.5, xs:double('INF'))");
        Assert.AreEqual(1.0, FnMath.Pow(1, double.PositiveInfinity), 0);
    }
}
