// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Regex;
using static Xena.XPath.Tests.Spec.RegexRuneSpecHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>regex_subtraction_test.go</c>: character class
/// subtraction (XSD 1.1 Part 2 §G.4.2.4).
/// </summary>
[TestClass]
public sealed class RegexSubtractionSpecTest
{
    /// <summary>
    /// Character-class subtraction (charClassSub: the set of the base group minus
    /// the set of the subtracted class), including negated base and negated
    /// subtrahend groups and the escapes a group may hold.
    /// </summary>
    [TestMethod]
    public void TestRxClassSubtraction()
    {
        RegexRuneSpecHelper.RunRunes(R("[a-z-[aeiou]]", 0x0062, true), R("[a-z-[aeiou]]", 0x0061, false), R("[a-z-[aeiou]]", 0x0041, false),
                                                                  // [^B-[S]] = (not B) minus S.
                                                                  R("[^a-z-[0-4]]", 0x0061, false), R("[^a-z-[0-4]]", 0x0031, false), R("[^a-z-[0-4]]", 0x0037, true), R("[^a-[b]]", 0x0061, false), R("[^a-[b]]", 0x0062, false), R("[^a-[b]]", 0x0063, true),
                                                                  // [B-[^S]] = B intersected with S.
                                                                  R("[a-z-[^aeiou]]", 0x0061, true), R("[a-z-[^aeiou]]", 0x0062, false), R("[a-z-[^aeiou]]", 0x0031, false),
                                                                  // [^B-[^S]] = (not B) intersected with S.
                                                                  R("[^a-c-[^a-e]]", 0x0064, true), R("[^a-c-[^a-e]]", 0x0061, false), R("[^a-c-[^a-e]]", 0x0066, false),
                                                                  // An empty difference matches nothing.
                                                                  R("[a-[a]]", 0x0061, false), R("[a-[a]]", 0x0062, false), R("[^a-z-[^aeiou]]", 0x0061, false), R("[^a-z-[^aeiou]]", 0x0031, false), R("[a-z-[^\\n]]", 0x0061, false),
                                                                  // Single-character escapes in either operand.
                                                                  R("[\\*\\+\\?-[\\+]]", 0x002A, true), R("[\\*\\+\\?-[\\+]]", 0x002B, false), R("[\\*\\+\\?-[\\+]]", 0x003F, true), R("[a\\]-[\\]]]", 0x0061, true), R("[a\\]-[\\]]]", 0x005D, false), R("[\\n\\t-[\\n]]", 0x0009, true), R("[\\n\\t-[\\n]]", 0x000A, false), R("[\\(\\)\\{\\}\\.\\|\\\\\\^-[\\.]]", 0x007B, true), R("[\\(\\)\\{\\}\\.\\|\\\\\\^-[\\.]]", 0x005C, true), R("[\\(\\)\\{\\}\\.\\|\\\\\\^-[\\.]]", 0x002E, false),
                                                                  // \i / \c (XML NameStartChar / NameChar) as operands.
                                                                  R("[\\i-[:]]", 0x0061, true), R("[\\i-[:]]", 0x005F, true), R("[\\i-[:]]", 0x003A, false), R("[\\i-[:]]", 0x0031, false), R("[\\c-[\\i]]", 0x0031, true), R("[\\c-[\\i]]", 0x002D, true), R("[\\c-[\\i]]", 0x002E, true), R("[\\c-[\\i]]", 0x0061, false), R("[\\c-[\\i]]", 0x003A, false),
                                                                  // Block and category escapes as operands.
                                                                  R("[\\p{IsBasicLatin}-[a-z]]", 0x0041, true), R("[\\p{IsBasicLatin}-[a-z]]", 0x0061, false), R("[\\p{IsBasicLatin}-[a-z]]", 0x00E9, false), R("[\\P{IsBasicLatin}-[é]]", 0x00FC, true), R("[\\P{IsBasicLatin}-[é]]", 0x00E9, false), R("[\\P{IsBasicLatin}-[é]]", 0x0061, false), R("[\\p{L}-[a-z]]", 0x0041, true), R("[\\p{L}-[a-z]]", 0x0061, false), R("[\\p{L}-[a-z]]", 0x0031, false), R("[\\P{Lu}-[a]]", 0x0062, true), R("[\\P{Lu}-[a]]", 0x0061, false), R("[\\P{Lu}-[a]]", 0x0042, false),
                                                                  // A surrogate block holds no character, so nothing is left.
                                                                  R("[\\p{IsHighSurrogates}-[a]]", 0x0061, false), R("[\\p{IsHighSurrogates}-[a]]", 0x0062, false), R("[\\r\\t-[\\t]]", 0x000D, true), R("[\\r\\t-[\\t]]", 0x0009, false), R("[\\p{Cn}-[a]]", 0x0378, true), // unassigned
                                                                      R("[\\p{Cn}-[a]]", 0x0007, false), R("[\\p{C}-[a]]", 0x0007, true),
                                                                  // Multi-character escapes as operands (XSD's Unicode semantics:
                                                                  // \d = \p{Nd}, \s = [#x20#x9#xA#xD], \w = not P, Z or C).
                                                                  R("[\\D-[a]]", 0x0062, true), R("[\\D-[a]]", 0x0061, false), R("[\\D-[a]]", 0x0035, false), R("[\\d-[5]]", 0x0663, true), // ARABIC-INDIC DIGIT THREE is Nd
                                                                      R("[\\S-[a]]", 0x0062, true), R("[\\S-[a]]", 0x0020, false), R("[\\S-[a]]", 0x0061, false), R("[\\W-[!]]", 0x003F, true), R("[\\W-[!]]", 0x0021, false), R("[\\W-[!]]", 0x0061, false), R("[\\w-[b]]", 0x00E9, true), R("[\\w-[b]]", 0x005F, false));
    }

    /// <summary>
    /// A range endpoint written as a single-character escape denotes that
    /// character (XSD Part 2 §G.4.2.4, seRange ::= charOrEsc '-' charOrEsc), so
    /// [\\t-\\r] is #x9..#xD.
    /// </summary>
    [TestMethod]
    public void TestRxClassSubtractionEscapedRangeEnd()
    {
        RegexRuneSpecHelper.RunRunes(R("[\\t-\\r-[\\n]]", 0x0009, true), R("[\\t-\\r-[\\n]]", 0x000D, true), R("[\\t-\\r-[\\n]]", 0x000A, false), R("[\\t-\\r-[\\n]]", 0x0061, false));
    }

    /// <summary>
    /// \\I and \\C (the complements of NameStartChar and NameChar, XSD Part 2
    /// §G.4.2.5) are valid operands of a subtraction too.
    /// </summary>
    [TestMethod]
    public void TestRxClassSubtractionComplementEscapes()
    {
        RegexRuneSpecHelper.RunRunes(R("[\\I-[a]]", 0x0031, true), R("[\\I-[a]]", 0x002D, true), R("[\\I-[a]]", 0x0062, false), R("[\\C-[a]]", 0x0020, true), R("[\\C-[a]]", 0x0062, false));
    }

    /// <summary>
    /// go-xslt checks its XSD pattern-facet entry point here; there is none in
    /// this port (XSD validation is left to the JDK), so the same checks run
    /// against the XPath entry point with the XSD 1.0 class grammar. The
    /// back-reference part is left out: XPath allows back-references.
    /// </summary>
    [TestMethod]
    public void TestRxClassSubtractionLenient()
    {
        var regex = XPathRegex.Compile("[a-z-[aeiou]]", "", false);
        Assert.IsTrue(regex.Pattern.IsMatch("b"));
        Assert.IsFalse(regex.Pattern.IsMatch("e"));
        foreach (var pattern in new string[] { "[\\p{Xx}-[a]]", "[abc", "[a-[b]c]", "[a-z-[b" })
            try
            {
                XPathRegex.Compile(pattern, "", false);
                Assert.Fail(pattern + ": want an error");
            }
            catch (XPathException)
            {
                // expected
            }
    }
}
