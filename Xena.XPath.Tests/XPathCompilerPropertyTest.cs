// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests;

/// <summary>
/// Property based robustness tests for XPathCompiler: any text either
/// compiles or is rejected with an XPathException carrying an error
/// code, and syntax errors carry a position inside the expression text.
/// </summary>
[TestClass]
public sealed class XPathCompilerPropertyTest
{
    /// <summary>Valid expressions covering most of the grammar</summary>
    private static readonly string[] Valid = { "1 + 2 * 3 idiv 4 mod 5",
        "//a[@x = '1']/b[last()]",
        "for $i in 1 to 10 return $i * $i",
        "some $x in (1, 2) satisfies $x gt 1",
        "every $x in //a satisfies exists($x/@y)",
        "let $a := 1, $b := $a + 1 return ($a, $b)",
        "if (//a) then 'y' else 'n'",
        "map { 'a' : 1, 2 : [3, 4] }?a",
        "[1, 2, 3]?*",
        "array { 1 to 3 }(2)",
        "function ($x as xs:integer) as xs:integer { $x + 1 }(3)",
        "fn:concat#3('a', 'b', 'c')",
        "substring(?, 2)('abc')",
        "'a' || 'b' || \"c\"",
        "(1, 2) ! (. * 2)",
        "1 instance of xs:integer",
        "'1' cast as xs:integer?",
        "'x' castable as xs:double",
        "() treat as empty-sequence()",
        "//p:a/ancestor-or-self::node()[1]",
        "child::text() | attribute::* except @x intersect @y",
        "-+-1.5e3",
        "(: comment (: nested :) :) 1",
        "Q{urn:x}local",
        "processing-instruction('pi')",
        "element(a, xs:untyped)",
        "$v => string() => upper-case()",
        "1 eq 1 and 2 ne 3 or 4 lt 5",
        "//a << //b",
        ". is .",
        "xs:date('2024-02-29') + xs:dayTimeDuration('P1D')",
        "matches('abc', '^a.c$', 'i')",
        "replace('abc', '(b)', '[$1]')",
        "format-number(1234.5, '#,##0.00')",
        "(1 to 5)[. mod 2 = 0][position() = 1]",
        "../preceding-sibling::*[2]/following::text()",
        "string-join(for $c in string-to-codepoints('ab') return string($c), '-')",
        "1.e2 + .5E-1 + 12",
        "'it''s' || \"say \"\"hi\"\"\"",
        "function-lookup(xs:QName('fn:true'), 0)()" };

    /// <summary>Characters with a meaning in XPath, as single replacements and insertions</summary>
    private const string SpecialChars = "()[]{}<>=!/@$:,.?*|+-#'\"&;\\^%~`0123456789abxyzE \t\n\r\u00e9\u0000\uffff\ud83d\ude00\ud800";

    /// <summary>Tokens for random token soup</summary>
    private static readonly string[] Tokens = { "(",
        ")",
        "[",
        "]",
        "{",
        "}",
        "/",
        "//",
        "@",
        "$v",
        "$",
        "::",
        ":",
        ",",
        ".",
        "..",
        "?",
        "*",
        "|",
        "||",
        "!",
        "=>",
        "#",
        "1",
        "1.5",
        "1e3",
        "'s'",
        "\"s\"",
        "a",
        "p:a",
        "Q{urn:x}a",
        "child",
        "for",
        "in",
        "return",
        "let",
        ":=",
        "if",
        "then",
        "else",
        "some",
        "every",
        "satisfies",
        "map",
        "array",
        "function",
        "as",
        "instance",
        "of",
        "cast",
        "castable",
        "treat",
        "xs:integer",
        "element",
        "node",
        "text",
        "to",
        "eq",
        "<",
        "<<",
        "-",
        "+",
        "div",
        "and",
        "or",
        "(:",
        ":)",
        " " };

    private static readonly Generator<string> Mutated = choices => {
        var sb = new StringBuilder(Valid[(int)choices.Draw(Valid.Length - 1)]);
        var mutations = 1 + (int)choices.Draw(3);
        for (var i = 0; i < mutations; ++i)
        {
            var len = sb.Length;
            var @new = SpecialChars[(int)choices.Draw(SpecialChars.Length - 1)];
            var kind = len == 0 ? 1 : (int)choices.Draw(4);
            switch (kind)
            {
                case 0:
                    sb[(int)choices.Draw(len - 1)] = @new;
                    break;
                case 1:
                    sb.Insert((int)choices.Draw(len), @new);
                    break;
                case 2:
                    sb.Remove((int)choices.Draw(len - 1), 1);
                    break;
                case 3:
                {
                    // Duplicate a slice
                    var start = (int)choices.Draw(len - 1);
                    var end = start + (int)choices.Draw(len - start);
                    sb.Insert(end, sb.ToString(start, end - start));
                    break;
                }
                default:
                    sb.Length = (int)choices.Draw(len - 1);
                    break;
            }
        }
        return sb.ToString();
    };

    private static readonly Generator<string> TokenSoup = Generators.Lists(Generators.Of(Tokens), 1, 20)
                                                                                                                                    .Map(x => string.Join(" ", x));

    private static readonly string[][] Nesting = [ [ "(", ")" ],
                                                                                                [ "[", "]" ],
                                                                                                [ "-", "" ],
                                                                                                [ "f(", ")" ],
                                                                                                [ "a[", "]" ],
                                                                                                [ "map{1:", "}" ],
                                                                                                [ "if (1) then ", " else 2" ],
                                                                                                [ "function () { ", " }" ],
                                                                                                [ "$v!(", ")" ] ];

    /// <summary>Deeply nested expressions of mixed kinds, up to a depth of 3000</summary>
    private static readonly Generator<string> Deep = (ChoiceSequence choices) => {
        var depth = 1 + (int)choices.Draw(2999);
        var open = new StringBuilder();
        var close = new StringBuilder();
        var kinds = 1 + (int)choices.Draw(2);
        var used = new string[kinds] [];
        for (var i = 0; i < kinds; ++i)
            used[i] = Nesting[(int)choices.Draw(Nesting.Length - 1)];
        for (var i = 0; i < depth; ++i)
        {
            var kind = used[i % kinds];
            open.Append(kind[0]);
            close.Insert(0, kind[1]);
        }
        return open + "1" + close;
    };

    private static void CheckCompile(StaticContext sc, string expr)
    {
        try
        {
            Assert.IsNotNull(XPathCompiler.Compile(expr, sc));
        }
        catch (XPathException ex)
        {
            var code = ex.Code;
            Assert.IsNotNull(code);
            Assert.IsTrue(code.Length == 8, expr + ": " + code);
            if ("XPST0003".Equals(code))
                Assert.IsTrue(ex.HasExpressionPosition, expr + ": syntax error without position: " + ex.Message);
            if (ex.HasExpressionPosition)
            {
                var offset = ex.ExpressionOffset;
                Assert.IsTrue(offset >= 0 && offset <= expr.Length, expr + ": offset " + offset);
                Assert.IsTrue(ex.ExpressionLine >= 1);
                Assert.IsTrue(ex.ExpressionColumn >= 1);
                // The line and column must describe the offset
                var line = 1;
                var lineStart = 0;
                for (var i = 0; i < offset; ++i)
                {
                    var c = expr[i];
                    if (c == '\n' || (c == '\r' && (i + 1 >= expr.Length || expr[i + 1] != '\n')))
                    {
                        line++;
                        lineStart = i + 1;
                    }
                }
                Assert.AreEqual(line, ex.ExpressionLine, expr);
                Assert.AreEqual(offset - lineStart + 1, ex.ExpressionColumn, expr);
            }
        }
    }

    private static StaticContext CreateStaticContext()
    {
        var sc = new StaticContext();
        sc.DeclareNamespace("p", "urn:p");
        sc.DeclareVariable(new XdmQName("v"));
        return sc;
    }

    private static bool HasLongNumber(string expr)
    {
        var run = 0;
        for (var i = 0; i < expr.Length; ++i)
        {
            if (char.IsDigit(expr[i]))
            {
                if (++run > 3)
                    return true;
            }
            else
                run = 0;
        }
        return false;
    }

    /// <summary>
    /// Compile and evaluate an expression against a small document with a step
    /// limit and a time limit; only an XPathException may be raised.
    /// </summary>
    private static void CheckEvaluate(StaticContext sc, IXdmNode doc, string expr)
    {
        CompiledXPath xPath;
        try
        {
            xPath = XPathCompiler.Compile(expr, sc);
        }
        catch (XPathException)
        {
            return;
        }
        var ctx = xPath.CreateDynamicContext()
                                                                            .WithVariable(new XdmQName("v"), XdmSequence.Of(XdmAtomic.String("x")))
                                                                            .WithFocus(doc, 1, 1);
        ctx.SetMaxSteps(100_000);
        var deadline = System.Diagnostics.Stopwatch.GetTimestamp() + (2 * System.Diagnostics.Stopwatch.Frequency);
        ctx.SetInterrupt(() => System.Diagnostics.Stopwatch.GetTimestamp() > deadline);
        try
        {
            xPath.Evaluate(ctx);
        }
        catch (XPathException ex)
        {
            Assert.IsNotNull(ex.Code, expr);
        }
    }

    /// <summary>The valid expressions of the pool compile.</summary>
    [TestMethod]
    public void TestPoolIsValid()
    {
        var sc = CreateStaticContext();
        foreach (var expr in Valid)
            Assert.IsNotNull(XPathCompiler.Compile(expr, sc), expr);
    }

    /// <summary>
    /// A mutated valid expression either compiles or raises an
    /// XPathException with an error code, and a syntax error has a
    /// position within the text whose line and column match its offset.
    /// </summary>
    public void TestMutatedExpressions()
    {
        var sc = CreateStaticContext();
        new PropertyChecker().SetTries(5000).ForAll(Mutated, expr => CheckCompile(sc, expr));
    }

    /// <summary>Random token sequences either compile or raise an XPathException.</summary>
    public void TestTokenSoup()
    {
        var sc = CreateStaticContext();
        new PropertyChecker().SetTries(5000).ForAll(TokenSoup, expr => CheckCompile(sc, expr));
    }

    /// <summary>Arbitrary text, also with unpaired surrogates and control characters, is handled.</summary>
    public void TestArbitraryText()
    {
        var sc = CreateStaticContext();
        new PropertyChecker().SetTries(2000)
                                                    .ForAll(Generators.OneOf(Generators.Strings(SpecialChars, 0, 40), Generators.UnicodeStrings(0, 40), Generators.Strings('\u0000', '\uffff', 0, 40)), expr => CheckCompile(sc, expr));
    }

    /// <summary>
    /// Deeply nested expressions compile or raise an XPathException; the
    /// depth never causes a StackOverflowError.
    /// </summary>
    public void TestDeepNesting()
    {
        var sc = CreateStaticContext();
        new PropertyChecker().SetTries(100).ForAll(Deep, expr => CheckCompile(sc, expr));
    }

    /// <summary>
    /// Inserting a comment or whitespace between the tokens of a token soup does
    /// not change whether it compiles or the error code (XPath 3.1 section A.2.2:
    /// comments and whitespace may occur between terminals).
    /// </summary>
    public void TestCommentsBetweenTokens()
    {
        var sc = CreateStaticContext();
        var tokens = Generators.Lists(Generators.Of(Tokens), 1, 12)
                                                                                                                  .Filter(x => !x.Contains("(:") &&
                                                                                                                      !x.Contains(":)") &&
                                                                                                                      !x.Contains(":") &&
                                                                                                                      !x.Contains("::") &&
                                                                                                                      !x.Contains("$") &&
                                                                                                                      !x.Contains("("));
        new PropertyChecker().SetTries(2000).ForAll(tokens, Generators.Of(" (: c :) ", "\n", "\t "), (list, sep) => {
            var plain = string.Join(" ", list);
            var commented = string.Join(sep, list);
            string? plainCode = null;
            string? commentedCode = null;
            try
            {
                XPathCompiler.Compile(plain, sc);
            }
            catch (XPathException ex)
            {
                plainCode = ex.Code;
            }
            try
            {
                XPathCompiler.Compile(commented, sc);
            }
            catch (XPathException ex)
            {
                commentedCode = ex.Code;
            }
            Assert.AreEqual(plainCode, commentedCode, plain + " vs. " + commented);
        });
    }

    /// <summary>
    /// A mutated valid expression that compiles evaluates against a small
    /// document to a result or an XPathException, never another
    /// exception. Expressions with long numbers are left out, as they may
    /// legitimately build huge ranges.
    /// </summary>
    public void TestMutatedExpressionsEvaluate()
    {
        var sc = CreateStaticContext();
        var doc = XPathPropertyTestHelper.Parse("<a xmlns:p=\"urn:p\" x=\"1\"><b y=\"2\">t<p:a/></b><!--c--><?pi d?><b/></a>");
        new PropertyChecker().SetTries(3000)
                                                    .ForAll(Generators.OneOf(Mutated, TokenSoup).Filter(x => !HasLongNumber(x)), expr => CheckEvaluate(sc, doc, expr));
    }
}
