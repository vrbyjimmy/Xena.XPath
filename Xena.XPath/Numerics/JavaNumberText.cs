// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;

namespace Xena.XPath.Numerics;

/// <summary>
/// The texts of doubles and floats as Java writes them (Double.toString, Float.toString: the shortest digits that read back, plain between
/// 10^-3 and 10^7, else <c>d.dddE±n</c>), which phoxtrot builds the canonical forms of xs:double and xs:float on.
/// </summary>
public static class JavaNumberText
{
    /// <summary>Gets the text of a double as Double.toString of Java.</summary>
    /// <param name="value">The double.</param>
    /// <returns>The text.</returns>
    public static string DoubleToString(double value)
    {
        if (double.IsNaN(value))
        {
            return "NaN";
        }

        if (double.IsPositiveInfinity(value))
        {
            return "Infinity";
        }

        if (double.IsNegativeInfinity(value))
        {
            return "-Infinity";
        }

        if (value == 0)
        {
            return double.IsNegative(value) ? "-0.0" : "0.0";
        }

        return Format(TwoDigitsIfOne(value.ToString("R", CultureInfo.InvariantCulture), value.ToString("E1", CultureInfo.InvariantCulture), x => double.Parse(x, CultureInfo.InvariantCulture) == value));
    }

    /// <summary>Gets the text of a float as Float.toString of Java.</summary>
    /// <param name="value">The float.</param>
    /// <returns>The text.</returns>
    public static string FloatToString(float value)
    {
        if (float.IsNaN(value))
        {
            return "NaN";
        }

        if (float.IsPositiveInfinity(value))
        {
            return "Infinity";
        }

        if (float.IsNegativeInfinity(value))
        {
            return "-Infinity";
        }

        if (value == 0)
        {
            return float.IsNegative(value) ? "-0.0" : "0.0";
        }

        return Format(TwoDigitsIfOne(value.ToString("R", CultureInfo.InvariantCulture), value.ToString("E1", CultureInfo.InvariantCulture), x => float.Parse(x, CultureInfo.InvariantCulture) == value));
    }

    /// <summary>
    /// Java (JDK 19 and later) writes a value whose shortest decimal has one digit with the decimal of
    /// one or two digits closest to the exact value: <c>4.9E-324</c>, not <c>5E-324</c>. The exact value
    /// rounded to two digits is that decimal when it reads back as the same value.
    /// </summary>
    private static string TwoDigitsIfOne(string shortest, string twoDigits, Func<string, bool> readsBack)
    {
        var mantissa = shortest.Split('E')[0].Replace("-", string.Empty, StringComparison.Ordinal).Replace(".", string.Empty, StringComparison.Ordinal).Trim('0');
        return mantissa.Length == 1 && readsBack(twoDigits) ? twoDigits : shortest;
    }

    /// <summary>Gets the shortest digits and the decimal exponent of a double: value = 0.d1d2... × 10^exponent.</summary>
    /// <param name="value">The finite double, not zero.</param>
    /// <returns>The digits (no leading or trailing zeros), the exponent and the sign.</returns>
    public static (string Digits, int Exponent, bool Negative) ShortestDigits(double value)
    {
        return Decompose(value.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>Gets the shortest digits and the decimal exponent of a float: value = 0.d1d2... × 10^exponent.</summary>
    /// <param name="value">The finite float, not zero.</param>
    /// <returns>The digits (no leading or trailing zeros), the exponent and the sign.</returns>
    public static (string Digits, int Exponent, bool Negative) ShortestDigits(float value)
    {
        return Decompose(value.ToString("R", CultureInfo.InvariantCulture));
    }

    private static (string Digits, int Exponent, bool Negative) Decompose(string text)
    {
        var negative = text.StartsWith('-');

        if (negative)
        {
            text = text[1..];
        }

        var exponent = 0;
        var e = text.IndexOfAny(['E', 'e']);

        if (e >= 0)
        {
            exponent = int.Parse(text[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            text = text[..e];
        }

        var point = text.IndexOf('.', StringComparison.Ordinal);
        var integerPart = point < 0 ? text : text[..point];
        var fraction = point < 0 ? string.Empty : text[(point + 1)..];
        var digits = integerPart + fraction;

        // value = 0.digits × 10^(exponent + integer digits)
        exponent += integerPart.Length;

        var leading = 0;

        while (leading < digits.Length - 1 && digits[leading] == '0')
        {
            leading++;
        }

        digits = digits[leading..].TrimEnd('0');
        exponent -= leading;
        return (digits.Length == 0 ? "0" : digits, exponent, negative);
    }

    private static string Format(string shortest)
    {
        var (digits, exponent, negative) = Decompose(shortest);
        var text = new StringBuilder();

        if (negative)
        {
            text.Append('-');
        }

        // decimal exponent of the first digit
        var scientific = exponent - 1;

        if (scientific is >= -3 and < 7)
        {
            if (exponent <= 0)
            {
                text.Append("0.").Append('0', -exponent).Append(digits);
            }
            else if (exponent >= digits.Length)
            {
                text.Append(digits).Append('0', exponent - digits.Length).Append(".0");
            }
            else
            {
                text.Append(digits, 0, exponent).Append('.').Append(digits, exponent, digits.Length - exponent);
            }
        }
        else
        {
            text.Append(digits[0]).Append('.');
            text.Append(digits.Length > 1 ? digits[1..] : "0");
            text.Append('E').Append(scientific.ToString(CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }
}
