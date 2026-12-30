// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests;

/// <summary>Test class for CompiledXPath.</summary>
[TestClass]
public sealed class CompiledXPathTest
{
    [TestMethod]
    public void TestEvaluatesWithOwnStaticContext()
    {
        var sc = new StaticContext();
        sc.DeclareNamespace("p", "urn:p");
        sc.AddDecimalFormat(new XdmQName("de"), FormatDecimalFormat.NewBuilder().DecimalSeparator(',').GroupingSeparator('.').Build());
        var var = new XdmQName("v");
        sc.DeclareVariable(var);
        var xPath = XPathCompiler.Compile("format-number($v, '#.##0,0', 'de'), namespace-uri-from-QName(xs:QName('p:x'))", sc);

        // A dynamic context of another origin: focus, variables and run-wide
        // state come from it, the static context of the expression is kept
        var ctx = new DynamicContext(new StaticContext()).WithVariable(var, XdmSequence.Of(XdmAtomic.Decimal(BigDecimal.Parse("1234.5"))));
        var result = xPath.Evaluate(ctx);
        Assert.AreEqual(2, result.Count);
        Assert.AreEqual("1.234,5", Atomizer.GetStringValue(result[0]));
        Assert.AreEqual("urn:p", Atomizer.GetStringValue(result[1]));
    }

    [TestMethod]
    public void TestFreeVariables()
    {
        var sc = new StaticContext();
        foreach (var s in new string[] { "a", "b", "c", "x", "unused" })
            sc.DeclareVariable(new XdmQName(s));
        var xPath = XPathCompiler.Compile("for $x in $a return $x + $b, $x, let $c := 1 return $c, " +
            "function ($b) { $b }, some $y in $c satisfies $y, " +
            "let $x := $x, $z := $x return $z", sc);
        CollectionAssert.AreEquivalent(new[] { new XdmQName("a"), new XdmQName("b"), new XdmQName("x"), new XdmQName("c") }, xPath.FreeVariables.ToList());
        // A copy each time
        xPath.FreeVariables.Clear();
        Assert.AreEqual(4, xPath.FreeVariables.Count);
        Assert.IsTrue(XPathCompiler.Compile("for $i in 1 to 3 return $i", sc).FreeVariables.Count == 0);
    }

    [TestMethod]
    public void TestNodeTestNamesAreInterned()
    {
        // A namespace URI read from a file is no interned literal
        var sc = new StaticContext();
        sc.DeclareNamespace("p", new string("urn:p:interned"));
        var path = (IExpr.PathExpr)XPathCompiler.Compile("p:a/b", sc).Expression;
        var first = path.Steps[0].Test;
        Assert.AreSame("urn:p:interned", first!.Name!.NamespaceUri);
        Assert.AreSame("a", first.Name.LocalName);
        Assert.AreSame("p", first.Name.Prefix);
        Assert.AreSame("b", path.Steps[1].Test!.Name!.LocalName);
    }
}
