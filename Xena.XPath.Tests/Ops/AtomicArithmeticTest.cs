// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using static Xena.XPath.Tests.Ops.OpsTestHelper;
using Xena.XPath.Ops;

namespace Xena.XPath.Tests.Ops;

/// <summary>Test class for class AtomicArithmetic.</summary>
[TestClass]
public sealed class AtomicArithmeticTest
{
    private static readonly DynamicContext Ctx = Ctx();

    private static XdmAtomic Op(BinaryOp op, XdmAtomic a, XdmAtomic b)
    {
        return AtomicArithmetic.Arithmetic(op, a, b, Ctx);
    }

    private static void Check(AtomicType type, string lexical, BinaryOp op, XdmAtomic a, XdmAtomic b)
    {
        var res = Op(op, a, b);
        Assert.AreEqual(type, res.Type);
        Assert.AreEqual(lexical, res.Lexical);
    }

    [TestMethod]
    public void TestIntegers()
    {
        Check(AtomicType.Integer, "5", BinaryOp.Add, I(2), I(3));
        Check(AtomicType.Integer, "-1", BinaryOp.Subtract, I(2), I(3));
        Check(AtomicType.Integer, "6", BinaryOp.Multiply, I(2), I(3));
        Check(AtomicType.Integer, "9223372036854775808", BinaryOp.Add, I(long.MaxValue), I(1));
        // derived integer types give xs:integer
        var @byte = XdmAtomic.Of(AtomicType.Byte, new BigInteger(100));
        Check(AtomicType.Integer, "200", BinaryOp.Add, @byte, @byte);
    }

    /// <summary>
    /// The long fast path against the BigInteger results on the boundaries of the
    /// long range: every pair of the values below, every operator but
    /// <c>div</c>, also with an integer subtype operand.
    /// </summary>
    [TestMethod]
    public void TestIntegerBoundaries()
    {
        BigInteger[] values = { new BigInteger(long.MinValue),
            new BigInteger(long.MinValue + 1),
            new BigInteger(long.MinValue / 2),
            new BigInteger(-3037000500L),
            new BigInteger(-4294967296L),
            new BigInteger(-7),
            new BigInteger(-2),
            new BigInteger(-1),
            BigInteger.Zero,
            BigInteger.One,
            new BigInteger(2),
            new BigInteger(3),
            new BigInteger(7),
            new BigInteger(3037000500L),
            new BigInteger(4294967296L),
            new BigInteger(long.MaxValue / 2 + 1),
            new BigInteger(long.MaxValue - 1),
            new BigInteger(long.MaxValue),
            new BigInteger(long.MaxValue).Add(BigInteger.One),
            new BigInteger(long.MinValue).Subtract(BigInteger.One) };
        BinaryOp[] ops = { BinaryOp.Add,
            BinaryOp.Subtract,
            BinaryOp.Multiply,
            BinaryOp.IntegerDivide,
            BinaryOp.Modulo };
        foreach (var a in values)
            foreach (var b in values)
                foreach (var op in ops)
                {
                    var msg = a + " " + op + " " + b;
                    if (b.Signum == 0 && (op == BinaryOp.IntegerDivide || op == BinaryOp.Modulo))
                    {
                        AssertError("FOAR0001", () => Op(op, XdmAtomic.Integer(a), XdmAtomic.Integer(b)));
                        continue;
                    }
                    var expected = (op) switch
                    {
                        BinaryOp.Add => a.Add(b),
                        BinaryOp.Subtract => a.Subtract(b),
                        BinaryOp.Multiply => a.Multiply(b),
                        BinaryOp.IntegerDivide => a.Divide(b),
                        _ => a.Remainder(b),
                    };
                    var res = Op(op, XdmAtomic.Integer(a), XdmAtomic.Integer(b));
                    Assert.AreEqual(AtomicType.Integer, res.Type, msg);
                    Assert.AreEqual(expected, res.BigIntegerValue, msg);
                    // A derived type as left operand gives xs:integer as well
                    var @long = XdmAtomic.Of(AtomicType.Long, a);
                    var res2 = Op(op, @long, XdmAtomic.Integer(b));
                    Assert.AreEqual(AtomicType.Integer, res2.Type, msg);
                    Assert.AreEqual(expected, res2.BigIntegerValue, msg);
                }
        // Truncation towards zero and the sign of the dividend
        Check(AtomicType.Integer, "-2", BinaryOp.IntegerDivide, I(-7), I(3));
        Check(AtomicType.Integer, "2", BinaryOp.IntegerDivide, I(-7), I(-3));
        Check(AtomicType.Integer, "-1", BinaryOp.Modulo, I(-7), I(-3));
        Check(AtomicType.Integer, "9223372036854775808", BinaryOp.IntegerDivide, I(long.MinValue), I(-1));
        Check(AtomicType.Integer, "0", BinaryOp.Modulo, I(long.MinValue), I(-1));
        Check(AtomicType.Integer, "-9223372036854775809", BinaryOp.Subtract, I(long.MinValue), I(1));
        Check(AtomicType.Integer, "85070591730234615847396907784232501249", BinaryOp.Multiply, I(long.MaxValue), I(long.MaxValue));
        Check(AtomicType.Decimal, "-4611686018427387904", BinaryOp.Divide, I(long.MinValue), I(2));
        AssertError("FOAR0001", () => Op(BinaryOp.Divide, I(long.MinValue), I(0)));
    }

    [TestMethod]
    public void TestDivision()
    {
        Check(AtomicType.Decimal, "0.5", BinaryOp.Divide, I(1), I(2));
        Check(AtomicType.Decimal, "2", BinaryOp.Divide, I(4), I(2));
        Check(AtomicType.Decimal, "0.333333333333333333", BinaryOp.Divide, I(1), I(3));
        Check(AtomicType.Decimal, "0.666666666666666667", BinaryOp.Divide, I(2), I(3));
        Check(AtomicType.Decimal, "-0.666666666666666667", BinaryOp.Divide, I(-2), I(3));
        Check(AtomicType.Decimal, "3.333333333333333333", BinaryOp.Divide, Dec("10"), Dec("3"));
        // terminating quotients are exact, however long
        Check(AtomicType.Decimal, "0.000000000000000000000000019999", BinaryOp.Divide, Dec("0.000000000000000000000000039998"), I(2));
        Check(AtomicType.Decimal, "0.0009765625", BinaryOp.Divide, I(1), I(1024));
        AssertError("FOAR0001", () => Op(BinaryOp.Divide, I(1), I(0)));
        AssertError("FOAR0001", () => Op(BinaryOp.Divide, Dec("1.5"), Dec("0.0")));
        Check(AtomicType.Double, "INF", BinaryOp.Divide, Dbl(1), Dbl(0));
        Check(AtomicType.Double, "-INF", BinaryOp.Divide, Dbl(-1), Dbl(0));
        Check(AtomicType.Double, "-INF", BinaryOp.Divide, Dbl(1), Dbl(-0.0));
        Check(AtomicType.Double, "NaN", BinaryOp.Divide, Dbl(0), Dbl(0));
        Check(AtomicType.Float, "INF", BinaryOp.Divide, Flt(1), I(0));
    }

    [TestMethod]
    public void TestDivisionPrecision()
    {
        // QT3 op-numeric-divide*: the quotient must survive rounding to 18 places
        var res = Op(BinaryOp.Divide, I(830993497117024304L), I(-999999999999999999L)).BigDecimalValue;
        Assert.AreEqual(BigDecimal.Parse("-0.830993497117024305"), res.SetScale(18, RoundingMode.HalfEven));
        res = Op(BinaryOp.Divide, I(-999999999999999999L), I(830993497117024304L)).BigDecimalValue;
        Assert.AreEqual(BigDecimal.Parse("-1.203378851301859738"), res.SetScale(18, RoundingMode.HalfEven));
        res = Op(BinaryOp.Divide, I(1), I(52704602390610033L)).BigDecimalValue;
        Assert.AreEqual(BigDecimal.Parse("0.00000000000000002"), res.SetScale(17, RoundingMode.HalfEven));
        // tiny quotients keep at least 18 significant digits
        res = Op(BinaryOp.Divide, I(1), XdmAtomic.Integer(BigInteger.Parse("700000000000000000000", CultureInfo.InvariantCulture))).BigDecimalValue;
        Assert.IsTrue(res.ToPlainString().StartsWith("0.00000000000000000000142857142857142857", StringComparison.Ordinal), res.ToPlainString());
    }

    [TestMethod]
    public void TestIntegerDivide()
    {
        Check(AtomicType.Integer, "3", BinaryOp.IntegerDivide, I(7), I(2));
        Check(AtomicType.Integer, "-3", BinaryOp.IntegerDivide, I(-7), I(2));
        Check(AtomicType.Integer, "-3", BinaryOp.IntegerDivide, I(7), I(-2));
        Check(AtomicType.Integer, "3", BinaryOp.IntegerDivide, Dec("7.5"), I(2));
        Check(AtomicType.Integer, "-1", BinaryOp.IntegerDivide, Dec("-3.5"), Dec("2"));
        Check(AtomicType.Integer, "3", BinaryOp.IntegerDivide, Dbl(7.9), Dbl(2));
        Check(AtomicType.Integer, "0", BinaryOp.IntegerDivide, Dbl(1), Dbl(double.PositiveInfinity));
        Check(AtomicType.Integer, "2", BinaryOp.IntegerDivide, Flt(5f), Flt(2f));
        AssertError("FOAR0001", () => Op(BinaryOp.IntegerDivide, I(7), I(0)));
        AssertError("FOAR0001", () => Op(BinaryOp.IntegerDivide, Dec("7.1"), Dec("0")));
        AssertError("FOAR0001", () => Op(BinaryOp.IntegerDivide, Dbl(1), Dbl(0)));
        AssertError("FOAR0002", () => Op(BinaryOp.IntegerDivide, Dbl(double.NaN), Dbl(1)));
        AssertError("FOAR0002", () => Op(BinaryOp.IntegerDivide, Dbl(1), Dbl(double.NaN)));
        AssertError("FOAR0002", () => Op(BinaryOp.IntegerDivide, Dbl(double.PositiveInfinity), Dbl(1)));
        // a quotient beyond 64 bit is still an xs:integer
        var big = Op(BinaryOp.IntegerDivide, Dbl(1e38), Dbl(1e-37));
        Assert.AreEqual(AtomicType.Integer, big.Type);
        Assert.AreEqual(BigDecimal.FromDouble(1e38 / 1e-37).ToBigInteger(), big.BigIntegerValue);
    }

    [TestMethod]
    public void TestModulo()
    {
        Check(AtomicType.Integer, "1", BinaryOp.Modulo, I(7), I(3));
        Check(AtomicType.Integer, "-1", BinaryOp.Modulo, I(-7), I(3));
        Check(AtomicType.Integer, "1", BinaryOp.Modulo, I(7), I(-3));
        // exact decimal: 0.9, not 0.8999999999999999
        Check(AtomicType.Decimal, "0.9", BinaryOp.Modulo, Dec("4.5"), Dec("1.2"));
        Check(AtomicType.Decimal, "-0.9", BinaryOp.Modulo, Dec("-4.5"), Dec("1.2"));
        Check(AtomicType.Double, "2", BinaryOp.Modulo, Dbl(5), I(3));
        Check(AtomicType.Double, "-2", BinaryOp.Modulo, Dbl(-5), I(3));
        Check(AtomicType.Double, "NaN", BinaryOp.Modulo, Dbl(1), Dbl(0));
        Check(AtomicType.Double, "NaN", BinaryOp.Modulo, Dbl(double.PositiveInfinity), Dbl(3));
        Check(AtomicType.Double, "3", BinaryOp.Modulo, Dbl(3), Dbl(double.NegativeInfinity));
        Check(AtomicType.Double, "-0", BinaryOp.Modulo, Dbl(-6), Dbl(3));
        AssertError("FOAR0001", () => Op(BinaryOp.Modulo, I(1), I(0)));
        AssertError("FOAR0001", () => Op(BinaryOp.Modulo, Dec("1.5"), I(0)));
    }

    [TestMethod]
    public void TestPromotion()
    {
        Check(AtomicType.Decimal, "0.3", BinaryOp.Add, Dec("0.1"), Dec("0.2"));
        Check(AtomicType.Double, "0.30000000000000004", BinaryOp.Add, Dbl(0.1), Dbl(0.2));
        Check(AtomicType.Decimal, "1.5", BinaryOp.Add, I(1), Dec("0.5"));
        Check(AtomicType.Double, "1.5", BinaryOp.Add, Dec("1"), Dbl(0.5));
        Check(AtomicType.Float, "1.5", BinaryOp.Add, Dec("1"), Flt(0.5f));
        Check(AtomicType.Float, "3", BinaryOp.Add, I(1), Flt(2f));
        Check(AtomicType.Double, "3", BinaryOp.Add, Flt(1f), Dbl(2));
        // float arithmetic happens at single precision
        Check(AtomicType.Float, "0.3", BinaryOp.Add, Flt(0.1f), Flt(0.2f));
        Check(AtomicType.Float, "1.1", BinaryOp.Multiply, Dec("1.1"), Flt(1f));
    }

    [TestMethod]
    public void TestOverflow()
    {
        Check(AtomicType.Double, "INF", BinaryOp.Multiply, Dbl(1e308), Dbl(10));
        Check(AtomicType.Double, "-INF", BinaryOp.Multiply, Dbl(-1e308), Dbl(10));
        Check(AtomicType.Float, "INF", BinaryOp.Multiply, Flt(1.5e38f), I(10));
        Check(AtomicType.Float, "0", BinaryOp.Multiply, Flt(1e-30f), Flt(1e-30f));
    }

    [TestMethod]
    public void TestTypeErrors()
    {
        AssertError("XPTY0004", () => Op(BinaryOp.Add, Str("3"), I(3)));
        AssertError("XPTY0004", () => Op(BinaryOp.Add, XdmAtomic.True, I(1)));
        AssertError("XPTY0004", () => Op(BinaryOp.Add, XdmAtomic.AnyUri("x"), I(1)));
        // untypedAtomic is cast to xs:double, should the caller not have done so
        Check(AtomicType.Double, "4", BinaryOp.Add, Untyped("3"), I(1));
        AssertError("FORG0001", () => Op(BinaryOp.Add, Untyped("x"), I(1)));
    }

    [TestMethod]
    public void TestNegate()
    {
        var res = AtomicArithmetic.Negate(I(5));
        Assert.AreEqual(AtomicType.Integer, res.Type);
        Assert.AreEqual("-5", res.Lexical);
        res = AtomicArithmetic.Negate(XdmAtomic.Of(AtomicType.PositiveInteger, new BigInteger(2)));
        Assert.AreEqual(AtomicType.Integer, res.Type);
        Assert.AreEqual("-2", res.Lexical);
        res = AtomicArithmetic.Negate(Dec("1.5"));
        Assert.AreEqual(AtomicType.Decimal, res.Type);
        Assert.AreEqual("-1.5", res.Lexical);
        res = AtomicArithmetic.Negate(Flt(0f));
        Assert.AreEqual(AtomicType.Float, res.Type);
        Assert.AreEqual("-0", res.Lexical);
        res = AtomicArithmetic.Negate(Dbl(double.NegativeInfinity));
        Assert.AreEqual("INF", res.Lexical);
        res = AtomicArithmetic.Negate(Untyped("3"));
        Assert.AreEqual(AtomicType.Double, res.Type);
        Assert.AreEqual("-3", res.Lexical);
        AssertError("XPTY0004", () => AtomicArithmetic.Negate(Str("a")));
        AssertError("XPTY0004", () => AtomicArithmetic.Negate(XdmAtomic.True));
    }

    [TestMethod]
    public void TestDateTimeDelegation()
    {
        var date = AtomicCaster.Cast(Str("2000-02-29"), AtomicType.Date, null);
        var ym = AtomicCaster.Cast(Str("P1Y"), AtomicType.YearMonthDuration, null);
        Assert.AreEqual("1999-02-28", Op(BinaryOp.Subtract, date, ym).Lexical);
        Assert.AreEqual("P2Y", Op(BinaryOp.Multiply, ym, I(2)).Lexical);
        AssertError("XPTY0004", () => Op(BinaryOp.Add, date, date));
        AssertError("XPTY0004", () => Op(BinaryOp.Add, date, I(1)));
    }
}
