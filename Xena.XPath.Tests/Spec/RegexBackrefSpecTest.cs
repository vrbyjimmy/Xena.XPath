// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>regex_backref_test.go</c>: back-references in
/// regular expressions (F&amp;O 3.1 §5.6.1.4).
/// </summary>
[TestClass]
public sealed class RegexBackrefSpecTest
{
    /// <summary>
    /// Back-references (F&amp;O 3.1 §5.6.1.4) together with quantifiers (greedy and
    /// reluctant, §5.6.1.2), alternation, capturing and non-capturing groups
    /// (§5.6.1.3) and the anchors (§5.6.1.1).
    /// </summary>
    [TestMethod]
    public void TestRxBackrefMatching()
    {
        Run(// The back-reference matches the string the group matched.
            Ok("matches('abcabc', '^(abc)\\1$')", "true"), Ok("matches('abcabd', '^(abc)\\1$')", "false"), Ok("matches('xabcabcy', '(abc)\\1')", "true"), Ok("matches('abab', '(ab)\\1')", "true"), Ok("matches('abba', '^(a)(b)\\2\\1$')", "true"), Ok("matches('abab', '^(a)(b)\\2\\1$')", "false"),
                  // A back-reference longer than the rest of the input fails.
                  Ok("matches('aba', '^(ab)\\1$')", "false"),
                  // "If the Nth group has not matched anything, the back-reference
                  // matches a zero-length string."
                  Ok("matches('b', '^(a)?b\\1$')", "true"), Ok("matches('ab', '^(a)?b\\1$')", "false"), Ok("matches('aba', '^(a)?b\\1$')", "true"),
                  // Alternation inside and outside groups.
                  Ok("matches('xx', '^(x|y)\\1$')", "true"), Ok("matches('yy', '^(x|y)\\1$')", "true"), Ok("matches('xy', '^(x|y)\\1$')", "false"), Ok("matches('zz', '^(a)\\1$|^zz$')", "true"), Ok("matches('aa', '^(a)\\1$|^zz$')", "true"), Ok("matches('az', '^(a)\\1$|^zz$')", "false"),
                  // Quantified back-references: *, +, ?, {n}, {n,}, {n,m}.
                  Ok("matches('a', '^(a)\\1*$')", "true"), Ok("matches('aaaa', '^(a)\\1*$')", "true"), Ok("matches('a', '^(a)\\1+$')", "false"), Ok("matches('aaa', '^(a)\\1+$')", "true"), Ok("matches('a', '^(a)\\1?$')", "true"), Ok("matches('aa', '^(a)\\1?$')", "true"), Ok("matches('aaa', '^(a)\\1?$')", "false"), Ok("matches('aaa', '^(a)\\1{2}$')", "true"), Ok("matches('aa', '^(a)\\1{2}$')", "false"), Ok("matches('aaaa', '^(a)\\1{2}$')", "false"), Ok("matches('aa', '^(a)\\1{2,}$')", "false"), Ok("matches('aaaaaa', '^(a)\\1{2,}$')", "true"), Ok("matches('aaa', '^(a)\\1{2,3}$')", "true"), Ok("matches('aaaa', '^(a)\\1{2,3}$')", "true"), Ok("matches('aaaaa', '^(a)\\1{2,3}$')", "false"), Ok("matches('aaaa', '^(a)\\1{2,3}?$')", "true"),
                  // A quantified group followed by its back-reference: the reference
                  // is to the LAST iteration's match (§5.6.1.3).
                  Ok("matches('abb', '^(a|b)+\\1$')", "true"), Ok("matches('aba', '^(a|b)+\\1$')", "false"),
                  // Non-capturing groups do not count for the numbering.
                  Ok("matches('xyy', '^(?:x)(y)\\1$')", "true"), Ok("matches('xyx', '^(?:x)(y)\\1$')", "false"),
                  // Leaves: character classes, multi-character and category escapes.
                  Ok("matches('77', '^([0-9])\\1$')", "true"), Ok("matches('78', '^([0-9])\\1$')", "false"), Ok("matches('55', '^(\\d)\\1$')", "true"), Ok("matches('ÄÄ', '^(\\p{Lu})\\1$')", "true"), Ok("matches('ää', '^(\\p{Lu})\\1$')", "false"), Ok("matches('ää', '^(\\P{Lu})\\1$')", "true"), Ok("matches('aa', '^(\\p{IsBasicLatin})\\1$')", "true"),
                  // '.' excludes #xA and #xD outside dot-all mode (§5.6.2 's').
                  Ok("matches('qq', '^(.)\\1$')", "true"), Ok("matches(codepoints-to-string((10, 10)), '^(.)\\1$')", "false"), Ok("matches('a.a.', '^(a\\.)\\1$')", "true"), Ok("matches('abab', '^(a\\.)\\1$')", "false"));
    }

    /// <summary>
    /// Under 's' the '.' matches every character, #xA included (F&amp;O 3.1
    /// §5.6.2), also in a pattern that uses a back-reference.
    /// </summary>
    [TestMethod]
    public void TestRxBackrefDotAll()
    {
        Run(Ok("matches(codepoints-to-string((10, 10)), '^(.)\\1$', 's')", "true"),
                  // '.' stays a wildcard under 's', not a literal full stop.
                  Ok("matches('qq', '^(.)\\1$', 's')", "true"), Ok("matches('qr', '^(.)\\1$', 's')", "false"), Ok("matches('..', '^(.)\\1$', 's')", "true"));
    }

    /// <summary>
    /// §5.6.1.4: a single digit is always a back-reference, a further digit is
    /// part of it only when the larger number names an existing group.
    /// </summary>
    [TestMethod]
    public void TestRxBackrefMultiDigit()
    {
        Run(// One group: "\10" is \1 followed by the literal '0'.
            Ok("matches('aa0', '^(a)\\10$')", "true"), Ok("matches('aa', '^(a)\\10$')", "false"),
                  // Eleven groups, all closed before the reference: "\11" is group 11.
                  Ok("matches('abcdefghijkk', '^(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)(k)\\11$')", "true"), Ok("matches('abcdefghijkaa', '^(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)(k)\\11$')", "false"),
                  // Two groups: "\21" is group 2 followed by '1'.
                  Ok("matches('abb1', '^(a)(b)\\21$')", "true"));
    }

    /// <summary>
    /// A further digit joins the reference only if the larger number names a group
    /// "whose opening parenthesis precedes the back-reference" (F&amp;O 3.1
    /// §5.6.1.4).
    /// </summary>
    [TestMethod]
    public void TestRxBackrefMultiDigitOpenAfter()
    {
        Run(Ok("matches('abcdefghia0j', '^(a)(b)(c)(d)(e)(f)(g)(h)(i)\\10(j)$')", "true"));
    }

    /// <summary>
    /// Under the 'i' flag back-references are compared case-blind (§5.6.1.4),
    /// while \p{Lu} keeps matching only upper-case letters (§5.6.2 'i').
    /// </summary>
    [TestMethod]
    public void TestRxBackrefCaseInsensitive()
    {
        Run(Ok("matches('aA', '^(a)\\1$', 'i')", "true"), Ok("matches('aA', '^(a)\\1$')", "false"), Ok("matches('ABac', '^(ab)\\1$', 'i')", "false"), Ok("matches('ABab', '^(ab)\\1$', 'i')", "true"), Ok("matches('Aa', '^(\\p{Lu})\\1$', 'i')", "true"), Ok("matches('aa', '^(\\p{Lu})\\1$', 'i')", "false"));
    }

    /// <summary>
    /// ^ and $ match at the whole string's ends by default, and at line boundaries
    /// (#xA only) under 'm' (§5.6.1.1, §5.6.2).
    /// </summary>
    [TestMethod]
    public void TestRxBackrefAnchors()
    {
        Run(Ok("matches(\"x\naa\ny\", '^(a)\\1$')", "false"), Ok("matches(\"x\naa\ny\", '^(a)\\1$', 'm')", "true"), Ok("matches(\"x\naab\ny\", '^(a)\\1$', 'm')", "false"), Ok("matches(\"baa\ny\", '^(a)\\1', 'm')", "false"), Ok("matches(\"aa\n\", '(a)\\1$', 'm')", "true"));
    }

    /// <summary>
    /// Reluctant quantifiers (§5.6.1.2: the shortest possible match) through
    /// fn:replace, where the captured text is visible.
    /// </summary>
    [TestMethod]
    public void TestRxBackrefReluctant()
    {
        Run(Ok("replace('aaaa', '(a)(a*)\\1', '[$2]')", "[aa]"), Ok("replace('aaaa', '(a)(a*?)\\1', '[$2]')", "[][]"), Ok("replace('aaaa', '(a)(a+?)\\1', '[$2]')", "[a]a"), Ok("replace('aaaa', '(a)(a??)\\1', '[$2]')", "[][]"), Ok("replace('aaaaa', '(a)(a{1,3}?)\\1', '[$2]')", "[a]aa"));
    }

    /// <summary>
    /// The back-reference matcher through fn:replace (§5.6.4's $N rules),
    /// fn:tokenize and fn:analyze-string.
    /// </summary>
    [TestMethod]
    public void TestRxBackrefFunctions()
    {
        Run(Ok("replace('abab', '(a)(b)\\1', 'X')", "Xb"), Ok("replace('xaay bbz', '(\\w)\\1', '<$1>')", "x<a>y <b>z"), Ok("replace('xaay', '(\\w)\\1', '$0$0')", "xaaaay"), Ok("replace('aa', '(a)\\1', '\\$')", "$"), Ok("replace('aa', '(a)\\1', '\\\\')", "\\"),
                  // A group that did not participate becomes the zero-length string.
                  Ok("replace('b', '(a)?b\\1', '[$1]')", "[]"),
                  // S < N <= 9: zero-length string.
                  Ok("replace('aa', '(a)\\1', '[$5]')", "[]"),
                  // Two groups: "$23" is group 2 followed by '3'.
                  Ok("replace('abab', '(a)(b)\\1\\2', '$23')", "b3"), Ok("replace('nomatch', '(a)\\1', 'X')", "nomatch"), Ok("string-join(tokenize('xaay bbz', '(\\w)\\1'), '|')", "x|y |z"), Ok("string-join(tokenize('aa', '(a)\\1'), '|')", "|"), Ok("string-join(analyze-string('xabay', '(a)(b)\\1')/*:match/*:group[@nr = 2], ',')", "b"), Ok("string-join(analyze-string('xabay', '(a)(b)\\1')/*:non-match, ',')", "x,y"), Ok("string-join(analyze-string('ééxéé', '(é)\\1')/*:match, ',')", "éé,éé"));
    }

    /// <summary>
    /// Invalid back-references (§5.6.1.4): one to a group that does not exist, or
    /// whose closing parenthesis comes after the reference, makes the pattern
    /// invalid (FORX0002).
    /// </summary>
    [TestMethod]
    public void TestRxBackrefErrors()
    {
        Run(Err("matches('aa', '(a)\\2')", "FORX0002"), Err("matches('aa', '\\1(a)')", "FORX0002"), Err("matches('aa', '(a\\1)')", "FORX0002"), Err("matches('aa', '((a)\\1)')", "FORX0002"), Err("matches('aa', '\\1')", "FORX0002"),
                  // Inside a character class a backslash before a digit is invalid.
                  Err("matches('aa', '(a)[\\1]')", "FORX0002"));
    }
}
