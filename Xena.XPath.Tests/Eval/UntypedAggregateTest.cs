// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Differential tests for <c>fn:sum</c>, <c>fn:avg</c>, <c>fn:min</c> and
/// <c>fn:max</c> of arity 1 over untyped nodes and xs:untypedAtomic values, whose doubles a
/// static call reads from the strings (see <c>FnNumeric.getUntypedAggregate</c>): the same
/// call through a named function reference (<c>fn:sum#1(...)</c>, a dynamic call, which
/// takes the function conversion rules and the general implementation) gives the same result or
/// error, over values in every lexical form of xs:double, strings that are none, and mixes with
/// typed values, comments and empty input.
/// </summary>
[TestClass]
public sealed class UntypedAggregateTest
{
    /// <summary>Lexical forms, including white space, special values, overflow and strings that are no double</summary>
    private static readonly string[] Lexicals = { "1",
        "2.5",
        "-3",
        " 4 ",
        "1e3",
        "-0",
        "0",
        "NaN",
        "INF",
        "-INF",
        "+INF",
        "Inf",
        "abc",
        "",
        "0x10",
        "9007199254740993",
        "1.7976931348623157e308",
        "4.9e-324",
        ".5",
        "5.",
        "+7",
        "1e400",
        "-1E-2",
        "00012" };

    /// <summary>Arguments; <c>$v</c> is a typed value, <c>$w</c> is empty</summary>
    private static readonly string[] Arguments = { "//v",
        "//v/@a",
        "//v/text()",
        "/r/v[1]",
        "(//v)[last()]",
        "//v ! data(.)",
        "//v/@a ! xs:untypedAtomic(.)",
        "(//v, //@a)",
        "(//v, $v)",
        "($v, //v)",
        "(//v, //comment())",
        "(//v, 1)",
        "//v/@zz",
        "$w",
        "/",
        "//v ! string(.)" };

    private static readonly string[] Functions = { "sum", "avg", "min", "max" };

    private static readonly Generator<XdmSequence> TypedValues = Generators.Of(XdmSequence.Of(XdmAtomic.Integer(2)), XdmSequence.Of(XdmAtomic.Double(-0.0)), XdmSequence.Of(XdmAtomic.Double(double.NaN)), XdmSequence.Of(XdmAtomic.Float(1.5f)), XdmSequence.Of(XdmAtomic.Untyped("7")), XdmSequence.Of(XdmAtomic.Untyped("x")), XdmSequence.Of(XdmAtomic.String("1")));

    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();

    /// <summary>Each function over each argument gives the same as the dynamic call of the same function.</summary>
    [TestMethod]
    public void TestMatchesGeneralPath()
    {
        new PropertyChecker().SetTries(500)
                                                    .ForAll(Generators.Lists(Generators.Ints(0, Lexicals.Length - 1), 0, 6), TypedValues, (lexicals, v) => {
                                                                          var sb = new StringBuilder("<r>");
                                                                          foreach (var index in lexicals)
                                                                          {
                                                                              var lexical = Lexicals[index];
                                                                              sb.Append("<v a=\"").Append(lexical).Append("\">").Append(lexical).Append("</v>");
                                                                          }
                                                                          sb.Append("<!--1--></r>");
                                                                          var doc = XPathPropertyTestHelper.Parse(sb.ToString());
                                                                          foreach (var function in Functions)
                                                                              foreach (var argument in Arguments)
                                                                                  this.helper.AssertEquivalent(function + "(" + argument + ")", "fn:" + function + "#1(" + argument + ")", doc, v, XdmSequence.Empty);
                                                                      });
    }

    /// <summary>
    /// The four functions of arity 1 resolve to the implementations the static call aggregates from
    /// the strings, and the aggregation answers for untyped values and declines a string that is no
    /// double; arity 2 of sum and min and max does not take it.
    /// </summary>
    [TestMethod]
    public void TestFastPathIsTaken()
    {
        var lib = FunctionLibrary.Default;
        foreach (var function in Functions)
            Assert.IsTrue(FnNumeric.IsUntypedAggregate(lib.GetFunction(new XdmQName(XdmConstants.NsFn, function), 1)!.Impl), function);
        foreach (var function in new string[] { "sum", "min", "max" })
            Assert.IsFalse(FnNumeric.IsUntypedAggregate(lib.GetFunction(new XdmQName(XdmConstants.NsFn, function), 2)!.Impl), function);
        var ctx = this.helper.Compile("1").CreateDynamicContext();
        var values = XdmSequence.Of(XdmAtomic.Untyped(" 1 "), XdmAtomic.Untyped("-0"), XdmAtomic.Untyped("2.5"));
        Assert.IsTrue(FnNumeric.IsUntypedAggregateInput(values));
        Assert.AreEqual("3.5", ((XdmAtomic)FnNumeric.GetUntypedAggregate(FnNumeric.Sum, values, ctx)!.First).Lexical);
        Assert.AreEqual("-0", ((XdmAtomic)FnNumeric.GetUntypedAggregate(FnNumeric.Min, values, ctx)!.First).Lexical);
        Assert.IsNull(FnNumeric.GetUntypedAggregate(FnNumeric.Sum, XdmSequence.Of(XdmAtomic.Untyped("x")), ctx));
        Assert.IsFalse(FnNumeric.IsUntypedAggregateInput(XdmSequence.Empty));
        Assert.IsFalse(FnNumeric.IsUntypedAggregateInput(XdmSequence.Of(XdmAtomic.String("1"))));
    }

    /// <summary>
    /// Many values: the interruption checks of the general path are made, and the sum is added from
    /// left to right.
    /// </summary>
    [TestMethod]
    public void TestManyValues()
    {
        var sb = new StringBuilder("<r>");
        for (var i = 0; i < 3000; ++i)
            sb.Append("<v a=\"").Append(i % 7 == 0 ? "0.1" : Convert.ToString(i, CultureInfo.InvariantCulture)).Append("\"/>");
        sb.Append("</r>");
        var doc = XPathPropertyTestHelper.Parse(sb.ToString());
        foreach (var function in new[] { "sum", "avg", "min", "max" })
            this.helper.AssertEquivalent(function + "(//v/@a)", "fn:" + function + "#1(//v/@a)", doc);
    }
}
