// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Xena.XPath.Numerics;

/// <summary>
/// A decimal of any precision: an unscaled integer and a scale, the value <c>unscaled × 10^-scale</c> - the semantics of java.math.BigDecimal,
/// which phoxtrot uses for xs:decimal (System.Decimal has 28 digits only). Equality is that of Java: of the value and the scale (2.0 is not
/// 2.00); <see cref="CompareTo(BigDecimal)"/> compares the values.
/// </summary>
public readonly struct BigDecimal : IComparable<BigDecimal>, IEquatable<BigDecimal>
{
    /// <summary>0 of scale 0.</summary>
    public static readonly BigDecimal Zero = new(BigInteger.Zero, 0);

    /// <summary>1 of scale 0.</summary>
    public static readonly BigDecimal One = new(BigInteger.One, 0);

    /// <summary>10 of scale 0.</summary>
    public static readonly BigDecimal Ten = new(new BigInteger(10), 0);

    private static readonly BigInteger Five = new(5);
    private static readonly BigInteger TenInteger = new(10);

    /// <summary>Initializes a new instance of the <see cref="BigDecimal"/> struct.</summary>
    /// <param name="unscaled">The unscaled value.</param>
    /// <param name="scale">The scale: the number of digits after the decimal point (negative: zeros before it).</param>
    public BigDecimal(BigInteger unscaled, int scale)
    {
        this.Unscaled = unscaled;
        this.Scale = scale;
    }

    /// <summary>Initializes a new instance of the <see cref="BigDecimal"/> struct of an integer (scale 0).</summary>
    /// <param name="value">The integer.</param>
    public BigDecimal(BigInteger value)
        : this(value, 0)
    {
    }

    /// <summary>Gets the unscaled value.</summary>
    public BigInteger Unscaled { get; }

    /// <summary>Gets the scale.</summary>
    public int Scale { get; }

    /// <summary>Gets -1, 0 or 1 by the sign of the value.</summary>
    public int Signum => this.Unscaled.Sign;

    /// <summary>Gets the number of the digits of the unscaled value (1 of zero).</summary>
    public int Precision => DigitCount(this.Unscaled);

    /// <summary>Makes a decimal of a long (scale 0).</summary>
    /// <param name="value">The value.</param>
    /// <returns>The decimal.</returns>
    public static BigDecimal ValueOf(long value)
    {
        return new BigDecimal(new BigInteger(value), 0);
    }

    /// <summary>Makes a decimal of an unscaled long and a scale.</summary>
    /// <param name="unscaled">The unscaled value.</param>
    /// <param name="scale">The scale.</param>
    /// <returns>The decimal.</returns>
    public static BigDecimal ValueOf(long unscaled, int scale)
    {
        return new BigDecimal(new BigInteger(unscaled), scale);
    }

    /// <summary>Makes a decimal of the shortest text of a double (BigDecimal.valueOf(double) of Java).</summary>
    /// <param name="value">The double, finite.</param>
    /// <returns>The decimal.</returns>
    public static BigDecimal ValueOf(double value)
    {
        return Parse(JavaNumberText.DoubleToString(value));
    }

    /// <summary>Makes the decimal of the exact binary value of a double (new BigDecimal(double) of Java).</summary>
    /// <param name="value">The double, finite.</param>
    /// <returns>The decimal.</returns>
    public static BigDecimal FromDouble(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new FormatException("Infinite or NaN");
        }

        if (value == 0)
        {
            return Zero;
        }

        var bits = BitConverter.DoubleToInt64Bits(value);
        var negative = bits < 0;
        var exponent = (int)((bits >> 52) & 0x7FF);
        var mantissa = bits & 0xFFFFFFFFFFFFFL;

        if (exponent == 0)
        {
            exponent = 1;
        }
        else
        {
            mantissa |= 1L << 52;
        }

        exponent -= 1075;

        // value = mantissa * 2^exponent
        while (mantissa != 0 && (mantissa & 1) == 0)
        {
            mantissa >>= 1;
            exponent++;
        }

        var unscaled = new BigInteger(mantissa);
        var scale = 0;

        if (exponent > 0)
        {
            unscaled <<= exponent;
        }
        else if (exponent < 0)
        {
            // m / 2^k = m * 5^k / 10^k
            unscaled *= BigInteger.Pow(Five, -exponent);
            scale = -exponent;
        }

        return new BigDecimal(negative ? -unscaled : unscaled, scale);
    }

    /// <summary>Parses a decimal as java.math.BigDecimal does: a sign, digits with a point, an exponent.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The decimal.</returns>
    public static BigDecimal Parse(string text)
    {
        return TryParse(text, out var result) ? result : throw new FormatException("Not a decimal: " + text);
    }

    /// <summary>Parses a decimal as java.math.BigDecimal does.</summary>
    /// <param name="text">The text.</param>
    /// <param name="result">The decimal.</param>
    /// <returns>Whether it is one.</returns>
    public static bool TryParse(string? text, out BigDecimal result)
    {
        result = Zero;

        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var i = 0;
        var negative = false;

        if (text[0] is '+' or '-')
        {
            negative = text[0] == '-';
            i++;
        }

        var digits = new StringBuilder();
        var scale = 0;
        var seenPoint = false;
        var seenDigit = false;

        for (; i < text.Length; i++)
        {
            var c = text[i];

            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
                seenDigit = true;

                if (seenPoint)
                {
                    scale++;
                }
            }
            else if (c == '.' && !seenPoint)
            {
                seenPoint = true;
            }
            else
            {
                break;
            }
        }

        if (!seenDigit)
        {
            return false;
        }

        if (i < text.Length)
        {
            if (text[i] is not ('e' or 'E') || i + 1 >= text.Length)
            {
                return false;
            }

            var exponentText = text[(i + 1)..];

            if (!long.TryParse(exponentText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var exponent) || exponentText.Contains(' ', StringComparison.Ordinal))
            {
                return false;
            }

            var newScale = scale - exponent;

            if (newScale is > int.MaxValue or < int.MinValue)
            {
                return false;
            }

            scale = (int)newScale;
        }

        var unscaled = BigInteger.Parse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture);

        result = new BigDecimal(negative ? -unscaled : unscaled, scale);
        return true;
    }

    /// <summary>Gets the bigger.</summary>
    /// <param name="a">One.</param>
    /// <param name="b">The other.</param>
    /// <returns>The bigger, <paramref name="a"/> if equal.</returns>
    public static BigDecimal Max(BigDecimal a, BigDecimal b) => a.CompareTo(b) >= 0 ? a : b;

    /// <summary>Gets the smaller.</summary>
    /// <param name="a">One.</param>
    /// <param name="b">The other.</param>
    /// <returns>The smaller, <paramref name="a"/> if equal.</returns>
    public static BigDecimal Min(BigDecimal a, BigDecimal b) => a.CompareTo(b) <= 0 ? a : b;

    /// <summary>Compares the values.</summary>
    /// <param name="left">One.</param>
    /// <param name="right">The other.</param>
    /// <returns>Whether equal (in the sense of Java: value and scale).</returns>
    public static bool operator ==(BigDecimal left, BigDecimal right) => left.Equals(right);

    /// <summary>Compares the values.</summary>
    /// <param name="left">One.</param>
    /// <param name="right">The other.</param>
    /// <returns>Whether not equal (in the sense of Java: value and scale).</returns>
    public static bool operator !=(BigDecimal left, BigDecimal right) => !left.Equals(right);

    /// <summary>Compares the values.</summary>
    /// <param name="left">One.</param>
    /// <param name="right">The other.</param>
    /// <returns>Whether less.</returns>
    public static bool operator <(BigDecimal left, BigDecimal right) => left.CompareTo(right) < 0;

    /// <summary>Compares the values.</summary>
    /// <param name="left">One.</param>
    /// <param name="right">The other.</param>
    /// <returns>Whether greater.</returns>
    public static bool operator >(BigDecimal left, BigDecimal right) => left.CompareTo(right) > 0;

    /// <summary>Compares the values.</summary>
    /// <param name="left">One.</param>
    /// <param name="right">The other.</param>
    /// <returns>Whether less or equal.</returns>
    public static bool operator <=(BigDecimal left, BigDecimal right) => left.CompareTo(right) <= 0;

    /// <summary>Compares the values.</summary>
    /// <param name="left">One.</param>
    /// <param name="right">The other.</param>
    /// <returns>Whether greater or equal.</returns>
    public static bool operator >=(BigDecimal left, BigDecimal right) => left.CompareTo(right) >= 0;

    /// <summary>Adds (the scale of the result is the bigger one).</summary>
    /// <param name="other">The addend.</param>
    /// <returns>The sum.</returns>
    public BigDecimal Add(BigDecimal other)
    {
        var scale = Math.Max(this.Scale, other.Scale);

        return new BigDecimal(this.UnscaledAt(scale) + other.UnscaledAt(scale), scale);
    }

    /// <summary>Subtracts (the scale of the result is the bigger one).</summary>
    /// <param name="other">The subtrahend.</param>
    /// <returns>The difference.</returns>
    public BigDecimal Subtract(BigDecimal other)
    {
        var scale = Math.Max(this.Scale, other.Scale);

        return new BigDecimal(this.UnscaledAt(scale) - other.UnscaledAt(scale), scale);
    }

    /// <summary>Multiplies (the scale of the result is the sum of the scales).</summary>
    /// <param name="other">The factor.</param>
    /// <returns>The product.</returns>
    public BigDecimal Multiply(BigDecimal other)
    {
        return new BigDecimal(this.Unscaled * other.Unscaled, checked(this.Scale + other.Scale));
    }

    /// <summary>Divides exactly; the preferred scale of the result is the difference of the scales.</summary>
    /// <param name="divisor">The divisor.</param>
    /// <returns>The quotient.</returns>
    /// <exception cref="ArithmeticException">Division by zero, or the quotient has no finite decimal expansion.</exception>
    public BigDecimal Divide(BigDecimal divisor)
    {
        if (divisor.Signum == 0)
        {
            throw new ArithmeticException(this.Signum == 0 ? "Division undefined" : "Division by zero");
        }

        var preferredScale = (int)Math.Clamp((long)this.Scale - divisor.Scale, int.MinValue, int.MaxValue);

        if (this.Signum == 0)
        {
            return new BigDecimal(BigInteger.Zero, preferredScale);
        }

        var numerator = this.Unscaled;
        var denominator = divisor.Unscaled;

        if (denominator.Sign < 0)
        {
            numerator = -numerator;
            denominator = -denominator;
        }

        var gcd = BigInteger.GreatestCommonDivisor(numerator, denominator);

        numerator /= gcd;
        denominator /= gcd;

        var twos = 0;
        var fives = 0;

        while (denominator.IsEven)
        {
            denominator >>= 1;
            twos++;
        }

        while ((denominator % Five).IsZero)
        {
            denominator /= Five;
            fives++;
        }

        if (!denominator.IsOne)
        {
            throw new ArithmeticException("Non-terminating decimal expansion; no exact representable decimal result.");
        }

        var k = Math.Max(twos, fives);

        // numerator / (2^twos 5^fives) = numerator * 2^(k - twos) * 5^(k - fives) / 10^k
        var unscaled = numerator * BigInteger.Pow(2, k - twos) * BigInteger.Pow(Five, k - fives);

        return StripZerosTo(unscaled, checked(preferredScale + k), preferredScale);
    }

    /// <summary>Divides, the quotient of a scale rounded.</summary>
    /// <param name="divisor">The divisor.</param>
    /// <param name="scale">The scale of the quotient.</param>
    /// <param name="rounding">The rounding.</param>
    /// <returns>The quotient.</returns>
    public BigDecimal Divide(BigDecimal divisor, int scale, RoundingMode rounding)
    {
        if (divisor.Signum == 0)
        {
            throw new ArithmeticException(this.Signum == 0 ? "Division undefined" : "Division by zero");
        }

        var numerator = this.Unscaled;
        var denominator = divisor.Unscaled;
        var shift = (long)scale - this.Scale + divisor.Scale;

        if (shift >= 0)
        {
            numerator *= BigInteger.Pow(TenInteger, checked((int)shift));
        }
        else
        {
            denominator *= BigInteger.Pow(TenInteger, checked((int)-shift));
        }

        return new BigDecimal(DivideRounded(numerator, denominator, rounding), scale);
    }

    /// <summary>Divides, the quotient of the scale of this rounded.</summary>
    /// <param name="divisor">The divisor.</param>
    /// <param name="rounding">The rounding.</param>
    /// <returns>The quotient.</returns>
    public BigDecimal Divide(BigDecimal divisor, RoundingMode rounding)
    {
        return this.Divide(divisor, this.Scale, rounding);
    }

    /// <summary>Divides, the quotient rounded to a precision; trailing zeros dropped to the preferred scale (the difference of the scales).</summary>
    /// <param name="divisor">The divisor.</param>
    /// <param name="context">The precision and rounding.</param>
    /// <returns>The quotient.</returns>
    public BigDecimal Divide(BigDecimal divisor, MathContext context)
    {
        if (context.Precision == 0)
        {
            return this.Divide(divisor);
        }

        if (divisor.Signum == 0)
        {
            throw new ArithmeticException(this.Signum == 0 ? "Division undefined" : "Division by zero");
        }

        var preferredScale = (int)Math.Clamp((long)this.Scale - divisor.Scale, int.MinValue, int.MaxValue);

        if (this.Signum == 0)
        {
            return new BigDecimal(BigInteger.Zero, preferredScale);
        }

        // the exponent of the first digit of the quotient, roughly; then the scale that gives the precision, corrected until it does
        var adjusted = ((long)this.Precision - this.Scale) - ((long)divisor.Precision - divisor.Scale);
        var scale = (int)Math.Clamp(context.Precision - adjusted + 1, int.MinValue / 2, int.MaxValue / 2);

        for (var attempt = 0; ; attempt++)
        {
            var quotient = this.Divide(divisor, scale, context.Rounding);
            var digits = quotient.Precision;

            if (digits > context.Precision && attempt < 4)
            {
                scale -= digits - context.Precision;
                continue;
            }

            if (digits < context.Precision && attempt < 4 && !this.IsExactQuotient(divisor, quotient))
            {
                scale += context.Precision - digits;
                continue;
            }

            return StripZerosTo(quotient.Unscaled, quotient.Scale, preferredScale);
        }
    }

    /// <summary>Gets the integer part of the exact quotient (truncated); its preferred scale is the difference of the scales.</summary>
    /// <param name="divisor">The divisor.</param>
    /// <returns>The integer part.</returns>
    public BigDecimal DivideToIntegralValue(BigDecimal divisor)
    {
        if (divisor.Signum == 0)
        {
            throw new ArithmeticException(this.Signum == 0 ? "Division undefined" : "Division by zero");
        }

        var preferredScale = (int)Math.Clamp((long)this.Scale - divisor.Scale, int.MinValue, int.MaxValue);
        var integer = this.Divide(divisor, 0, RoundingMode.Down).Unscaled;

        if (preferredScale >= 0)
        {
            return new BigDecimal(integer * BigInteger.Pow(TenInteger, preferredScale), preferredScale);
        }

        return StripZerosTo(integer, 0, preferredScale);
    }

    /// <summary>Gets the remainder of the division by the integral quotient: <c>this - this.DivideToIntegralValue(divisor) × divisor</c>.</summary>
    /// <param name="divisor">The divisor.</param>
    /// <returns>The remainder, of the sign of this.</returns>
    public BigDecimal Remainder(BigDecimal divisor)
    {
        return this.Subtract(this.DivideToIntegralValue(divisor).Multiply(divisor));
    }

    /// <summary>Gets the integral quotient and the remainder.</summary>
    /// <param name="divisor">The divisor.</param>
    /// <returns>Both.</returns>
    public BigDecimal[] DivideAndRemainder(BigDecimal divisor)
    {
        var quotient = this.DivideToIntegralValue(divisor);

        return [quotient, this.Subtract(quotient.Multiply(divisor))];
    }

    /// <summary>Gets the value of another scale.</summary>
    /// <param name="scale">The scale.</param>
    /// <param name="rounding">The rounding when digits are dropped.</param>
    /// <returns>The value.</returns>
    public BigDecimal SetScale(int scale, RoundingMode rounding = RoundingMode.Unnecessary)
    {
        if (scale == this.Scale)
        {
            return this;
        }

        if (scale > this.Scale)
        {
            return new BigDecimal(this.Unscaled * BigInteger.Pow(TenInteger, checked(scale - this.Scale)), scale);
        }

        return new BigDecimal(DivideRounded(this.Unscaled, BigInteger.Pow(TenInteger, checked(this.Scale - scale)), rounding), scale);
    }

    /// <summary>Rounds to a precision.</summary>
    /// <param name="context">The precision and rounding.</param>
    /// <returns>The value.</returns>
    public BigDecimal Round(MathContext context)
    {
        var drop = this.Precision - context.Precision;

        if (context.Precision == 0 || drop <= 0)
        {
            return this;
        }

        var rounded = this.SetScale(checked(this.Scale - drop), context.Rounding);

        // rounding up to a power of ten adds a digit
        return rounded.Precision > context.Precision ? rounded.SetScale(rounded.Scale - 1, context.Rounding) : rounded;
    }

    /// <summary>Drops the trailing zeros (zero is 0 of scale 0).</summary>
    /// <returns>The value.</returns>
    public BigDecimal StripTrailingZeros()
    {
        return this.Signum == 0 ? Zero : StripZerosTo(this.Unscaled, this.Scale, int.MinValue);
    }

    /// <summary>Gets the value with the sign turned.</summary>
    /// <returns>The value.</returns>
    public BigDecimal Negate() => new(-this.Unscaled, this.Scale);

    /// <summary>Gets the absolute value.</summary>
    /// <returns>The value.</returns>
    public BigDecimal Abs() => this.Signum < 0 ? this.Negate() : this;

    /// <summary>Gets the power of an exponent, exactly.</summary>
    /// <param name="exponent">The exponent, 0 or more.</param>
    /// <returns>The value.</returns>
    public BigDecimal Pow(int exponent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exponent);
        return new BigDecimal(BigInteger.Pow(this.Unscaled, exponent), checked(this.Scale * exponent));
    }

    /// <summary>Moves the decimal point to the left.</summary>
    /// <param name="n">The number of places.</param>
    /// <returns>The value; of scale 0 or more.</returns>
    public BigDecimal MovePointLeft(int n)
    {
        var moved = new BigDecimal(this.Unscaled, checked(this.Scale + n));

        return moved.Scale < 0 ? moved.SetScale(0) : moved;
    }

    /// <summary>Multiplies by a power of ten, changing the scale only.</summary>
    /// <param name="n">The power.</param>
    /// <returns>The value.</returns>
    public BigDecimal ScaleByPowerOfTen(int n) => new(this.Unscaled, checked(this.Scale - n));

    /// <summary>Gets the integer part (truncated).</summary>
    /// <returns>The integer.</returns>
    public BigInteger ToBigInteger()
    {
        if (this.Scale <= 0)
        {
            return this.Unscaled * BigInteger.Pow(TenInteger, -this.Scale);
        }

        return BigInteger.Divide(this.Unscaled, BigInteger.Pow(TenInteger, this.Scale));
    }

    /// <summary>Gets the integer, which it must be.</summary>
    /// <returns>The integer.</returns>
    public BigInteger ToBigIntegerExact()
    {
        var integer = this.ToBigInteger();

        if (this.CompareTo(new BigDecimal(integer)) != 0)
        {
            throw new ArithmeticException("Rounding necessary");
        }

        return integer;
    }

    /// <summary>Gets the long, which it must be.</summary>
    /// <returns>The long.</returns>
    public long LongValueExact()
    {
        var integer = this.ToBigIntegerExact();

        if (integer < long.MinValue || integer > long.MaxValue)
        {
            throw new ArithmeticException("Overflow");
        }

        return (long)integer;
    }

    /// <summary>Gets the int, which it must be.</summary>
    /// <returns>The int.</returns>
    public int IntValueExact()
    {
        var integer = this.ToBigIntegerExact();

        if (integer < int.MinValue || integer > int.MaxValue)
        {
            throw new ArithmeticException("Overflow");
        }

        return (int)integer;
    }

    /// <summary>Gets the integer part as Java's <c>intValue</c> does: truncated, its low 32 bits.</summary>
    /// <returns>The value.</returns>
    public int IntValue() => this.ToBigInteger().IntValue();

    /// <summary>Gets the integer part as Java's <c>longValue</c> does: truncated, its low 64 bits.</summary>
    /// <returns>The value.</returns>
    public long LongValue() => this.ToBigInteger().LongValue();

    /// <summary>Gets the nearest double.</summary>
    /// <returns>The value.</returns>
    public double ToDouble()
    {
        return double.Parse(this.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>Gets the nearest float.</summary>
    /// <returns>The float.</returns>
    public float ToSingle()
    {
        return float.Parse(this.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>Gets the text without an exponent.</summary>
    /// <returns>The text.</returns>
    public string ToPlainString()
    {
        var digits = BigInteger.Abs(this.Unscaled).ToString(CultureInfo.InvariantCulture);
        var sign = this.Signum < 0 ? "-" : string.Empty;

        if (this.Scale <= 0)
        {
            return sign + digits + (this.Signum == 0 ? string.Empty : new string('0', -this.Scale));
        }

        if (digits.Length > this.Scale)
        {
            return sign + digits[..^this.Scale] + "." + digits[^this.Scale..];
        }

        return sign + "0." + new string('0', this.Scale - digits.Length) + digits;
    }

    /// <summary>Gets the text as BigDecimal.toString of Java: plain, or of an exponent when small or of a negative scale.</summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        var adjusted = -(long)this.Scale + (this.Precision - 1);

        if (this.Scale >= 0 && adjusted >= -6)
        {
            return this.ToPlainString();
        }

        var digits = BigInteger.Abs(this.Unscaled).ToString(CultureInfo.InvariantCulture);
        var text = new StringBuilder();

        if (this.Signum < 0)
        {
            text.Append('-');
        }

        text.Append(digits[0]);

        if (digits.Length > 1)
        {
            text.Append('.').Append(digits, 1, digits.Length - 1);
        }

        text.Append('E');

        if (adjusted >= 0)
        {
            text.Append('+');
        }

        text.Append(adjusted.ToString(CultureInfo.InvariantCulture));
        return text.ToString();
    }

    /// <inheritdoc/>
    public int CompareTo(BigDecimal other)
    {
        if (this.Scale == other.Scale)
        {
            return this.Unscaled.CompareTo(other.Unscaled);
        }

        if (this.Signum != other.Signum)
        {
            return this.Signum.CompareTo(other.Signum);
        }

        var scale = Math.Max(this.Scale, other.Scale);

        return this.UnscaledAt(scale).CompareTo(other.UnscaledAt(scale));
    }

    /// <inheritdoc/>
    public bool Equals(BigDecimal other)
    {
        return this.Scale == other.Scale && this.Unscaled.Equals(other.Unscaled);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return obj is BigDecimal other && this.Equals(other);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(this.Unscaled, this.Scale);
    }

    /// <summary>Divides integers, the quotient rounded.</summary>
    /// <param name="numerator">The numerator.</param>
    /// <param name="denominator">The denominator, not zero.</param>
    /// <param name="rounding">The rounding.</param>
    /// <returns>The quotient.</returns>
    internal static BigInteger DivideRounded(BigInteger numerator, BigInteger denominator, RoundingMode rounding)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);

        if (remainder.IsZero)
        {
            return quotient;
        }

        var sign = numerator.Sign * denominator.Sign;
        var half = (BigInteger.Abs(remainder) * 2).CompareTo(BigInteger.Abs(denominator));
        bool away;

        switch (rounding)
        {
            case RoundingMode.Up:
                away = true;
                break;
            case RoundingMode.Down:
                away = false;
                break;
            case RoundingMode.Ceiling:
                away = sign > 0;
                break;
            case RoundingMode.Floor:
                away = sign < 0;
                break;
            case RoundingMode.HalfUp:
                away = half >= 0;
                break;
            case RoundingMode.HalfDown:
                away = half > 0;
                break;
            case RoundingMode.HalfEven:
                away = half > 0 || (half == 0 && !quotient.IsEven);
                break;
            default:
                throw new ArithmeticException("Rounding necessary");
        }

        return away ? quotient + sign : quotient;
    }

    private static int DigitCount(BigInteger value)
    {
        if (value.IsZero)
        {
            return 1;
        }

        var abs = BigInteger.Abs(value);

        if (abs < long.MaxValue)
        {
            return ((long)abs).ToString(CultureInfo.InvariantCulture).Length;
        }

        // an estimate by the bits, corrected
        var digits = (int)Math.Floor((double)(abs.GetBitLength() - 1) * 0.30102999566398120) + 1;
        var power = BigInteger.Pow(TenInteger, digits - 1);

        while (power > abs)
        {
            power /= TenInteger;
            digits--;
        }

        while (power * TenInteger <= abs)
        {
            power *= TenInteger;
            digits++;
        }

        return digits;
    }

    private static BigDecimal StripZerosTo(BigInteger unscaled, int scale, int preferredScale)
    {
        if (unscaled.IsZero)
        {
            return new BigDecimal(unscaled, preferredScale == int.MinValue ? 0 : preferredScale);
        }

        while (scale > preferredScale)
        {
            var quotient = BigInteger.DivRem(unscaled, TenInteger, out var remainder);

            if (!remainder.IsZero)
            {
                break;
            }

            unscaled = quotient;
            scale--;
        }

        return new BigDecimal(unscaled, scale);
    }

    private bool IsExactQuotient(BigDecimal divisor, BigDecimal quotient)
    {
        return quotient.Multiply(divisor).CompareTo(this) == 0;
    }

    private BigInteger UnscaledAt(int scale)
    {
        return scale == this.Scale ? this.Unscaled : this.Unscaled * BigInteger.Pow(TenInteger, scale - this.Scale);
    }
}
