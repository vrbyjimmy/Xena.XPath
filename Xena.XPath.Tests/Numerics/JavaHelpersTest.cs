// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;
using Xena.XPath.Regex;

namespace Xena.XPath.Tests.Numerics;

/// <summary>
/// Test of the helpers that do what the Java runtime did for phoxtrot: the root locale case
/// mapping (final sigma), the number texts, the digits of characters, the integer arithmetic and the
/// code point sets of the regular expressions.
/// </summary>
[TestClass]
public sealed class JavaHelpersTest
{
    [TestMethod]
    public void TestFinalSigma()
    {
        // A capital sigma after a cased letter and before none is the final sigma, as String.toLowerCase of Java
        Assert.AreEqual("οδος", JavaCase.ToLowerRoot("ΟΔΟΣ"));
        Assert.AreEqual("σ", JavaCase.ToLowerRoot("Σ"));
        Assert.AreEqual("σα", JavaCase.ToLowerRoot("ΣΑ"));
        Assert.AreEqual("ος α", JavaCase.ToLowerRoot("ΟΣ Α"));
        // Case-ignorable characters are skipped on both sides
        Assert.AreEqual("ο'ς", JavaCase.ToLowerRoot("Ο'Σ"));
        Assert.AreEqual("οσ.α", JavaCase.ToLowerRoot("ΟΣ.Α"));
        Assert.AreEqual("ος.", JavaCase.ToLowerRoot("ΟΣ."));
        Assert.AreEqual("'σ", JavaCase.ToLowerRoot("'Σ"));
        Assert.AreEqual("1σ", JavaCase.ToLowerRoot("1Σ"));
        Assert.AreEqual("i\u0307", JavaCase.ToLowerRoot("\u0130"));
        Assert.AreEqual("\U00010428", JavaCase.ToLowerRoot("\U00010400"));
    }

    [TestMethod]
    public void TestNumberTexts()
    {
        Assert.AreEqual("NaN", JavaNumberText.DoubleToString(double.NaN));
        Assert.AreEqual("Infinity", JavaNumberText.DoubleToString(double.PositiveInfinity));
        Assert.AreEqual("-Infinity", JavaNumberText.DoubleToString(double.NegativeInfinity));
        Assert.AreEqual("1.5", JavaNumberText.DoubleToString(1.5));
        Assert.AreEqual("NaN", JavaNumberText.FloatToString(float.NaN));
        Assert.AreEqual("Infinity", JavaNumberText.FloatToString(float.PositiveInfinity));
        Assert.AreEqual("-Infinity", JavaNumberText.FloatToString(float.NegativeInfinity));
        Assert.AreEqual("0.0", JavaNumberText.FloatToString(0f));
        Assert.AreEqual("-0.0", JavaNumberText.FloatToString(-0f));
        Assert.AreEqual("2.5", JavaNumberText.FloatToString(2.5f));
        var (digits, exponent, negative) = JavaNumberText.ShortestDigits(-0.125);
        Assert.AreEqual("125", digits);
        Assert.IsTrue(negative);
        var f = JavaNumberText.ShortestDigits(1250f);
        Assert.AreEqual("125", f.Digits);
        Assert.IsFalse(f.Negative);
        Assert.AreEqual(exponent + 4, f.Exponent);
    }

    [TestMethod]
    public void TestCharacters()
    {
        Assert.AreEqual(-1, JavaCharacter.Digit('1', 1));
        Assert.AreEqual(-1, JavaCharacter.Digit('1', 37));
        Assert.AreEqual(10, JavaCharacter.Digit(0xFF41, 16));
        Assert.AreEqual(15, JavaCharacter.Digit(0xFF26, 16));
        Assert.AreEqual(-1, JavaCharacter.Digit(0xFF27, 16));
        Assert.AreEqual('\uD801', JavaCharacter.HighSurrogate(0x10400));
        Assert.AreEqual('\uDC00', JavaCharacter.LowSurrogate(0x10400));
    }

    [TestMethod]
    public void TestArithmetic()
    {
        Assert.AreEqual(2, Arith.FloorMod(-7, 3));
        Assert.AreEqual(-2, Arith.FloorMod(7, -3));
        Assert.AreEqual(1, Arith.FloorMod(7, 3));
        Assert.AreEqual(0, Arith.FloorMod(-6, 3));
        Assert.AreEqual(-3, Arith.FloorDiv(-7, 3));
        Assert.AreEqual(2, Arith.FloorDiv(7, 3));
        Assert.AreEqual(-2, Arith.FloorDiv(-6, 3));
        Assert.AreEqual(12L, Arith.MultiplyExact(3L, 4L));
        Assert.ThrowsExactly<OverflowException>(() => Arith.MultiplyExact(long.MaxValue, 2L));
        Assert.AreEqual(-5L, Arith.NegateExact(5L));
        Assert.ThrowsExactly<OverflowException>(() => Arith.NegateExact(long.MinValue));
    }

    [TestMethod]
    public void TestCodePointSets()
    {
        // An empty range (low above high) is left out
        var set = CodePointSet.Of('a', 'c', 'x', 'w', 0x10000, 0x10001);
        Assert.IsTrue(set.Contains('a'));
        Assert.IsTrue(set.Contains('c'));
        Assert.IsFalse(set.Contains('d'));
        Assert.IsFalse(set.Contains('x'));
        Assert.IsFalse(set.Contains('0'));
        Assert.IsTrue(set.Contains(0x10001));
        Assert.IsFalse(set.Contains(0x10002));
        Assert.AreEqual(set.ToPattern(), set.ToString());
        Assert.IsFalse(CodePointSet.Empty.Contains('a'));
    }
}
