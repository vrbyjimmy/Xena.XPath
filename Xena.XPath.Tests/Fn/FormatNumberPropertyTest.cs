// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for <c>fn:format-number</c> (FormatNumber, F&amp;O 3.1 section
/// 4.7) with xs:decimal input, whose exact value makes the rounding (half to even) predictable;
/// BigDecimal serves as reference.
/// </summary>
[TestClass]
public sealed class FormatNumberPropertyTest
{
    /// <summary>Decimals with up to 10 digit unscaled values and up to 6 fraction digits</summary>
    private static readonly Generator<BigDecimal> Decimals = Generators.Lists(Generators.Longs(-9_999_999_999L, 9_999_999_999L), 2, 2)
                                                                                                                                        .Map(x => BigDecimal.ValueOf(x[0]
                                                                                                                                                                                                        , (int)Arith.FloorMod(x[1]
                                                                                                                                                                                                                                      , 7)));

    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();

    private string Format(BigDecimal value, string picture)
    {
        var result = this.helper.Eval("format-number($v, $w)", null, XdmSequence.Of(XdmAtomic.Decimal(value)), XdmSequence.Of(XdmAtomic.String(picture)));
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
    /// The model of a picture with one mandatory integer digit, optional grouping by three, and the
    /// given minimum and maximum number of fraction digits.
    /// </summary>
    private static string Model(BigDecimal value, bool grouping, int minFraction, int maxFraction)
    {
        var rounded = value.Abs().SetScale(maxFraction, RoundingMode.HalfEven);
        // Drop the optional fraction digits that are zero
        while (rounded.Scale > minFraction && rounded.Unscaled.Mod(new BigInteger(10)).Signum == 0)
            rounded = rounded.SetScale(rounded.Scale - 1);
        var plain = rounded.ToPlainString();
        var dot = plain.IndexOf('.');
        var @int = dot < 0 ? plain : plain[0..dot];
        var fraction = dot < 0 ? "" : plain[dot..];
        return (value.Signum < 0 ? "-" : "") + (grouping ? Group(@int) : @int) + fraction;
    }

    /// <summary>
    /// <c>0.###</c>, <c>#,##0.00</c>, <c>0.0%</c> and a negative sub-picture round
    /// the exact decimal value half to even to the maximum number of fraction digits, drop optional
    /// trailing zeros and group the integer digits by three (F&amp;O 3.1 section 4.7.5).
    /// </summary>
    /// <summary>The value times 100 with the scale lowered by 2, not below 0 (Java's movePointRight(2)).</summary>
    private static BigDecimal MovePointRight2(BigDecimal value)
    {
        return new BigDecimal(value.Unscaled, value.Scale - 2).SetScale(Math.Max(value.Scale - 2, 0), RoundingMode.Unnecessary);
    }

    [TestMethod]
    public void TestDecimalPictures()
    {
        new PropertyChecker().SetTries(3000).ForAll(Decimals, value => {
            // Whether a negative value that rounds to zero keeps its sign is left out
            PropertyAssume.That(value.Signum >= 0 || value.Abs().SetScale(0, RoundingMode.HalfEven).Signum != 0);
            var msg = value.ToPlainString();
            Assert.AreEqual(Model(value, false, 0, 3), Format(value, "0.###"), msg);
            Assert.AreEqual(Model(value, true, 2, 2), Format(value, "#,##0.00"), msg);
            Assert.AreEqual(Model(MovePointRight2(value), false, 1, 1) + "%", Format(value, "0.0%"), msg);
            var positive = Model(value.Abs(), true, 0, 0);
            Assert.AreEqual(value.Signum < 0 ? "(" + positive + ")" : positive, Format(value, "#,##0;(#,##0)"), msg);
        });
    }

    /// <summary>
    /// Any picture text either formats the value or is rejected with FODF1310, never with another
    /// exception.
    /// </summary>
    [TestMethod]
    public void TestArbitraryPictures()
    {
        var pictures = Generators.Strings("0#.,;%\u2030eE-+9a' ", 0, 10);
        new PropertyChecker().SetTries(3000).ForAll(Decimals, pictures, (value, picture) => {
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
