// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Value;

using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Context;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for <c>fn:format-integer</c> (FormatInteger,
/// F&amp;O 3.1 section 4.6.1): decimal digit patterns against a Java model, Roman
/// numerals and alphabetic sequences by decoding them again, and words by their
/// uniqueness.
/// </summary>
[TestClass]
public sealed class FormatIntegerPropertyTest
{
    /// <summary>A canonical Roman numeral from 1 to 4999</summary>
    private static readonly System.Text.RegularExpressions.Regex Roman = new("^(?:M{0,4}(CM|CD|D?C{0,3})(XC|XL|L?X{0,3})(IX|IV|V?I{0,3}))$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly Generator<BigInteger> Integers = Generators.OneOf(Generators.Longs(-100_000, 100_000)
                                                                                                                                                                            .Map(x => new BigInteger(x)), Generators.Longs().Map(x => new BigInteger(x)), Generators.Longs()
                                                                                                                                                                            .Map(x => new BigInteger(x)
                                                                                                                                                                                                                      .Multiply(new BigInteger(10).Pow(12))));

    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();

    private string Format(BigInteger value, string picture)
    {
        var result = this.helper.Eval("format-integer($v, $w)", null, XdmSequence.Of(XdmAtomic.Integer(value)), XdmSequence.Of(XdmAtomic.String(picture)));
        return ((XdmAtomic)result[0]).StringValue;
    }

    private static string Group(string digits)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < digits.Length; ++i)
        {
            if (i > 0 && (digits.Length - i) % 3 == 0)
                sb.Append(',');
            sb.Append(digits[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// The decimal digit pictures <c>1</c>, <c>0001</c> and
    /// <c>#,##0</c> give the digits with a sign for negative values, padded
    /// to the number of mandatory digits and grouped by three.
    /// </summary>
    [TestMethod]
    public void TestDecimalDigitPatterns()
    {
        new PropertyChecker().SetTries(2000).ForAll(Integers, value => {
            var sign = value.Signum < 0 ? "-" : "";
            var digits = value.Abs().ToString(CultureInfo.InvariantCulture);
            Assert.AreEqual(value.ToString(CultureInfo.InvariantCulture), Format(value, "1"));
            Assert.AreEqual(sign + "0".Repeat(Math.Max(0, 4 - digits.Length)) + digits, Format(value, "0001"));
            Assert.AreEqual(sign + Group(digits), Format(value, "#,##0"));
            Assert.AreEqual(sign + Group("0".Repeat(Math.Max(0, 6 - digits.Length)) + digits), Format(value, "000,000"));
        });
    }

    private static int GetRomanValue(char c)
    {
        return (c) switch
        {
            'I' => 1,
                'V' => 5,
                'X' => 10,
                'L' => 50,
                'C' => 100,
                'D' => 500,
                'M' => 1000,
                _ => throw new ArgumentException("Not a Roman digit: " + c),
        };
    }

    private static int DecodeRoman(string roman)
    {
        var ret = 0;
        for (var i = 0; i < roman.Length; ++i)
        {
            var value = GetRomanValue(roman[i]);
            if (i + 1 < roman.Length && value < GetRomanValue(roman[i + 1]))
                ret -= value;
            else
                ret += value;
        }
        return ret;
    }

    private static long DecodeAlphabetic(string text, char first)
    {
        long ret = 0;
        for (var i = 0; i < text.Length; ++i)
        {
            var digit = text[i] - first + 1;
            Assert.IsTrue(digit >= 1 && digit <= 26, text);
            ret = ret * 26 + digit;
        }
        return ret;
    }

    /// <summary>
    /// The pictures <c>I</c> and <c>i</c> give canonical Roman
    /// numerals of the value (1 to 4999), and <c>A</c> and <c>a</c>
    /// the bijective base-26 letter sequence of any positive value, which decode
    /// to the value again.
    /// </summary>
    [TestMethod]
    public void TestRomanAndAlphabetic()
    {
        new PropertyChecker().SetTries(2000).ForAll(Generators.Ints(1, 4999), Generators.Longs(1, long.MaxValue - 1), (roman, alpha) => {
            var r = new BigInteger(roman);
            var upper = Format(r, "I");
            Assert.IsTrue(Roman.IsMatch(upper), upper);
            Assert.AreEqual(roman, DecodeRoman(upper), upper);
            Assert.AreEqual(upper.ToLowerInvariant(), Format(r, "i"));
            Assert.AreEqual("-" + upper, Format(r.Negate(), "I"));

            var a = new BigInteger(alpha);
            var alphaText = Format(a, "a");
            Assert.AreEqual(alpha, DecodeAlphabetic(alphaText, 'a'), alphaText);
            Assert.AreEqual(alpha, DecodeAlphabetic(Format(a, "A"), 'A'));
        });
    }

    /// <summary>
    /// Different numbers are spelled differently in words (<c>w</c>), also
    /// as ordinals (<c>w;o</c>).
    /// </summary>
    [TestMethod]
    public void TestWordsAreUnique()
    {
        var small = Generators.Longs(-1_000_000, 1_000_000);
        new PropertyChecker().SetTries(2000).ForAll(small, small, (first, second) => {
            var a = new BigInteger(first);
            var b = new BigInteger(second);
            if (first != second)
            {
                Assert.AreNotEqual(Format(a, "w"), Format(b, "w"));
                Assert.AreNotEqual(Format(a, "w;o"), Format(b, "w;o"));
            }
            Assert.AreEqual(Format(a, "w").ToUpperInvariant(), Format(a, "W"));
        });
    }

    /// <summary>
    /// Any picture text either formats the value or is rejected with FODF1310,
    /// never with another exception.
    /// </summary>
    [TestMethod]
    public void TestArbitraryPictures()
    {
        var pictures = Generators.Strings("019#,.;:aAiIwWot()-c\u0661\u0669\u2460", 0, 8);
        new PropertyChecker().SetTries(3000).ForAll(Integers, pictures, (value, picture) => {
            try
            {
                Format(value, picture);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("FODF1310", ex.Code, picture + ": " + ex.Message);
            }
        });
    }
}
