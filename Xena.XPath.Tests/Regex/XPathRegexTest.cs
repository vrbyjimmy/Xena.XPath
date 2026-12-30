// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Text.RegularExpressions;
using Xena.XPath;
using Xena.XPath.Regex;

namespace Xena.XPath.Tests.Regex;

/// <summary>Test class for class XPathRegex.</summary>
[TestClass]
public sealed class XPathRegexTest
{
    [TestMethod]
    public void TestCache()
    {
        Assert.AreSame(XPathRegex.Compile("a+b", "i"), XPathRegex.Compile("a+b", "i"));
    }

    [TestMethod]
    public void TestGroups()
    {
        var regex = XPathRegex.Compile("(a(b)(?:c(d))[(]e)(f)", null);
        Assert.AreEqual(4, regex.GroupCount);
        Assert.AreEqual(0, regex.GetParentGroup(1));
        Assert.AreEqual(1, regex.GetParentGroup(2));
        Assert.AreEqual(1, regex.GetParentGroup(3));
        Assert.AreEqual(0, regex.GetParentGroup(4));
        Assert.AreEqual(0, XPathRegex.Compile("(a)", "q").GroupCount);
        Assert.IsTrue(XPathRegex.Compile("(a)", "q").IsLiteral);
    }

    [TestMethod]
    public void TestEmptyString()
    {
        Assert.IsTrue(XPathRegex.Compile("a*", null).MatchesEmptyString());
        Assert.IsTrue(XPathRegex.Compile("^", null).MatchesEmptyString());
        Assert.IsFalse(XPathRegex.Compile("a", null).MatchesEmptyString());
    }

    [TestMethod]
    public void TestXsdVersions()
    {
        // XSD 1.0: a '-' after a range is only allowed at the end
        try
        {
            XPathRegex.Compile("[a-c-1-4]", null, false);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FORX0002", ex.Code);
        }
        XPathRegex.Compile("[a-c-]", null, false);
        XPathRegex.Compile("[a-z--[b]]", null, false);
        // XSD 1.1 (default): a literal
        Assert.IsTrue(XPathRegex.Compile("^[a-c-1-4]+$", null, true).Pattern.IsMatch("-2b"));
        Assert.IsTrue(XPathRegex.Compile("^[a-c-1-4]+$", null).Pattern.IsMatch("-2b"));
    }

    [TestMethod]
    public void TestStripWhitespace()
    {
        Assert.AreEqual("hello\\sworld", RegexTranslator.StripWhitespace("hello\\ sworld"));
        Assert.AreEqual("a[ b]c", RegexTranslator.StripWhitespace(" a [ b] c "));
    }

    [TestMethod]
    public void TestCaseVariants()
    {
        var k = CaseVariants.GetVariants('k');
        Assert.AreEqual(3, k.Length);
        Assert.AreEqual(0, CaseVariants.GetVariants('1').Length);
        // Dotted and dotless i are not folded together with i
        foreach (var c in CaseVariants.GetVariants('i'))
            Assert.IsTrue(c == 'i' || c == 'I');
    }

    [TestMethod]
    public void TestBlocks()
    {
        Assert.AreEqual(0x0000, UnicodeBlocks.GetBlockRanges("BasicLatin")![0]);
        // XSD 1.0 alias of a renamed block
        Assert.AreEqual(0x0370, UnicodeBlocks.GetBlockRanges("Greek")![0]);
        // Unicode 9.0 block
        Assert.AreEqual(0x1E900, UnicodeBlocks.GetBlockRanges("Adlam")![0]);
        Assert.AreEqual(0, UnicodeBlocks.GetBlockRanges("HighSurrogates")!.Length);
        Assert.AreEqual(6, UnicodeBlocks.GetBlockRanges("PrivateUse")!.Length);
        Assert.AreEqual(null, UnicodeBlocks.GetBlockRanges("Klingon"));
    }

    /// <summary>
    /// The anchors of the m flag (lookarounds) made .NET backtrack: a nested quantifier then ran into the match timeout (XPDY0130,
    /// FnRegexPropertyTest seed -7262265673206034380). An input that does not end with a newline is matched without backtracking.
    /// </summary>
    [TestMethod]
    public void TheMultiLineAnchorsMatchWithoutBacktracking()
    {
        var regex = XPathRegex.Compile("^((a*a*?)*)*aa$", "m");
        Assert.IsFalse(regex.Matches(null!, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaab"));
        Assert.IsTrue(regex.Matches(null!, "x\naaaa"));
        Assert.AreEqual(RegexOptions.NonBacktracking, regex.RegexFor("aab").Options & RegexOptions.NonBacktracking);
        Assert.AreSame(regex.Pattern, regex.RegexFor("aab\n"));
        // A back reference backtracks
        Assert.AreSame(XPathRegex.Compile("^(a)\\1$", "m").Pattern, XPathRegex.Compile("^(a)\\1$", "m").RegexFor("aa"));
    }

    /// <summary>Both expressions of the m flag give the anchors of F&amp;O 3.1 section 5.6.2.</summary>
    [TestMethod]
    [DataRow("a\nb", "^b$", true)]
    [DataRow("a\nb", "^a$", true)]
    [DataRow("a\nb\n", "^b$", true)]
    [DataRow("a\n", "^$", false)]
    [DataRow("a\n\n", "^$", true)]
    [DataRow("a\n", "a$", true)]
    [DataRow("", "^$", true)]
    public void TheMultiLineAnchorsAreThoseOfXPath(string input, string pattern, bool matches)
    {
        Assert.AreEqual(matches, XPathRegex.Compile(pattern, "m").Matches(null!, input), input + " / " + pattern);
    }
}
