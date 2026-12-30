// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// A quantified expression <c>some $v in S satisfies $v op E</c> (or <c>E op $v</c>)
/// whose E does not reference <c>$v</c> is evaluated as one general comparison of S with E.
/// The reference is the same expression with <c>and true()</c> added to the test, which keeps
/// it on the loop.
/// </summary>
[TestClass]
public sealed class QuantifiedComparisonTest
{
    private const string Doc = "<r><p v='a' n='1'/><p v='b' n='2'/><p v='c' n='3'/></r>";

    private static readonly string[] Sequences = { "()",
        "(1, 2, 3)",
        "('a', 'b')",
        "/r/p/@v",
        "/r/p/@n",
        "/r/p",
        "(1, 'a')",
        "('a', 1)",
        "(xs:untypedAtomic('2'), 3)",
        "(1 to 5)",
        "([1, 2], 3)",
        "(true(), false())",
        "$codes",
        "(xs:double('NaN'), 1e0)" };

    private static readonly string[] Operands = { "2",
        "'b'",
        "@x",
        "/r/p[2]/@v",
        "/r/p[2]/@n",
        "error()",
        "(1, 'b')",
        "xs:untypedAtomic('1')",
        "/r/p/@v",
        "true()",
        "()",
        "$n",
        "count(/r/p)" };

    private static readonly string[] Operators = { "=", "!=", "<", ">=" };

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static string EvalOrError(string expr, IXdmNode doc, bool xPath10Compatibility)
    {
        try
        {
            var staticCtx = new StaticContext().SetXPath10Compatibility(xPath10Compatibility);
            var compiled = XPathCompiler.Compile("let $n := 2, $codes := ('x', 'b', 'y') return " +
                expr, staticCtx);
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
        foreach (var seq in Sequences)
            foreach (var operand in Operands)
                foreach (var op in Operators)
                    foreach (var variableLeft in new bool[] { true, false })
                    {
                        var test = variableLeft ? "$v " + op + " " + operand : operand + " " + op + " $v";
                        var direct = "some $v in " + seq + " satisfies " + test;
                        var reference = "some $v in " + seq + " satisfies " + test + " and true()";
                        Assert.AreEqual(EvalOrError(reference, doc, xPath10Compatibility), EvalOrError(direct, doc, xPath10Compatibility), direct + ", 1.0 mode " + xPath10Compatibility);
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
        Assert.AreEqual("true", EvalOrError("some $c in $codes satisfies $c = /r/p[2]/@v", doc, false));
        Assert.AreEqual("false", EvalOrError("some $c in $codes satisfies $c = /r/p[1]/@v", doc, false));
        Assert.AreEqual("true", EvalOrError("some $c in $codes satisfies /r/p/@v = $c", doc, false));
        // An empty binding sequence does not evaluate the other operand
        Assert.AreEqual("false", EvalOrError("some $c in () satisfies $c = error()", doc, false));
        // The other operand references the variable: the loop
        Assert.AreEqual("true", EvalOrError("some $c in (1, 2) satisfies $c = $c * 1", doc, false));
        Assert.AreEqual("false", EvalOrError("some $c in (1, 2) satisfies $c = $c + 1", doc, false));
        // every is not rewritten
        Assert.AreEqual("false", EvalOrError("every $c in $codes satisfies $c = 'b'", doc, false));
    }
}
