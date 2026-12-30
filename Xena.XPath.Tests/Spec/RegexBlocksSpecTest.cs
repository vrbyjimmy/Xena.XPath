// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.RegexRuneSpecHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>regex_blocks_test.go</c>: block escapes (XSD 1.1
/// Part 2 §G.4.2.3). <c>TestRxXSDBlockKnown</c> is not ported: it tests
/// go-xslt's XSD pattern-facet validator, XSD validation is left to the JDK
/// here.
/// </summary>
[TestClass]
public sealed class RegexBlocksSpecTest
{
    /// <summary>
    /// The \\p{IsX} / \\P{IsX} block escapes inside and outside a character class:
    /// current Unicode block names, the superseded Unicode 3.1 names §G.4.2.3
    /// asks processors to keep, and the surrogate blocks, which contain no
    /// character at all.
    /// </summary>
    [TestMethod]
    public void TestRxBlockEscapes()
    {
        RegexRuneSpecHelper.RunRunes(R("\\p{IsBasicLatin}", 0x0061, true), R("\\p{IsBasicLatin}", 0x00E9, false), R("\\P{IsBasicLatin}", 0x00E9, true), R("\\P{IsBasicLatin}", 0x0061, false), R("[\\p{IsBasicLatin}]", 0x0061, true), R("[\\P{IsBasicLatin}]", 0x00E9, true), R("[\\P{IsBasicLatin}]", 0x0061, false), R("[\\P{IsBasicLatin}a]", 0x0061, true), R("[\\p{IsLatin-1Supplement}x]", 0x00E9, true), R("[\\p{IsLatin-1Supplement}x]", 0x0078, true), R("[\\p{IsLatin-1Supplement}x]", 0x0079, false),
                                                                  // A block that is newer than Unicode 3.1 (Adlam: U+1E900..U+1E95F).
                                                                  R("\\p{IsAdlam}", 0x1E900, true), R("\\p{IsAdlam}", 0x1E95F, true), R("\\p{IsAdlam}", 0x1E8FF, false),
                                                                  // Superseded names keep their Unicode 3.1 ranges.
                                                                  R("\\p{IsGreek}", 0x03B1, true), R("\\p{IsGreek}", 0x03FF, true), R("\\p{IsGreek}", 0x0061, false), R("\\p{IsCombiningMarksforSymbols}", 0x20D0, true), R("\\p{IsCombiningMarksforSymbols}", 0x20FF, true), R("\\p{IsCombiningMarksforSymbols}", 0x2100, false), R("\\p{IsPrivateUse}", 0xE000, true), R("\\p{IsPrivateUse}", 0xF8FF, true), R("\\p{IsPrivateUse}", 0xF0000, true), R("\\p{IsPrivateUse}", 0x100000, true), R("\\p{IsPrivateUse}", 0xF900, false), R("\\P{IsPrivateUse}", 0xF0000, false), R("\\P{IsPrivateUse}", 0x0061, true),
                                                                  // Surrogate blocks hold no scalar value: \p matches nothing, \P
                                                                  // everything.
                                                                  R("\\p{IsHighSurrogates}", 0x0061, false), R("\\p{IsHighSurrogates}", 0x10000, false), R("\\P{IsHighSurrogates}", 0x0061, true), R("\\P{IsLowSurrogates}", 0x10FFFF, true), R("[\\p{IsHighSurrogates}a]", 0x0061, true), R("[\\p{IsHighSurrogates}a]", 0x0062, false), R("[\\P{IsHighPrivateUseSurrogates}]", 0x0061, true));
        // Under 'i' a block escape is unaffected (F&O 3.1 §5.6.2 'i' changes
        // only characters and ranges); BasicLatin contains both cases anyway.
        Assert.IsTrue(RegexRuneSpecHelper.Find("^\\p{IsBasicLatin}+$", "i", "aZ"));
        Assert.IsFalse(RegexRuneSpecHelper.Find("^\\p{IsBasicLatin}+$", "i", "\u00E9"));
    }
}
