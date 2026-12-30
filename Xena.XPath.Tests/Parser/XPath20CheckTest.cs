// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Xdm;
using Xena.XPath.Parser;

namespace Xena.XPath.Tests.Parser;

/// <summary>
/// The XPath 2.0 language check of the parser
/// (StaticContext.setXPath20WarningListener(XPathLanguageWarningListener),
/// StaticContext.setXPath20Strict(boolean)).
/// </summary>
[TestClass]
public sealed class XPath20CheckTest
{
    // Expression, error code, offset of the construct
    private static readonly object[][] Newer = [ [ "1 ! 2", "XPST0003", (2) ],
                                                                                            [ "'a' || 'b'", "XPST0003", (4) ],
                                                                                            [ "let $a := 1 return $a", "XPST0003", (0) ],
                                                                                            [ "'a' => string-length()", "XPST0003", (4) ],
                                                                                            [ "function ($a) { $a }", "XPST0003", (0) ],
                                                                                            [ "count#1", "XPST0003", (0) ],
                                                                                            [ "count#1(())", "XPST0003", (0) ],
                                                                                            [ "substring(?, 1)", "XPST0003", (10) ],
                                                                                            [ "map { 1: 2 }", "XPST0003", (0) ],
                                                                                            [ "[1, 2]", "XPST0003", (0) ],
                                                                                            [ "array { 1 }", "XPST0003", (0) ],
                                                                                            [ "(1, 2) ! ?1", "XPST0003", (7) ],
                                                                                            [ "Q{http://www.w3.org/2005/xpath-functions}true()",
                                                                                                "XPST0003",
                                                                                                (0) ],
                                                                                            [ ". instance of map(*)", "XPST0003", (14) ],
                                                                                            [ ". instance of function(*)", "XPST0003", (14) ],
                                                                                            [ ". instance of array(*)", "XPST0003", (14) ],
                                                                                            [ "namespace::namespace-node()", "XPST0003", (11) ],
                                                                                            [ "string-join(('a', 'b'))", "XPST0017", (0) ],
                                                                                            [ "round(1.5, 1)", "XPST0017", (0) ],
                                                                                            [ "sort((2, 1))", "XPST0017", (0) ],
                                                                                            [ "math:pi()", "XPST0017", (0) ],
                                                                                            [ "head((1, 2))", "XPST0017", (0) ],
                                                                                            [ "data()", "XPST0017", (0) ] ];

    private static readonly string[] Xpath20 = { "for $a in (1, 2), $b in 3 return $a + $b",
        "if (1) then 2 else 3",
        "some $x in (1, 2) satisfies $x = 1",
        "every $x in (1, 2) satisfies $x = 1",
        "string-join(('a', 'b'), ',')",
        "concat('a', 'b', 'c', 'd')",
        "//a[1]/@b",
        "xs:integer('1') instance of xs:integer",
        "1 to 5",
        "a union b | c",
        "a intersect b except c",
        "'2020-01-01' castable as xs:date",
        "round-half-to-even(1.25, 1)",
        "self::element(a)",
        "/document-node()",
        "(1, 2)[. = 1]",
        "-1 idiv 2 * 3 mod 4",
        "$x treat as xs:integer",
        "(: comment :) 1 ne 2",
        "fn:true() and fn:not(false())",
        "matches('a', 'a', 'i')",
        "replace('a', 'a', 'b', 'i')",
        "deep-equal((1), (1))",
        "resolve-QName('a', .)",
        "a/b/(c | d)",
        "1 is 1 or a << b" };

    private static StaticContext Ctx()
    {
        return new StaticContext().DeclareVariable(new XdmQName("x"));
    }

    private static List<XPathLanguageWarning> Warnings(string expr)
    {
        List<XPathLanguageWarning> ret = new();
        XPathParser.Parse(expr, Ctx().SetXPath20WarningListener(ret.Add));
        return ret;
    }

    [TestMethod]
    public void TestNewerConstructsWarn()
    {
        foreach (var @case in Newer)
        {
            var expr = (string)@case[0];
            var warnings = Warnings(expr);
            Assert.IsTrue(warnings.Count != 0, expr + ": " + warnings);
            var first = warnings.FirstOrDefault();
            Assert.AreEqual(@case[1], first!.ErrorCode, expr);
            Assert.AreEqual(((int?)@case[2]).Value, first.Offset, expr);
            Assert.AreEqual(expr, first.Expression, expr);
        }
    }

    [TestMethod]
    public void TestNewerConstructsStrict()
    {
        foreach (var @case in Newer)
        {
            var expr = (string)@case[0];
            try
            {
                XPathParser.Parse(expr, Ctx().SetXPath20Strict(true));
                Assert.Fail(expr);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual(@case[1], ex.Code, expr);
                Assert.AreEqual(((int?)@case[2]).Value, ex.ExpressionOffset, expr);
            }
        }
    }

    [TestMethod]
    public void TestXPath20Accepted()
    {
        foreach (var expr in Xpath20)
        {
            Assert.AreEqual("[]", JavaText.List(Warnings(expr)), expr);
            // Strict accepts it too
            XPathParser.Parse(expr, Ctx().SetXPath20Strict(true));
        }
    }

    [TestMethod]
    public void TestOffByDefault()
    {
        foreach (var @case in Newer)
            XPathParser.Parse((string)@case[0], Ctx());
    }

    [TestMethod]
    public void TestAllInTextOrder()
    {
        var warnings = Warnings("let $a := Q{}b ! map:size(map { 1: 2 }) return $a || 'x'");
        var constructs = warnings.Select(w => w.Construct).ToList();
        Assert.AreEqual("[let expression, URI-qualified name 'Q{...}', simple map operator '!', function Q{http://www.w3.org/2005/xpath-functions/map}size#1, map constructor, string concatenation operator '||']", JavaText.List(constructs));
        var lines = Warnings("1 +\n  (1 ! 2)");
        Assert.AreEqual(1, lines.Count);
        Assert.AreEqual(2, lines.First().Line);
        Assert.AreEqual(6, lines.First().Column);
    }

    [TestMethod]
    public void TestPatterns()
    {
        string[] newer = { ".[@a]",
            "$x/a",
            "doc('a.xml')/b",
            "root()/a",
            "id('a', $x)",
            "descendant::a",
            "self::a",
            "(a | b)/c",
            "a union b",
            "a except b",
            "a intersect b" };
        foreach (var pattern in newer)
        {
            List<XPathLanguageWarning> warnings = new();
            XPathParser.ParsePattern(pattern, Ctx().SetXPath20WarningListener(warnings.Add));
            Assert.IsTrue(warnings.Count != 0, pattern);
        }
        string[] xPath20 = { "a | b", "child::a/attribute::b", "id('a')/b", "/", "a//b[1]", "@*", "node()" };
        foreach (var pattern in xPath20)
        {
            List<XPathLanguageWarning> warnings = new();
            XPathParser.ParsePattern(pattern, Ctx().SetXPath20WarningListener(warnings.Add));
            Assert.AreEqual("[]", JavaText.List(warnings), pattern);
        }
    }

    [TestMethod]
    public void TestSequenceTypes()
    {
        foreach (var type in new string[] { "map(*)", "array(xs:string)", "function(*)", "item()*", "element(a)?" })
        {
            List<XPathLanguageWarning> warnings = new();
            XPathParser.ParseSequenceType(type, Ctx().SetXPath20WarningListener(warnings.Add));
            Assert.AreEqual(type.StartsWith("item", StringComparison.Ordinal) || type.StartsWith("element", StringComparison.Ordinal) ? 0 : 1, warnings.Count, type);
        }
    }
}
