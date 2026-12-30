// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test of the position predicates of XPathEvaluator (<c>[position() &gt; $n]</c>,
/// <c>[position() = $a to $b]</c>), which keep a subsequence: they give the same results and
/// errors as the generic evaluation per item, for every comparison operator, operand order and kind
/// of value, in XPath 1.0 compatibility mode too.
/// </summary>
[TestClass]
public sealed class PositionPredicateTest
{
    private const string Doc = "<r><p v='a'/><p v='b'/><p v='c'/><p v='d'/><p v='e'/></r>";

    private static readonly string[] Predicates = { "position() > {B}",
        "position() >= {B}",
        "position() < {B}",
        "position() <= {B}",
        "position() gt {B}",
        "position() ge {B}",
        "position() lt {B}",
        "position() le {B}",
        "{B} < position()",
        "{B} >= position()",
        "{B} lt position()",
        "{B} ge position()",
        "position() = {B}",
        "position() eq {B}",
        "position() != {B}",
        "position() = {B} to 4",
        "position() = 2 to {B}",
        "position() > {B} to 3",
        "position() > . - {B}" };

    private static readonly string[] Bounds = { "1",
        "0",
        "-1",
        "3",
        "5",
        "6",
        "100",
        "2.5",
        "xs:decimal('2.0')",
        "1e0",
        "2.5e0",
        "xs:double('NaN')",
        "xs:double('INF')",
        "xs:double('-INF')",
        "xs:float(2)",
        "2147483648",
        "-2147483649",
        "99999999999999999999",
        "()",
        "(1, 3)",
        "(3, 1)",
        "'a'",
        "xs:untypedAtomic('2')",
        "true()",
        "$n",
        "$n + 1",
        "count(//p) - 2",
        "error()" };

    private static readonly string[] Templates = { "string-join((10 to 15)[#] ! string(), ',')",
        "string-join((/r/p)[#]/@v, ',')",
        "string-join(/r/p[#]/@v, ',')",
        "string-join(/r/p[last()]/preceding-sibling::p[#]/@v, ',')",
        "string-join((10 to 20)[. mod 2 = 0][#] ! string(), ',')",
        "string-join((10 to 20)[#][. mod 2 = 0] ! string(), ',')",
        "exists((10 to 15)[#])",
        "empty(/r/p[#])",
        "count(()[#])",
        "string-join((7)[#] ! string(), ',')",
        "let $s := /r/p return string-join($s[#]/@v, ',')" };

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static string EvalOrError(string expr, IXdmNode doc, bool xPath10Compatibility)
    {
        try
        {
            var staticCtx = new StaticContext().SetXPath10Compatibility(xPath10Compatibility);
            var compiled = XPathCompiler.Compile(expr, staticCtx);
            var ctx = compiled.CreateDynamicContext().WithFocus(doc, 1, 1);
            var sb = new StringBuilder();
            foreach (var item in compiled.Evaluate(ctx))
            {
                if (sb.Length != 0)
                    sb.Append(' ');
                sb.Append(FnAccessor.GetStringValue(item));
            }
            return sb.ToString();
        }
        catch (XPathException ex)
        {
            return "error " + ex.Code;
        }
    }

    private static void AssertEquivalence(IXdmNode doc, bool xPath10Compatibility)
    {
        foreach (var predicate in Predicates)
            foreach (var bound in Bounds)
            {
                var pred = predicate.Replace("{B}", bound);
                // The reference has another shape, so it takes the generic evaluation
                var reference = "[if (true()) then (" + pred + ") else ()]";
                var direct = "[" + pred + "]";
                foreach (var template in Templates)
                {
                    var let = "let $n := 2 return ";
                    var expected = EvalOrError(let + template.Replace("#", reference), doc, xPath10Compatibility);
                    var actual = EvalOrError(let + template.Replace("#", direct), doc, xPath10Compatibility);
                    Assert.AreEqual(expected, actual, template + " with " + pred + ", 1.0 mode " + xPath10Compatibility);
                }
            }
    }

    [TestMethod]
    public void TestEquivalence()
    {
        var doc = ParseImpl(Doc);
        AssertEquivalence(doc, false);
        AssertEquivalence(doc, true);
    }

    [TestMethod]
    public void TestResults()
    {
        var doc = ParseImpl(Doc);
        Assert.AreEqual("b c d e", EvalOrError("/r/p[position() > 1]/@v", doc, false));
        Assert.AreEqual("a b", EvalOrError("/r/p[position() < 2.5]/@v", doc, false));
        Assert.AreEqual("c d e", EvalOrError("let $n := 2 return /r/p[$n lt position()]/@v", doc, false));
        Assert.AreEqual("b c", EvalOrError("/r/p[position() = 2 to 3]/@v", doc, false));
        Assert.AreEqual("", EvalOrError("/r/p[position() > xs:double('NaN')]/@v", doc, false));
        Assert.AreEqual("a b c d e", EvalOrError("/r/p[position() > (9, 0)]/@v", doc, false));
        Assert.AreEqual("", EvalOrError("/r/p[position() gt ()]/@v", doc, false));
        Assert.AreEqual("d c", EvalOrError("/r/p[last()]/preceding-sibling::p[position() <= 2]/@v ! string() => reverse()", doc, false));
        // The errors of the operand and of the comparison come as from the generic evaluation
        Assert.AreEqual("error XPTY0004", EvalOrError("/r/p[position() gt (1, 2)]", doc, false));
        Assert.AreEqual("error XPTY0004", EvalOrError("/r/p[position() > 'a']", doc, false));
        Assert.AreEqual("error FOER0000", EvalOrError("/r/p[position() > error()]", doc, false));
        // No item: the operand is not evaluated
        Assert.AreEqual("", EvalOrError("/r/x[position() > error()]", doc, false));
    }
}
