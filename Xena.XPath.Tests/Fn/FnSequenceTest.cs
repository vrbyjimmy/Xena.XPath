// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Eval;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnTestHelper;
using Xena.XPath.Fn;

using Xena.XPath.Tests.Eval;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnSequence.</summary>
[TestClass]
public sealed class FnSequenceTest
{
    private static readonly string Doc = "<!DOCTYPE r [<!ATTLIST e id ID #IMPLIED ref IDREF #IMPLIED refs IDREFS #IMPLIED>]>" +
        "<r xml:lang='en-GB'>" +
        "<e id='a' refs='b c'><e id='b' ref='a'/></e>" +
        "<f xml:id='c' xml:lang='de'><g/></f>" +
        "<e id=' d ' ref='c'/>" +
        "</r>";

    [TestMethod]
    public void TestBasics()
    {
        AssertLex("true", "empty(())");
        AssertLex("false", "empty((1, 2))");
        AssertLex("true", "exists(0)");
        AssertLex("1", "head((1, 2, 3))");
        AssertLex("", "head(())");
        AssertLex("2 3", "tail((1, 2, 3))");
        AssertLex("", "tail(1)");
        AssertLex("3 2 1", "reverse(1 to 3)");
        AssertLex("1 2 3", "unordered(1 to 3)");
    }

    [TestMethod]
    public void TestInsertBeforeRemove()
    {
        AssertLex("z a b c", "insert-before(('a', 'b', 'c'), 0, 'z')");
        AssertLex("a z b c", "insert-before(('a', 'b', 'c'), 2, 'z')");
        AssertLex("a b c z", "insert-before(('a', 'b', 'c'), 99999999999999999999, 'z')");
        AssertLex("a b c", "insert-before(('a', 'b', 'c'), 2, ())");
        AssertLex("a c", "remove(('a', 'b', 'c'), 2)");
        AssertLex("a b c", "remove(('a', 'b', 'c'), 0)");
        AssertLex("a b c", "remove(('a', 'b', 'c'), -99999999999999999999)");
        AssertXPathError("XPTY0004", "remove((1, 2), 1.0)");
        AssertXPathError("XPTY0004", "insert-before((1, 2), (), 3)");
    }

    [TestMethod]
    public void TestSubsequence()
    {
        AssertLex("3 4 5", "subsequence(1 to 5, 3)");
        AssertLex("3 4", "subsequence(1 to 5, 3, 2)");
        AssertLex("1 2", "subsequence(1 to 5, 0, 3)");
        AssertLex("2 3", "subsequence(1 to 5, 1.5, 2.4)");
        AssertLex("", "subsequence(1 to 5, xs:double('NaN'))");
        AssertLex("", "subsequence(1 to 5, xs:double('-INF'), xs:double('INF'))");
        AssertLex("1 2 3 4 5", "subsequence(1 to 5, -3, xs:double('INF'))");
        AssertLex("99 100", "subsequence(1 to 100, 99, 2147483648)");
        // Rounded like fn:round: just below a half rounds down
        AssertLex("0", "count(subsequence(('a', 'b'), 0.49999999999999994, 1))");
        AssertLex("a", "subsequence(('a', 'b'), 1.4999999999999998, 1)");
        AssertLex("b", "subsequence(('a', 'b'), 1.5, 1)");
        AssertLex("a b", "subsequence(('a', 'b'), -0.5, 3)");
    }

    [TestMethod]
    public void TestDistinctValues()
    {
        AssertLex("1 2 3", "distinct-values((1, 2.0, 1e0, 3, 2))");
        AssertLex("NaN", "distinct-values((xs:double('NaN'), xs:float('NaN')))");
        AssertLex("NaN NaN", "distinct-values((xs:float('NaN'), 'NaN'))");
        AssertLex("a A b", "distinct-values(('a', 'A', xs:untypedAtomic('a'), xs:anyURI('b'), 'b'))");
        AssertLex("0", "distinct-values((0e0, -0e0))");
        AssertLex("1.2", "distinct-values((1.2, xs:float('1.2')))");
        AssertLex("true 1", "distinct-values((true(), 1, true()))");
        AssertLex("1.2", "distinct-values((1.2, 1.2e0))");
        // eq rounds the decimal to xs:float once: equal to the float
        AssertLex("1", "count(distinct-values((xs:float('1.0000001'), 1.000000059604644775390625000001)))");
        AssertLex("10000", "count(distinct-values((1 to 10000, 1 to 10000)))");
        AssertXPathError("FOCH0002", "distinct-values(('a'), 'http://example.org/nope')");
    }

    [TestMethod]
    public void TestIndexOf()
    {
        AssertLex("2 4", "index-of((10, 20, 30, 20), 20)");
        AssertLex("", "index-of((10, 20, 30), 'x')");
        AssertLex("", "index-of(xs:double('NaN'), xs:double('NaN'))");
        AssertLex("1 2", "index-of(('a', xs:untypedAtomic('a')), 'a')");
        AssertLex("1", "index-of(1.0, 1)");
    }

    [TestMethod]
    public void TestDeepEqualAndCardinality()
    {
        AssertLex("true", "deep-equal((1, 'a'), (1.0, 'a'))");
        AssertLex("false", "deep-equal((1, 2), (2, 1))");
        AssertLex("true", "deep-equal(xs:double('NaN'), xs:float('NaN'))");
        AssertXPathError("FOTY0015", "deep-equal(abs#1, abs#1)");
        AssertLex("", "zero-or-one(())");
        AssertXPathError("FORG0003", "zero-or-one((1, 2))");
        AssertLex("1 2", "one-or-more((1, 2))");
        AssertXPathError("FORG0004", "one-or-more(())");
        AssertLex("1", "exactly-one(1)");
        AssertXPathError("FORG0005", "exactly-one(())");
        AssertXPathError("FORG0005", "exactly-one((1, 2))");
    }

    [TestMethod]
    public void TestIDFunctions()
    {
        var doc = ExprTestHelper.Parse(Doc);
        Assert.AreEqual("e e", Lex(EvalExpr("id(('a', 'b'))", doc)));
        Assert.AreEqual("e f", Lex(EvalExpr("id('c a')", doc)));
        Assert.AreEqual("e", Lex(EvalExpr("id('d')", doc)));
        Assert.AreEqual("", Lex(EvalExpr("id('x')", doc)));
        Assert.AreEqual("e", Lex(EvalExpr("element-with-id('b')", doc)));
        Assert.AreEqual("ref", Lex(EvalExpr("idref('a')", doc)));
        Assert.AreEqual("refs ref", Lex(EvalExpr("idref('c')", doc)));
        Assert.AreEqual("refs ref", Lex(EvalExpr("idref(' c ')", doc)));
        Assert.AreEqual("", Lex(EvalExpr("idref('b c')", doc)));
        Assert.AreEqual("e", Lex(EvalExpr("id('a', //g)", doc)));
        FnTestHelper.AssertXPathError("XPDY0002", "id('a')");
        FnTestHelper.AssertXPathError("XPTY0004", "id('a')", XdmAtomic.Integer(1));
        var element = ExprTestHelper.Parse("<a id='x'/>").GetChildAtIndex(0);
        var orphan = IXdmNode.CreateElement(element.Name!);
        FnTestHelper.AssertXPathError("FODC0001", "id('x')", orphan);
        FnTestHelper.AssertXPathError("FODC0001", "idref('x', .)", orphan);
    }

    [TestMethod]
    public void TestLang()
    {
        var doc = ExprTestHelper.Parse(Doc);
        Assert.AreEqual("true", Lex(EvalExpr("lang('en', (//e)[1])", doc)));
        Assert.AreEqual("true", Lex(EvalExpr("lang('EN-gb', (//e)[1])", doc)));
        Assert.AreEqual("false", Lex(EvalExpr("lang('en-US', (//e)[1])", doc)));
        Assert.AreEqual("true", Lex(EvalExpr("lang('de', //g)", doc)));
        Assert.AreEqual("true", Lex(EvalExpr("//g/lang('de')", doc)));
        Assert.AreEqual("false", Lex(EvalExpr("lang('en', .)", doc)));
        Assert.AreEqual("false", Lex(EvalExpr("lang((), //g)", doc)));
        FnTestHelper.AssertXPathError("XPTY0004", "lang('en')", XdmAtomic.Integer(1));
    }

    [TestMethod]
    public void TestInnermostOutermost()
    {
        var doc = ExprTestHelper.Parse(Doc);
        Assert.AreEqual("e g e", Lex(EvalExpr("innermost(//*)", doc)));
        Assert.AreEqual("r", Lex(EvalExpr("outermost(//*)", doc)));
        Assert.AreEqual("e f e", Lex(EvalExpr("outermost(//*[not(self::r)])", doc)));
        Assert.AreEqual("id refs id ref id ref", Lex(EvalExpr("innermost((//e, //e/@*))", doc)));
        AssertTyped("", "innermost(())");
        AssertXPathError("XPTY0004", "innermost(1)");
    }
}
