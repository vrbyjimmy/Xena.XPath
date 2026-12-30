// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Test of durations multiplied by floats, date arithmetic out of range, encodings that are not supported
/// by the functions of resources, and the equality of date/time values.
/// </summary>
[TestClass]
public sealed class DurationAndResourceBranchTest
{
    [TestMethod]
    [DataRow("xs:dayTimeDuration('PT1H') * xs:float(2.5)", "PT2H30M")]
    [DataRow("xs:yearMonthDuration('P1Y') * xs:float(0.5)", "P6M")]
    [DataRow("xs:dayTimeDuration('PT1H') div xs:float(2)", "PT30M")]
    public void TestDurationTimesFloat(string expr, string expected)
    {
        Assert.AreEqual(expected, EvalString(expr), expr);
    }

    [TestMethod]
    [DataRow("FODT0002", "xs:dayTimeDuration('PT1H') * xs:float('INF')")]
    [DataRow("FOCA0005", "xs:dayTimeDuration('PT1H') * xs:float('NaN')")]
    [DataRow("FOCA0005", "xs:dayTimeDuration('PT1H') * xs:double('NaN')")]
    [DataRow("FODT0001", "xs:date('2000-01-01') + xs:yearMonthDuration('P999999999999Y')")]
    [DataRow("FOUT1190", "unparsed-text('data:,x', 'bogus-encoding')")]
    [DataRow("FOUT1190", "unparsed-text-lines('data:,x', 'bogus-encoding')")]
    [DataRow("FOUT1190", "unparsed-text('data:,x', '')")]
    public void TestErrors(string code, string expr)
    {
        AssertError(code, expr);
    }

    [TestMethod]
    public void TestDateTimeEquality()
    {
        var a = XdmDateTimeValueOf("2020-01-01");
        Assert.IsTrue(a.Equals(a));
        Assert.IsFalse(a.Equals(null));
        Assert.IsFalse(a.Equals("2020-01-01"));
        Assert.IsTrue(a.Equals(XdmDateTimeValueOf("2020-01-01")));
    }

    private static object XdmDateTimeValueOf(string lexical)
    {
        var atomic = (global::Xena.XPath.Value.XdmAtomic)XPathTestEval.Eval("xs:date('" + lexical + "')").First();
        return atomic.Value;
    }
}
