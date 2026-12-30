// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

namespace Xena.XPath.Fn;

/// <summary>
/// The algorithm of <c>fn:format-number</c> (F&amp;O 3.1 section 4.7):
/// picture validation (FODF1310), sub-picture analysis and rendering of plain
/// and exponential notation, with exact decimal arithmetic.
/// </summary>
public sealed class FormatNumber
{
    private static readonly FormatNumber Instance = new FormatNumber();

    /// <summary>
    /// A format-number input: an exact non-negative magnitude with its sign, or a
    /// non-finite value.
    /// </summary>
    private sealed class Input
    {
        internal BigDecimal abs;
        internal bool neg;
        internal bool naN;
        internal bool inf;
        internal bool @float;
        internal double absDouble;
        internal bool single;
    }

    /// <summary>The analysis of one sub-picture (F&amp;O 4.7.4).</summary>
    private sealed class SubPicture
    {
        internal string prefix = "";
        internal string suffix = "";
        internal int minInt;
        internal int scale;
        internal int minFrac;
        internal int maxFrac;
        internal int groupInt;
        internal readonly HashSet<int> groupSeps = new HashSet<int>();
        internal readonly List<int> fracSeps = new List<int>();
        internal int mult = 1;
        internal bool hasExp;
        internal int expChar;
        internal int minExp;
    }

    private FormatNumber()
    { }


    private static XPathException Err(string msg, string picture)
    {
        return new XPathException("FODF1310", msg + " in picture '" + picture + "'");
    }

    /// <summary>
    /// Convert a float or double. NaN and the infinities are flagged; a finite
    /// value keeps its absolute value both as double (for the floating point
    /// scaling by percent or per-mille) and as the exact decimal of its shortest
    /// canonical string (Float.toString(float) or
    /// Double.toString(double)), so <c>0.1e0</c> formats as 0.1,
    /// not as its binary expansion. Negative zero counts as negative.
    /// </summary>
    private static Input FromFloating(double d, bool single)
    {
        var ret = new Input();
        if (double.IsNaN(d))
        {
            ret.naN = true;
            return ret;
        }
        if (double.IsInfinity(d))
        {
            ret.inf = true;
            ret.neg = d < 0;
            return ret;
        }
        ret.neg = BitConverter.DoubleToInt64Bits(d) < 0;
        ret.@float = true;
        ret.single = single;
        ret.absDouble = Math.Abs(d);
        ret.abs = single ? BigDecimal.Parse(((float)ret.absDouble).ToString("R", CultureInfo.InvariantCulture))
                                                  : BigDecimal.Parse(ret.absDouble.ToString("R", CultureInfo.InvariantCulture));
        return ret;
    }

    /// <summary>
    /// Analyse the value to format: an xs:integer or xs:decimal payload is taken
    /// exactly, an xs:float or anything else through
    /// boolean).
    /// </summary>
    private static Input InputImpl(XdmAtomic value)
    {
        if (value == null)
        {
            var ret = new Input();
            ret.naN = true;
            return ret;
        }
        var payload = value.Value;
        if (payload is BigInteger bi)
        {
            var ret = new Input();
            ret.abs = new BigDecimal(bi.Abs());
            ret.neg = bi.Signum < 0;
            return ret;
        }
        if (payload is BigDecimal bd)
        {
            var ret = new Input();
            ret.abs = bd.Abs();
            ret.neg = bd.Signum < 0;
            return ret;
        }
        if (payload is float @float)
            return FromFloating(@float, true);
        return FromFloating(value.GetAsDouble(), false);
    }

    private static int Count(int[] cPs, int c)
    {
        var ret = 0;
        foreach (var x in cPs)
            if (x == c)
                ret++;
        return ret;
    }

    private static bool ContainsImpl(int[] cPs, int c)
    {
        foreach (var x in cPs)
            if (x == c)
                return true;
        return false;
    }


    private static int[][] Split(int[] cPs, int sep)
    {
        for (var i = 0; i < cPs.Length; ++i)
            if (cPs[i] == sep)
                return new int[][] { Arith.CopyOfRange(cPs, 0, i), Arith.CopyOfRange(cPs, i + 1, cPs.Length) };
        return new int[][] { cPs };
    }

    private static bool IsDigitSign(int c, FormatDecimalFormat df)
    {
        return df.IsDecimalDigit(c) || c == df.Digit;
    }

    private static bool IsActive(int c, FormatDecimalFormat df)
    {
        return IsDigitSign(c, df) || c == df.DecimalSeparator || c == df.GroupingSeparator;
    }


    private static int[] ExpSepIndex(int[] cPs, FormatDecimalFormat df)
    {
        var idx = -1;
        var count = 0;
        for (var i = 0; i < cPs.Length; ++i)
        {
            if (cPs[i] != df.ExponentSeparator)
                continue;
            var before = false;
            var after = false;
            for (var j = 0; j < i; ++j)
                if (IsActive(cPs[j], df))
                {
                    before = true;
                    break;
                }
            for (var j = i + 1; j < cPs.Length; ++j)
                if (IsActive(cPs[j], df))
                {
                    after = true;
                    break;
                }
            if (before && after)
            {
                if (idx < 0)
                    idx = i;
                count++;
            }
        }
        return new int[] { idx, count };
    }

    /// <summary>
    /// Check the rules of F&amp;O 3.1 section 4.7.3 that depend on the order of
    /// the characters in one sub-picture: at most one exponent separator (a
    /// character equal to it counts only if it has an active character somewhere
    /// before and after it); no passive character between two active ones; with
    /// an exponent no percent or per-mille sign, only decimal digits after the
    /// separator and at least one of them; a digit sign in the mantissa; no two
    /// adjacent grouping separators and none next to the decimal separator; a
    /// grouping separator in the integer part followed by a digit sign; no
    /// optional digit after a mandatory one in the integer part, and no mandatory
    /// digit after an optional one in the fractional part.
    /// </summary>
    private static void ValidateSubPictureShape(int[] cPs, FormatDecimalFormat df, string picture)
    {
        var exp = ExpSepIndex(cPs, df);
        var expIdx = exp[0];
        if (exp[1] > 1)
            throw Err("More than one exponent separator", picture);
        // A passive character between two active characters is invalid
        var lastActive = -1;
        var passiveSince = false;
        for (var i = 0; i < cPs.Length; ++i)
        {
            if (IsActive(cPs[i], df) || i == expIdx)
            {
                if (lastActive >= 0 && passiveSince)
                    throw Err("Passive character inside the number", picture);
                lastActive = i;
                passiveSince = false;
                continue;
            }
            if (lastActive >= 0)
                passiveSince = true;
        }
        var mantEnd = cPs.Length;
        if (expIdx >= 0)
        {
            mantEnd = expIdx;
            if (ContainsImpl(cPs, df.Percent) || ContainsImpl(cPs, df.PerMille))
                throw Err("Percent or per-mille with an exponent", picture);
            var expDigits = 0;
            for (var i = expIdx + 1; i < cPs.Length; ++i)
                if (df.IsDecimalDigit(cPs[i]))
                    expDigits++;
                else
                    if (IsActive(cPs[i], df))
                        throw Err("Exponent part must contain only digits", picture);
            if (expDigits == 0)
                throw Err("Exponent separator without exponent digits", picture);
        }
        var mantissaDigit = false;
        for (var i = 0; i < mantEnd; ++i)
            if (IsDigitSign(cPs[i], df))
                mantissaDigit = true;
        if (!mantissaDigit)
            throw Err("Mantissa has no digit sign", picture);
        var dec = -1;
        for (var i = 0; i < mantEnd; ++i)
            if (cPs[i] == df.DecimalSeparator)
            {
                dec = i;
                break;
            }
        var inFrac = false;
        var seenZeroInt = false;
        var seenOptFrac = false;
        for (var i = 0; i < mantEnd; ++i)
        {
            var c = cPs[i];
            if (c == df.DecimalSeparator)
            {
                inFrac = true;
                continue;
            }
            if (c == df.GroupingSeparator)
            {
                if (i + 1 < cPs.Length && cPs[i + 1] == df.GroupingSeparator)
                    throw Err("Adjacent grouping separators", picture);
                if (dec >= 0 && (i == dec - 1 || i == dec + 1))
                    throw Err("Grouping separator adjacent to decimal separator", picture);
                if (!inFrac)
                {
                    var intEnd = dec >= 0 ? dec : mantEnd;
                    var followed = false;
                    for (var j = i + 1; j < intEnd; ++j)
                        if (IsDigitSign(cPs[j], df))
                        {
                            followed = true;
                            break;
                        }
                    if (!followed)
                        throw Err("Grouping separator at the end of the integer part", picture);
                }
            }
            else
                if (df.IsDecimalDigit(c) && !inFrac)
                    seenZeroInt = true;
                else
                    if (c == df.Digit && !inFrac)
                    {
                        if (seenZeroInt)
                            throw Err("Optional digit after mandatory digit in the integer part", picture);
                    }
                    else
                        if (c == df.Digit && inFrac)
                            seenOptFrac = true;
                        else
                            if (df.IsDecimalDigit(c) && inFrac && seenOptFrac)
                                throw Err("Mandatory digit after optional digit in the fractional part", picture);
        }
    }

    /// <summary>Check a picture for the FODF1310 conditions.</summary>
    private static void ValidatePicture(string picture, FormatDecimalFormat df)
    {
        var cPs = Arith.GetCodePoints(picture);
        if (Count(cPs, df.PatternSeparator) > 1)
            throw Err("Too many sub-pictures", picture);
        foreach (var sub in Split(cPs, df.PatternSeparator))
        {
            var hasDigit = false;
            var decSeps = 0;
            foreach (var c in sub)
                if (IsDigitSign(c, df))
                    hasDigit = true;
                else
                    if (c == df.DecimalSeparator)
                        decSeps++;
            if (!hasDigit)
                throw Err("Sub-picture has no digit sign", picture);
            if (decSeps > 1)
                throw Err("Multiple decimal separators", picture);
            var pct = Count(sub, df.Percent);
            var perMille = Count(sub, df.PerMille);
            if (pct > 0 && perMille > 0)
                throw Err("Both percent and per-mille", picture);
            if (pct > 1 || perMille > 1)
                throw Err("Multiple percent or per-mille signs", picture);
            ValidateSubPictureShape(sub, df, picture);
        }
    }


    private static string Str(int[] cPs, int from, int to)
    {
        return Arith.FromCodePoints(cPs, from, to - from);
    }

    private static int ClassifyGrouping(List<int> pos, int totalIntDigits)
    {
        if (pos.Count == 0)
            return 0;
        var sorted = pos.ToArray();
        Array.Sort(sorted);
        var g = sorted[0];
        if (g <= 0)
            return 0;
        var want = g;
        var maxSep = 0;
        foreach (var iv in sorted)
        {
            if (iv != want)
                return 0;
            want += g;
            maxSep = iv;
        }
        if (totalIntDigits - maxSep > g)
            return 0;
        return g;
    }

    /// <summary>
    /// Analyse a sub-picture that passed validation (F&amp;O 3.1 section 4.7.4):
    /// prefix and suffix are the passive characters before the first and after
    /// the last active character (the exponent separator counts as active); the
    /// multiplier is 100 for a percent and 1000 for a per-mille sign; the minimum
    /// integer, minimum and maximum fraction digits and the minimum exponent size
    /// are counted from the digit signs; the scaling factor is the minimum
    /// integer part size. The adjustments of section 4.7.4 then apply: with no
    /// digit at all on either side of the decimal separator there is one
    /// mandatory integer digit (or with an exponent one fraction digit), with an
    /// exponent and only optional integer digits one mandatory integer digit, and
    /// if neither part has a mandatory digit one mandatory fraction digit.
    /// Integer grouping separators become a regular interval when
    /// int) finds one, otherwise a set
    /// of positions counted from the right; fraction separators are kept as
    /// positions from the left.
    /// </summary>
    private static SubPicture ParseSubPicture(int[] cPs, FormatDecimalFormat df)
    {
        var ret = new SubPicture();
        var expIdx = ExpSepIndex(cPs, df)[0];
        if (ContainsImpl(cPs, df.Percent))
            ret.mult = 100;
        else
            if (ContainsImpl(cPs, df.PerMille))
                ret.mult = 1000;
        var first = -1;
        var last = -1;
        for (var i = 0; i < cPs.Length; ++i)
            if (IsActive(cPs[i], df) || i == expIdx)
            {
                if (first < 0)
                    first = i;
                last = i;
            }
        if (first < 0)
        {
            ret.prefix = Str(cPs, 0, cPs.Length);
            ret.minInt = 1;
            return ret;
        }
        ret.prefix = Str(cPs, 0, first);
        ret.suffix = Str(cPs, last + 1, cPs.Length);
        var mantEnd = last + 1;
        if (expIdx >= 0)
        {
            mantEnd = expIdx;
            ret.hasExp = true;
            ret.expChar = cPs[expIdx];
            for (var i = expIdx + 1; i <= last; ++i)
                if (df.IsDecimalDigit(cPs[i]))
                    ret.minExp++;
        }
        var inFrac = false;
        var intDigits = 0;
        var optInt = 0;
        var sepLeftDigits = new List<int>();
        for (var i = first; i < mantEnd; ++i)
        {
            var c = cPs[i];
            if (c == df.DecimalSeparator)
                inFrac = true;
            else
                if (c == df.GroupingSeparator)
                {
                    if (inFrac)
                        ret.fracSeps.Add(ret.maxFrac);
                    else
                        sepLeftDigits.Add(intDigits);
                }
                else
                    if (IsDigitSign(c, df))
                    {
                        if (!inFrac)
                        {
                            intDigits++;
                            if (df.IsDecimalDigit(c))
                                ret.minInt++;
                            else
                                optInt++;
                        }
                        else
                        {
                            ret.maxFrac++;
                            if (df.IsDecimalDigit(c))
                                ret.minFrac++;
                        }
                    }
        }
        ret.scale = ret.minInt;
        if (ret.minInt == 0 && ret.maxFrac == 0)
        {
            if (ret.hasExp)
            {
                ret.minFrac = 1;
                ret.maxFrac = 1;
            }
            else
                ret.minInt = 1;
        }
        if (ret.hasExp && ret.minInt == 0 && optInt > 0)
            ret.minInt = 1;
        if (ret.minInt == 0 && ret.minFrac == 0)
            ret.minFrac = 1;
        if (sepLeftDigits.Count != 0)
        {
            var posFromRight = new List<int>();
            for (var i = 0; i < sepLeftDigits.Count; ++i)
            {
                var p = intDigits - sepLeftDigits[i];
                if (p > 0)
                    posFromRight.Add(p);
            }
            var g = ClassifyGrouping(posFromRight, intDigits);
            if (g > 0)
                ret.groupInt = g;
            else
                ret.groupSeps.UnionWith(posFromRight);
        }
        return ret;
    }


    private static string DfDigits(string s, FormatDecimalFormat df)
    {
        if (df.ZeroDigit == '0')
            return s;
        var sb = new StringBuilder();
        foreach (var c in s.ToCharArray())
            if (c >= '0' && c <= '9')
                sb.AppendCodePoint(df.ZeroDigit + (c - '0'));
            else
                sb.Append(c);
        return sb.ToString();
    }

    /// <summary>
    /// Insert a grouping separator at every multiple of the interval, counted
    /// from the right.
    /// </summary>
    private static string Group(string digits, int size, int sep)
    {
        var cPs = Arith.GetCodePoints(digits);
        if (size <= 0 || cPs.Length <= size)
            return digits;
        var sb = new StringBuilder();
        var n = cPs.Length;
        for (var i = 0; i < n; ++i)
        {
            var posFromRight = n - i;
            if (i > 0 && posFromRight % size == 0)
                sb.AppendCodePoint(sep);
            sb.AppendCodePoint(cPs[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Insert a grouping separator at each given position, counted from the
    /// right; positions beyond the length of the digits are ignored.
    /// </summary>
    private static string GroupPositional(string digits, HashSet<int> seps, int sep)
    {
        var cPs = Arith.GetCodePoints(digits);
        var n = cPs.Length;
        var sb = new StringBuilder();
        for (var i = 0; i < n; ++i)
        {
            if (i > 0 && seps.Contains(n - i))
                sb.AppendCodePoint(sep);
            sb.AppendCodePoint(cPs[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Insert a grouping separator into the fractional digits at each given
    /// position, counted from the decimal separator; positions at or beyond the
    /// end of the digits are ignored.
    /// </summary>
    private static string GroupFrac(string digits, List<int> positions, int sep)
    {
        if (positions.Count == 0)
            return digits;
        var cPs = Arith.GetCodePoints(digits);
        var sb = new StringBuilder();
        for (var i = 0; i < cPs.Length; ++i)
        {
            if (i > 0 && positions.Contains(i))
                sb.AppendCodePoint(sep);
            sb.AppendCodePoint(cPs[i]);
        }
        return sb.ToString();
    }

    private static string RepeatImpl(char c, int n)
    {
        return n <= 0 ? "" : (c).ToString().Repeat(n);
    }

    /// <summary>
    /// Round half-to-even at maxFrac places and render with minimum integer and
    /// fraction digits, the format's digit family and grouping.
    /// </summary>
    private static string RenderMantissa(BigDecimal abs, SubPicture sp, FormatDecimalFormat df)
    {
        var rounded = abs.SetScale(sp.maxFrac, RoundingMode.HalfEven);
        var unscaled = rounded.Unscaled;
        var qr = unscaled.DivideAndRemainder(new BigInteger(10).Pow(sp.maxFrac));
        var @int = qr[0].Signum != 0 ? qr[0].ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        var frac = "";
        if (sp.maxFrac > 0)
        {
            frac = qr[1].ToString(System.Globalization.CultureInfo.InvariantCulture);
            frac = RepeatImpl('0', sp.maxFrac - frac.Length) + frac;
            var end = frac.Length;
            while (end > 0 && frac[end - 1] == '0')
                end--;
            frac = frac[0..end];
        }
        @int = RepeatImpl('0', sp.minInt - @int.Length) + @int;
        frac = frac + RepeatImpl('0', sp.minFrac - frac.Length);
        @int = DfDigits(@int, df);
        if (sp.groupInt > 0)
            @int = Group(@int, sp.groupInt, df.GroupingSeparator);
        else
            if (sp.groupSeps.Count != 0)
                @int = GroupPositional(@int, sp.groupSeps, df.GroupingSeparator);
        if (frac.Length == 0)
            return @int;
        return @int +
            JavaCharacter.ToString(df.DecimalSeparator) +
            GroupFrac(DfDigits(frac, df), sp.fracSeps, df.GroupingSeparator);
    }

    /// <summary>
    /// Render in exponential notation (F&amp;O 3.1 section 4.7.5): for a non-zero
    /// value the exponent is chosen so that the mantissa has as many integer
    /// digits as the scaling factor, then the mantissa is rendered like a plain
    /// number
    /// (FormatDecimalFormat))
    /// and followed by the exponent separator of the picture, the minus sign of
    /// the decimal format for a negative exponent, and the exponent padded with
    /// zeros to the minimum exponent size. Zero has the exponent 0. The exponent
    /// is not adjusted again if rounding the mantissa carries into another
    /// integer digit.
    /// </summary>
    private static string RenderScientific(BigDecimal abs, SubPicture sp, FormatDecimalFormat df)
    {
        var expCount = 0;
        var mant = abs;
        if (abs.Signum != 0)
        {
            // Number of integer digits: 10^(k-1) <= v < 10^k
            var k = abs.Precision - abs.Scale;
            expCount = k - sp.scale;
            mant = abs.MovePointLeft(expCount);
        }
        var @out = RenderMantissa(mant, sp, df);
        var expText = Convert.ToString(Math.Abs(expCount), CultureInfo.InvariantCulture);
        var sign = expCount < 0 ? JavaCharacter.ToString(df.MinusSign) : "";
        expText = RepeatImpl('0', sp.minExp - expText.Length) + expText;
        return @out + JavaCharacter.ToString(sp.expChar) + sign + DfDigits(expText, df);
    }

    /// <summary>Format a number.</summary>
    public static string Format(XdmAtomic value, string picture, FormatDecimalFormat df)
    {
        ValidatePicture(picture, df);
        var @in = InputImpl(value);
        if (@in.naN)
            return df.NaN;
        var subs = Split(Arith.GetCodePoints(picture), df.PatternSeparator);
        var sp = ParseSubPicture(subs[0], df);
        var soleNeg = false;
        if (@in.neg)
        {
            if (subs.Length == 2)
                sp = ParseSubPicture(subs[1], df);
            else
                soleNeg = true;
        }
        var minus = JavaCharacter.ToString(df.MinusSign);
        // A double is scaled by percent/per-mille in floating point arithmetic
        // (and may become infinite), decimals are scaled exactly
        if (!@in.inf && @in.@float && sp.mult != 1)
        {
            var scaledDouble = @in.absDouble * sp.mult;
            var scaled = FromFloating(@in.single ? (float)scaledDouble : scaledDouble, @in.single);
            @in.abs = scaled.abs;
            @in.inf = scaled.inf;
        }
        if (@in.inf)
        {
            var infinity = sp.prefix + df.Infinity + sp.suffix;
            return soleNeg ? minus + infinity : infinity;
        }
        var abs = @in.abs;
        if (sp.mult != 1 && !@in.@float)
            abs = abs.Multiply(BigDecimal.ValueOf(sp.mult));
        var body = sp.hasExp ? RenderScientific(abs, sp, df) : RenderMantissa(abs, sp, df);
        var @out = sp.prefix + body + sp.suffix;
        return soleNeg ? minus + @out : @out;
    }
}
