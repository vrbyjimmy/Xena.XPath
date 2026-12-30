// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;

namespace Xena.XPath.Tests.Numerics;

/// <summary>
/// BigDecimal as java.math.BigDecimal, which the engine was ported with: equality of value and scale but comparison of value alone, the texts it
/// reads, the roundings of a scale, divisions by zero and to a precision, the exact conversions that overflow or would round.
/// </summary>
[TestClass]
public sealed class BigDecimalTest
{
    [TestMethod]
    public void EqualityKeepsTheScaleButComparisonDoesNot()
    {
        var one = BigDecimal.Parse("1.0");
        var same = BigDecimal.Parse("1.00");
        var two = BigDecimal.Parse("2");

        Assert.IsFalse(one == same);
        Assert.IsTrue(one != same);
        Assert.IsTrue(one == BigDecimal.Parse("1.0"));
        Assert.AreEqual(0, one.CompareTo(same));
        Assert.IsTrue(one < two && two > one && one <= same && one >= same);
        Assert.IsFalse(one > two || two < one || two <= one || one >= two);
    }

    [TestMethod]
    [DataRow("-1.5e2", "-150")]
    [DataRow("+.5", "0.5")]
    [DataRow("12E-3", "0.012")]
    public void ATextIsRead(string text, string plain)
    {
        Assert.IsTrue(BigDecimal.TryParse(text, out var value), text);
        Assert.AreEqual(plain, value.ToPlainString());
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("-")]
    [DataRow("e5")]
    [DataRow("1e")]
    [DataRow("1x")]
    [DataRow("1e+ 5")]
    [DataRow("1e99999999999")]
    [DataRow("1e-99999999999")]
    public void WhatIsNoNumberIsNotRead(string text)
    {
        Assert.IsFalse(BigDecimal.TryParse(text, out var value), text);
        Assert.AreEqual(BigDecimal.Zero, value);
    }

    [TestMethod]
    public void ADoubleThatIsNoNumberIsRefused()
    {
        Assert.ThrowsExactly<FormatException>(() => BigDecimal.FromDouble(double.NaN));
        Assert.ThrowsExactly<FormatException>(() => BigDecimal.FromDouble(double.NegativeInfinity));
    }

    [TestMethod]
    [DataRow(RoundingMode.Up, "3", "-3", "2")]
    [DataRow(RoundingMode.Down, "2", "-2", "1")]
    [DataRow(RoundingMode.Ceiling, "3", "-2", "2")]
    [DataRow(RoundingMode.Floor, "2", "-3", "1")]
    [DataRow(RoundingMode.HalfUp, "3", "-3", "1")]
    [DataRow(RoundingMode.HalfDown, "2", "-2", "1")]
    [DataRow(RoundingMode.HalfEven, "2", "-2", "1")]
    public void AScaleIsRoundedByItsMode(RoundingMode mode, string half, string negativeHalf, string tenth)
    {
        Assert.AreEqual(half, BigDecimal.Parse("2.5").SetScale(0, mode).ToPlainString());
        Assert.AreEqual(negativeHalf, BigDecimal.Parse("-2.5").SetScale(0, mode).ToPlainString());
        Assert.AreEqual(tenth, BigDecimal.Parse("1.1").SetScale(0, mode).ToPlainString());
    }

    [TestMethod]
    public void ARoundingThatIsNotAllowedIsAnError()
    {
        StringAssert.Contains(Assert.ThrowsExactly<ArithmeticException>(() => BigDecimal.Parse("2.5").SetScale(0)).Message, "Rounding necessary");
        StringAssert.Contains(Assert.ThrowsExactly<ArithmeticException>(() => BigDecimal.Parse("1.5").ToBigIntegerExact()).Message, "Rounding necessary");
        StringAssert.Contains(Assert.ThrowsExactly<ArithmeticException>(() => BigDecimal.Parse("9223372036854775808").LongValueExact()).Message, "Overflow");
        StringAssert.Contains(Assert.ThrowsExactly<ArithmeticException>(() => BigDecimal.Parse("2147483648").IntValueExact()).Message, "Overflow");
        Assert.AreEqual(-2147483648, BigDecimal.Parse("-2147483648").IntValueExact());
    }

    [TestMethod]
    public void ADivisionByZeroIsAnError()
    {
        var one = BigDecimal.One;
        var zero = BigDecimal.Zero;
        var divisions = new Func<BigDecimal, BigDecimal>[]
        {
            x => x.Divide(zero), x => x.Divide(zero, 2, RoundingMode.HalfUp), x => x.Divide(zero, MathContext.Decimal128), x => x.DivideToIntegralValue(zero)
        };

        foreach (var division in divisions)
        {
            Assert.AreEqual("Division by zero", Assert.ThrowsExactly<ArithmeticException>(() => division(one)).Message);
            Assert.AreEqual("Division undefined", Assert.ThrowsExactly<ArithmeticException>(() => division(zero)).Message);
        }
    }

    [TestMethod]
    public void ADivisionToAPrecisionIsRoundedAndOneOfNoPrecisionIsExact()
    {
        Assert.AreEqual("0.25", BigDecimal.One.Divide(BigDecimal.ValueOf(4), MathContext.Unlimited).ToPlainString());
        Assert.AreEqual("0.33333", BigDecimal.One.Divide(BigDecimal.ValueOf(3), new MathContext(5)).ToPlainString());
        Assert.AreEqual("0.66667", BigDecimal.ValueOf(2).Divide(BigDecimal.ValueOf(3), new MathContext(5)).ToPlainString());
        Assert.AreEqual("33333", BigDecimal.Parse("100000").Divide(BigDecimal.ValueOf(3), new MathContext(5)).ToPlainString());
        Assert.AreEqual("0.0000012346", BigDecimal.Parse("0.0000012345678").Divide(BigDecimal.One, new MathContext(5)).ToPlainString());
    }

    [TestMethod]
    public void ThePrecisionOfALongNumberIsCounted()
    {
        Assert.AreEqual(31, BigDecimal.Parse("1" + new string('0', 30)).Precision);
        Assert.AreEqual(30, BigDecimal.Parse(new string('9', 30)).Precision);
        Assert.AreEqual(1, BigDecimal.Zero.Precision);
    }

    [TestMethod]
    public void TheMembersOfJavaBigDecimalAHostMayCall()
    {
        Assert.AreEqual("0.1", BigDecimal.ValueOf(0.1).ToPlainString());
        Assert.AreEqual("100", BigDecimal.ValueOf(100).ToPlainString());
        var small = BigDecimal.Parse("1.5");
        var big = BigDecimal.Parse("2.25");
        Assert.AreEqual(big, BigDecimal.Max(small, big));
        Assert.AreEqual(small, BigDecimal.Min(small, big));
        Assert.AreEqual(small, BigDecimal.Max(small, BigDecimal.Parse("1.50")));
        Assert.AreEqual("5.0625", big.Pow(2).ToPlainString());
        Assert.AreEqual("1", big.Pow(0).ToPlainString());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => big.Pow(-1));
        Assert.AreEqual("225", big.ScaleByPowerOfTen(2).ToPlainString());
        Assert.AreEqual("0.0225", big.ScaleByPowerOfTen(-2).ToPlainString());
        Assert.AreEqual(2L, big.LongValue());
        Assert.AreEqual(-1L, BigDecimal.Parse("-1.9").LongValue());
        // Divide keeping the scale of the dividend
        Assert.AreEqual("0.67", BigDecimal.Parse("2.00").Divide(BigDecimal.Parse("3"), RoundingMode.HalfUp).ToPlainString());
        Assert.AreEqual("0.66", BigDecimal.Parse("2.00").Divide(BigDecimal.Parse("3"), RoundingMode.Down).ToPlainString());
        // Round to a precision; rounding up to a power of ten keeps the precision
        Assert.AreEqual("2.3", big.Round(new MathContext(2)).ToPlainString());
        Assert.AreEqual("10", BigDecimal.Parse("9.96").Round(new MathContext(2)).ToPlainString());
        Assert.AreEqual(big, big.Round(new MathContext(0)));
        Assert.AreEqual(big, big.Round(new MathContext(5)));
    }
}
