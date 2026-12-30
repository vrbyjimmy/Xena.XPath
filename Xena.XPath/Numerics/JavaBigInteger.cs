// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;

namespace Xena.XPath.Numerics;

/// <summary>The instance operations of <c>java.math.BigInteger</c> that phoxtrot uses, on the <see cref="BigInteger"/> of .NET.</summary>
public static class JavaBigInteger
{
    extension(BigInteger value)
    {
        /// <summary>Gets the sign: -1, 0 or 1.</summary>
        public int Signum => value.Sign;

        /// <summary>Gets the index of the lowest bit set, -1 for zero.</summary>
        public int LowestSetBit => value.IsZero ? -1 : (int)BigInteger.TrailingZeroCount(value);

        /// <summary>Adds a number.</summary>
        /// <param name="other">The number.</param>
        /// <returns>The sum.</returns>
        public BigInteger Add(BigInteger other) => value + other;

        /// <summary>Subtracts a number.</summary>
        /// <param name="other">The number.</param>
        /// <returns>The difference.</returns>
        public BigInteger Subtract(BigInteger other) => value - other;

        /// <summary>Multiplies by a number.</summary>
        /// <param name="other">The number.</param>
        /// <returns>The product.</returns>
        public BigInteger Multiply(BigInteger other) => value * other;

        /// <summary>Divides by a number, truncating.</summary>
        /// <param name="other">The divisor.</param>
        /// <returns>The quotient.</returns>
        public BigInteger Divide(BigInteger other) => value / other;

        /// <summary>Gets the remainder of a truncating division (the sign of the dividend).</summary>
        /// <param name="other">The divisor.</param>
        /// <returns>The remainder.</returns>
        public BigInteger Remainder(BigInteger other) => value % other;

        /// <summary>Gets the non-negative modulus.</summary>
        /// <param name="other">The modulus, positive.</param>
        /// <returns>The modulus.</returns>
        public BigInteger Mod(BigInteger other)
        {
            var ret = value % other;
            return ret.Sign < 0 ? ret + other : ret;
        }

        /// <summary>Gets the quotient and the remainder of a truncating division.</summary>
        /// <param name="other">The divisor.</param>
        /// <returns>The quotient and the remainder.</returns>
        public BigInteger[] DivideAndRemainder(BigInteger other)
        {
            var quotient = BigInteger.DivRem(value, other, out var remainder);
            return [quotient, remainder];
        }

        /// <summary>Raises to a power.</summary>
        /// <param name="exponent">The exponent.</param>
        /// <returns>The power.</returns>
        public BigInteger Pow(int exponent) => BigInteger.Pow(value, exponent);

        /// <summary>Gets the absolute value.</summary>
        /// <returns>The absolute value.</returns>
        public BigInteger Abs() => BigInteger.Abs(value);

        /// <summary>Negates.</summary>
        /// <returns>The negation.</returns>
        public BigInteger Negate() => -value;

        /// <summary>Gets the greatest common divisor.</summary>
        /// <param name="other">The other number.</param>
        /// <returns>The divisor.</returns>
        public BigInteger Gcd(BigInteger other) => BigInteger.GreatestCommonDivisor(value, other);

        /// <summary>Shifts left.</summary>
        /// <param name="n">The number of bits.</param>
        /// <returns>The result.</returns>
        public BigInteger ShiftLeft(int n) => value << n;

        /// <summary>Shifts right (arithmetically).</summary>
        /// <param name="n">The number of bits.</param>
        /// <returns>The result.</returns>
        public BigInteger ShiftRight(int n) => value >> n;

        /// <summary>Gets the low 32 bits (Java's <c>intValue</c>).</summary>
        /// <returns>The value.</returns>
        public int IntValue() => unchecked((int)(uint)(value & uint.MaxValue));

        /// <summary>Gets the low 64 bits (Java's <c>longValue</c>).</summary>
        /// <returns>The value.</returns>
        public long LongValue() => unchecked((long)(ulong)(value & ulong.MaxValue));

        /// <summary>Gets the value as a long, throwing if it does not fit.</summary>
        /// <returns>The value.</returns>
        public long LongValueExact() => (long)value;

        /// <summary>Gets the value as an int, throwing if it does not fit.</summary>
        /// <returns>The value.</returns>
        public int IntValueExact() => (int)value;

        /// <summary>Gets the nearest double.</summary>
        /// <returns>The value.</returns>
        public double ToDouble() => (double)value;

        /// <summary>Gets the nearest float.</summary>
        /// <returns>The value.</returns>
        public float ToSingle() => (float)value;
    }
}
