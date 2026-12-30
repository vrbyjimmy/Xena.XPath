// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test of the string comparisons and existence tests of the candidate predicates of
/// XPathEvaluator (<c>[@name = substring($param, 2)]</c>, <c>[@name]</c>): they
/// give the same results and errors as the generic evaluation, in XPath 1.0 compatibility mode too,
/// and on nodes with a typed value.
/// </summary>
[TestClass]
public sealed class CandidatePredicateTest
{
    private static readonly string Doc = "<r><p name='a' value='1'/><p name='b' value='2'><n>b</n><n>c</n></p>" +
        "<p name=' a' value='3'>a</p><p value='4'/><p name='' value='5'/>" +
        "<q name='a'/>t<!--a--><?a a?></r>";

    private static readonly string[] Predicates = { "@name = $s",
        "@name eq $s",
        "$s = @name",
        "@name = substring(concat('$', $s), 2)",
        "string(@name) = $s",
        "string(@name) eq $s",
        "n = $s",
        ". = $s",
        ". eq $s",
        "string() = $s",
        "string(.) = $s",
        "@name = $s and @value = '1'",
        "@name = ($s, 'b')",
        "@name = //q/@name",
        "@name",
        "n" };

    private static readonly string[] Values = { "'a'",
        "''",
        "' a'",
        "xs:untypedAtomic('b')",
        "xs:anyURI(' a')",
        "xs:token(' a')",
        "1",
        "()",
        "('a', 'b')" };

    private static readonly string[] Templates = { "string-join(/r/node()#/@value, ',')",
        "string-join(/r/p#/@value, ',')",
        "string-join(/r/p#[2]/@value, ',')",
        "exists(/r/p#)",
        "count((/r/node(), /r/p/@*)#)",
        "count((/r/p, 1)#)" };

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
            foreach (var value in Values)
            {
                var bound = "let $s := " + value + " return ";
                // The reference has another shape, so it takes the generic evaluation
                var reference = "[if (exists(.)) then (" + predicate + ") else ()]";
                var direct = "[" + predicate + "]";
                foreach (var template in Templates)
                {
                    var expected = EvalOrError(bound + template.Replace("#", reference), doc, xPath10Compatibility);
                    var actual = EvalOrError(bound + template.Replace("#", direct), doc, xPath10Compatibility);
                    Assert.AreEqual(expected, actual, template + " with " + predicate + ", $s = " + value + ", 1.0 mode " + xPath10Compatibility);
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
    public void TestTypedNodes()
    {
        // Typed values that differ from the string value: an attribute and a child element as xs:integer
        var doc = ParseImpl(Doc);
        var root = doc.GetChildAtIndex(0);
        var second = root.GetChildAtIndex(1);
        var integer = new XdmQName(XdmConstants.NsXs, "integer", "xs");
        second.GetAttribute("", "value")!.TypeAnnotation = integer;
        root.GetChildAtIndex(0).GetAttribute("", "value")!.TypeAnnotation = integer;
        AssertEquivalence(doc, false);
        Assert.AreEqual("error XPTY0004", EvalOrError("/r/p[@value = '2']", doc, false));
        Assert.AreEqual("b", EvalOrError("/r/p[@value = 2]/@name", doc, false));
    }

    [TestMethod]
    public void TestResults()
    {
        var doc = ParseImpl(Doc);
        Assert.AreEqual("1", EvalOrError("let $p := '$a' return /r/p[@name = substring($p, 2)]/@value", doc, false));
        Assert.AreEqual("4", EvalOrError("/r/p[string(@name) = '' and not(@name)]/@value", doc, false));
        Assert.AreEqual("5", EvalOrError("/r/p[@name = '']/@value", doc, false));
        Assert.AreEqual("2", EvalOrError("/r/p[n = 'c']/@value", doc, false));
        Assert.AreEqual("3", EvalOrError("/r/p[. = 'a']/@value", doc, false));
        Assert.AreEqual("1 2 3 5", EvalOrError("/r/p[@name]/@value", doc, false));
        Assert.AreEqual("2", EvalOrError("/r/p[n]/@value", doc, false));
        // The value is evaluated only if there is a candidate, and then raises its error
        Assert.AreEqual("", EvalOrError("/r/x[@name = error()]", doc, false));
        Assert.AreEqual("error FOER0000", EvalOrError("/r/p[@name = error()]", doc, false));
        Assert.AreEqual("error XPTY0004", EvalOrError("/r/p[@name eq ('a', 'b')]", doc, false));
        Assert.AreEqual("error XPTY0020", EvalOrError("(/r/p, 1)[@name = 'a']", doc, false));
        Assert.AreEqual("error XPTY0020", EvalOrError("(/r/p, 1)[@name]", doc, false));
    }
}
