// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnStringTest;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnRegex.</summary>
[TestClass]
public sealed class FnRegexTest
{
    /// <summary>Serialise an element tree compactly: name, attributes and content.</summary>
    private static void Dump(IXdmNode node, StringBuilder sb)
    {
        if (node.IsText)
        {
            sb.Append(node.Value);
            return;
        }
        sb.Append('<').Append(node.Name!.LocalName);
        foreach (var attr in node.GetAllAttributes())
            sb.Append(' ').Append(attr.Name!.LocalName).Append('=').Append(attr.Value);
        sb.Append('>');
        foreach (var child in node.GetAllChildren())
            Dump(child, sb);
        sb.Append("</").Append(node.Name.LocalName).Append('>');
    }

    private static string Analyze(string expr)
    {
        var compiled = XPathCompiler.Compile(expr, new StaticContext());
        var result = compiled.Evaluate(compiled.CreateDynamicContext());
        var root = (IXdmNode)result[0];
        Assert.AreEqual("http://www.w3.org/2005/xpath-functions", root.Name!.NamespaceUri);
        var sb = new StringBuilder();
        foreach (var child in root.GetAllChildren())
            Dump(child, sb);
        return sb.ToString();
    }

    [TestMethod]
    public void TestMatches()
    {
        Assert.AreEqual("true", EvalExpr("matches('abracadabra', 'bra')"));
        Assert.AreEqual("true", EvalExpr("matches('abracadabra', '^a.*a$')"));
        Assert.AreEqual("false", EvalExpr("matches('abracadabra', '^bra')"));
        Assert.AreEqual("false", EvalExpr("matches((), 'a')"));
        Assert.AreEqual("true", EvalExpr("matches('', '')"));
        // '$' without 'm' matches only at the very end
        Assert.AreEqual("false", EvalExpr("matches('abc' || codepoints-to-string(10), 'c$')"));
        // '.' excludes CR and LF unless 's' is given
        Assert.AreEqual("false", EvalExpr("matches(codepoints-to-string(13), '^.$')"));
        Assert.AreEqual("true", EvalExpr("matches(codepoints-to-string(13), '^.$', 's')"));
        // A surrogate pair is one character
        Assert.AreEqual("true", EvalExpr("matches('x' || codepoints-to-string(65536) || 'y', '^x.y$')"));
    }

    [TestMethod]
    public void TestMultiLine()
    {
        var input = "concat('abcd', codepoints-to-string(10), 'defg', codepoints-to-string(10))";
        Assert.AreEqual("true", EvalExpr("matches(" + input + ", '^defg$', 'm')"));
        Assert.AreEqual("false", EvalExpr("matches(" + input + ", '^defg$')"));
        // Neither anchor matches after a trailing newline
        Assert.AreEqual("false", EvalExpr("matches(" + input + ", '^$', 'm')"));
    }

    [TestMethod]
    public void TestFlags()
    {
        Assert.AreEqual("true", EvalExpr("matches('ABC', '[a-c]+', 'i')"));
        Assert.AreEqual("true", EvalExpr("matches(codepoints-to-string(8490), 'k', 'i')"));
        Assert.AreEqual("false", EvalExpr("matches('A', '[^a]', 'i')"));
        // Category escapes are not affected by 'i'
        Assert.AreEqual("false", EvalExpr("matches('abc', '\\p{Lu}', 'i')"));
        Assert.AreEqual("true", EvalExpr("matches('hello world', 'hello\\ sworld', 'x')"));
        Assert.AreEqual("true", EvalExpr("matches('hello world', 'hello[ ]world', 'x')"));
        Assert.AreEqual("true", EvalExpr("matches('a.b', 'a.b', 'q')"));
        Assert.AreEqual("false", EvalExpr("matches('axb', 'a.b', 'q')"));
        AssertError("FORX0001", "matches('a', 'a', 'g')");
    }

    [TestMethod]
    public void TestEscapesAndClasses()
    {
        Assert.AreEqual("true", EvalExpr("matches('٣', '^\\d$')"));
        Assert.AreEqual("false", EvalExpr("matches('_', '^\\w$')"));
        Assert.AreEqual("true", EvalExpr("matches(' ', '^\\S$')"));
        Assert.AreEqual("true", EvalExpr("matches('ab', '^[\\i-[:]]+$')"));
        Assert.AreEqual("false", EvalExpr("matches(':', '^[\\i-[:]]$')"));
        Assert.AreEqual("true", EvalExpr("matches('-', '^\\c$')"));
        Assert.AreEqual("true", EvalExpr("matches('b', '^[a-z-[aeiou]]$')"));
        Assert.AreEqual("false", EvalExpr("matches('e', '^[a-z-[aeiou]]$')"));
        Assert.AreEqual("false", EvalExpr("matches('A', '^[^a-z-[A-Z]]$')"));
        Assert.AreEqual("true", EvalExpr("matches('a', '^\\p{IsBasicLatin}$')"));
        Assert.AreEqual("true", EvalExpr("matches('Α', '^\\p{IsGreek}$')"));
        Assert.AreEqual("true", EvalExpr("matches('͸', '^\\p{Cn}$')"));
        Assert.AreEqual("true", EvalExpr("matches('a', '^[a-c-]$')"));
    }

    [TestMethod]
    public void TestInvalidPatterns()
    {
        foreach (var pattern in new string[] { "(", ")", "a]", "a}", "a{", "a{2,1}", "a**", "*a", "[]", "[a", "[[a]]", "[a-\\d]", "[z-a]", "[--z]", "[-[a]]", "[a-z-[aeiou]b]", "\\b", "\\x41", "\\p{Foo}", "\\p{IsUnknownBlock}", "\\p{L", "(?i)a", "(?=a)", "\\1", "(a\\1)", "\\0", "a\\" })
            AssertError("FORX0002", "matches('a', '" + pattern + "')");
        // XSD 1.1 character class grammar unless XSD 1.0 is declared
        Assert.AreEqual("true", EvalExpr("matches('-', '^[a-c-1-4]$')"));
    }

    [TestMethod]
    public void TestBackReferences()
    {
        Assert.AreEqual("true", EvalExpr("matches('abab', '^(ab)\\1$')"));
        Assert.AreEqual("false", EvalExpr("matches('abac', '^(ab)\\1$')"));
        Assert.AreEqual("true", EvalExpr("matches('aA', '^(a)\\1$', 'i')"));
        // \10 is group 1 followed by '0' when there are fewer than 10 groups
        Assert.AreEqual("true", EvalExpr("matches('aa0', '^(a)\\10$')"));
        Assert.AreEqual("true", EvalExpr("matches('aaa', '^(a)(?:\\1)*$')"));
        // A reference to a group that did not take part matches the empty string
        Assert.AreEqual("true", EvalExpr("matches('b', '^(a)?b\\1$')"));
        Assert.AreEqual("true", EvalExpr("matches('aba', '^(a)?b\\1$')"));
        Assert.AreEqual("false", EvalExpr("matches('abc', '^(a)?b\\1$')"));
        // Marker groups do not shift the group numbers
        Assert.AreEqual("x[a]y", EvalExpr("replace('xaay', '(a)\\1', '[$1]')"));
        Assert.AreEqual("<match><group nr=1>a</group>a<group nr=2>b</group></match>", Analyze("analyze-string('aab', '(a)\\1(b)')"));
    }

    [TestMethod]
    public void TestReplace()
    {
        Assert.AreEqual("a*cada*", EvalExpr("replace('abracadabra', 'bra', '*')"));
        Assert.AreEqual("*", EvalExpr("replace('abracadabra', 'a.*a', '*')"));
        Assert.AreEqual("*c*bra", EvalExpr("replace('abracadabra', 'a.*?a', '*')"));
        Assert.AreEqual("brcdbr", EvalExpr("replace('abracadabra', 'a', '')"));
        Assert.AreEqual("abbraccaddabbra", EvalExpr("replace('abracadabra', 'a(.)', 'a$1$1')"));
        Assert.AreEqual("b", EvalExpr("replace('AAAA', 'A+', 'b')"));
        Assert.AreEqual("bbbb", EvalExpr("replace('AAAA', 'A+?', 'b')"));
        Assert.AreEqual("[ab]c[ab]c", EvalExpr("replace('abcabc', '(a)(b)?', '[$1$2$3]')"));
        Assert.AreEqual("a$x\\c", EvalExpr("replace('abc', 'b', '\\$x\\\\')"));
        Assert.AreEqual("a$1c", EvalExpr("replace('abc', 'b', '$1', 'q')"));
        Assert.AreEqual("a-b-c", EvalExpr("replace('a.b.c', '.', '-', 'q')"));
        AssertError("FORX0003", "replace('abc', '.*', 'x')");
        AssertError("FORX0003", "replace('abc', '', 'x')");
        AssertError("FORX0004", "replace('abc', 'b', '$')");
        AssertError("FORX0004", "replace('abc', 'b', '\\x')");
    }

    [TestMethod]
    public void TestTokenize()
    {
        Assert.AreEqual("The|cat|sat|on|the|mat", EvalExpr("tokenize('The cat sat on the mat', '\\s+')"));
        Assert.AreEqual("a|b", EvalExpr("tokenize('  a  b ')"));
        Assert.AreEqual("", EvalExpr("tokenize('')"));
        Assert.AreEqual("1|15|24|50", EvalExpr("tokenize('1, 15, 24, 50', ',\\s*')"));
        Assert.AreEqual("1||15||24|50|", EvalExpr("tokenize('1,,15,,24,50,', ',')"));
        Assert.AreEqual("|r|c|d|r|", EvalExpr("tokenize('abracadabra', '(ab)|(a)')"));
        Assert.AreEqual("Some unparsed|HTML|text", EvalExpr("tokenize('Some unparsed <br> HTML <BR> text', '\\s*<br>\\s*', 'i')"));
        AssertError("FORX0003", "tokenize('abba', '.?')");
    }

    /// <summary>A plain separator is found by code points, not by the culture (QT3 re00228, re00292: a comma after a combining mark).</summary>
    [TestMethod]
    public void TokenizeSplitsAfterACombiningMark()
    {
        Assert.AreEqual("\u0900\u097F|\u0900", EvalExpr("tokenize('\u0900\u097F,\u0900', ',')"));
        Assert.AreEqual("\uFE20\uFE2F|\uFE20", EvalExpr("tokenize('\uFE20\uFE2F,\uFE20', ',')"));
        Assert.AreEqual("a\u0301|b", EvalExpr("tokenize('a\u0301,b', ',')"));
    }

    /// <summary>A block of supplementary code points matches its last code point (QT3 re00288a).</summary>
    [TestMethod]
    public void ASupplementaryBlockMatchesItsCodePoints()
    {
        Assert.AreEqual("true", EvalExpr("matches('\U000F0000\U000FFFFD', '^(?:\\p{IsSupplementaryPrivateUseArea-A}+)$')"));
        Assert.AreEqual("true", EvalExpr("matches('\U000FFFFD', '^\\p{IsSupplementaryPrivateUseArea-A}$')"));
        Assert.AreEqual("true", EvalExpr("matches('\U00100000\U0010FFFD', '^(?:\\p{IsSupplementaryPrivateUseArea-B}+)$')"));
    }

    [TestMethod]
    public void TestPlainPatterns()
    {
        // A plain pattern (no flags, no metacharacter, or the q flag) is searched as a string: the results must equal the
        // regular expression's, which a non-capturing group forces
        string[] inputs = { "", "-", "a", "a-b", "-a-", "a--b-", "--", "x" + "\uD800\uDC00" + "-y", "a-b-c-d-e" };
        string[] patterns = { "-", "--", "ab", "a-b" };
        foreach (var input in inputs)
            foreach (var pattern in patterns)
            {
                var args = "'" + input + "', '" + pattern + "'";
                var regexArgs = "'" + input + "', '(?:" + pattern + ")'";
                Assert.AreEqual(EvalExpr("tokenize(" + regexArgs + ")"), EvalExpr("tokenize(" + args + ")"), args);
                Assert.AreEqual(EvalExpr("count(tokenize(" + regexArgs + "))"), EvalExpr("count(tokenize(" + args + "))"), args);
                Assert.AreEqual(EvalExpr("matches(" + regexArgs + ")"), EvalExpr("matches(" + args + ")"), args);
                Assert.AreEqual(EvalExpr("replace(" + regexArgs + ", '+')"), EvalExpr("replace(" + args + ", '+')"), args);
                Assert.AreEqual(EvalExpr("replace(" + regexArgs + ", '[$0]')"), EvalExpr("replace(" + args + ", '[$0]')"), args);
                Assert.AreEqual(EvalExpr("tokenize(" + regexArgs + ")"), EvalExpr("tokenize(" + args + ", 'q')"), args);
            }
        // The q flag makes metacharacters plain
        Assert.AreEqual("a|b|c", EvalExpr("tokenize('a.b.c', '.', 'q')"));
        Assert.AreEqual("a|b", EvalExpr("tokenize('a||b', '||', 'q')"));
        Assert.AreEqual("true", EvalExpr("matches('a(b', '(', 'q')"));
        Assert.AreEqual("a$1$1", EvalExpr("replace('a(b', '(b', '$1$1', 'q')"));
        // A replacement with '$' or '\' still goes through the regular expression: $1 has no group here
        AssertError("FORX0004", "replace('abc', 'b', '$')");
        Assert.AreEqual("ac", EvalExpr("replace('abc', 'b', '$1')"));
        Assert.AreEqual("a\\c", EvalExpr("replace('abc', 'b', '\\\\')"));
        // An empty pattern is not plain and keeps its error
        AssertError("FORX0003", "tokenize('abc', '')");
        AssertError("FORX0003", "tokenize('abc', '', 'q')");
        // Flags other than q keep the regular expression
        Assert.AreEqual("a|c", EvalExpr("tokenize('aBc', 'b', 'i')"));
        AssertError("FORX0001", "tokenize('abc', 'b', 'z')");
        // A pattern with a surrogate keeps the regular expression
        Assert.AreEqual("x|y", EvalExpr("tokenize('x' || codepoints-to-string(65536) || 'y', codepoints-to-string(65536))"));
    }

    [TestMethod]
    public void TestLongInput()
    {
        // The Java matcher recurses per repetition of a group
        Assert.AreEqual("true", EvalExpr("matches(string-join(for $i in 1 to 50000 return 'ab'), '^(a|b)*$')"));
    }

    [TestMethod]
    public void TestAnalyzeString()
    {
        Assert.AreEqual("", Analyze("analyze-string('', 'abc')"));
        Assert.AreEqual("<non-match>b</non-match><match>a</match><non-match>n</non-match><match>a</match>" +
            "<non-match>n</non-match><match>a</match>", Analyze("analyze-string('banana', 'a')"));
        Assert.AreEqual("<non-match>b</non-match><match><group nr=1>a<group nr=2>n</group></group></match>" +
            "<match><group nr=1>a<group nr=2>n</group></group></match>" +
            "<match><group nr=1>a<group nr=2></group></group></match>", Analyze("analyze-string('banana', '(a(n?))')"));
        // (a)(b?) and (a(b?)) capture the same spans, but nest differently
        Assert.AreEqual("<match><group nr=1>b</group><group nr=2></group></match><non-match>anana</non-match>", Analyze("analyze-string('banana', '(b)(x?)')"));
        Assert.AreEqual("<match>ban<group nr=1>an</group>a</match>", Analyze("analyze-string('banana', '(?:b(an)*a)')"));
        Assert.AreEqual("<non-match>(</non-match><match>(banana)</match><non-match>)</non-match>", Analyze("analyze-string('((banana))', '(banana)', 'q')"));
        AssertError("FORX0003", "analyze-string('abc', 'x*')");
        Assert.IsTrue(Analyze("analyze-string('how now', '(how)|(now)')").Contains("<group nr=2>now</group>"));
    }

    [TestMethod]
    public void TestAnalyzeStringTypes()
    {
        // analyzeString-020/021: the result tree carries type annotations
        var let = "let $r := analyze-string('banana', '(b)(anana)') return ";
        Assert.AreEqual("true", EvalExpr(let + "($r//@nr)[1] instance of attribute(nr, xs:positiveInteger)"));
        Assert.AreEqual("true", EvalExpr(let + "($r//@nr)[1] instance of attribute(*, xs:anyAtomicType)"));
        Assert.AreEqual("false", EvalExpr(let + "($r//@nr)[1] instance of attribute(*, xs:untypedAtomic)"));
        Assert.AreEqual("true", EvalExpr(let + "data(($r//@nr)[2]) instance of xs:positiveInteger"));
        Assert.AreEqual("false", EvalExpr(let + "$r instance of element(*, xs:untyped)"));
        Assert.AreEqual("true", EvalExpr(let + "$r instance of element(*, xs:anyType)"));
        Assert.AreEqual("true", EvalExpr(let + "data($r) instance of xs:untypedAtomic"));
        Assert.AreEqual("anana", EvalExpr(let + "string($r//*:group[@nr = 2])"));
    }

    [TestMethod]
    public void TestUnicode15Categories()
    {
        // U+0897 (2199) is unassigned in Unicode 15.0 and a mark since Unicode 16.0 (JDK 24): an input
        // with it is matched with the corrected classes, an input without it with the built-in ones
        var @new = "codepoints-to-string(2199)";
        Assert.AreEqual("true", EvalExpr("matches(" + @new + ", '^\\p{Cn}$')"));
        Assert.AreEqual("false", EvalExpr("matches(" + @new + ", '\\w')"));
        Assert.AreEqual("true", EvalExpr("replace('a' || " + @new + " || 'b', '\\w', 'x') eq 'x' || " + @new + " || 'x'"));
        Assert.AreEqual("2", EvalExpr("count(tokenize('a' || " + @new + " || 'b', '\\W'))"));
        Assert.AreEqual("x x", EvalExpr("replace('a b', '\\w', 'x')"));
        Assert.AreEqual("$a = 1", EvalExpr("replace('$name = 1', '(\\W*)\\$name(\\W*)', '$1\\$a$2')"));
        Assert.AreEqual("<non-match>a</non-match><match>1</match><non-match>\u0897</non-match>", Analyze("analyze-string('a1' || " + @new + ", '\\d')"));
    }
}
