// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for the regular expression functions of
/// FnRegex (F&amp;O 3.1 section 5.6). A pattern without metacharacters
/// (and any pattern with the <c>q</c> flag alone) takes a plain string
/// search; adding the flag <c>s</c>, which does not change the meaning of
/// such a pattern, forces the compiled regular expression, so the two paths
/// can be compared. Java string operations serve as reference for literal
/// patterns.
/// </summary>
[TestClass]
public sealed class FnRegexPropertyTest
{
    private static readonly string[] VarNames = { "a", "b", "c", "d" };

    /// <summary>Inputs with regex metacharacters, a combining character and a supplementary character</summary>
    private static readonly Generator<string> Inputs = Generators.Strings("ab.*+?()[]{}|\\^$-x \n\u00e9\ud83d\ude00", 0, 12)
                                                                                                                            .Filter(FnRegexPropertyTest.IsWellFormed);

    /// <summary>Patterns with metacharacters, read literally with the q flag</summary>
    private static readonly Generator<string> Literals = Generators.Strings("ab.*+?()[]{}|\\^$-x\u00e9\ud83d\ude00", 1, 3)
                                                                                                                                .Filter(FnRegexPropertyTest.IsWellFormed);

    /// <summary>Patterns without metacharacters, which take the plain string search</summary>
    private static readonly Generator<string> Plain = Generators.Strings("abx -\u00e9", 1, 3);

    private static readonly Generator<string> Replacements = Generators.Strings("xy$1\\0", 0, 4);

    private static readonly string[] RegexAtoms = { "a",
        "b",
        "x",
        ".",
        "[ab]",
        "[^a]",
        "\\d",
        "\\s",
        "\\p{L}",
        "\\P{Lu}",
        "[a-c-[b]]",
        "\\.",
        "\u00e9",
        "\ud83d\ude00",
        "\\i",
        "\\c" };
    private static readonly string[] Quantifiers = { "", "", "", "*", "+", "?", "{1,2}", "{2}", "*?", "+?" };

    /// <summary>Valid regular expressions of the XSD regex grammar with the F&amp;O extensions</summary>
    private static readonly Generator<string> Regexes = choices => {
        var sb = new StringBuilder();
        if (choices.Draw(5) == 0)
            sb.Append('^');
        AppendRegexRecursive(choices, sb, 0);
        if (choices.Draw(5) == 0)
            sb.Append('$');
        return sb.ToString();
    };

    private Dictionary<string, CompiledXPath> cache = new();
    private readonly StaticContext staticCtx = new StaticContext();

    public FnRegexPropertyTest()
    {
        foreach (var name in VarNames)
            this.staticCtx.DeclareVariable(new XdmQName(name));
    }

    private static bool IsWellFormed(string s)
    {
        for (var i = 0; i < s.Length; ++i)
        {
            var c = s[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1]))
                    return false;
                i++;
            }
            else
                if (char.IsLowSurrogate(c))
                    return false;
        }
        return true;
    }

    /// <summary>
    /// Evaluate with the strings bound to <c>$a</c>, <c>$b</c>,
    /// <c>$c</c> and <c>$d</c> in this order.
    /// </summary>
    private XdmSequence Eval(string expr, params string[] values)
    {
        var xPath = this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
        var ctx = xPath.CreateDynamicContext();
        for (var i = 0; i < VarNames.Length; ++i)
            ctx = ctx.WithVariable(new XdmQName(VarNames[i]), i < values.Length ? XdmSequence.Of(XdmAtomic.String(values[i])) : XdmSequence.Empty);
        return xPath.Evaluate(ctx);
    }

    private static List<string> GetStrings(XdmSequence seq)
    {
        var ret = new List<string>();
        foreach (var item in seq)
            ret.Add(((XdmAtomic)item).StringValue);
        return ret;
    }


    private string GetOutcome(string expr, params string[] values)
    {
        try
        {
            return JavaText.List(GetStrings(Eval(expr, values)));
        }
        catch (XPathException ex)
        {
            return "error " + ex.Code;
        }
    }


    private static List<string> SplitLiteral(string input, string separator)
    {
        var ret = new List<string>();
        if (input.Length == 0)
            return ret;
        var start = 0;
        int pos;
        while ((pos = input.IndexOf(separator, start, StringComparison.Ordinal)) >= 0)
        {
            ret.Add(input[start..pos]);
            start = pos + separator.Length;
        }
        ret.Add(input[start..]);
        return ret;
    }

    /// <summary>
    /// With the <c>q</c> flag, <c>matches</c>, <c>replace</c>
    /// and <c>tokenize</c> treat the pattern (and the replacement) as
    /// literal strings: the string search path agrees with the compiled regular
    /// expression (flags <c>qs</c>) and with the Java string operations.
    /// </summary>
    [TestMethod]
    public void TestQuotedPatternMatchesLiteralSearch()
    {
        new PropertyChecker().SetTries(2000).ForAll(Inputs, Literals, Replacements, (input, pattern, replacement) => {
            var msg = "'" + input + "' / '" + pattern + "' / '" + replacement + "'";
            var contains = input.Contains(pattern);
            Assert.AreEqual("[" + (contains ? "true" : "false") + "]", GetOutcome("string(matches($a, $b, 'q'))", input, pattern), msg);
            Assert.AreEqual("[" + (contains ? "true" : "false") + "]", GetOutcome("string(matches($a, $b, 'qs'))", input, pattern), msg);

            var replaced = "[" + input.Replace(pattern, replacement) + "]";
            Assert.AreEqual(replaced, GetOutcome("replace($a, $b, $c, 'q')", input, pattern, replacement), msg);
            Assert.AreEqual(replaced, GetOutcome("replace($a, $b, $c, 'qs')", input, pattern, replacement), msg);

            var tokens = JavaText.List(SplitLiteral(input, pattern));
            Assert.AreEqual(tokens, GetOutcome("tokenize($a, $b, 'q')", input, pattern), msg);
            Assert.AreEqual(tokens, GetOutcome("tokenize($a, $b, 'qs')", input, pattern), msg);
            Assert.AreEqual("[" + input + "]", GetOutcome("string-join(tokenize($a, $b, 'q'), $b)", input, pattern), msg);
        });
    }

    /// <summary>
    /// A pattern without metacharacters gives the same results on the string
    /// search path (no flags) and on the regular expression path (flag
    /// <c>s</c>), also for replacements with <c>$</c> and
    /// <c>\</c> (which take the regular expression path) and their errors.
    /// </summary>
    [TestMethod]
    public void TestPlainPatternMatchesRegexPath()
    {
        new PropertyChecker().SetTries(2000).ForAll(Inputs, Plain, Replacements, (input, pattern, replacement) => {
            var msg = "'" + input + "' / '" + pattern + "' / '" + replacement + "'";
            Assert.AreEqual(GetOutcome("string(matches($a, $b, 's'))", input, pattern), GetOutcome("string(matches($a, $b))", input, pattern), msg);
            Assert.AreEqual(GetOutcome("replace($a, $b, $c, 's')", input, pattern, replacement), GetOutcome("replace($a, $b, $c)", input, pattern, replacement), msg);
            Assert.AreEqual(GetOutcome("tokenize($a, $b, 's')", input, pattern), GetOutcome("tokenize($a, $b)", input, pattern), msg);
            Assert.AreEqual(GetOutcome("string(matches($a, $b, 'q'))", input, pattern), GetOutcome("string(matches($a, $b))", input, pattern), msg);
        });
    }

    private static void AppendRegexRecursive(ChoiceSequence choices, StringBuilder sb, int depth)
    {
        var terms = 1 + (int)choices.Draw(2);
        for (var i = 0; i < terms; ++i)
        {
            // Groups only up to a depth of 2
            if (depth < 2 && choices.Draw(4) == 0)
            {
                sb.Append('(');
                AppendRegexRecursive(choices, sb, depth + 1);
                if (choices.Draw(2) == 0)
                {
                    sb.Append('|');
                    AppendRegexRecursive(choices, sb, depth + 1);
                }
                sb.Append(')');
            }
            else
                sb.Append(RegexAtoms[(int)choices.Draw(RegexAtoms.Length - 1)]);
            sb.Append(Quantifiers[(int)choices.Draw(Quantifiers.Length - 1)]);
        }
    }

    private static string? GetTextOfMatches(XdmSequence seq)
    {
        return seq.IsEmpty ? null : ((XdmAtomic)seq[0]).StringValue;
    }

    /// <summary>
    /// For a regular expression that does not match the empty string,
    /// <c>analyze-string</c>, <c>replace</c>,
    /// <c>tokenize</c> and <c>matches</c> agree: the match and
    /// non-match parts together give the input, replacing each match gives the
    /// result of <c>replace</c>, the non-match parts are the tokens, and
    /// there is a match exactly if <c>matches</c> is true.
    /// </summary>
    [TestMethod]
    public void TestRegexFunctionsAgree()
    {
        new PropertyChecker().SetTries(1500)
                                                    .ForAll(Inputs, Regexes, Generators.Of("", "i", "s", "m", "x", "ms"), (input, regex, flags) => {
                                                        PropertyAssume.That(!((XdmAtomic)Eval("matches('', $b, $c)", "", regex, flags)[0]).BooleanValue);
                                                        var msg = "'" + input + "' / '" + regex + "' / '" + flags + "'";
                                                        Assert.AreEqual(input, GetTextOfMatches(Eval("string-join(analyze-string($a, $b, $c)/*)", input, regex, flags)), msg);
                                                        Assert.AreEqual(GetTextOfMatches(Eval("replace($a, $b, '#', $c)", input, regex, flags)), GetTextOfMatches(Eval("string-join(analyze-string($a, $b, $c)/* ! (if (self::fn:match) then '#' else string(.)))", input, regex, flags)), msg);
                                                        CollectionAssert.AreEqual(GetStrings(Eval("tokenize($a, $b, $c)", input, regex, flags)), GetStrings(Eval("if ($a eq '') then () else " +
                                                            "let $r := analyze-string($a, $b, $c) return " +
                                                            "for $i in 0 to count($r/fn:match) return " +
                                                            "string-join($r/fn:non-match[count(preceding-sibling::fn:match) eq $i])", input, regex, flags)), msg);
                                                        Assert.AreEqual(GetTextOfMatches(Eval("string(matches($a, $b, $c))", input, regex, flags)), GetTextOfMatches(Eval("string(exists(analyze-string($a, $b, $c)/fn:match))", input, regex, flags)), msg);
                                                    });
    }

    /// <summary>
    /// Any pattern and flags text either works or is rejected with an
    /// XPathException (FORX0001 for the flags, FORX0002 for the
    /// pattern); the regex translation never fails with another exception.
    /// </summary>
    [TestMethod]
    public void TestArbitraryPatternsAreHandled()
    {
        var patterns = Generators.OneOf(Generators.Strings("ab()[]{}|\\^$-.*+?,0123456789pPdDsSiIcCwW{}&#x;", 1, 10), Regexes.Map(x => x[..(x.Length / 2)]));
        var flags = Generators.OneOf(Generators.Of("", "q", "i", "smix"), Generators.Strings("smixqjQ!", 0, 3));
        new PropertyChecker().SetTries(3000).ForAll(Inputs, patterns, flags, (input, pattern, flagsText) => {
            foreach (var expr in new string[] { "matches($a, $b, $c)", "replace($a, $b, 'x', $c)", "tokenize($a, $b, $c)", "analyze-string($a, $b, $c)" })
            {
                try
                {
                    Eval(expr, input, pattern, flagsText);
                }
                catch (XPathException ex)
                {
                    var code = ex.Code;
                    Assert.IsTrue(code.Equals("FORX0001") || code.Equals("FORX0002") || code.Equals("FORX0003"), expr + " '" + pattern + "' '" + flagsText + "': " + code);
                }
            }
        });
    }
}
