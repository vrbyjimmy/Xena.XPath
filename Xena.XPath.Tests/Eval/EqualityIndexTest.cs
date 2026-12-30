// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// The equality index of general <c>=</c> against long sequences
/// (DynamicContext)): a
/// sequence is indexed when it is compared a second time in a run. The reference is the same
/// comparison made once per run, which never uses the index.
/// </summary>
[TestClass]
public sealed class EqualityIndexTest
{
    private static readonly string Doc;
    static EqualityIndexTest()
    {
        var sb = new StringBuilder("<r><p v='c7'/><p v='zz'/><p v='5'/>");
        for (var i = 1; i <= 100; ++i)
            sb.Append("<q>c").Append(i).Append("</q>");
        Doc = sb.Append("</r>").ToString();
    }

    // The long sequences, bound once per run to $big
    private static readonly string[] Big = { "(for $i in 1 to 100 return 'c' || $i)",
        "(for $i in 1 to 100 return xs:untypedAtomic('c' || $i))",
        "(for $i in 1 to 100 return 'c' || $i, 5)",
        "(5, for $i in 1 to 100 return 'c' || $i)",
        "(for $i in 1 to 100 return 'c' || $i, map { 1: 2 })",
        "(for $i in 1 to 100 return xs:anyURI('c' || $i))",
        "(for $i in 1 to 100 return xs:token('c' || $i))",
        "(for $i in 1 to 100 return $i)",
        "(for $i in 1 to 100 return xs:untypedAtomic(string($i)))",
        "(for $i in 1 to 100 return xs:untypedAtomic(string($i)), 'x')",
        "/r/q",
        "(for $i in 1 to 30 return 'c' || $i)" };

    private static readonly string[] Probes = { "'c5'",
        "'zz'",
        "/r/p[1]/@v",
        "/r/p/@v",
        "/r/p[3]/@v",
        "xs:untypedAtomic('c3')",
        "xs:untypedAtomic('5')",
        "5",
        "1e0",
        "xs:double('NaN')",
        "('zz', 'c9')",
        "('zz', 5)",
        "(5, 'c9')",
        "()",
        "xs:anyURI('c4')",
        "/r/q[3]",
        "(/r/p[2]/@v, xs:untypedAtomic('c100'))",
        "map { 1: 2 }" };

    private static readonly string[] Forms = { "$big = P",
        "P = $big",
        "$big != P",
        "some $v in $big satisfies P = $v",
        "some $v in $big satisfies $v = P" };

    private const int Runs = 3;

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static string EvalOrError(string expr, IXdmNode doc)
    {
        try
        {
            var compiled = XPathCompiler.Compile(expr, new StaticContext());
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

    [TestMethod]
    public void TestEquivalence()
    {
        var doc = ParseImpl(Doc);
        foreach (var big in Big)
            foreach (var probe in Probes)
                foreach (var form in Forms)
                {
                    var test = form.Replace("P", probe);
                    // Once per run: never indexed
                    var once = EvalOrError("let $big := " + big + " return " + test, doc);
                    var expected = new StringBuilder();
                    if (once.StartsWith("error", StringComparison.Ordinal))
                        expected.Append(once);
                    else
                        for (var i = 0; i < Runs; ++i)
                        {
                            if (i > 0)
                                expected.Append(' ');
                            expected.Append(once);
                        }
                    // The same sequence compared several times: indexed from the second comparison on
                    var repeated = EvalOrError("let $big := " +
                        big +
                        " return for $i in 1 to " +
                        Runs +
                        " return (" +
                        test +
                        ")", doc);
                    Assert.AreEqual(expected.ToString(), repeated, big + ": " + test);
                }
    }

    [TestMethod]
    public void TestIndexedOnSecondComparison()
    {
        var builder = new XdmSequence.Builder();
        for (var i = 0; i < 100; ++i)
            builder.Add(XdmAtomic.String("c" + i));
        var big = builder.Build();
        var probe = XdmSequence.Of(XdmAtomic.Untyped("c42"));
        var ctx = XPathCompiler.Compile("1", new StaticContext()).CreateDynamicContext();
        // First comparison: no index
        Assert.IsNull(XPathOperators.GetIndexedEquality(probe, big, ctx));
        // Second comparison of the same sequence: indexed, also with the operands swapped
        Assert.AreEqual(true, XPathOperators.GetIndexedEquality(big, probe, ctx));
        Assert.AreEqual(false, XPathOperators.GetIndexedEquality(XdmSequence.Of(XdmAtomic.String("x")), big, ctx));
        // An equal but different sequence object starts again
        var other = big.SubSequence(0, 99);
        Assert.IsNull(XPathOperators.GetIndexedEquality(probe, other, ctx));
        // A short sequence is never indexed
        var @short = big.SubSequence(0, XPathOperators.EqualityIndexMinSize - 1);
        Assert.IsNull(XPathOperators.GetIndexedEquality(probe, @short, ctx));
        Assert.IsNull(XPathOperators.GetIndexedEquality(probe, @short, ctx));
        // A typed probe that cannot be compared with strings is not decided by the index
        Assert.IsNull(XPathOperators.GetIndexedEquality(XdmSequence.Of(XdmAtomic.Bool(true)), big, ctx));
        Assert.IsNotNull(XPathOperators.GetIndexedEquality(XdmSequence.Of(XdmAtomic.String("c1")), big, ctx));
    }
}
