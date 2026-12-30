// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Regex;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>regex_grammar_test.go</c>: the regular
/// expression grammar and flags of F&amp;O 3.1 §5.6.
/// </summary>
[TestClass]
public sealed class RegexGrammarSpecTest
{
    /// <summary>
    /// A pattern and its validity in the three grammars go-xslt implements; only
    /// the XPath column is checked here (XSD pattern facets are left to the JDK).
    /// </summary>
    private sealed record GrammarCase(string Pat, bool Xsd10, bool Xsd11, bool Xpath)
    { }

    private static GrammarCase G(string pat, bool xsd10, bool xsd11, bool xPath)
    {
        return new GrammarCase(pat, xsd10, xsd11, xPath);
    }

    private static void RunGrammar(params GrammarCase[] cases)
    {
        List<string> errors = new();
        foreach (var @case in cases)
        {
            string? error = null;
            try
            {
                XPathRegex.Compile(@case.Pat, "");
            }
            catch (XPathException ex)
            {
                error = ex.Code + ": " + ex.Message;
            }
            if ((error == null) != @case.Xpath)
                errors.Add("XPath " + @case.Pat + ": err=" + error + ", want valid=" + @case.Xpath);
        }
        if (errors.Count != 0)
            Assert.Fail(errors.Count + " of " + cases.Length + " cases failed:\n  " + string.Join("\n  ", errors));
    }

    /// <summary>
    /// The XPath grammar of F&amp;O 3.1 §5.6.1 (XSD's plus anchors, reluctant
    /// quantifiers, back-references and "(?:...)"). The XSD 1.0 and 1.1 columns
    /// are kept as data only.
    /// </summary>
    [TestMethod]
    public void TestRxValidateRegexGrammar()
    {
        RunGrammar(G("abc", true, true, true), G("a|", true, true, true), G("|", true, true, true), G("(a|)", true, true, true), G("a()b", true, true, true), G("(a", false, false, false), G("a)", false, false, false), G("a]", false, false, false),
                                // Quantifiers: a quantifier needs an atom and a piece has at most one.
                                G("a*", true, true, true), G("a{2}", true, true, true), G("a{2,}", true, true, true), G("a{1,2}", true, true, true), G("a{09,10}", true, true, true), G("a{2,1}", false, false, false), G("a{0010,9}", false, false, false), G("a{,2}", false, false, false), G("a{x}", false, false, false), G("a{1", false, false, false), G("a**", false, false, false), G("a{2}*", false, false, false), G("a*{2}", false, false, false), G("a{1,2}{3}", false, false, false), G("a?+", false, false, false), G("*a", false, false, false), G("+", false, false, false), G("?", false, false, false), G("{2}", false, false, false), G("a|*", false, false, false), G("(*)", false, false, false),
                                // Reluctant quantifiers are F&O-only (§5.6.1.2).
                                G("a*?", false, false, true), G("a+?", false, false, true), G("a??", false, false, true), G("a{2}?", false, false, true), G("a{2,3}?", false, false, true), G("a*?*", false, false, false),
                                // Back-references (§5.6.1.4) and "(?:…)" (§5.6.1.3) are F&O-only;
                                // no other "(?…)" form exists in any of the grammars.
                                G("(a)\\1", false, false, true), G("(a)\\12", false, false, true), G("(?:a)", false, false, true), G("(?=a)", false, false, false), G("(?i)a", false, false, false),
                                // Escapes: the repertoire is closed.
                                G("\\n\\r\\t\\\\\\|\\.\\?\\*\\+\\(\\)\\{\\}\\-\\[\\]\\^", true, true, true), G("\\s\\S\\i\\I\\c\\C\\d\\D\\w\\W", true, true, true), G("\\$", false, false, true), G("\\", false, false, false), G("a\\", false, false, false), G("\\b", false, false, false), G("\\x41", false, false, false), G("\\0", false, false, false), G("\\p", false, false, false), G("\\pL", false, false, false), G("\\p{L", false, false, false), G("\\p{Lu}", true, true, true), G("\\P{Nd}", true, true, true), G("\\p{Cn}", true, true, true), G("\\p{Xx}", false, false, false), G("\\p{L&}", false, false, false),
                                // Block escapes: IsX with a grammatical name; an unknown block is an
                                // error in XSD 1.0 only at the grammar level.
                                G("\\p{IsBasicLatin}", true, true, true), G("\\p{IsLatin-1Supplement}", true, true, true), G("\\p{Is}", false, false, false), G("\\p{Is_A}", false, false, false),
                                // go-xslt: grammatically valid (true); this port checks
                                // through the function-level compile, where an unknown block
                                // is FORX0002 (as testRxGrammarErrorsThroughFunctions asserts)
                                G("\\p{IsFooBar}", false, true, false),
                                // Character classes.
                                G("[abc]", true, true, true), G("[^abc]", true, true, true), G("[a-z]", true, true, true), G("[\\t-\\r]", true, true, true), G("[\\--\\[]", true, true, true), G("[a-]", true, true, true), G("[-a]", true, true, true), G("[a-z-]", true, true, true), G("[]", false, false, false), G("[^]", false, false, false), G("a[]]b", false, false, false), G("[[a]", false, false, false), G("[a", false, false, false), G("[a-", false, false, false), G("[\\", false, false, false), G("[z-a]", false, false, false), G("[a-\\n]", false, false, false), G("[--z]", false, false, false), G("[!--]", false, false, false), G("[a--b]", false, false, false), G("[a-\\d]", false, false, false), G("[\\d-z]", false, false, false), G("[a-\\p{L}]", false, false, false), G("[\\p{L]", false, false, false), G("[\\p{Lu}\\d]", true, true, true), G("[\\$-a]", false, false, true), G("[\\1]", false, false, false),
                                // Class subtraction: a non-empty base, and the subtraction last.
                                G("[a-z-[aeiou]]", true, true, true), G("[a-z-[^b]]", true, true, true), G("[\\p{L}-[a]]", true, true, true), G("[-[a]]", false, false, false), G("[a-z-[b]c]", false, false, false), G("[a-z-[b]", false, false, false), G("[a-z-[[b]]]", false, false, false),
                                // XSD 1.0's charClass production rejects a chained range and a bare
                                // '-' after a range unless it closes the class or precedes '-[';
                                // XSD 1.1's charGroupPart (G.2) reads it as a literal.
                                G("[a-z--[b-z]]", true, true, true), G("[a-c-1-4]", false, true, true), G("[0-9-.]", false, true, true));
    }

    /// <summary>
    /// The flags argument (F&amp;O 3.1 §5.6.2), using the spec's own examples for
    /// 'x' and 'q'.
    /// </summary>
    [TestMethod]
    public void TestRxFlags()
    {
        Run(// 'x': whitespace is removed from the pattern, except inside a class.
            Ok("matches('helloworld', 'hello world', 'x')", "true"), Ok("matches('helloworld', 'hello[ ]world', 'x')", "false"), Ok("matches('hello world', 'hello\\ sworld', 'x')", "true"), Ok("matches('hello world', 'hello world', 'x')", "false"), Ok("matches('ab', ' a\tb\n\r ', 'x')", "true"), Ok("matches('a b', 'a[ ]b', 'x')", "true"), Ok("matches('[a', '\\[ a', 'x')", "true"), Ok("matches('a]', 'a \\]', 'x')", "true"),
                // 'q': every character is literal.
                Ok("matches('a.b', '.', 'q')", "true"), Ok("matches('ab', '.', 'q')", "false"), Ok("matches('a(b', '(', 'q')", "true"), Ok("replace('a/b/c', '/', '$', 'q')", "a$b$c"),
                // 's' and 'm'.
                Ok("matches(codepoints-to-string(10), '.')", "false"), Ok("matches(codepoints-to-string(13), '.')", "false"), Ok("matches(codepoints-to-string(10), '.', 's')", "true"), Ok("matches(concat('a', codepoints-to-string(10), 'b'), '^b$')", "false"), Ok("matches(concat('a', codepoints-to-string(10), 'b'), '^b$', 'm')", "true"),
                // 'i': case-variants; \p{Lu} keeps matching upper-case letters only.
                Ok("matches('ABC', 'abc', 'i')", "true"), Ok("matches('a', '\\p{Lu}', 'i')", "false"), Ok("matches('A', '\\p{Lu}', 'i')", "true"), Ok("matches('ab', 'AB', 'ims')", "true"), Err("matches('a', 'a', 'z')", "FORX0001"), Err("matches('a', 'a', 'I')", "FORX0001"), Err("replace('a', 'a', 'b', 'g')", "FORX0001"), Err("tokenize('a', 'a', 'X')", "FORX0001"));
    }

    /// <summary>
    /// A pattern outside the F&amp;O grammar is FORX0002 at the function level
    /// (§5.6.1).
    /// </summary>
    [TestMethod]
    public void TestRxGrammarErrorsThroughFunctions()
    {
        Run(Err("matches('a', 'a**')", "FORX0002"), Err("matches('a', '[a-\\d]')", "FORX0002"), Err("matches('a', '(?=a)')", "FORX0002"), Err("matches('a', '\\b')", "FORX0002"), Err("matches('a', '[a-z-[b]c]')", "FORX0002"), Err("replace('a', '[]', 'x')", "FORX0002"), Err("tokenize('a', 'a{2,1}')", "FORX0002"), Err("matches('a', '\\p{IsBadBlockName}')", "FORX0002"), Err("matches('a', '\\p{Unknown}')", "FORX0002"));
    }
}
