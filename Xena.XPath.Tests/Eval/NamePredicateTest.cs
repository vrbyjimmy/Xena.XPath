// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test of the name predicates of XPathEvaluator (<c>[name() = name($c)]</c>): they
/// give the same results and errors as the generic evaluation.
/// </summary>
[TestClass]
public sealed class NamePredicateTest
{
    private static readonly string Doc = "<r xmlns:p='urn:p' xmlns:q='urn:p'><p:a/><a/><q:a/><b x='urn:p'/>" +
        "<a x='a'/><p:b/>t<!--c--><?a pi?><q:a/><a/></r>";

    private static readonly string[] Predicates = { "name() = name($c)",
        "local-name() = local-name($c)",
        "namespace-uri() = namespace-uri($c)",
        "local-name() = local-name($c) and namespace-uri() = namespace-uri($c)",
        "name() eq name($c)",
        "name() eq 'a'",
        "'a' = local-name()",
        "local-name() = ('a', 'b')",
        "local-name() eq ('a', 'b')",
        "local-name() eq ()",
        "local-name() = ()",
        "name() = 1",
        "namespace-uri() = $c/@x",
        "local-name() = $c/@x",
        "local-name() = $c",
        "namespace-uri() = 'urn:p' and name() = 'q:a'",
        "name() = 'a' and local-name() = 'b'" };

    private static readonly string[] Templates = { "count($c/preceding-sibling::node()#)",
        "count($c/preceding-sibling::*#)",
        "exists($c/following-sibling::node()#)",
        "string-join(/r/node()#!path(), ',')",
        "string-join(/r/node()#[2]!path(), ',')",
        "count((/r/node(), 1)#)",
        "count(/r/@*#)" };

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
        foreach (var predicate in Predicates)
        {
            // The reference has another shape, so it takes the generic evaluation
            var reference = "[if (exists(.)) then (" + predicate + ") else ()]";
            var direct = "[" + predicate + "]";
            foreach (var template in Templates)
            {
                var @for = "for $c in /r/node() return ";
                var expected = EvalOrError(@for + template.Replace("#", reference), doc);
                var actual = EvalOrError(@for + template.Replace("#", direct), doc);
                Assert.AreEqual(expected, actual, template + " with " + predicate);
            }
        }
    }

    [TestMethod]
    public void TestResults()
    {
        var doc = ParseImpl(Doc);
        // Same name: p:a and q:a differ in name() but not in their expanded name
        Assert.AreEqual("0 0 0 0 1 0 1 2", EvalOrError("for $c in /r/* return count($c/preceding-sibling::*[name() = name($c)])", doc));
        Assert.AreEqual("0 0 1 0 1 0 2 2", EvalOrError("for $c in /r/* return count($c/preceding-sibling::*[local-name() = local-name($c) and " +
            "namespace-uri() = namespace-uri($c)])", doc));
        Assert.AreEqual("error XPTY0004", EvalOrError("(/r/a, 1)[name() = 'a']", doc));
        Assert.AreEqual("error XPTY0004", EvalOrError("/r/*[local-name() eq ('a', 'b')]", doc));
    }
}
