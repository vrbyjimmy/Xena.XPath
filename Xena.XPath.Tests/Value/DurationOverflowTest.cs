// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Value;

/// <summary>A duration of long.MinValue months has no magnitude of a long: arithmetic that would make one is FODT0002, never an OverflowException.</summary>
[TestClass]
public sealed class DurationOverflowTest
{
    [TestMethod]
    public void ArithmeticToTheSmallestMonthsIsFODT0002()
    {
        XPathTestEval.AssertError("FODT0002", "xs:yearMonthDuration('-P768614336404564650Y7M') - xs:yearMonthDuration('P1M')");
        XPathTestEval.AssertError("FODT0002", "xs:yearMonthDuration('-P768614336404564650Y7M') + xs:yearMonthDuration('-P1M')");
        Assert.AreEqual("-P768614336404564650Y7M", XPathTestEval.EvalString("xs:yearMonthDuration('-P768614336404564650Y6M') - xs:yearMonthDuration('P1M')"));
    }
}
