// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath.Numerics;
using System.Numerics;
using System.Text;
using Xena.XPath;

namespace Xena.XPath.Fn;

/// <summary>
/// The algorithm of <c>fn:format-integer</c> (F&amp;O 3.1 section 4.6) and
/// the numbering helpers shared with the date/time formatting: decimal digit
/// patterns in any Unicode digit family, Roman numerals, alphabetic sequences
/// and words.
/// </summary>
public sealed class FormatInteger
{
    /// <summary>A parsed decimal-digit-pattern.</summary>
    public sealed class DigitPattern
    {
        internal int mandatory;
        internal int zero = '0';
        internal Dictionary<int, int> seps = new Dictionary<int, int>();
        internal int regular;
        internal int regularSep;

        internal DigitPattern()
        { }

        /// <summary>Get the number of mandatory digit positions.</summary>
        public int Mandatory => this.mandatory;

        /// <summary>Get the zero code point of the digit family.</summary>
        public int Zero => this.zero;

        /// <summary>Insert the family digits and grouping separators.</summary>
        public string Render(string ascii)
        {
            var fam = MapDigitsToFamily(ascii, this.zero);
            var cPs = Arith.GetCodePoints(fam);
            var n = cPs.Length;
            var sb = new StringBuilder();
            for (var i = 0; i < n; ++i)
            {
                var posFromRight = n - i;
                if (i > 0)
                {
                    var sep = this.seps.GetValueOrDefault(posFromRight, -1);
                    if (sep >= 0)
                        sb.AppendCodePoint(sep);
                    else
                        if (this.regular > 0 && posFromRight % this.regular == 0)
                            sb.AppendCodePoint(this.regularSep);
                }
                sb.AppendCodePoint(cPs[i]);
            }
            return sb.ToString();
        }
    }

    private static readonly FormatInteger Instance = new FormatInteger();

    private FormatInteger()
    { }

    /// <summary>Check if a code point is a Unicode decimal digit.</summary>
    public static bool IsDigit(int c)
    {
        return JavaCharacter.GetType(c) == UnicodeCategory.DecimalDigitNumber;
    }

    /// <summary>Check if a code point is a Unicode number.</summary>
    public static bool IsNumber(int c)
    {
        var type = JavaCharacter.GetType(c);
        return type == UnicodeCategory.DecimalDigitNumber ||
            type == UnicodeCategory.LetterNumber ||
            type == UnicodeCategory.OtherNumber;
    }

    /// <summary>Get the value of a Unicode decimal digit.</summary>
    public static int GetDigitValue(int c)
    {
        var n = JavaCharacter.Digit(c, 10);
        return n < 0 ? 0 : n;
    }

    /// <summary>Rewrite ASCII digits into another digit family.</summary>
    public static string MapDigitsToFamily(string ascii, int zero)
    {
        if (zero == '0')
            return ascii;
        var sb = new StringBuilder();
        foreach (var c in ascii.ToCharArray())
            if (c >= '0' && c <= '9')
                sb.AppendCodePoint(zero + (c - '0'));
            else
                sb.Append(c);
        return sb.ToString();
    }

    /// <summary>Check if a picture is a decimal-digit-pattern.</summary>
    public static bool IsDigitPatternPicture(string s)
    {
        for (var i = 0; i < s.Length; i += Arith.CharCount(Arith.CodePointAt(s, i)))
            if (IsDigit(Arith.CodePointAt(s, i)))
                return true;
        return false;
    }

    /// <summary>Parse a decimal-digit-pattern.</summary>
    public static DigitPattern? ParseDigitPattern(string pattern)
    {
        var cPs = Arith.GetCodePoints(pattern);
        if (cPs.Length == 0)
            return null;
        var total = 0;
        foreach (var c in cPs)
            if (c == '#' || IsDigit(c))
                total++;
        if (total == 0)
            return null;
        var ret = new DigitPattern();
        var famZero = -1;
        var sawMandatory = false;
        var digitCount = 0;
        var lastWasSep = false;
        var sepAt = new Dictionary<int, int>();
        var sepIntervals = new List<int>();
        for (var i = 0; i < cPs.Length; ++i)
        {
            var c = cPs[i];
            if (c == '#')
            {
                if (sawMandatory)
                    return null;
                digitCount++;
                lastWasSep = false;
            }
            else
                if (IsDigit(c))
                {
                    var z = c - GetDigitValue(c);
                    if (famZero < 0)
                        famZero = z;
                    else
                        if (z != famZero)
                            return null;
                    sawMandatory = true;
                    ret.mandatory++;
                    digitCount++;
                    lastWasSep = false;
                }
                else
                {
                    if (i == 0 || i == cPs.Length - 1 || lastWasSep || JavaCharacter.IsLetter(c) || IsNumber(c))
                        return null;
                    var posFromRight = total - digitCount;
                    sepAt[posFromRight] = c;
                    sepIntervals.Add(posFromRight);
                    lastWasSep = true;
                }
        }
        ret.zero = famZero < 0 ? '0' : famZero;
        ret.seps = sepAt;
        if (sepIntervals.Count != 0)
        {
            var intervals = sepIntervals.ToArray();
            var g = int.MaxValue;
            foreach (var iv in intervals)
                g = Math.Min(g, iv);
            var firstSep = sepAt.GetValueOrDefault(intervals[0], -1);
            var sameRune = true;
            var regular = g > 0;
            foreach (var iv in intervals)
            {
                if (sepAt.GetValueOrDefault(iv, -1) != firstSep)
                    sameRune = false;
                if (g == 0 || iv % g != 0)
                    regular = false;
            }
            if (regular && sameRune)
            {
                var want = g;
                var maxSep = 0;
                Array.Sort(intervals);
                foreach (var iv in intervals)
                {
                    if (iv != want)
                    {
                        regular = false;
                        break;
                    }
                    want += g;
                    maxSep = iv;
                }
                if (regular && total - maxSep > g)
                    regular = false;
                if (regular)
                {
                    ret.regular = g;
                    ret.regularSep = firstSep;
                    ret.seps = new Dictionary<int, int>();
                }
            }
        }
        return ret;
    }

    /// <summary>Format a number as Roman numeral.</summary>
    public static string ToRoman(long n, bool upper)
    {
        int[] values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
        string[] syms = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
        var rest = n;
        var sb = new StringBuilder();
        for (var i = 0; i < values.Length; ++i)
            while (rest >= values[i])
            {
                sb.Append(syms[i]);
                rest -= values[i];
            }
        return upper ? sb.ToString() : sb.ToString().ToLowerInvariant();
    }

    /// <summary>
    /// Bijective numeration over an alphabet: 1 is the first letter, len the
    /// last, len+1 the first letter twice.
    /// </summary>
    public static string ToAlphabetic(long n, int[] alphabet)
    {
        long @base = alphabet.Length;
        var rev = new List<int>();
        var rest = n;
        while (rest > 0)
        {
            rest--;
            rev.Add(alphabet[(int)(rest % @base)]);
            rest /= @base;
        }
        var sb = new StringBuilder();
        for (var i = rev.Count - 1; i >= 0; --i)
            sb.AppendCodePoint(rev[i]);
        return sb.ToString();
    }

    /// <summary>Get the code points of the Latin alphabet.</summary>
    public static int[] GetLatinAlphabet(bool upper)
    {
        var ret = new int[26];
        for (var i = 0; i < 26; ++i)
            ret[i] = (upper ? 'A' : 'a') + i;
        return ret;
    }


    private static int[] GreekAlphabet(bool upper)
    {
        var ret = new int[24];
        var j = 0;
        for (var c = 0x391; c <= 0x3a9; ++c)
        {
            if (c == 0x3a2)
                continue;
            ret[j++] = upper ? c : c + 0x20;
        }
        return ret;
    }

    /// <summary>
    /// Write a number in Japanese kanji numerals, for the format token U+4E00:
    /// thousands, hundreds and tens as the digit (left out if it is one) followed
    /// by the unit character, then the units digit; zero digits are left out
    /// entirely.
    /// </summary>
    private static string Kanji(long n)
    {
        var digits = "〇一二三四五六七八九";
        long[] units = { 1000, 100, 10 };
        char[] unitChars = { '千', '百', '十' };
        var rest = n;
        var sb = new StringBuilder();
        for (var i = 0; i < units.Length; ++i)
        {
            var d = rest / units[i];
            if (d > 0)
            {
                if (d > 1)
                    sb.Append(digits[(int)d]);
                sb.Append(unitChars[i]);
            }
            rest %= units[i];
        }
        if (rest > 0)
            sb.Append(digits[(int)rest]);
        return sb.ToString();
    }

    /// <summary>Result of parsing a format-integer modifier.</summary>
    private sealed record Modifier(bool Ordinal, string Variant)
    { }

    /// <summary>Validate the modifier against <c>^([co](\(.+\))?)?[at]?$</c>.</summary>
    private static Modifier ParseModifier(string modifier)
    {
        var rest = modifier;
        var ordinal = false;
        var variant = "";
        if (rest.Length != 0 && (rest[0] == 'c' || rest[0] == 'o'))
        {
            ordinal = rest[0] == 'o';
            rest = rest[1..];
            if (rest.StartsWith("(", StringComparison.Ordinal))
            {
                if (rest.Length >= 3 && rest.EndsWith(")", StringComparison.Ordinal))
                {
                    variant = rest[1..(rest.Length - 1)];
                    rest = "";
                }
                else
                    if (rest.Length >= 4 && (rest.EndsWith(")a", StringComparison.Ordinal) || rest.EndsWith(")t", StringComparison.Ordinal)))
                    {
                        variant = rest[1..(rest.Length - 2)];
                        rest = rest[(rest.Length - 1)..];
                    }
                    else
                        throw new XPathException("FODF1310", "Invalid format-integer modifier '" + modifier + "'");
            }
        }
        if (rest.Length != 0 && !rest.Equals("a") && !rest.Equals("t"))
            throw new XPathException("FODF1310", "Invalid format-integer modifier '" + modifier + "'");
        return new Modifier(ordinal, variant);
    }


    private static int[]? UnicodeNumberSequence(string primary)
    {
        if (primary.CodePointCount() != 1)
            return null;
        switch (primary.CodePointAt(0))
        {
            case 0x2460:
                // circled digit one
                return new int[] { 0x2460, 20 };
            case 0x2474:
                // parenthesised digit one
                return new int[] { 0x2474, 20 };
            case 0x2488:
                // digit one full stop
                return new int[] { 0x2488, 20 };
            default:
                return null;
        }
    }

    /// <summary>Format an integer.</summary>
    public static string Format(BigInteger value, string picture, string? language)
    {
        if (picture.Length == 0)
            throw new XPathException("FODF1310", "The format-integer picture must not be empty");
        var primary = picture;
        var modifier = "";
        var semi = picture.LastIndexOf(';');
        if (semi >= 0)
        {
            primary = picture[0..semi];
            modifier = picture[(semi + 1)..];
        }
        if (primary.Length == 0)
            throw new XPathException("FODF1310", "The format-integer primary format token must not be empty");
        var mod = ParseModifier(modifier);
        var ordinal = mod.Ordinal;
        var abs = value.Abs();
        var sign = value.Signum < 0 ? "-" : "";
        var fits = abs.GetBitLength() < 64;
        var n64 = fits ? abs.LongValue() : 0;
        switch (primary)
        {
            case "I":
            case "i":
                if (fits && n64 > 0 && n64 < 5000)
                    return sign + ToRoman(n64, primary.Equals("I"));
                break;
            case "A":
            case "a":
                if (fits && n64 > 0)
                    return sign + ToAlphabetic(n64, GetLatinAlphabet(primary.Equals("A")));
                break;
            case "w":
            case "W":
            case "Ww":
                if (fits)
                    return sign + FormatWords.Spell(n64, primary, ordinal, language, mod.Variant);
                break;
            case "\u0391":
            case "\u03b1":
                if (fits && n64 > 0)
                    return sign + ToAlphabetic(n64, GreekAlphabet(primary.Equals("\u0391")));
                break;
            case "\u4e00":
                if (fits && n64 > 0 && n64 < 10000)
                    return sign + Kanji(n64);
                break;
            default:
                break;
        }
        var seq = UnicodeNumberSequence(primary);
        if (seq != null && fits && n64 >= 1 && n64 <= seq[1])
            return sign + new string(JavaCharacter.ToString(seq[0] + (int)n64 - 1));
        var dp = ParseDigitPattern(primary);
        if (dp != null)
        {
            var digits = abs.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (digits.Length < dp.Mandatory)
                digits = "0".Repeat(dp.Mandatory - digits.Length) + digits;
            var rendered = dp.Render(digits);
            if (ordinal && fits)
                rendered += FormatWords.GetOrdinalSuffix(n64);
            return sign + rendered;
        }
        if (IsDigitPatternPicture(primary))
            throw new XPathException("FODF1310", "Invalid format-integer picture '" + primary + "'");
        // Any other token is formatted as if the picture were "1"
        var @out = abs.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (ordinal && fits)
            @out += FormatWords.GetOrdinalSuffix(n64);
        return sign + @out;
    }
}
