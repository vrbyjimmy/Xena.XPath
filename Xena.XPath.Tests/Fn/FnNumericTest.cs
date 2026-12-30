// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Eval;
using Xena.XPath.Value;
using static Xena.XPath.Tests.Fn.FnTestHelper;
using Xena.XPath.Fn;

using Xena.XPath.Tests.Eval;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnNumeric.</summary>
[TestClass]
public sealed class FnNumericTest
{
    [TestMethod]
    public void TestAbsFloorCeiling()
    {
        AssertTyped("integer:5", "abs(xs:byte(-5))");
        AssertTyped("decimal:2.5", "abs(-2.5)");
        AssertTyped("float:2", "abs(xs:float('-2'))");
        AssertTyped("double:0", "abs(-0e0)");
        AssertTyped("", "abs(())");
        AssertTyped("decimal:-3", "floor(-2.5)");
        AssertTyped("decimal:-2", "ceiling(-2.5)");
        AssertTyped("double:-0", "ceiling(-0.5e0)");
        AssertTyped("double:-1", "floor(-0.5e0)");
        AssertTyped("double:3", "floor(xs:untypedAtomic('3.7'))");
        AssertXPathError("XPTY0004", "abs('1')");
    }

    [TestMethod]
    public void TestRound()
    {
        AssertTyped("decimal:3", "round(2.5)");
        AssertTyped("decimal:-2", "round(-2.5)");
        AssertTyped("double:-0", "round(-0.4e0)");
        AssertTyped("double:-0", "round(-0.5e0)");
        AssertTyped("double:3", "round(2.5e0)");
        AssertTyped("double:-2", "round(-2.5e0)");
        AssertTyped("double:-3", "round(-2.6e0)");
        AssertTyped("double:1", "round(0.5e0)");
        // The largest double below 0.5: adding 0.5 to it would give 1
        AssertTyped("double:0", "round(0.49999999999999994e0)");
        // The largest double with a fraction
        AssertTyped("double:4.503599627370496E15", "round(4503599627370495.5e0)");
        AssertTyped("decimal:1.13", "round(1.125, 2)");
        AssertTyped("decimal:-1.12", "round(-1.125, 2)");
        AssertTyped("integer:12300", "round(12345, -2)");
        AssertTyped("integer:-100", "round(-150, -2)");
        AssertTyped("integer:12345", "round(12345, 3)");
        AssertTyped("double:12000", "round(12345.6e0, -3)");
        // The double nearest -13.65 is below it
        AssertTyped("double:-13.7", "round(-1.365e1, 1)");
        AssertTyped("double:5.0E101", "round(45e100, -101)");
        AssertTyped("decimal:0", "round(4.5, -1000)");
        AssertTyped("decimal:1.5", "round(1.5, 4294967296)");
        AssertTyped("double:INF", "round(xs:double('INF'))");
        AssertTyped("float:NaN", "round(xs:float('NaN'))");
    }

    [TestMethod]
    public void TestRoundHalfToEven()
    {
        AssertTyped("decimal:0", "round-half-to-even(0.5)");
        AssertTyped("decimal:2", "round-half-to-even(1.5)");
        AssertTyped("decimal:2", "round-half-to-even(2.5)");
        AssertTyped("decimal:3567.81", "round-half-to-even(3.567812e+3 cast as xs:decimal, 2)");
        AssertTyped("double:3567.81", "round-half-to-even(3.567812e+3, 2)");
        AssertTyped("double:0", "round-half-to-even(4.7564e-3, 2)");
        AssertTyped("integer:35600", "round-half-to-even(35612.25, -2) cast as xs:integer");
        AssertTyped("integer:200", "round-half-to-even(250, -2)");
        AssertTyped("double:-0", "round-half-to-even(-0.5e0)");
        // 250.0250 has no exact double: the double is above the tie
        AssertTyped("double:250.03", "round-half-to-even(250.0250e0, 2)");
    }

    [TestMethod]
    public void TestNumber()
    {
        AssertTyped("double:12", "number(' 12 ')");
        AssertTyped("double:NaN", "number('abc')");
        AssertTyped("double:NaN", "number(())");
        AssertTyped("double:1", "number(true())");
        AssertTyped("double:NaN", "number(xs:anyURI('1'))");
        AssertTyped("double:-2.147483648E9", "number(xs:int('-2147483648'))");
        Assert.AreEqual("double:42", FnTestHelper.Typed(EvalExpr("number()", ExprTestHelper.Parse("<a>42</a>").GetChildAtIndex(0))));
        Assert.AreEqual("double:3", FnTestHelper.Typed(EvalExpr("number()", XdmAtomic.String("3"))));
        AssertXPathError("XPDY0002", "number()");
        AssertXPathError("XPTY0004", "number((1, 2))");
    }

    [TestMethod]
    public void TestNumberOfDate()
    {
        AssertTyped("double:NaN", "number(xs:gYear('2000'))");
    }

    [TestMethod]
    public void TestRandomNumberGenerator()
    {
        AssertLex("true", "let $r := random-number-generator(42) return $r?number ge 0 and $r?number lt 1");
        AssertLex("true", "random-number-generator(42)?number eq random-number-generator(42)?number");
        AssertLex("true", "random-number-generator()?number eq random-number-generator()?number");
        AssertLex("true", "random-number-generator(1)?number ne random-number-generator(2)?number");
        AssertLex("true", "random-number-generator(1)?next()?number ne random-number-generator(1)?number");
        AssertLex("true", "let $p := random-number-generator(7)?permute(1 to 100) return count($p) eq 100 and " +
            "deep-equal(sort($p), 1 to 100) and not(deep-equal($p, 1 to 100))");
        AssertLex("true", "deep-equal(random-number-generator(7)?permute(1 to 10), random-number-generator(7)?permute(1 to 10))");
        Assert.AreNotEqual("", FnTestHelper.Lex(EvalExpr("random-number-generator('seed')?next()?next()?number")));
    }

    [TestMethod]
    public void TestCountSumAvg()
    {
        AssertTyped("integer:0", "count(())");
        AssertTyped("integer:3", "count((1, 'a', 2.0))");
        AssertTyped("integer:0", "sum(())");
        AssertTyped("", "sum((), ())");
        AssertTyped("string:x", "sum((), 'x')");
        AssertTyped("integer:6", "sum((1, 2, 3))");
        AssertTyped("unsignedShort:5", "sum(xs:unsignedShort(5))");
        AssertTyped("decimal:6.5", "sum((1, 2, 3.5))");
        AssertTyped("double:6", "sum((1, xs:untypedAtomic('2'), 3))");
        AssertTyped("float:3", "sum((1, xs:float('2')))");
        AssertTyped("double:-INF", "sum((-1.7976931348623157E308, -1.7976931348623157E308))");
        AssertXPathError("FORG0006", "sum(('a', 'b'))");
        AssertXPathError("FORG0006", "sum((1, 'b'))");
        AssertXPathError("FORG0001", "sum(xs:untypedAtomic('x'))");
        AssertTyped("decimal:2", "avg((1, 2, 3))");
        AssertTyped("decimal:2.5", "avg((2, 3))");
        AssertTyped("decimal:0.333333333333333333", "avg((0, 0, 1))");
        AssertTyped("double:2", "avg((1e0, 3))");
        AssertTyped("", "avg(())");
        AssertTyped("double:NaN", "avg((1, xs:double('NaN')))");
        AssertXPathError("FORG0006", "avg(('a'))");
    }

    [TestMethod]
    public void TestMinMax()
    {
        AssertTyped("integer:3", "max((1, 3, 2))");
        AssertTyped("integer:1", "min((1, 3, 2))");
        AssertTyped("double:3", "max((1, 3, 2e0))");
        AssertTyped("float:3", "max((1, 3, xs:float('2')))");
        AssertTyped("decimal:3.5", "max((1, 3.5, 2))");
        AssertTyped("double:NaN", "max((1, xs:double('NaN'), 2))");
        AssertTyped("float:NaN", "min((1, xs:float('NaN')))");
        AssertTyped("unsignedShort:7", "max((xs:positiveInteger(5), xs:unsignedShort(7)))");
        AssertTyped("double:5", "max((xs:untypedAtomic('5'), 2))");
        AssertTyped("double:7", "max((xs:untypedAtomic(' 7 '), xs:untypedAtomic('-INF'), 2))");
        AssertTyped("double:-INF", "min((xs:untypedAtomic('-INF'), xs:untypedAtomic('1e3')))");
        AssertTyped("double:INF", "max((xs:untypedAtomic('+INF'), 2))");
        AssertTyped("double:NaN", "min((xs:untypedAtomic('NaN'), 2))");
        AssertTyped("double:3.5", "sum((xs:untypedAtomic('1.5'), xs:untypedAtomic('2')))");
        AssertXPathError("FORG0001", "max((xs:untypedAtomic('1,5'), 2))");
        AssertXPathError("FORG0001", "max((xs:untypedAtomic(''), 2))");
        AssertTyped("string:b", "max(('a', 'b'))");
        AssertTyped("string:b", "max((xs:anyURI('b'), 'a'))");
        AssertTyped("anyURI:b", "max((xs:anyURI('b'), xs:anyURI('a')))");
        AssertTyped("boolean:true", "max((false(), true()))");
        AssertTyped("", "min(())");
        AssertTyped("string:a", "min(('b', 'a'), 'http://www.w3.org/2005/xpath-functions/collation/codepoint')");
        AssertXPathError("FORG0006", "max((1, 'a'))");
        AssertXPathError("FORG0006", "max(xs:QName('xs:a'))");
        AssertXPathError("FORG0001", "max((xs:untypedAtomic('x'), 'a'))");
        AssertXPathError("FOCH0002", "max(('a', 'b'), 'http://example.org/unknown')");
    }
}
