// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test class for CallMemo: an expression with memoised calls gives the
/// same result as the same expression whose calls cannot be memoised (an
/// argument with <c>[position() ge 1]</c>), and the memo is used where it
/// should be.
/// </summary>
[TestClass]
public sealed class CallMemoTest
{
    private static readonly string Doc = "<r><l id='1' p=''>10</l><l id='2' p=' 1 '>4</l><l id='3' p='1'>6</l>" +
        "<l id='4' p='3'>x</l><l id='5' p='3'> 7 </l></r>";

    // Pairs of an expression and its reference without memo
    private static readonly string[][] Pairs = [ [ "for $n in /r/l return count(/r/l[normalize-space(@p) = normalize-space($n/@id)])",
        "for $n in /r/l return count(/r/l[normalize-space(@p) = normalize-space($n/@id[position() ge 1])])" ],
                                                                                            [ "every $n in /r/l[normalize-space(@p) = ''] satisfies sum(/r/l[normalize-space(@p) = string($n/@id)]) = 10",
                                                                                                "every $n in /r/l[normalize-space(@p) = ''] satisfies sum(/r/l[normalize-space(@p) = string($n/@id[position() ge 1])]) = 10" ],
                                                                                            // A call reading the focus in the loop body: the same focus in every iteration
                                                                                            [ "for $p in /r/l/@p return /r/l[normalize-space($p) = normalize-space(/r/l[2]/@p)]/@id/string()",
                                                                                                "for $p in /r/l/@p return /r/l[normalize-space($p) = normalize-space(/r/l[2]/@p[position() ge 1])]/@id/string()" ],
                                                                                            [ "/r/l ! (some $p in /r/l/@p satisfies normalize-space($p) = normalize-space(@id))",
                                                                                                "/r/l ! (some $p in /r/l/@p satisfies normalize-space($p) = normalize-space(@id[position() ge 1]))" ],
                                                                                            // Nested loops, the same variable name bound twice
                                                                                            [ "for $a in (1, 2) return for $a in (3, 4) return string-length(concat(/r/l[$a], $a))",
                                                                                                "for $a in (1, 2) return for $a in (3, 4) return string-length(concat(/r/l[$a][position() ge 1], $a))" ],
                                                                                            [ "for $a in /r/l return (for $a in $a/@id return string-length(string($a/../text())))",
                                                                                                "for $a in /r/l return (for $a in $a/@id return string-length(string($a/../text()[position() ge 1])))" ],
                                                                                            // A call in a predicate inside the loop body reads another focus
                                                                                            [ "for $i in 1 to 3 return count(/r/l[string-length(normalize-space(text())) = $i])",
                                                                                                "for $i in 1 to 3 return count(/r/l[string-length(normalize-space(text()[position() ge 1])) = $i])" ],
                                                                                            // let and quantifiers inside the call
                                                                                            [ "for $n in /r/l return string-join(for $x in $n/@* return string($x), ',')",
                                                                                                "for $n in /r/l return string-join(for $x in $n/@*[position() ge 1] return string($x), ',')" ],
                                                                                            // An error is raised every time
                                                                                            [ "for $n in /r/l return number($n/text())",
                                                                                                "for $n in /r/l return number($n/text()[position() ge 1])" ],
                                                                                            [ "for $n in /r/l return xs:integer(normalize-space($n/text()))",
                                                                                                "for $n in /r/l return xs:integer(normalize-space($n/text()[position() ge 1]))" ],
                                                                                            // Filters: [position() ge 1] makes the filter ineligible
                                                                                            [ "let $all := /r/l return for $n in /r/l return count($all[normalize-space(@p) = $n/@id])",
                                                                                                "let $all := /r/l return for $n in /r/l return count($all[normalize-space(@p) = $n/@id][position() ge 1])" ],
                                                                                            [ "let $all := /r/l return for $n in /r/l return string-join($all[@p = '3']/@id, ',')",
                                                                                                "let $all := /r/l return for $n in /r/l return string-join($all[@p = '3'][position() ge 1]/@id, ',')" ],
                                                                                            [ "for $all in (/r/l, /r) return count($all[@id])",
                                                                                                "for $all in (/r/l, /r) return count($all[@id][position() ge 1])" ],
                                                                                            [ "let $all := /r/l return for $i in 1 to 3 return count($all[let $x := string-length(.) return $x = $i])",
                                                                                                "let $all := /r/l return for $i in 1 to 3 return count($all[let $x := string-length(.) return $x = $i][position() ge 1])" ],
                                                                                            [ "for $n in /r/l return count((/r/l)[@p = '3'])",
                                                                                                "for $n in /r/l return count((/r/l)[@p = '3'][position() ge 1])" ],
                                                                                            [ "/r/l ! count((../l)[@p = current-dateTime()!'3'])",
                                                                                                "/r/l ! count((../l)[@p = current-dateTime()!'3'][position() ge 1])" ],
                                                                                            [ "let $all := /r/l return for $n in 1 to 2 return $all[xs:integer(.) = 4]/@id/string()",
                                                                                                "let $all := /r/l return for $n in 1 to 2 return $all[xs:integer(.) = 4][position() ge 1]/@id/string()" ] ];

    private static readonly IXdmNode DocNode;

    static CallMemoTest()
    {
        DocNode = XdmParser.Parse(Doc);
    }

    private static string EvalOrError(string expr)
    {
        try
        {
            var compiled = XPathCompiler.Compile(expr, new StaticContext());
            var sb = new StringBuilder();
            foreach (var item in compiled.Evaluate(compiled.CreateDynamicContext().WithFocus(DocNode, 1, 1)))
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
    public void TestSameAsWithoutMemo()
    {
        foreach (var pair in Pairs)
            Assert.AreEqual(EvalOrError(pair[1]), EvalOrError(pair[0]), pair[0]);
    }

    [TestMethod]
    public void TestMemoUsed()
    {
        var compiled = XPathCompiler.Compile("for $n in /r/l return count(/r/l[normalize-space(@p) = normalize-space($n/@id)])", new StaticContext());
        var ctx = compiled.CreateDynamicContext().WithFocus(DocNode, 1, 1);
        Assert.AreEqual(5, compiled.Evaluate(ctx).Count);
        // Of the two normalize-space calls only the one with the variable is kept: the other one reads
        // the focus of the predicate
        var calls = 0;
        foreach (var key in ctx.RunMemo.Keys)
            if (key is IExpr.FunctionCallExpr call && "normalize-space".Equals(call.Name.LocalName))
            {
                calls++;
                Assert.IsTrue(call.Args[0] is IExpr.PathExpr path && path.Start is IExpr.VarRefExpr, call.ToString());
            }
        Assert.AreEqual(1, calls);

        // Calls without work or that are not determined by their inputs are not kept
        foreach (var expr in new string[] { "for $n in /r/l return count(/r/l[normalize-space(@p) = normalize-space($n)])", "for $n in /r/l return count(/r/l[@p = generate-id($n/@id)])", "for $n in /r/l return count(/r/l[@p = string(($n/@id)[last()])])" })
        {
            var other = XPathCompiler.Compile(expr, new StaticContext());
            var otherCtx = other.CreateDynamicContext().WithFocus(DocNode, 1, 1);
            other.Evaluate(otherCtx);
            foreach (var key in otherCtx.RunMemo.Keys)
                Assert.IsFalse(key is IExpr.FunctionCallExpr call && !"count".Equals(call.Name.LocalName), expr);
        }
    }

    /// <summary>
    /// A filter over a variable bound outside the loop is kept once for the loop; one with
    /// <c>position()</c> or only literal predicates is not kept, and a call of
    /// <c>count</c> over such a filter does not read the focus of the loop.
    /// </summary>
    [TestMethod]
    public void TestFilterMemoUsed()
    {
        string[][] cases = [ [ "let $all := /r/l return for $n in 1 to 3 return count($all[@p = '3'])", "true" ],
                                                                    [ "let $all := /r/l return for $n in 1 to 3 return string-join($all[@p = '3']/@id, ',')", "true" ],
                                                                    [ "let $all := /r/l return for $n in 1 to 3 return count($all[position() = 1 and @p = '3'])", "false" ],
                                                                    [ "let $all := /r/l return for $n in 1 to 3 return count($all[1])", "false" ] ];
        foreach (var @case in cases)
        {
            var compiled = XPathCompiler.Compile(@case[0], new StaticContext());
            var ctx = compiled.CreateDynamicContext().WithFocus(DocNode, 1, 1);
            compiled.Evaluate(ctx);
            var filterKept = false;
            foreach (var key in ctx.RunMemo.Keys)
                if (key is IExpr.FilterExpr)
                    filterKept = true;
            Assert.AreEqual(bool.Parse(@case[1]), filterKept, @case[0]);
        }
        // The count call over the filter reads no focus of its own (the predicate reads that of the
        // filtered items): kept in a simple map too, which is no loop of the memo
        var countText = "let $all := /r/l return /r/l ! count($all[@p = '3'])";
        var count = XPathCompiler.Compile(countText, new StaticContext());
        var countCtx = count.CreateDynamicContext().WithFocus(DocNode, 1, 1);
        Assert.AreEqual("2 2 2 2 2", EvalOrError(countText));
        count.Evaluate(countCtx);
        var countKept = false;
        foreach (var key in countCtx.RunMemo.Keys)
            if (key is IExpr.FunctionCallExpr call && "count".Equals(call.Name.LocalName))
                countKept = true;
        Assert.IsTrue(countKept);
    }

    [TestMethod]
    public void TestMissLimit()
    {
        // A call whose variable changes on every evaluation is no longer memoised after MAX_MISSES
        // misses in a row; one that hits in between stays memoised
        string[][] cases = [ [ "for $i in 1 to 40 return string-join(($i, 'a'), '-')", "true" ],
                                                                    [ "for $o in 1 to 40 return for $i in 1 to 2 return string-join(($o, 'a'), '-')", "false" ] ];
        foreach (var @case in cases)
        {
            var compiled = XPathCompiler.Compile(@case[0], new StaticContext());
            var ctx = compiled.CreateDynamicContext().WithFocus(DocNode, 1, 1);
            var result = compiled.Evaluate(ctx);
            Assert.AreEqual(@case[0].Contains("$o") ? 80 : 40, result.Count, @case[0]);
            Assert.AreEqual("40-a", FnAccessor.GetStringValue(result[result.Count - 1]));
            IExpr? call = null;
            foreach (var key in ctx.RunMemo.Keys)
                if (key is IExpr.FunctionCallExpr functionCall && "string-join".Equals(functionCall.Name.LocalName))
                    call = functionCall;
            Assert.IsNotNull(call, @case[0]);
            Assert.AreEqual(bool.Parse(@case[1]), CallMemo.IsMemoStopped(ctx, call), @case[0]);
        }
    }

    [TestMethod]
    public void TestVariableTokens()
    {
        var sc = new StaticContext();
        var name = new XdmQName("n");
        sc.DeclareVariable(name);
        var compiled = XPathCompiler.Compile("string($n/@id)", sc);
        var root = compiled.CreateDynamicContext().WithFocus(DocNode, 1, 1);
        var lines = XPathCompiler.Compile("/r/l", sc).Evaluate(root);
        // The same run, other bindings: a new value each time, the same binding: the kept value
        var first = root.WithVariable(name, XdmSequence.Of(lines[0]));
        var second = root.WithVariable(name, XdmSequence.Of(lines[1]));
        Assert.AreEqual("1", FnAccessor.GetStringValue(compiled.Evaluate(first)[0]));
        Assert.AreEqual("2", FnAccessor.GetStringValue(compiled.Evaluate(second)[0]));
        Assert.AreEqual("1", FnAccessor.GetStringValue(compiled.Evaluate(first.WithFocus(lines[3], 1, 1))[0]));
        Assert.AreSame(first.GetVariableToken(name), first.WithFocus(lines[3], 1, 1).GetVariableToken(name));
        Assert.IsFalse(first.GetVariableToken(name) == second.GetVariableToken(name));
        Assert.AreSame(root.GetVariableToken(name), root.GetVariableToken(new XdmQName("other")));
        var memo = root.RunMemo;
        Assert.AreSame(memo, second.RunMemo);
    }
}
