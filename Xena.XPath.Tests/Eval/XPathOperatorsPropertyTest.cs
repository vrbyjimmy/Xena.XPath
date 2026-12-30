// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Property based tests for the operators of XPathOperators (arithmetic, value and general
/// comparisons, cast and castable), evaluated through expressions over the variables <c>$v</c>
/// and <c>$w</c>. BigInteger, BigDecimal and the IEEE arithmetic of Java serve
/// as the reference (F&amp;O 3.1 section 4.2).
/// </summary>
[TestClass]
public sealed class XPathOperatorsPropertyTest
{
    private static readonly BigInteger TwoPow64 = BigInteger.One.ShiftLeft(64);

    /// <summary>Integers around zero, around the long range and far beyond it</summary>
    private static readonly Generator<BigInteger> Integers = Generators.OneOf(Generators.Longs(-1000, 1000)
                                                                                                                                                                            .Map(x => new BigInteger(x)), Generators.Longs()
                                                                                                                                                                            .Map(x => new BigInteger(x)), Generators.Of(new BigInteger(long.MinValue), new BigInteger(long.MaxValue), new BigInteger(-1), BigInteger.Zero, BigInteger.One.ShiftLeft(63), BigInteger.One.ShiftLeft(32)), Generators.Lists(Generators.Longs(), 2, 2)
                                                                                                                                                                            .Map(x => new BigInteger(x[0]
                                                                                                                                                                                                                                            )
                                                                                                                                                                                                                      .Multiply(TwoPow64)
                                                                                                                                                                                                                      .Add(new BigInteger(x[1]
                                                                                                                                                                                                                                                                            ))));

    /// <summary>Decimals with up to 12 digit unscaled values and up to 6 fraction digits</summary>
    private static readonly Generator<BigDecimal> Decimals = Generators.Lists(Generators.Longs(-999_999_999_999L, 999_999_999_999L), 2, 2)
                                                                                                                                        .Map(x => BigDecimal.ValueOf(x[0]
                                                                                                                                                                                                        , (int)Arith.FloorMod(x[1]
                                                                                                                                                                                                                                      , 7)));

    /// <summary>Doubles from random bit patterns, small integers and special values</summary>
    private static readonly Generator<double> Doubles = Generators.OneOf(Generators.Longs()
                                                                                                                                                                  .Map(x =>(BitConverter.Int64BitsToDouble(x))), Generators.Ints(-20, 20)
                                                                                                                                                                  .Map(x =>(x /
                                                                                                                                                                      4.0)), Generators.Of((0.0), (-0.0), (double.NaN), (double.PositiveInfinity), (double.NegativeInfinity), (double.Epsilon), (double.MaxValue), (1e6), (999999.9999999999), (1e-6), (9.999999999999999e-7), (9007199254740993.0), (0.1)));

    private static readonly Generator<float> Floats = Generators.OneOf(Generators.Ints()
                                                                                                                                                              .Map(x => BitConverter.Int32BitsToSingle(x)), Generators.Ints(-20, 20)
                                                                                                                                                              .Map(x => x /
                                                                                                                                                                  4.0f), Generators.Of(0f, -0f, float.NaN, float.PositiveInfinity, float.MinValue, float.MaxValue, 1e6f, 1e-6f));

    /// <summary>Numeric values of the four primitive numeric types</summary>
    private static readonly Generator<XdmAtomic> Numerics = Generators.OneOf(Integers.Map(XdmAtomic.Integer), Decimals.Map(XdmAtomic.Decimal), Doubles.Map(XdmAtomic.Double), Floats.Map(XdmAtomic.Float));

    private static readonly string[] CastTargets = { "xs:integer",
        "xs:decimal",
        "xs:double",
        "xs:float",
        "xs:boolean",
        "xs:date",
        "xs:time",
        "xs:dateTime",
        "xs:dateTimeStamp",
        "xs:duration",
        "xs:dayTimeDuration",
        "xs:yearMonthDuration",
        "xs:gYear",
        "xs:gYearMonth",
        "xs:gMonth",
        "xs:gMonthDay",
        "xs:gDay",
        "xs:hexBinary",
        "xs:base64Binary",
        "xs:anyURI",
        "xs:QName",
        "xs:NCName",
        "xs:Name",
        "xs:NMTOKEN",
        "xs:language",
        "xs:token",
        "xs:normalizedString",
        "xs:byte",
        "xs:unsignedShort",
        "xs:nonNegativeInteger",
        "xs:negativeInteger",
        "xs:long",
        "xs:string",
        "xs:untypedAtomic" };

    /// <summary>Strings that are valid or almost valid for one of the cast targets</summary>
    private static readonly string[] CastSources = { "1",
        "-0",
        "+1",
        "1.",
        ".5",
        "1e5",
        "1E-400",
        "INF",
        "-INF",
        "+INF",
        "NaN",
        "true",
        "0",
        "2024-02-29",
        "2023-02-29",
        "-0001-01-01",
        "0000-01-01",
        "2024-01-01T24:00:00",
        "2024-01-01T24:00:01",
        "2024-01-01T10:00:00Z",
        "2024-01-01T10:00:00+14:00",
        "2024-01-01T10:00:00+14:01",
        "24:00:00",
        "23:59:60",
        "P1Y",
        "PT",
        "P",
        "-P1D",
        "P1DT",
        "PT1.5S",
        "P1Y2M3DT4H5M6.7S",
        "--12-31",
        "--02-30",
        "---31",
        "--13",
        "2024-13",
        "AF",
        "aF0",
        "QUJD",
        "QUJ=",
        "p:a",
        "q:a",
        "a b",
        " a ",
        "en-GB",
        "x-123456789",
        "99999999999999999999",
        "-129",
        "256",
        "65536",
        "",
        " 1 ",
        "\t2\n",
        "http://a b",
        "%",
        "1_000" };

    private static readonly Generator<XdmAtomic> CastValues = Generators.OneOf(Generators.Of(CastSources)
                                                                                                                                                                                .Map(XdmAtomic.String), Generators.Of(CastSources)
                                                                                                                                                                                .Map(XdmAtomic.Untyped), Generators.Strings("0123456789+-.eEINFaTZPYMDHS:/ _xq", 0, 12)
                                                                                                                                                                                .Map(XdmAtomic.String), Numerics, Generators.Of(XdmAtomic.Bool(true), XdmAtomic.Bool(false)));

    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();

    private XdmAtomic EvalImpl(string expr, XdmAtomic v, XdmAtomic w)
    {
        var result = this.helper.Eval(expr, null, XdmSequence.Of(v), XdmSequence.Of(w));
        Assert.AreEqual(1, result.Count, expr);
        return (XdmAtomic)result[0];
    }

    private XdmAtomic EvalImpl(string expr, XdmAtomic v)
    {
        return EvalImpl(expr, v, v);
    }


    private string? GetErrorCode(string expr, XdmAtomic v, XdmAtomic w)
    {
        try
        {
            this.helper.Eval(expr, null, XdmSequence.Of(v), XdmSequence.Of(w));
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }


    private static string GetCanonicalDecimal(BigDecimal value)
    {
        if (value.Signum == 0)
            return "0";
        var stripped = value.StripTrailingZeros();
        return stripped.Scale < 0 ? stripped.SetScale(0).ToPlainString() : stripped.ToPlainString();
    }

    private static void AssertDecimal(string msg, BigDecimal expected, XdmAtomic actual)
    {
        Assert.AreEqual(AtomicType.Decimal, actual.Type, msg);
        Assert.AreEqual(GetCanonicalDecimal(expected), actual.Lexical, msg);
    }

    private static void AssertInteger(string msg, BigInteger expected, XdmAtomic actual)
    {
        Assert.AreEqual(AtomicType.Integer, actual.Type, msg);
        Assert.AreEqual(expected.ToString(CultureInfo.InvariantCulture), actual.Lexical, msg);
    }

    /// <summary>
    /// Integer <c>+</c>, <c>-</c>, <c>*</c>, <c>idiv</c> (truncating) and
    /// <c>mod</c> (sign of the dividend) are exact at any magnitude, also across the boundary of
    /// the long fast path; <c>div</c> is exact where the quotient terminates; division by zero
    /// is FOAR0001.
    /// </summary>
    [TestMethod]
    public void TestIntegerArithmetic()
    {
        new PropertyChecker().SetTries(2000).ForAll(Integers, Integers, (a, b) => {
            var v = XdmAtomic.Integer(a);
            var w = XdmAtomic.Integer(b);
            var msg = a + " op " + b;
            AssertInteger(msg + " +", a.Add(b), EvalImpl("$v + $w", v, w));
            AssertInteger(msg + " -", a.Subtract(b), EvalImpl("$v - $w", v, w));
            AssertInteger(msg + " *", a.Multiply(b), EvalImpl("$v * $w", v, w));
            AssertInteger(msg + " neg", a.Negate(), EvalImpl("-$v", v, w));
            if (b.Signum == 0)
            {
                Assert.AreEqual("FOAR0001", GetErrorCode("$v idiv $w", v, w));
                Assert.AreEqual("FOAR0001", GetErrorCode("$v mod $w", v, w));
                Assert.AreEqual("FOAR0001", GetErrorCode("$v div $w", v, w));
            }
            else
            {
                AssertInteger(msg + " idiv", a.Divide(b), EvalImpl("$v idiv $w", v, w));
                AssertInteger(msg + " mod", a.Remainder(b), EvalImpl("$v mod $w", v, w));
                // The identity of F&O 3.1 section 4.2.10
                Assert.IsTrue(EvalImpl("($v idiv $w) * $w + ($v mod $w) eq $v", v, w).BooleanValue, msg);
                BigDecimal? exact = null;
                try
                {
                    exact = new BigDecimal(a).Divide(new BigDecimal(b));
                }
                catch (ArithmeticException)
                {
                    // Non-terminating quotient: the precision is implementation-defined
                }
                if (exact is { } exactValue)
                    AssertDecimal(msg + " div", exactValue, EvalImpl("$v div $w", v, w));
            }
        });
    }

    /// <summary>
    /// Decimal <c>+</c>, <c>-</c>, <c>*</c>, <c>idiv</c> and <c>mod</c>
    /// are exact and their results are in canonical form; mixed integer and decimal operands are
    /// promoted to xs:decimal.
    /// </summary>
    [TestMethod]
    public void TestDecimalArithmetic()
    {
        new PropertyChecker().SetTries(2000)
                                                    .ForAll(Decimals, Decimals, Generators.Booleans(), (a, b, integerRight) => {
                                                        var v = XdmAtomic.Decimal(a);
                                                        var right = integerRight ? new BigDecimal(b.ToBigInteger())
                                                                                                                                                                        : b;
                                                        var w = integerRight ? XdmAtomic.Integer(b.ToBigInteger())
                                                                                                                                                              : XdmAtomic.Decimal(b);
                                                        var msg = a + " op " + right;
                                                        AssertDecimal(msg + " +", a.Add(right), EvalImpl("$v + $w", v, w));
                                                        AssertDecimal(msg + " -", a.Subtract(right), EvalImpl("$v - $w", v, w));
                                                        AssertDecimal(msg + " *", a.Multiply(right), EvalImpl("$v * $w", v, w));
                                                        if (right.Signum == 0)
                                                            Assert.AreEqual("FOAR0001", GetErrorCode("$v mod $w", v, w));
                                                        else
                                                        {
                                                            AssertInteger(msg + " idiv", a.DivideToIntegralValue(right).ToBigInteger(), EvalImpl("$v idiv $w", v, w));
                                                            AssertDecimal(msg + " mod", a.Remainder(right), EvalImpl("$v mod $w", v, w));
                                                        }
                                                        // The string of a decimal is its canonical form, and casts back to the
                                                        // same value
                                                        Assert.AreEqual(GetCanonicalDecimal(a), EvalImpl("string($v)", v).StringValue);
                                                        Assert.IsTrue(EvalImpl("xs:decimal(string($v)) eq $v", v).BooleanValue);
                                                    });
    }

    /// <summary>
    /// xs:double and xs:float <c>+</c>, <c>-</c>, <c>*</c>, <c>div</c> and
    /// <c>mod</c> give the IEEE 754 results of the type (including signed zeros, infinities and
    /// NaN).
    /// </summary>
    [TestMethod]
    public void TestFloatingPointArithmetic()
    {
        string[] exprs = { "$v + $w", "$v - $w", "$v * $w", "$v div $w", "$v mod $w", "-$v" };
        new PropertyChecker().SetTries(2000).ForAll(Doubles, Doubles, (a, b) => {
            var aDouble = a;
            var bDouble = b;
            double[] expected = { aDouble + bDouble, aDouble - bDouble, aDouble * bDouble, aDouble / bDouble, aDouble % bDouble, -aDouble };
            for (var i = 0; i < exprs.Length; ++i)
            {
                var result = EvalImpl(exprs[i], XdmAtomic.Double(aDouble), XdmAtomic.Double(bDouble));
                Assert.AreEqual(AtomicType.Double, result.Type);
                Assert.AreEqual((expected[i]), (result.GetAsDouble()), aDouble + " " + exprs[i] + " " + bDouble);
            }
        });
        new PropertyChecker().SetTries(2000).ForAll(Floats, Floats, (a, b) => {
            var aFloat = a;
            var bFloat = b;
            float[] expected = { aFloat + bFloat, aFloat - bFloat, aFloat * bFloat, aFloat / bFloat, aFloat % bFloat, -aFloat };
            for (var i = 0; i < exprs.Length; ++i)
            {
                var result = EvalImpl(exprs[i], XdmAtomic.Float(aFloat), XdmAtomic.Float(bFloat));
                Assert.AreEqual(AtomicType.Float, result.Type);
                Assert.AreEqual(JavaFloatBits(expected[i]), JavaFloatBits((float)result.GetAsDouble()), aFloat + " " + exprs[i] + " " + bFloat);
            }
        });
    }

    private static BigDecimal ToBigDecimal(XdmAtomic value)
    {
        var payload = value.Value;
        if (payload is BigInteger bi)
            return new BigDecimal(bi);
        return (BigDecimal)payload;
    }


    private static int? GetExpectedComparison(XdmAtomic a, XdmAtomic b)
    {
        var aType = a.Type;
        var bType = b.Type;
        if (aType == AtomicType.Float || bType == AtomicType.Float)
        {
            if (aType != AtomicType.Float || bType != AtomicType.Float)
                return null;
            var aFloat = (float)a.GetAsDouble();
            var bFloat = (float)b.GetAsDouble();
            if (float.IsNaN(aFloat) || float.IsNaN(bFloat))
                return null;
            return (aFloat < bFloat ? -1 : aFloat == bFloat ? 0 : 1);
        }
        if (aType == AtomicType.Double || bType == AtomicType.Double)
        {
            // Decimal to double promotion rounds to the nearest double
            var aDouble = aType == AtomicType.Double ? a.GetAsDouble() : ToBigDecimal(a).ToDouble();
            var bDouble = bType == AtomicType.Double ? b.GetAsDouble() : ToBigDecimal(b).ToDouble();
            if (double.IsNaN(aDouble) || double.IsNaN(bDouble))
                return null;
            return (aDouble < bDouble ? -1 : aDouble == bDouble ? 0 : 1);
        }
        return (ToBigDecimal(a).CompareTo(ToBigDecimal(b)));
    }

    /// <summary>
    /// The value comparisons of two numeric values are consistent: exactly one of <c>lt</c>,
    /// <c>eq</c> and <c>gt</c> holds unless an operand is NaN (then none does and
    /// <c>ne</c> holds), <c>le</c>/<c>ge</c>/<c>ne</c> follow from them,
    /// swapping the operands swaps the result, the general comparisons agree for single values, and
    /// the result matches the promoted comparison of the operands.
    /// </summary>
    [TestMethod]
    public void TestNumericComparison()
    {
        new PropertyChecker().SetTries(3000).ForAll(Numerics, Numerics, (a, b) => {
            var msg = a.Type.LocalName +
                " " +
                a.Lexical +
                " vs. " +
                b.Type.LocalName +
                " " +
                b.Lexical;
            var lt = EvalImpl("$v lt $w", a, b).BooleanValue;
            var eq = EvalImpl("$v eq $w", a, b).BooleanValue;
            var gt = EvalImpl("$v gt $w", a, b).BooleanValue;
            var naN = double.IsNaN(a.GetAsDouble()) || double.IsNaN(b.GetAsDouble());
            var @true = (lt ? 1 : 0) + (eq ? 1 : 0) + (gt ? 1 : 0);
            Assert.AreEqual(naN ? 0 : 1, @true, msg);
            Assert.AreEqual((!eq), (EvalImpl("$v ne $w", a, b).BooleanValue), msg);
            Assert.AreEqual((lt || eq), (EvalImpl("$v le $w", a, b).BooleanValue), msg);
            Assert.AreEqual((gt || eq), (EvalImpl("$v ge $w", a, b).BooleanValue), msg);
            Assert.AreEqual((lt), (EvalImpl("$w gt $v", a, b).BooleanValue), msg);
            Assert.AreEqual((eq), (EvalImpl("$w eq $v", a, b).BooleanValue), msg);
            Assert.AreEqual((lt), (EvalImpl("$v < $w", a, b).BooleanValue), msg);
            Assert.AreEqual((eq), (EvalImpl("$v = $w", a, b).BooleanValue), msg);
            Assert.AreEqual((!eq), (EvalImpl("$v != $w", a, b).BooleanValue), msg);
            Assert.AreEqual((gt), (EvalImpl("$v > $w", a, b).BooleanValue), msg);
            var expected = GetExpectedComparison(a, b);
            if (expected != null)
            {
                Assert.AreEqual((expected.Value < 0), (lt), msg);
                Assert.AreEqual((expected.Value == 0), (eq), msg);
            }
        });
    }

    private static bool IsExponentRange(double abs)
    {
        var exact = BigDecimal.FromDouble(abs);
        return exact.CompareTo(BigDecimal.Parse("0.000001")) < 0 || exact.CompareTo(BigDecimal.ValueOf(1_000_000)) >= 0;
    }

    /// <summary>
    /// Casting xs:double and xs:float values to xs:string and back gives the same value (also for
    /// signed zeros, infinities and NaN), and the string uses an exponent exactly if the value lies
    /// outside the range 0.000001 to 1000000 (F&amp;O 3.1 section 19.1.2.2).
    /// </summary>
    [TestMethod]
    public void TestFloatingPointStringRoundTrip()
    {
        new PropertyChecker().SetTries(3000).ForAll(Doubles, a => {
            var d = a;
            var v = XdmAtomic.Double(d);
            var @string = EvalImpl("string($v)", v).StringValue;
            var back = EvalImpl("xs:double(string($v))", v);
            Assert.AreEqual(a, (back.GetAsDouble()), @string);
            var absDouble = Math.Abs(d);
            if (double.IsNaN(d) || double.IsInfinity(d))
                Assert.IsTrue(@string.Equals("NaN") || @string.Equals("INF") || @string.Equals("-INF"), @string);
            else
                if (d == 0)
                    Assert.AreEqual(BitConverter.DoubleToInt64Bits(d) == 0 ? "0" : "-0", @string);
                else
                    if (absDouble != 1e-6)
                        Assert.AreEqual((IsExponentRange(absDouble)), (@string.Contains("E")), @string);
        });
        new PropertyChecker().SetTries(3000).ForAll(Floats, a => {
            var f = a;
            var v = XdmAtomic.Float(f);
            var @string = EvalImpl("string($v)", v).StringValue;
            var back = EvalImpl("xs:float(string($v))", v);
            Assert.AreEqual(JavaFloatBits(a), JavaFloatBits((float)back.GetAsDouble()), @string);
            var absFloat = Math.Abs(f);
            if (!float.IsNaN(f) && !float.IsInfinity(f) && f != 0 && absFloat != 1e-6f)
                Assert.AreEqual((IsExponentRange(absFloat)), (@string.Contains("E")), @string);
        });
    }

    /// <summary>
    /// Integers cast to xs:string and back are unchanged, and integers within +/-2^53 survive a round
    /// trip through xs:double.
    /// </summary>
    [TestMethod]
    public void TestIntegerCastRoundTrip()
    {
        new PropertyChecker().SetTries(2000).ForAll(Integers, a => {
            var v = XdmAtomic.Integer(a);
            Assert.AreEqual(a.ToString(CultureInfo.InvariantCulture), EvalImpl("string($v)", v).StringValue);
            Assert.IsTrue(EvalImpl("xs:integer(string($v)) eq $v", v).BooleanValue);
            if (a.Abs().GetBitLength() <= 53)
                AssertInteger(a.ToString(CultureInfo.InvariantCulture), a, EvalImpl("xs:integer(xs:double($v))", v));
        });
    }

    // Float.equals of Java: equal bits, every NaN one value, 0.0 and -0.0 apart
    private static int JavaFloatBits(float value) => float.IsNaN(value) ? 0x7fc00000 : BitConverter.SingleToInt32Bits(value);

    private static string Pad(int value, int digits)
    {
        return value.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
    }

    /// <summary>
    /// A dateTime written with any fraction digits, timezone offset and the hour 24 casts to the
    /// canonical form (fraction without trailing zeros, Z for a zero offset, 24:00:00 as midnight of
    /// the next day), which casts back to an equal value.
    /// </summary>
    [TestMethod]
    public void TestDateTimeCanonicalForm()
    {
        var parts = Generators.Lists(Generators.Ints(0, int.MaxValue), 9, 9).Map(x => {
            var ret = new int[x.Count];
            for (var i = 0; i < ret.Length; ++i)
                ret[i] = x[i];
            return ret;
        });
        new PropertyChecker().SetTries(2000).ForAll(parts, p => {
            var year = 1 + p[0] % 9999;
            var month = 1 + p[1] % 12;
            var date = new DateOnly(year, month, 1 + p[2] % DateTime.DaysInMonth(year, month));
            var midnight24 = p[3] % 8 == 0;
            var hour = midnight24 ? 24 : p[3] % 24;
            var minute = midnight24 ? 0 : p[4] % 60;
            var second = midnight24 ? 0 : p[5] % 60;
            var fractionDigits = p[6] % 5;
            var fraction = fractionDigits == 0 ? ""
                : midnight24 ? "0".Repeat(fractionDigits)
                                                                                                                                    : Pad(p[7] % (int)Math.Pow(10, fractionDigits), fractionDigits);
            // Timezone: none, or an offset in minutes from -14:00 to +14:00
            var tzChoice = p[8] % 4;
            var tzMinutes = tzChoice == 0 ? 0 : (p[8] / 4) % (14 * 60 * 2 + 1) - 14 * 60;
            string tz;
            string canonicalTz;
            if (tzChoice == 0)
            {
                tz = "";
                canonicalTz = "";
            }
            else
            {
                var abs = Math.Abs(tzMinutes);
                var offset = Pad(abs / 60, 2) + ":" + Pad(abs % 60, 2);
                tz = tzChoice == 1 && tzMinutes == 0 ? "Z" : (tzMinutes < 0 ? "-" : "+") + offset;
                canonicalTz = tzMinutes == 0 ? "Z" : (tzMinutes < 0 ? "-" : "+") + offset;
            }
            var datePart = Pad(date.Year, 4) +
                "-" +
                Pad(date.Month, 2) +
                "-" +
                Pad(date.Day, 2);
            var lexical = datePart +
                "T" +
                Pad(hour, 2) +
                ":" +
                Pad(minute, 2) +
                ":" +
                Pad(second, 2) +
                (fraction.Length == 0 ? "" : "." + fraction) +
                tz;

            // The day after 9999-12-31 is past DateOnly: 24:00 of it is 10000-01-01
            var (canonicalYear, canonicalMonth, canonicalDay) = !midnight24 ? (date.Year, date.Month, date.Day)
                : date == DateOnly.MaxValue ? (10000, 1, 1)
                : (date.AddDays(1).Year, date.AddDays(1).Month, date.AddDays(1).Day);
            var canonicalFraction = fraction;
            while (canonicalFraction.EndsWith("0", StringComparison.Ordinal))
                canonicalFraction = canonicalFraction[..^1];
            var expected = Pad(canonicalYear, 4) +
                "-" +
                Pad(canonicalMonth, 2) +
                "-" +
                Pad(canonicalDay, 2) +
                "T" +
                Pad(midnight24 ? 0 : hour, 2) +
                ":" +
                Pad(minute, 2) +
                ":" +
                Pad(second, 2) +
                (canonicalFraction.Length == 0 ? "" : "." + canonicalFraction) +
                canonicalTz;
            var v = XdmAtomic.String(lexical);
            Assert.AreEqual(expected, EvalImpl("string(xs:dateTime($v))", v).StringValue, lexical);
            Assert.IsTrue(EvalImpl("xs:dateTime(string(xs:dateTime($v))) eq xs:dateTime($v)", v).BooleanValue, lexical);
            // The date and time components agree with the dateTime
            Assert.IsTrue(EvalImpl("let $d := xs:dateTime($v) return dateTime(xs:date($d), xs:time($d)) eq $d", v)
                                                                                                                                                                                                                  .BooleanValue, lexical);
        });
    }


    private static string GetCanonicalDayTime(BigDecimal seconds)
    {
        if (seconds.Signum == 0)
            return "PT0S";
        var abs = seconds.Abs();
        var whole = abs.ToBigInteger();
        var fraction = abs.Subtract(new BigDecimal(whole));
        var days = whole.DivideAndRemainder(new BigInteger(86_400));
        var rest = days[1].IntValue();
        var hours = rest / 3600;
        var minutes = rest % 3600 / 60;
        var secs = BigDecimal.ValueOf(rest % 60).Add(fraction);
        var sb = new StringBuilder();
        if (seconds.Signum < 0)
            sb.Append('-');
        sb.Append('P');
        if (days[0].Signum != 0)
            sb.Append(days[0]).Append('D');
        if (hours != 0 || minutes != 0 || secs.Signum != 0)
        {
            sb.Append('T');
            if (hours != 0)
                sb.Append(hours).Append('H');
            if (minutes != 0)
                sb.Append(minutes).Append('M');
            if (secs.Signum != 0)
                sb.Append(GetCanonicalDecimal(secs)).Append('S');
        }
        return sb.ToString();
    }

    /// <summary>
    /// A dayTimeDuration and a yearMonthDuration written with components of any size cast to xs:string
    /// in canonical form, computed from the total seconds and months, and cast back to an equal value.
    /// </summary>
    [TestMethod]
    public void TestDurationCanonicalForm()
    {
        var component = Generators.OneOf(Generators.Ints(-1, 3), Generators.Ints(-1, 100), Generators.Ints(-1, 100_000));
        new PropertyChecker().SetTries(2000)
                                                    .ForAll(Generators.Lists(component, 4, 4), Generators.Ints(0, 999), Generators.Booleans(), (comp, millis, negative) => {
                                                                          // -1 leaves the component out
                                                                          var sb = new StringBuilder();
                                                                          if (negative)
                                                                              sb.Append('-');
                                                                          sb.Append('P');
                                                                          var total = BigDecimal.Zero;
                                                                          var d = comp[0];
                                                                          var h = comp[1];
                                                                          var m = comp[2];
                                                                          var s = comp[3];
                                                                          if (d >= 0)
                                                                          {
                                                                              sb.Append(d).Append('D');
                                                                              total = total.Add(BigDecimal.ValueOf(86_400L * d));
                                                                          }
                                                                          var time = h >= 0 || m >= 0 || s >= 0 || d < 0;
                                                                          if (time)
                                                                          {
                                                                              sb.Append('T');
                                                                              if (h >= 0)
                                                                              {
                                                                                  sb.Append(h).Append('H');
                                                                                  total = total.Add(BigDecimal.ValueOf(3600L * h));
                                                                              }
                                                                              if (m >= 0)
                                                                              {
                                                                                  sb.Append(m).Append('M');
                                                                                  total = total.Add(BigDecimal.ValueOf(60L * m));
                                                                              }
                                                                              var secs = BigDecimal.ValueOf(Math.Max(s, 0))
                                                                                                                                                    .Add(BigDecimal.ValueOf(millis, 3));
                                                                              if (s >= 0 || (h < 0 && m < 0))
                                                                              {
                                                                                  sb.Append(secs.ToPlainString()).Append('S');
                                                                                  total = total.Add(secs);
                                                                              }
                                                                          }
                                                                          if (negative)
                                                                              total = total.Negate();
                                                                          var lexical = sb.ToString();
                                                                          var v = XdmAtomic.String(lexical);
                                                                          Assert.AreEqual(GetCanonicalDayTime(total), EvalImpl("string(xs:dayTimeDuration($v))", v).StringValue, lexical);
                                                                          Assert.IsTrue(EvalImpl("xs:dayTimeDuration(string(xs:dayTimeDuration($v))) eq xs:dayTimeDuration($v)", v).BooleanValue, lexical);

                                                                          // Years and months from the first two components
                                                                          var years = Math.Max(d, 0);
                                                                          var months = Math.Max(h, 0);
                                                                          var ym = (negative ? "-" : "") +
                                                                              "P" +
                                                                              years +
                                                                              "Y" +
                                                                              months +
                                                                              "M";
                                                                          var totalMonths = years * 12 + months;
                                                                          var expected = new StringBuilder();
                                                                          if (totalMonths == 0)
                                                                              expected.Append("P0M");
                                                                          else
                                                                          {
                                                                              if (negative)
                                                                                  expected.Append('-');
                                                                              expected.Append('P');
                                                                              if (totalMonths >= 12)
                                                                                  expected.Append(totalMonths / 12).Append('Y');
                                                                              if (totalMonths % 12 != 0)
                                                                                  expected.Append(totalMonths % 12).Append('M');
                                                                          }
                                                                          Assert.AreEqual(expected.ToString(), EvalImpl("string(xs:yearMonthDuration($v))", XdmAtomic.String(ym))
                                                                                                                                                                                                                                          .StringValue, ym);
                                                                      });
    }

    /// <summary>
    /// <c>$v castable as T</c> is true exactly when <c>$v cast as
    /// T</c> raises no error (XPath 3.1 section 3.14.3), every failure is an
    /// XPathException, and the string of a cast result casts to the same value again.
    /// </summary>
    [TestMethod]
    public void TestCastableMatchesCast()
    {
        new PropertyChecker().SetTries(5000).ForAll(CastValues, Generators.Of(CastTargets), (v, type) => {
            var msg = v.Type.LocalName + " '" + v.Lexical + "' as " + type;
            var castable = EvalImpl("$v castable as " + type, v).BooleanValue;
            var error = GetErrorCode("$v cast as " + type, v, v);
            Assert.AreEqual((castable), (error == null), msg + ": " + error);
            if (castable)
            {
                var cast = EvalImpl("$v cast as " + type, v);
                var again = EvalImpl("string($v cast as " + type + ") cast as " + type, v);
                Assert.AreEqual(cast.Lexical, again.Lexical, msg);
                Assert.AreEqual(cast.Type, again.Type, msg);
            }
            // The empty sequence is castable to an optional type only
            Assert.IsTrue(EvalImpl("() castable as " + type + "?", v).BooleanValue);
            Assert.IsFalse(EvalImpl("() castable as " + type, v).BooleanValue);
        });
    }
}
