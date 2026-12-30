// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>fn_numeric_spec_test.go</c>. Expected values come
/// from F&amp;O 3.1 §4.4 (abs, ceiling, floor, round, round-half-to-even),
/// §4.6.1 (format-integer), §4.7 (format-number) and §4.8.14 (math:atan2) -
/// mostly the REC's own examples, otherwise derived directly from the numbered
/// rules of those sections. <c>TestNumFormatNumberPic</c> is not ported:
/// it tests go-xslt's internal <c>formatNumberPic</c> entry point.
/// </summary>
[TestClass]
public sealed class FnNumericSpecTest
{
    private static void SetupNamedFormats(StaticContext sc)
    {
        var ch = FormatDecimalFormat.NewBuilder().GroupingSeparator(0x02B9).DecimalSeparator(0x00B7).Build();
        var fortran = FormatDecimalFormat.NewBuilder().ExponentSeparator('E').Build();
        var ar = FormatDecimalFormat.NewBuilder().ZeroDigit(0x0660).DecimalSeparator(0x066B).Build();
        var symbols = FormatDecimalFormat.NewBuilder()
                                                                                                                        .Nan("nan")
                                                                                                                        .Infinity("\u221E")
                                                                                                                        .MinusSign('~')
                                                                                                                        .PatternSeparator('|')
                                                                                                                        .Digit('x')
                                                                                                                        .Percent('p')
                                                                                                                        .Build();
        // go-xslt: a format whose exponent separator field is unset (Go zero
        // value) means 'e'; here that is simply the builder default
        var legacy = FormatDecimalFormat.NewBuilder().Build();
        sc.AddDecimalFormat(new XdmQName("ch"), ch);
        sc.AddDecimalFormat(new XdmQName("fortran"), fortran);
        sc.AddDecimalFormat(new XdmQName("ar"), ar);
        sc.AddDecimalFormat(new XdmQName("sym"), symbols);
        sc.AddDecimalFormat(new XdmQName("legacy"), legacy);
        sc.AddDecimalFormat(new XdmQName("http://example.com/d", "f"), fortran);
        sc.AddDecimalFormat(new XdmQName("http://www.w3.org/2005/xpath-functions", "fn"), ch);
        sc.DeclareNamespace("d", "http://example.com/d");
    }

    /// <summary>fn:abs, fn:ceiling, fn:floor and fn:round (§4.4.1-§4.4.4).</summary>
    [TestMethod]
    public void TestNumRoundingFamilySpec()
    {
        Run(// §4.4.1 fn:abs examples + type preservation.
            Ok("abs(10.5)", "10.5"), Ok("abs(-10.5)", "10.5"), Ok("abs(-3)", "3"), Ok("abs(-3) instance of xs:integer", "true"), Ok("abs(-10.5) instance of xs:decimal", "true"), Ok("abs(xs:float('-1.5'))", "1.5"), Ok("abs(xs:float('-1.5')) instance of xs:float", "true"), Ok("abs(-2.5e0)", "2.5"), Ok("abs(-2.5e0) instance of xs:double", "true"), Ok("empty(abs(()))", "true"),
                // §4.4.2 fn:ceiling examples; -1 < x < 0 gives negative zero.
                Ok("ceiling(10.5)", "11"), Ok("ceiling(-10.5)", "-10"), Ok("ceiling(7)", "7"), Ok("ceiling(xs:float('1.2'))", "2"), Ok("ceiling(xs:float('1.2')) instance of xs:float", "true"), Ok("ceiling(1.2e0)", "2"), Ok("ceiling(-0.5e0)", "-0"), Ok("empty(ceiling(()))", "true"),
                // §4.4.3 fn:floor examples.
                Ok("floor(10.5)", "10"), Ok("floor(-10.5)", "-11"), Ok("floor(7)", "7"), Ok("floor(xs:float('-1.2'))", "-2"), Ok("floor(xs:float('-1.2')) instance of xs:float", "true"), Ok("floor(-1.2e0)", "-2"), Ok("floor(-0e0)", "-0"), Ok("empty(floor(()))", "true"),
                // §4.4.4 fn:round examples.
                Ok("round(2.5)", "3"), Ok("round(2.4999)", "2"), Ok("round(-2.5)", "-2"), Ok("round(1.125, 2)", "1.13"), Ok("round(8452, -2)", "8500"), Ok("round(8452, -2) instance of xs:integer", "true"), Ok("round(8452, 2)", "8452"), Ok("round(3.1415e0, 2)", "3.14"), Ok("round(3.1415e0, 2) instance of xs:double", "true"), Ok("round(xs:float('2.5'))", "3"), Ok("round(xs:float('2.5')) instance of xs:float", "true"),
                // A zero result keeps the sign of the argument (§4.4.4 rules).
                Ok("round(-0.4e0)", "-0"), Ok("round(xs:double('NaN'))", "NaN"), Ok("round(xs:double('-INF'))", "-INF"),
                // Huge precisions: more places than the value has leaves it unchanged,
                // a power of ten above any value gives zero.
                Ok("round(1.5, 5000)", "1.5"), Ok("round(12345, -5000)", "0"), Ok("round(1.5e0, 400)", "1.5"), Ok("round(1.5e300, -400)", "0"), Ok("empty(round(()))", "true"),
                // xs:untypedAtomic is cast to xs:double (§4.4 general rules).
                Ok("round(xs:untypedAtomic('2.5'))", "3"), Ok("round(xs:untypedAtomic('2.5')) instance of xs:double", "true"), Err("round('2.5')", "XPTY0004"), Err("abs('x')", "XPTY0004"), Err("floor(true())", "XPTY0004"), Err("ceiling(xs:untypedAtomic('abc'))", "FORG0001"));
    }

    /// <summary>An untyped node value is cast to xs:double (§4.4).</summary>
    [TestMethod]
    public void TestNumRoundingUntypedNode()
    {
        Run(Env("<r>2.5</r>"), Ok("round(/r)", "3"));
        Run(Env("<r>-4</r>"), Ok("abs(/r) instance of xs:double", "true"));
    }

    /// <summary>fn:round-half-to-even (§4.4.5).</summary>
    [TestMethod]
    public void TestNumRoundHalfToEvenSpec()
    {
        Run(// §4.4.5 examples.
            Ok("round-half-to-even(0.5)", "0"), Ok("round-half-to-even(1.5)", "2"), Ok("round-half-to-even(2.5)", "2"), Ok("round-half-to-even(3.567812e+3, 2)", "3567.81"), Ok("round-half-to-even(4.7564e-3, 2)", "0"), Ok("round-half-to-even(35612.25, -2)", "35600"),
                // Ties to even on both signs, integers at negative precision.
                Ok("round-half-to-even(-2.5)", "-2"), Ok("round-half-to-even(-3.5)", "-4"), Ok("round-half-to-even(-3.6)", "-4"), Ok("round-half-to-even(1350, -2)", "1400"), Ok("round-half-to-even(-1250, -2)", "-1200"), Ok("round-half-to-even(1251, -2)", "1300"), Ok("round-half-to-even(1250, -2) instance of xs:integer", "true"),
                // xs:float keeps its type; 1.25 is exact in binary, so it is a tie.
                Ok("round-half-to-even(xs:float('1.25'), 1)", "1.2"), Ok("round-half-to-even(xs:float('1.25'), 1) instance of xs:float", "true"), Ok("round-half-to-even(xs:float('NaN'))", "NaN"), Ok("round-half-to-even(xs:float('INF'))", "INF"), Ok("round-half-to-even(xs:double('INF'))", "INF"), Ok("round-half-to-even(xs:double('NaN'))", "NaN"),
                // The double nearest 2.675 is below it: no tie (cast to exact decimal).
                Ok("round-half-to-even(2.675e0, 2)", "2.67"), Ok("round-half-to-even(-0.5e0)", "-0"),
                // Huge precisions.
                Ok("round-half-to-even(1.5, 5000)", "1.5"), Ok("round-half-to-even(12345, -5000)", "0"), Ok("round-half-to-even(1.5e0, 400)", "1.5"), Ok("round-half-to-even(1.5e0, -400)", "0"), Ok("empty(round-half-to-even(()))", "true"), Ok("round-half-to-even(xs:untypedAtomic('2.5'))", "2"), Err("round-half-to-even('1')", "XPTY0004"), Err("round-half-to-even(1.5, 'two')", "XPTY0004"));
    }

    /// <summary>math:atan2 (§4.8.14 examples).</summary>
    [TestMethod]
    public void TestNumAtan2Spec()
    {
        Run(Ok("math:atan2(+0.0e0, 0.0e0)", "0"), Ok("math:atan2(-0.0e0, 0.0e0)", "-0"), Ok("math:atan2(+0.0e0, -0.0e0)", "3.141592653589793"), Ok("math:atan2(-0.0e0, -0.0e0)", "-3.141592653589793"), Ok("math:atan2(-1, 0.0e0)", "-1.5707963267948966"), Ok("math:atan2(+1, 0.0e0)", "1.5707963267948966"), Ok("math:atan2(-0.0e0, -1)", "-3.141592653589793"), Ok("math:atan2(+0.0e0, -1)", "3.141592653589793"), Ok("math:atan2(-0.0e0, +1)", "-0"), Ok("math:atan2(+0.0e0, +1)", "0"), Ok("math:atan2(xs:double('NaN'), 1)", "NaN"),
                  // go-xslt expects true; the REC declares $y as xs:double (not xs:double?)
                  Err("empty(math:atan2((), 1))", "XPTY0004"));
    }

    /// <summary>fn:format-integer (§4.6.1).</summary>
    [TestMethod]
    public void TestNumFormatIntegerSpec()
    {
        Run(// §4.6.1 examples.
            Ok("format-integer(123, '0000')", "0123"), Ok("format-integer(123, 'w')", "one hundred and twenty-three"), Ok("format-integer(21, '1;o', 'en')", "21st"), Ok("format-integer(7, 'a')", "g"), Ok("format-integer(57, 'I')", "LVII"), Ok("format-integer(1234, '#;##0;')", "1;234"),
                // Empty value → zero-length string; negatives get a leading minus.
                Ok("format-integer((), '1')", ""), Ok("format-integer(-57, 'I')", "-LVII"), Ok("format-integer(-5, '000')", "-005"),
                // Notes of §4.6.1: regular grouping extrapolates leftward.
                Ok("format-integer(1000000, '0''000')", "1'000'000"), Ok("format-integer(15, '0''000')", "0'015"), Ok("format-integer(1000000, '#''##0')", "1'000'000"), Ok("format-integer(15, '#''##0')", "15"), Ok("format-integer(300, '01')", "300"), Ok("format-integer(3, '99')", "03"),
                // Not regular (positions 3 and 5): only the explicit positions.
                Ok("format-integer(1234567, '#,##,##0')", "12,34,567"),
                // Not regular (multiple 6 of G=2 missing): positional.
                Ok("format-integer(1234567, '###,##,00')", "123,45,67"),
                // Not regular (different separator characters).
                Ok("format-integer(1234567, '0.000,000')", "1.234,567"),
                // Positions 2 and 6 are multiples of 2, but 4 is missing: positional.
                Ok("format-integer(12345678, '00,0000,00')", "12,3456,78"),
                // Regular with G=2 repeating.
                Ok("format-integer(1234567, '00,00,00')", "1,23,45,67"), Ok("format-integer(12345678901234567890, '#,##0')", "12,345,678,901,234,567,890"),
                // Other digit families (§4.6.1: Arabic-Indic one; Thai).
                Ok("format-integer(3, '١')", "٣"), Ok("format-integer(123, '๐๐๐๐')", "๐๑๒๓"),
                // Ordinals with digits (English: 1st 2nd 3rd 4th …).
                Ok("format-integer(2, '1;o')", "2nd"), Ok("format-integer(3, '1;o')", "3rd"), Ok("format-integer(4, '1;o')", "4th"), Ok("format-integer(12, '1;o')", "12th"), Ok("format-integer(113, '1;o')", "113th"), Ok("format-integer(22, '1;o(-e)')", "22nd"), Ok("format-integer(5, '1;c')", "5"), Ok("format-integer(5, '1;c(x)a')", "5"), Ok("format-integer(5, '1;t')", "5"),
                // A/a and I/i sequences.
                Ok("format-integer(26, 'A')", "Z"), Ok("format-integer(27, 'A')", "AA"), Ok("format-integer(28, 'a')", "ab"), Ok("format-integer(1999, 'i')", "mcmxcix"), Ok("format-integer(4, 'I')", "IV"),
                // 0 has no Roman/alphabetic form: fallback to token 1.
                Ok("format-integer(0, 'I')", "0"), Ok("format-integer(0, 'a')", "0"),
                // Words (English).
                Ok("format-integer(7, 'W', 'en')", "SEVEN"), Ok("format-integer(7, 'Ww', 'en')", "Seven"), Ok("format-integer(2, 'Ww;o', 'en')", "Second"), Ok("format-integer(0, 'w', 'en')", "zero"), Ok("format-integer(-3, 'w', 'en')", "-three"), Ok("format-integer(1, 'w;o', 'en')", "first"), Ok("format-integer(21, 'w;o', 'en')", "twenty-first"), Ok("format-integer(20, 'w;o', 'en')", "twentieth"), Ok("format-integer(100, 'w;o', 'en')", "one hundredth"), Ok("format-integer(1000000, 'w', 'en')", "one million"), Ok("format-integer(2000000000, 'w', 'en')", "two billion"), Ok("format-integer(1001, 'w', 'en')", "one thousand and one"), Ok("format-integer(1001, 'w;o', 'en')", "one thousand and first"), Ok("format-integer(1200, 'w', 'en')", "one thousand two hundred"), Ok("format-integer(1200, 'w;o', 'en')", "one thousand two hundredth"),
                // Greek alphabetic sequence and Kanji numerals.
                Ok("format-integer(1, 'α')", "α"), Ok("format-integer(24, 'Α')", "Ω"), Ok("format-integer(25, 'α')", "αα"), Ok("format-integer(151, '一')", "百五十一"), Ok("format-integer(2025, '一')", "二千二十五"), Ok("format-integer(10, '一')", "十"),
                // Circled digits.
                Ok("format-integer(3, '①')", "③"), Ok("format-integer(3, '⑴')", "⑶"), Ok("format-integer(3, '⒈')", "⒊"),
                // Unsupported tokens fall back to the token '1'.
                Ok("format-integer(1500000, '#a')", "1500000"), Ok("format-integer(5, '#')", "5"), Ok("format-integer(5, 'x;o')", "5th"), Err("format-integer(1, '')", "FODF1310"), Err("format-integer(1, ';o')", "FODF1310"), Err("format-integer(1, '0#')", "FODF1310"), Err("format-integer(1, ',00')", "FODF1310"), Err("format-integer(1, '00,')", "FODF1310"), Err("format-integer(1, '0,,0')", "FODF1310"), Err("format-integer(1, '0١')", "FODF1310"), Err("format-integer(1, '0a0')", "FODF1310"), Err("format-integer(1, '1;o(')", "FODF1310"), Err("format-integer(1, '1;oz')", "FODF1310"), Err("format-integer(1, '1;at')", "FODF1310"), Err("format-integer(1, '1;o(-er)z')", "FODF1310"));
    }

    /// <summary>The two-argument form depends on the default language (§4.6.1 properties).</summary>
    [TestMethod]
    public void TestNumFormatIntegerDefaultLanguage()
    {
        Run(Env().DynamicSetup(x =>
        {
            x.SetDefaultLanguage("en");
            return x;
        }), Ok("format-integer(3, 'w')", "three"));
    }

    /// <summary>fn:format-number (§4.7) with the default decimal format.</summary>
    [TestMethod]
    public void TestNumFormatNumberSpec()
    {
        Run(// §4.7.2 examples (default decimal format).
            Ok("format-number(12345.6, '#,###.00')", "12,345.60"), Ok("format-number(12345678.9, '9,999.99')", "12,345,678.90"), Ok("format-number(123.9, '9999')", "0124"), Ok("format-number(0.14, '01%')", "14%"), Ok("format-number(-6, '000')", "-006"),
                // The four exponent examples, with the default exponent separator 'e'.
                Ok("format-number(1234.5678, '00.000e0')", "12.346e2"), Ok("format-number(0.234, '0.0e0')", "2.3e-1"), Ok("format-number(0.234, '#.00e0')", "0.23e0"), Ok("format-number(0.234, '.00e0')", ".23e0"),
                // §4.7.4 notes: '#.e9', '.9e9', '#.9e9', '#'.
                Ok("format-number(0.123, '#.e9')", "0.1e0"), Ok("format-number(0.1, '.9e9')", ".1e0"), Ok("format-number(0.1, '#.9e9')", "0.1e0"), Ok("format-number(0.23, '#')", "0"),
                // Minimum exponent size pads the exponent.
                Ok("format-number(0.234, '0.0e00')", "2.3e-01"), Ok("format-number(5, '0e00')", "5e00"),
                // Per-mille and percent (§4.7.5 adjusted number).
                Ok("format-number(0.5, '#‰')", "500‰"), Ok("format-number(0.4857, '###.###%')", "48.57%"), Ok("format-number(0.1e0, '0%')", "10%"),
                // Overflow on scaling gives infinity, no error.
                Ok("format-number(1.7e308, '0%')", "Infinity%"),
                // Sub-pictures: negative uses the second, a sole one gets minus + prefix.
                Ok("format-number(-6, '0;(0)')", "(6)"), Ok("format-number(0, '0;(0)')", "0"), Ok("format-number(-0e0, '0;(0)')", "(0)"), Ok("format-number(-5, '$0')", "-$5"),
                // NaN / infinity / empty.
                Ok("format-number(xs:double('NaN'), '0;(0)')", "NaN"), Ok("format-number((), '0')", "NaN"), Ok("format-number(xs:double('INF'), '0')", "Infinity"), Ok("format-number(xs:double('-INF'), '0')", "-Infinity"), Ok("format-number(xs:double('-INF'), '0;(0)')", "(Infinity)"),
                // Shortest decimal representation of doubles / floats.
                Ok("format-number(1e25, '#')", "10000000000000000000000000"), Ok("format-number(xs:float('0.1'), '0.000')", "0.100"), Ok("format-number(12345678901234567890, '#,###')", "12,345,678,901,234,567,890"),
                // Grouping: regular, irregular, non-regular, fractional.
                Ok("format-number(1234567, '#,###')", "1,234,567"), Ok("format-number(1234567, '#,##,##0')", "12,34,567"), Ok("format-number(1234567, '####,##')", "12345,67"), Ok("format-number(1234567, ',##0')", "1,234,567"), Ok("format-number(12345.6789, '#.#,##,#')", "12345.6,78,9"),
                // Decimal separator removed when no fractional digit follows; zero.
                Ok("format-number(5, '0.#')", "5"), Ok("format-number(0, '#.#')", ".0"), Ok("format-number(0.2, '#.#')", ".2"),
                // Rounding is round-half-to-even on the exact decimal.
                Ok("format-number(0.125, '0.00')", "0.12"), Ok("format-number(0.135, '0.00')", "0.14"),
                // Fewer digits than one group; leading zeros inside the fraction.
                Ok("format-number(12, '#,###')", "12"), Ok("format-number(1.05, '0.00')", "1.05"),
                // An empty or absent $decimal-format-name means the unnamed format.
                Ok("format-number(1.5, '0.0', '')", "1.5"), Ok("format-number(1.5, '0.0', ())", "1.5"),
                // Passive prefix and suffix.
                Ok("format-number(42, 'n=0 units')", "n=42 units"));
        Run(Env("<r>2.25</r>"), Ok("format-number(/r, '0.0')", "2.2"));
        Run(// §4.7.3 FODF1310 rules, one per rule.
            Err("format-number(1, '0;0;0')", "FODF1310"), Err("format-number(1, '#.#.#')", "FODF1310"), Err("format-number(1, 'abc')", "FODF1310"), Err("format-number(1, '#%‰')", "FODF1310"), Err("format-number(1, '#%%')", "FODF1310"), Err("format-number(1, '#‰‰')", "FODF1310"), Err("format-number(1, '0$0')", "FODF1310"), Err("format-number(1, '#,.0')", "FODF1310"), Err("format-number(1, '#.,0')", "FODF1310"), Err("format-number(1, '#,')", "FODF1310"), Err("format-number(1, '#,,#')", "FODF1310"), Err("format-number(1, '0#')", "FODF1310"), Err("format-number(1, '#.#0')", "FODF1310"), Err("format-number(1, '0e0e0')", "FODF1310"), Err("format-number(1, '0e0%')", "FODF1310"), Err("format-number(1, '0e#')", "FODF1310"), Err("format-number(1, '0e0#')", "FODF1310"), Err("format-number(1, '.e0')", "FODF1310"),
                // 'E' is not the default exponent separator: a passive char inside.
                Err("format-number(1, '0E0')", "FODF1310"),
                // $picture is xs:string.
                Err("format-number(1, 2)", "XPTY0004"),
                // No decimal format of that name in the static context.
                Err("format-number(1, '0', 'nope')", "FODF1280"));
    }

    /// <summary>
    /// fn:format-number with named decimal formats (§4.7.2 examples, the EQName
    /// rules for $decimal-format-name).
    /// </summary>
    [TestMethod]
    public void TestNumFormatNumberNamedFormats()
    {
        Run(Env().StaticSetup(FnNumericSpecTest.SetupNamedFormats),
                // §4.7.2 examples with named formats.
                Ok("format-number(1234.5678, '#ʹ##0·00', 'ch')", "1ʹ234·57"), Ok("format-number(1234.5678, '00.000E0', 'fortran')", "12.346E2"), Ok("format-number(0.234, '0.0E0', 'fortran')", "2.3E-1"), Ok("format-number(0.234, '#.00E0', 'fortran')", "0.23E0"), Ok("format-number(0.234, '.00E0', 'fortran')", ".23E0"),
                // The name is an EQName: whitespace stripped, prefixes from the
                // static context, Q{uri}local.
                Ok("format-number(1234.5678, '#ʹ##0·00', ' ch ')", "1ʹ234·57"), Ok("format-number(0.234, '0.0E0', 'd:f')", "2.3E-1"), Ok("format-number(0.234, '0.0E0', 'Q{http://example.com/d}f')", "2.3E-1"), Ok("format-number(1234.5678, '#ʹ##0·00', 'Q{}ch')", "1ʹ234·57"), Ok("format-number(1234.5678, '#ʹ##0·00', 'fn:fn')", "1ʹ234·57"),
                // Digits of the zero-digit family (Arabic-Indic), also in exponents.
                Ok("format-number(1234.5, '٠٫٠', 'ar')", "١٢٣٤٫٥"), Ok("format-number(0.234, '٠٫٠e٠', 'ar')", "٢٫٣e-١"),
                // Other symbols: NaN, infinity, minus-sign, pattern-separator, digit,
                // percent.
                Ok("format-number(number('x'), '0', 'sym')", "nan"), Ok("format-number(xs:double('-INF'), '0', 'sym')", "~∞"), Ok("format-number(-5, 'x0', 'sym')", "~5"), Ok("format-number(-5, '0|[0]', 'sym')", "[5]"), Ok("format-number(0.25, '0p', 'sym')", "25p"),
                // An unset exponent separator still means 'e'.
                Ok("format-number(0.234, '0.0e0', 'legacy')", "2.3e-1"),
                // With no name the unnamed format is used.
                Ok("format-number(1.5, '0.0')", "1.5"));
        Run(Env().StaticSetup(FnNumericSpecTest.SetupNamedFormats), Err("format-number(1, '0', 'unknown')", "FODF1280"), Err("format-number(1, '0;0;0', 'ch')", "FODF1310"), Err("format-number(1, '0|0|0', 'sym')", "FODF1310"));
    }
}
