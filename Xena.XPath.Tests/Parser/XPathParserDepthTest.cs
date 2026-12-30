// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Parser;

namespace Xena.XPath.Tests.Parser;

/// <summary>
/// Test class for the nesting depth limit of XPathParser: hostile input must yield XPDY0130,
/// never a StackOverflowError, independent of the stack size of the calling thread.
/// </summary>
[TestClass]
public sealed class XPathParserDepthTest
{
    private static readonly int Max = XPathParserImpl.MaxDepth;

    private static string Nest(string open, string core, string close, int n)
    {
        return open.Repeat(n) + core + close.Repeat(n);
    }

    private static void Ok(string expr)
    {
        var ctx = ParserTestHelper.CreateContext();
        Assert.IsNotNull(XPathParser.Parse(expr, ctx));
    }

    private static void TooDeep(string expr)
    {
        try
        {
            XPathParser.Parse(expr, ParserTestHelper.CreateContext());
            Assert.Fail("Expected XPDY0130");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPDY0130", ex.Code, ex.Message);
            // The message must not contain the whole input
            Assert.IsTrue(ex.Message.Length < 1000);
        }
    }

    private static void CheckAll()
    {
        // The outermost ExprSingle counts as one level
        Ok(Nest("(", "1", ")", Max - 1));
        TooDeep(Nest("(", "1", ")", Max));
        TooDeep(Nest("(", "1", ")", 1_000_000));
        TooDeep("(".Repeat(1_000_000));

        string[][] nestings = [ [ "[", "1", "]" ],
                                                                          [ "count(", "1", ")" ],
                                                                          [ "$v[", "1", "]" ],
                                                                          [ "if (1) then ", "1", " else 2" ],
                                                                          [ "-(", "1", ")" ],
                                                                          [ "map{1:", "1", "}" ],
                                                                          [ "array{", "1", "}" ],
                                                                          [ "function($a){", "1", "}" ],
                                                                          [ "for $x in 1 return ", "$x", "" ],
                                                                          [ "let $x := ", "1", " return $x" ],
                                                                          [ "$f(", "1", ")" ],
                                                                          [ "$m?(", "1", ")" ],
                                                                          [ "a[", "1", "]" ],
                                                                          [ "a/(", "1", ")" ] ];
        foreach (var a in nestings)
        {
            Ok(Nest(a[0], a[1], a[2], Max / 2));
            TooDeep(Nest(a[0], a[1], a[2], Max + 1));
        }

        // Operator chains build nested AST nodes and count as well
        Ok("1" + " + 1".Repeat(Max - 2));
        TooDeep("1" + " + 1".Repeat(Max + 10));
        TooDeep("1" + " or 1".Repeat(100_000));
        TooDeep("$m" + "?a".Repeat(Max + 10));
        TooDeep("$f" + "(1)".Repeat(Max + 10));
        TooDeep("1" + " => abs()".Repeat(Max + 10));
        Ok("1" + " => abs()".Repeat(Max / 2));

        // Flat structures are not limited
        Ok("-".Repeat(100_000) + "1");
        Ok("1" + ", 1".Repeat(100_000));
        Ok("a" + "/a".Repeat(100_000));
        Ok("1" + " ! 1".Repeat(100_000));
        Ok("$v" + "[1]".Repeat(100_000));
        Ok(Nest("(:", "", ":)", 100_000) + "1");
        Ok("'" + "x".Repeat(1_000_000) + "'");

        // Nested sequence types
        var ctx = ParserTestHelper.CreateContext();
        Assert.IsNotNull(XPathParser.ParseSequenceType(Nest("array(", "xs:integer", ")", Max / 2), ctx));
        try
        {
            XPathParser.ParseSequenceType(Nest("array(", "xs:integer", ")", Max + 1), ctx);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPDY0130", ex.Code);
        }
        try
        {
            XPathParser.Parse("1 instance of " + Nest("function(", "item()", ") as item()", 100_000), ctx);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPDY0130", ex.Code);
        }
    }

    [TestMethod]
    public void TestDepthLimit()
    {
        CheckAll();
    }

    [TestMethod]
    public void TestDepthLimitOnSmallStack()
    {
        // The same results on a thread with a tiny stack
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                CheckAll();
            }
            catch (Exception t)
            {
                error = t;
            }
        }, 256 * 1024);
        thread.Start();
        thread.Join();
        Assert.IsNull(error, error?.ToString());
    }
}
