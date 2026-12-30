// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Xdm;

namespace Xena.XPath.Value;

/// <summary>The canonical lexical forms of the atomic values (phoxtrot AtomicLexical, XPath F&amp;O 19.1.2).</summary>
public static class AtomicLexical
{
    /// <summary>Gets the canonical form of a double: plain from 10^-6 to 10^6, else of an exponent; INF, -INF, NaN, -0.</summary>
    /// <param name="d">The double.</param>
    /// <returns>The text.</returns>
    public static string FormatDouble(double d)
    {
        if (double.IsNaN(d))
        {
            return "NaN";
        }

        if (double.IsPositiveInfinity(d))
        {
            return "INF";
        }

        if (double.IsNegativeInfinity(d))
        {
            return "-INF";
        }

        if (d == 0)
        {
            return double.IsNegative(d) ? "-0" : "0";
        }

        var abs = Math.Abs(d);

        return FormatFloating(d < 0, JavaNumberText.DoubleToString(abs), abs is >= 1e-6 and < 1e6);
    }

    /// <summary>Gets the canonical form of a float.</summary>
    /// <param name="f">The float.</param>
    /// <returns>The text.</returns>
    public static string FormatFloat(float f)
    {
        if (float.IsNaN(f))
        {
            return "NaN";
        }

        if (float.IsPositiveInfinity(f))
        {
            return "INF";
        }

        if (float.IsNegativeInfinity(f))
        {
            return "-INF";
        }

        if (f == 0)
        {
            return float.IsNegative(f) ? "-0" : "0";
        }

        var abs = Math.Abs(f);
        double absDouble = abs;

        return FormatFloating(f < 0, JavaNumberText.FloatToString(abs), absDouble is >= 1e-6 and < 1e6);
    }

    /// <summary>Gets the canonical form of a decimal: no trailing zeros, no point of an integer.</summary>
    /// <param name="value">The decimal.</param>
    /// <returns>The text.</returns>
    public static string FormatDecimal(BigDecimal value)
    {
        if (value.Signum == 0)
        {
            return "0";
        }

        if (value.Scale <= 0)
        {
            return value.ToBigInteger().ToString(CultureInfo.InvariantCulture);
        }

        return value.StripTrailingZeros().ToPlainString();
    }

    /// <summary>Gets the canonical form of an atomic value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string ToLexical(XdmAtomic value)
    {
        var type = value.Type;

        return value.Value switch
        {
            string s => s,
            bool b => b ? "true" : "false",
            BigInteger i => i.ToString(CultureInfo.InvariantCulture),
            BigDecimal m => FormatDecimal(m),
            double d => FormatDouble(d),
            float f => FormatFloat(f),
            XdmQName q => q.LexicalName,
            byte[] bytes => type == AtomicType.Base64Binary ? Convert.ToBase64String(bytes) : XsdLexical.EncodeHex(bytes),
            XdmDateTimeValue dateTime => dateTime.ToLexical(type),
            XdmDurationValue duration => duration.ToLexical(type),
            _ => throw new InvalidOperationException("Unexpected payload " + value.Value.GetType() + " for " + type),
        };
    }

    // the digits and the place of the point of the text of Java, then plain or of an exponent (an exponent of a plain mantissa as XPath wants)
    private static string FormatFloating(bool negative, string java, bool plain)
    {
        var e = java.IndexOf('E', StringComparison.Ordinal);
        var mantissa = e < 0 ? java : java[..e];
        var exponent = e < 0 ? 0 : int.Parse(java[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var dot = mantissa.IndexOf('.', StringComparison.Ordinal);
        var integerPart = dot < 0 ? mantissa : mantissa[..dot];
        var fractionPart = dot < 0 ? string.Empty : mantissa[(dot + 1)..];
        var digits = integerPart + fractionPart;
        var point = integerPart.Length + exponent;
        var lead = 0;

        while (lead < digits.Length - 1 && digits[lead] == '0')
        {
            lead++;
        }

        digits = digits[lead..];
        point -= lead;

        var trail = digits.Length;

        while (trail > 1 && digits[trail - 1] == '0')
        {
            trail--;
        }

        digits = digits[..trail];

        var text = new StringBuilder(digits.Length + 10);

        if (negative)
        {
            text.Append('-');
        }

        if (plain)
        {
            if (point <= 0)
            {
                text.Append("0.").Append('0', -point).Append(digits);
            }
            else if (point >= digits.Length)
            {
                text.Append(digits).Append('0', point - digits.Length);
            }
            else
            {
                text.Append(digits, 0, point).Append('.').Append(digits, point, digits.Length - point);
            }
        }
        else
        {
            text.Append(digits[0]).Append('.');
            text.Append(digits.Length > 1 ? digits[1..] : "0");
            text.Append('E').Append((point - 1).ToString(CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }
}
