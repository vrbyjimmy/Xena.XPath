// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

namespace Xena.XPath.Ops;

/// <summary>
/// Arithmetic on atomic values (XPath 3.1 section 3.5, F&amp;O 3.1 sections 4.2,
/// 8.2 and 9.7): numeric type promotion, xs:integer/xs:decimal exactness,
/// the error codes FOAR0001/FOAR0002, and the date/time and duration
/// operators.
/// <para/>
/// xs:decimal division is exact when the quotient has a terminating decimal
/// expansion; otherwise it is rounded (half up) to at least
/// <see cref="DecimalDivisionDigits"/> fraction digits and at least
/// <see cref="DecimalDivisionDigits"/> significant digits.
/// </summary>
public sealed class AtomicArithmetic
{
    /// <summary>Minimum number of digits of a non-terminating xs:decimal quotient.</summary>
    public const int DecimalDivisionDigits = 18;

    private static readonly AtomicArithmetic Instance = new AtomicArithmetic();

    private AtomicArithmetic()
    { }


    private static XPathException DivByZero()
    {
        return XPathException.Of("FOAR0001", "Division by zero");
    }

    /// <summary>
    /// The <c>long</c> fast path of
    /// BigInteger) for
    /// <c>+</c>, <c>-</c>, <c>*</c>, <c>idiv</c> and
    /// <c>mod</c> on operands that fit into a <c>long</c>: the exact
    /// result as xs:integer, or <c>null</c> if it would overflow
    /// (<c>Long.MIN_VALUE idiv -1</c> included), if <c>b</c> is zero
    /// (the caller raises FOAR0001), or for <c>div</c>, which the caller
    /// computes as xs:decimal. Java's <c>/</c> and <c>%</c> truncate
    /// towards zero and give the remainder the sign of the dividend, as
    /// BigInteger.divide(BigInteger) and
    /// BigInteger.remainder(BigInteger) do.
    /// </summary>
    private static XdmAtomic? LongArithmetic(BinaryOp op, long a, long b)
    {
        switch (op)
        {
            case BinaryOp.Add:
                {
                    var r = a + b;
                    // Overflow if both operands have the sign opposite to the result
                    return ((a ^ r) & (b ^ r)) < 0 ? null : XdmAtomic.Integer(r);
                }
            case BinaryOp.Subtract:
                {
                    var r = a - b;
                    // Overflow if the operands have different signs and the result has
                    // the sign of b
                    return ((a ^ b) & (a ^ r)) < 0 ? null : XdmAtomic.Integer(r);
                }
            case BinaryOp.Multiply:
                {
                    var high = Math.BigMul(a, b, out _);
                    var low = a * b;
                    // The product fits if the high word is only the sign extension of
                    // the low word
                    return (high == 0 && low >= 0) || (high == -1 && low < 0) ? XdmAtomic.Integer(low) : null;
                }
            case BinaryOp.IntegerDivide:
                if (b == 0 || (a == long.MinValue && b == -1))
                    return null;
                return XdmAtomic.Integer(a / b);
            case BinaryOp.Modulo:
                if (b == 0)
                    return null;
                // long.MinValue % -1 overflows in .NET (0 in Java)
                return XdmAtomic.Integer(b == -1 ? 0 : a % b);
            default:
                return null;
        }
    }

    /// <summary>
    /// Arithmetic on two xs:integer operands (F&amp;O 3.1 section 4.2). The
    /// operands are unbounded, so <c>+</c>, <c>-</c> and
    /// <c>*</c> never overflow and return xs:integer. <c>div</c>
    /// returns an xs:decimal computed by <c>DivideDecimal</c>, as
    /// op:numeric-divide does for two integers. <c>idiv</c> truncates
    /// towards zero and <c>mod</c> keeps the sign of the dividend, both as
    /// xs:integer. Operands that fit into a <c>long</c> take
    /// long) first.
    /// </summary>
    private static XdmAtomic IntegerArithmetic(BinaryOp op, BigInteger a, BigInteger b)
    {
        if (a.GetBitLength() < 64 && b.GetBitLength() < 64)
        {
            var ret = LongArithmetic(op, a.LongValue(), b.LongValue());
            if (ret != null)
                return ret;
        }
        switch (op)
        {
            case BinaryOp.Add:
                return XdmAtomic.Integer(a.Add(b));
            case BinaryOp.Subtract:
                return XdmAtomic.Integer(a.Subtract(b));
            case BinaryOp.Multiply:
                return XdmAtomic.Integer(a.Multiply(b));
            case BinaryOp.Divide:
                if (b.Signum == 0)
                    throw DivByZero();
                return XdmAtomic.Decimal(DivideDecimal(new BigDecimal(a), new BigDecimal(b)));
            case BinaryOp.IntegerDivide:
                if (b.Signum == 0)
                    throw DivByZero();
                return XdmAtomic.Integer(a.Divide(b));
            case BinaryOp.Modulo:
                if (b.Signum == 0)
                    throw DivByZero();
                return XdmAtomic.Integer(a.Remainder(b));
            default:
                throw new ArgumentException("Not an arithmetic operator: " + op);
        }
    }

    /// <summary>
    /// Exact arithmetic on two xs:decimal operands (F&amp;O 3.1 section 4.2), used
    /// when at least one operand is an xs:decimal and neither is a float or
    /// double. <c>+</c>, <c>-</c>, <c>*</c> and
    /// <c>mod</c> are exact; <c>div</c> uses.divideDecimal;
    /// <c>idiv</c> truncates the quotient towards zero and returns an
    /// xs:integer; <c>mod</c> keeps the sign of the dividend.
    /// </summary>
    private static XdmAtomic DecimalArithmetic(BinaryOp op, BigDecimal a, BigDecimal b)
    {
        switch (op)
        {
            case BinaryOp.Add:
                return XdmAtomic.Decimal(a.Add(b));
            case BinaryOp.Subtract:
                return XdmAtomic.Decimal(a.Subtract(b));
            case BinaryOp.Multiply:
                return XdmAtomic.Decimal(a.Multiply(b));
            case BinaryOp.Divide:
                if (b.Signum == 0)
                    throw DivByZero();
                return XdmAtomic.Decimal(DivideDecimal(a, b));
            case BinaryOp.IntegerDivide:
                if (b.Signum == 0)
                    throw DivByZero();
                return XdmAtomic.Integer(a.DivideToIntegralValue(b).ToBigInteger());
            case BinaryOp.Modulo:
                if (b.Signum == 0)
                    throw DivByZero();
                // a - b * trunc(a div b), exact
                return XdmAtomic.Decimal(a.Remainder(b));
            default:
                throw new ArgumentException("Not an arithmetic operator: " + op);
        }
    }

    /// <summary>
    /// <c>idiv</c> on xs:double or xs:float operands
    /// (op:numeric-integer-divide, F&amp;O 3.1 section 4.2.5): the quotient
    /// already computed in the precision of the operand type is truncated
    /// towards zero. A finite dividend divided by an infinite divisor gives 0.
    /// The checks run in this order, so <c>NaN idiv 0</c> reports
    /// FOAR0002.
    /// </summary>
    private static BigInteger FloatingIntegerDivide(double a, double b, double quotient)
    {
        if (double.IsNaN(a) || double.IsNaN(b) || double.IsInfinity(a))
            throw XPathException.Of("FOAR0002", "Integer division with a NaN or infinite operand");
        if (b == 0)
            throw DivByZero();
        if (double.IsInfinity(quotient))
            throw XPathException.Of("FOAR0002", "Integer division overflow");
        return AtomicCaster.TruncateToBigInteger(quotient);
    }

    /// <summary>
    /// IEEE 754 double arithmetic (F&amp;O 3.1 section 4.2): no error for
    /// division by zero or overflow, which give INF, -INF or NaN; <c>mod</c>
    /// is the truncated remainder with the sign of the dividend; <c>idiv</c>
    /// goes through._floatingIntegerDivide and returns an xs:integer.
    /// </summary>
    private static XdmAtomic DoubleArithmetic(BinaryOp op, double a, double b)
    {
        return (op) switch
        {
            BinaryOp.Add => XdmAtomic.Double(a + b),
            BinaryOp.Subtract => XdmAtomic.Double(a - b),
            BinaryOp.Multiply => XdmAtomic.Double(a * b),
            BinaryOp.Divide => XdmAtomic.Double(a / b),
            // Java's % is the IEEE truncated remainder, sign of the dividend
            BinaryOp.Modulo => XdmAtomic.Double(a % b),
            BinaryOp.IntegerDivide => XdmAtomic.Integer(FloatingIntegerDivide(a, b, a / b)),
            _ => throw new ArgumentException("Not an arithmetic operator: " + op),
        };
    }

    /// <summary>
    /// Like <c>DoubleArithmetic</c>, but every operation is done in single
    /// precision, so the result is rounded to xs:float once. For
    /// <c>idiv</c> the float quotient is checked, so a quotient that
    /// overflows the float range raises FOAR0002 even if it would fit into a
    /// double.
    /// </summary>
    private static XdmAtomic FloatArithmetic(BinaryOp op, float a, float b)
    {
        return (op) switch
        {
            BinaryOp.Add => XdmAtomic.Float(a + b),
            BinaryOp.Subtract => XdmAtomic.Float(a - b),
            BinaryOp.Multiply => XdmAtomic.Float(a * b),
            BinaryOp.Divide => XdmAtomic.Float(a / b),
            BinaryOp.Modulo => XdmAtomic.Float(a % b),
            BinaryOp.IntegerDivide => XdmAtomic.Integer(FloatingIntegerDivide(a, b, a / b)),
            _ => throw new ArgumentException("Not an arithmetic operator: " + op),
        };
    }


    private static BigDecimal ToBigDecimal(XdmAtomic value)
    {
        var payload = value.Value;
        if (payload is BigDecimal bd)
            return bd;
        return new BigDecimal((BigInteger)payload);
    }

    /// <summary>
    /// Numeric type promotion (XPath 3.1 appendix B.1) followed by the operator
    /// of the common type: xs:double if either operand is a double, else xs:float
    /// if either is a float, else xs:integer if both payloads are integers (any
    /// integer subtype counts as xs:integer), else xs:decimal.
    /// </summary>
    private static XdmAtomic NumericArithmetic(BinaryOp op, XdmAtomic left, XdmAtomic right)
    {
        var leftType = left.Type;
        var rightType = right.Type;
        if (leftType == AtomicType.Double || rightType == AtomicType.Double)
            return DoubleArithmetic(op, left.GetAsDouble(), right.GetAsDouble());
        if (leftType == AtomicType.Float || rightType == AtomicType.Float)
            return FloatArithmetic(op, AtomicCaster.ToFloat(left), AtomicCaster.ToFloat(right));
        var l = left.Value;
        var r = right.Value;
        if (l is BigInteger li && r is BigInteger ri)
            return IntegerArithmetic(op, li, ri);
        return DecimalArithmetic(op, ToBigDecimal(left), ToBigDecimal(right));
    }

    /// <summary>
    /// The termination check of BigDecimal)
    /// for unscaled values that fit into a <c>long</c>: does the divisor,
    /// reduced by the greatest common divisor with the dividend, have no prime
    /// factors other than 2 and 5?
    /// </summary>
    internal static bool IsTerminatingLong(long a, long b)
    {
        var x = a;
        var y = b;
        // Euclid; gcd (0, b) = b
        while (x != 0)
        {
            var t = y % x;
            y = x;
            x = t;
        }
        var den = b / y;
        den >>>= (int)long.TrailingZeroCount(den);
        while (den % 5 == 0)
            den /= 5;
        return den == 1;
    }

    /// <summary>
    /// The termination check of BigDecimal)
    /// for any unscaled values, as long).
    /// </summary>
    internal static bool IsTerminatingWide(BigInteger a, BigInteger b)
    {
        var den = b;
        var gcd = den.Gcd(a);
        if (gcd.Signum != 0)
            den = den.Divide(gcd);
        var twos = den.LowestSetBit;
        den = den.ShiftRight(twos);
        var five = new BigInteger(5);
        while (den.CompareTo(BigInteger.One) > 0)
        {
            var qr = den.DivideAndRemainder(five);
            if (qr[1].Signum != 0)
                break;
            den = qr[0];
        }
        return den.Equals(BigInteger.One);
    }

    /// <summary>
    /// The non-terminating case of
    /// BigDecimal): scale so that there are
    /// enough fraction digits and enough significant digits, rounded half up.
    /// </summary>
    private static BigDecimal DivideRounded(BigDecimal a, BigDecimal b)
    {
        var magnitude = a.Precision - a.Scale - (b.Precision - b.Scale);
        var scale = Math.Max(DecimalDivisionDigits, DecimalDivisionDigits - magnitude);
        return a.Divide(b, scale, RoundingMode.HalfUp);
    }

    /// <summary>
    /// xs:decimal division: exact if the quotient terminates, otherwise rounded
    /// half up to at least <see cref="DecimalDivisionDigits"/> fraction and
    /// significant digits.
    /// </summary>
    public static BigDecimal DivideDecimal(BigDecimal a, BigDecimal b)
    {
        // A quotient terminates exactly when the reduced divisor's unscaled value
        // has no prime factors other than 2 and 5. Check that cheaply first, so
        // the exact division never runs into its exception path.
        var unscaledA = a.Unscaled;
        var unscaledB = b.Unscaled;
        // Optimisation: unscaled values of less than 63 bits are checked in long
        // arithmetic, without a BigInteger per step
        bool terminating;
        if (unscaledA.GetBitLength() < 63 && unscaledB.GetBitLength() < 63)
            terminating = IsTerminatingLong(Math.Abs(unscaledA.LongValue()), Math.Abs(unscaledB.LongValue()));
        else
            terminating = IsTerminatingWide(unscaledA.Abs(), unscaledB.Abs());
        return terminating ? a.Divide(b) : DivideRounded(a, b);
    }

    /// <summary>
    /// Apply a binary arithmetic operator to two atomized operands (XPath 3.1
    /// section 3.5.1). An xs:untypedAtomic operand is still cast to xs:double
    /// here as a safety net. Two numeric operands go through numeric type
    /// promotion and the op:numeric-* operators (F&amp;O 3.1 section 4.2). If
    /// either operand is a date/time or duration value, the operation is
    /// delegated to DateTimeOps.arithmetic. Any other combination, or a
    /// date/time combination that DateTimeOps does not define, is a type
    /// error.
    /// </summary>
    public static XdmAtomic Arithmetic(BinaryOp op, XdmAtomic left, XdmAtomic right, DynamicContext ctx)
    {
        var l = left;
        var r = right;
        // Defensive: the caller should have done this already
        if (l.Type == AtomicType.UntypedAtomic)
            l = AtomicCaster.Cast(l, AtomicType.Double, null);
        if (r.Type == AtomicType.UntypedAtomic)
            r = AtomicCaster.Cast(r, AtomicType.Double, null);
        var leftType = l.Type;
        var rightType = r.Type;
        if (leftType.IsNumeric && rightType.IsNumeric)
            return NumericArithmetic(op, l, r);
        if (leftType.IsDateTimeFamily ||
            leftType.IsDurationFamily ||
            rightType.IsDateTimeFamily ||
            rightType.IsDurationFamily)
        {
            var ret = DateTimeOps.Arithmetic(op, l, r, ctx);
            if (ret != null)
                return ret;
        }
        throw XPathException.Type("Operator " +
            op +
            " is not defined for " +
            leftType.QualifiedName +
            " and " +
            rightType.QualifiedName);
    }

    /// <summary>
    /// Unary minus on a numeric value. The result has the primitive numeric type
    /// (xs:integer for all integer subtypes).
    /// </summary>
    public static XdmAtomic Negate(XdmAtomic value)
    {
        var payload = value.Value;
        if (value.Type == AtomicType.UntypedAtomic)
            return Negate(AtomicCaster.Cast(value, AtomicType.Double, null));
        if (!value.IsNumeric)
            throw XPathException.Type("Unary minus is not defined for " + value.Type.QualifiedName);
        if (payload is BigInteger bi)
            return XdmAtomic.Integer(bi.Negate());
        if (payload is BigDecimal bd)
            return XdmAtomic.Decimal(bd.Negate());
        if (payload is float @float)
            return XdmAtomic.Float(-@float);
        return XdmAtomic.Double(-value.GetAsDouble());
    }
}
