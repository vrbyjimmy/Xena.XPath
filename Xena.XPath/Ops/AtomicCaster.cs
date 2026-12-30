// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Ops;

/// <summary>
/// Casting between atomic types (F&amp;O 3.1 section 19), including the
/// whitespace handling and value-space checks of derived types. Owner:
/// atomic-values workstream; casts from and to date/time and duration types
/// delegate to the date/time workstream's classes.
/// <para/>
/// The lexical spaces are those of XML Schema 1.1 (so <c>+INF</c> is a
/// valid xs:double), unless the static context asks for XSD 1.0: then
/// <c>+INF</c> and the year <c>0000</c> of xs:gYear and
/// xs:gYearMonth are rejected. Without a static context the XSD 1.1 rules
/// apply.
/// </summary>
public sealed class AtomicCaster
{
    /// <summary>Inclusive bounds of a derived integer type; <c>null</c> is unbounded.</summary>
    private sealed record IntRange(BigInteger? Lo, BigInteger? Hi)
    { }

    private static Dictionary<AtomicType, IntRange> IntRanges = new();
    private const double TwoPow63 = 9.223372036854775808E18;

    static AtomicCaster()
    {
        IntRanges[AtomicType.Byte] = new IntRange(new BigInteger(-128), new BigInteger(127));
        IntRanges[AtomicType.Short] = new IntRange(new BigInteger(-32768), new BigInteger(32767));
        IntRanges[AtomicType.Int] = new IntRange(new BigInteger(int.MinValue), new BigInteger(int.MaxValue));
        IntRanges[AtomicType.Long] = new IntRange(new BigInteger(long.MinValue), new BigInteger(long.MaxValue));
        IntRanges[AtomicType.UnsignedByte] = new IntRange(BigInteger.Zero, new BigInteger(255));
        IntRanges[AtomicType.UnsignedShort] = new IntRange(BigInteger.Zero, new BigInteger(65535));
        IntRanges[AtomicType.UnsignedInt] = new IntRange(BigInteger.Zero, new BigInteger(4294967295L));
        IntRanges[AtomicType.UnsignedLong] = new IntRange(BigInteger.Zero, BigInteger.Parse("18446744073709551615", CultureInfo.InvariantCulture));
        IntRanges[AtomicType.NonNegativeInteger] = new IntRange(BigInteger.Zero, null);
        IntRanges[AtomicType.PositiveInteger] = new IntRange(BigInteger.One, null);
        IntRanges[AtomicType.NonPositiveInteger] = new IntRange(null, BigInteger.Zero);
        IntRanges[AtomicType.NegativeInteger] = new IntRange(null, new BigInteger(-1));
    }

    private static readonly AtomicCaster Instance = new AtomicCaster();

    private AtomicCaster()
    { }


    private static XPathException NotAllowed(AtomicType source, AtomicType target)
    {
        return XPathException.Type("Cannot cast " + source.QualifiedName + " to " + target.QualifiedName);
    }


    private static XPathException Invalid(string value, AtomicType target)
    {
        return XPathException.InvalidValue("'" + value + "' is not a valid " + target.QualifiedName);
    }

    private static bool IsStringSource(AtomicType type)
    {
        return type == AtomicType.UntypedAtomic || type.IsStringFamily;
    }

    /// <summary>
    /// Create a value of an integer type after checking the value space bounds
    /// of the derived integer types (XSD 1.1 part 2, section 3.4.13 ff.). xs:integer
    /// itself has no bounds.
    /// </summary>
    private static XdmAtomic CheckIntegerRange(BigInteger value, AtomicType target)
    {
        var range = IntRanges.GetValueOrDefault(target);
        if (range != null &&
            ((range.Lo != null && value.CompareTo(range.Lo) < 0) ||
            (range.Hi != null && value.CompareTo(range.Hi) > 0)))
            throw XPathException.InvalidValue("Value " + value + " is outside the range of " + target.QualifiedName);
        return XdmAtomic.Of(target, value);
    }

    /// <summary>Convert a finite double to the integer obtained by truncation.</summary>
    internal static BigInteger TruncateToBigInteger(double d)
    {
        if (d > -TwoPow63 && d < TwoPow63)
            return new BigInteger((long)d);
        return BigDecimal.FromDouble(d).ToBigInteger();
    }

    /// <summary>
    /// Apply the whitespace facet of a type derived from xs:string and check its
    /// lexical space.
    /// </summary>
    private static XdmAtomic CastToDerivedString(string lexical, AtomicType target)
    {
        switch (target)
        {
            case AtomicType.String:
                return XdmAtomic.String(lexical);
            case AtomicType.NormalizedString:
                return XdmAtomic.Of(target, XsdLexical.ReplaceWhitespace(lexical));
            default:
                break;
        }
        var s = XsdLexical.CollapseWhitespace(lexical);
        var valid = (target) switch
        {
            AtomicType.Token => true,
            AtomicType.Language => XsdLexical.IsLanguage(s),
            AtomicType.NmToken => XsdLexical.IsNmtoken(s),
            AtomicType.Name => XsdLexical.IsName(s),
            AtomicType.NCName or AtomicType.Id or AtomicType.IdRef or AtomicType.Entity => XsdLexical.IsNCName(s),
            _ => throw new InvalidOperationException("Not a string type: " + target),
        };
        if (!valid)
            throw Invalid(lexical, target);
        return XdmAtomic.Of(target, s);
    }

    /// <summary>
    /// Cast a string to xs:QName. The whitespace is collapsed and the result
    /// must be a lexical QName. An unprefixed name gets the default element
    /// namespace of the static context (no namespace without a static context);
    /// a prefix is resolved against the statically known namespaces, and the
    /// prefix <c>xml</c> is bound implicitly if the context does not
    /// declare it.
    /// </summary>
    private static XdmAtomic CastStringToQName(string value, StaticContext? staticCtx)
    {
        var s = XsdLexical.CollapseWhitespace(value);
        if (!XsdLexical.IsQNameLexical(s))
            throw Invalid(value, AtomicType.QName);
        var colon = s.IndexOf(':');
        if (colon < 0)
        {
            var innerNs = staticCtx == null ? "" : staticCtx.DefaultElementNamespace;
            return XdmAtomic.QName(new XdmQName(innerNs, s, ""));
        }
        var prefix = s[0..colon];
        var ns = staticCtx == null ? null : staticCtx.GetNamespaceUri(prefix);
        if (ns == null && "xml".Equals(prefix))
            ns = XdmConstants.NsXml;
        if (ns == null)
            throw XPathException.Of("FONS0004", "No namespace is bound to the prefix '" + prefix + "'");
        return XdmAtomic.QName(new XdmQName(ns, s[(colon + 1)..], prefix));
    }

    private static bool IsXsd10(StaticContext? staticCtx)
    {
        return staticCtx != null && staticCtx.XsdVersion == XsdVersion.V10;
    }

    private static bool HasYearZero(string s)
    {
        // The year of a gYear/gYearMonth lexical: optional '-', then digits
        var i = s.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
        var start = i;
        while (i < s.Length && s[i] >= '0' && s[i] <= '9')
        {
            if (s[i] != '0')
                return false;
            i++;
        }
        return i > start;
    }

    /// <summary>
    /// Cast from a string-like value (string family or untypedAtomic) to a target
    /// that is not xs:string/xs:untypedAtomic or a type derived from xs:string.
    /// </summary>
    private static XdmAtomic CastFromStringLike(string valueText, AtomicType target, StaticContext? staticCtx)
    {
        if (target == AtomicType.QName)
            return CastStringToQName(valueText, staticCtx);

        var s = XsdLexical.CollapseWhitespace(valueText);
        if (target.IsIntegerFamily)
        {
            if (!XsdLexical.IsIntegerLexical(s))
                throw Invalid(valueText, target);
            BigInteger value;
            if (s.Length <= 18)
                value = new BigInteger(long.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
            else
                value = BigInteger.Parse(s, CultureInfo.InvariantCulture);
            return CheckIntegerRange(value, target);
        }
        if (target.IsDateTimeFamily)
        {
            // XSD 1.0 prohibits the year 0000; XSD 1.1 reads it as 1 BCE
            if ((target == AtomicType.GYear || target == AtomicType.GYearMonth) &&
                IsXsd10(staticCtx) &&
                HasYearZero(s))
                throw XPathException.InvalidValue("The year 0000 is not allowed in XSD 1.0: '" + valueText + "'");
            var dt = XdmDateTimeValue.Parse(target, s);
            if (target == AtomicType.DateTimeStamp && !dt.HasTimezone)
                throw XPathException.InvalidValue("An xs:dateTimeStamp requires a timezone: '" + valueText + "'");
            return XdmAtomic.Of(target, dt);
        }
        if (target.IsDurationFamily)
            return XdmAtomic.Of(target, XdmDurationValue.Parse(target, s));

        switch (target)
        {
            case AtomicType.AnyUri:
                if (!XsdLexical.IsAnyUriLexical(s))
                    throw Invalid(valueText, target);
                return XdmAtomic.AnyUri(s);
            case AtomicType.Boolean:
                switch (s)
                {
                    case "true":
                    case "1":
                        return XdmAtomic.True;
                    case "false":
                    case "0":
                        return XdmAtomic.False;
                    default:
                        throw Invalid(valueText, target);
                }
            case AtomicType.Decimal:
                if (!XsdLexical.IsDecimalLexical(s))
                    throw Invalid(valueText, target);
                return XdmAtomic.Decimal(BigDecimal.Parse(s));
            case AtomicType.Double:
                return CastCollapsedToDouble(valueText, s, staticCtx);
            case AtomicType.Float:
                // "+INF" was added in XSD 1.1
                if (!XsdLexical.IsDoubleLexical(s) || (IsXsd10(staticCtx) && s.Equals("+INF")))
                    throw Invalid(valueText, target);
                return XdmAtomic.Float(ParseFloatImpl(s));
            case AtomicType.HexBinary:
                {
                    var bytes = XsdLexical.DecodeHex(s);
                    if (bytes == null)
                        throw Invalid(valueText, target);
                    return XdmAtomic.Of(target, bytes);
                }
            case AtomicType.Base64Binary:
                {
                    var bytes = XsdLexical.DecodeBase64(s);
                    if (bytes == null)
                        throw Invalid(valueText, target);
                    return XdmAtomic.Of(target, bytes);
                }
            default:
                throw new InvalidOperationException("Unhandled target type " + target);
        }
    }

    private static double ParseDoubleImpl(string s)
    {
        switch (s)
        {
            case "INF":
            case "+INF":
                return double.PositiveInfinity;
            case "-INF":
                return double.NegativeInfinity;
            case "NaN":
                return double.NaN;
            default:
                return double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// The value of an xs:double lexical form without an atomic value, as the cast of the string to
    /// xs:double gives it.
    /// </summary>
    public static double ParseDoubleLexical(string s)
    {
        return ParseDoubleImpl(s);
    }

    /// <summary>The cast of a whitespace-collapsed string to xs:double.</summary>
    private static XdmAtomic CastCollapsedToDouble(string value, string s, StaticContext? staticCtx)
    {
        // "+INF" was added in XSD 1.1
        if (!XsdLexical.IsDoubleLexical(s) || (IsXsd10(staticCtx) && s.Equals("+INF")))
            throw Invalid(value, AtomicType.Double);
        return XdmAtomic.Double(ParseDoubleImpl(s));
    }

    /// <summary>
    /// Like <c>ParseDouble</c> for xs:float; the number is parsed
    /// directly in single precision, so it is rounded only once.
    /// </summary>
    private static float ParseFloatImpl(string s)
    {
        switch (s)
        {
            case "INF":
            case "+INF":
                return float.PositiveInfinity;
            case "-INF":
                return float.NegativeInfinity;
            case "NaN":
                return float.NaN;
            default:
                // Parsing directly at single precision avoids double rounding
                return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Cast a numeric or xs:boolean value to a non-string target (F&amp;O 3.1
    /// section 19):
    /// <ul>
    /// <li>xs:boolean: <c>false</c> for zero and NaN, <c>true</c>
    /// otherwise.</li>
    /// <li>xs:integer and its subtypes: decimals and floating point values are
    /// truncated towards zero, a boolean becomes 1 or 0; the range of the
    /// target is checked.</li>
    /// <li>xs:decimal: a floating point value is converted exactly (its binary
    /// value written in decimal), negative zero becomes 0; a boolean becomes
    /// 1 or 0.</li>
    /// <li>xs:double and xs:float: numeric conversion with a single rounding,
    /// a boolean becomes 1 or 0.</li>
    /// </ul>
    /// </summary>
    private static XdmAtomic CastNumericOrBoolean(XdmAtomic value, AtomicType target)
    {
        var source = value.Type;
        var payload = value.Value;
        if (target == AtomicType.Boolean)
        {
            if (payload is BigInteger bi)
                return XdmAtomic.Bool(bi.Signum != 0);
            if (payload is BigDecimal bd)
                return XdmAtomic.Bool(bd.Signum != 0);
            var d = value.GetAsDouble();
            return XdmAtomic.Bool(d != 0 && !double.IsNaN(d));
        }
        if (target.IsIntegerFamily)
        {
            BigInteger @int;
            if (payload is BigInteger bi)
                @int = bi;
            else
                if (payload is BigDecimal bd)
                    @int = bd.ToBigInteger();
                else
                    if (payload is bool @bool)
                        @int = @bool ? BigInteger.One : BigInteger.Zero;
                    else
                    {
                        var d = value.GetAsDouble();
                        if (double.IsNaN(d) || double.IsInfinity(d))
                            throw XPathException.Of("FOCA0002", "Cannot cast " + value.Lexical + " to " + target.QualifiedName);
                        @int = TruncateToBigInteger(d);
                    }
            return CheckIntegerRange(@int, target);
        }
        switch (target)
        {
            case AtomicType.Decimal:
                if (payload is BigInteger bi)
                    return XdmAtomic.Decimal(new BigDecimal(bi));
                if (payload is BigDecimal)
                    return XdmAtomic.Of(AtomicType.Decimal, payload);
                if (payload is bool @bool)
                    return XdmAtomic.Decimal(@bool ? BigDecimal.One : BigDecimal.Zero);
                {
                    var d = value.GetAsDouble();
                    if (double.IsNaN(d) || double.IsInfinity(d))
                        throw XPathException.Of("FOCA0002", "Cannot cast " + value.Lexical + " to xs:decimal");
                    // Exact conversion: the numerically closest decimal is the value
                    // itself
                    return XdmAtomic.Decimal(d == 0 ? BigDecimal.Zero : BigDecimal.FromDouble(d));
                }
            case AtomicType.Double:
                if (payload is bool doubleFlag)
                    return XdmAtomic.Double(doubleFlag ? 1 : 0);
                return XdmAtomic.Double(value.GetAsDouble());
            case AtomicType.Float:
                if (payload is bool floatBool)
                    return XdmAtomic.Float(floatBool ? 1 : 0);
                return XdmAtomic.Float(ToFloat(value));
            default:
                throw NotAllowed(source, target);
        }
    }

    internal static float ToFloat(XdmAtomic value)
    {
        var payload = value.Value;
        if (payload is float @float)
            return @float;
        if (payload is double @double)
            return (float)@double;
        if (payload is BigInteger bi)
            return bi.ToSingle();
        if (payload is BigDecimal bd)
            return bd.ToSingle();
        throw new InvalidOperationException("Not numeric: " + value.Type);
    }

    /// <summary>
    /// Cast an atomic value to a built-in atomic type (XPath 3.1 section 3.14.2,
    /// F&amp;O 3.1 section 19). In this order:
    /// <ul>
    /// <li>A value of exactly the target type is returned unchanged.</li>
    /// <li>xs:anyAtomicType and xs:NOTATION as target raise XPST0080, xs:error
    /// raises FORG0001. For xs:numeric a numeric value is returned unchanged,
    /// anything else is cast to xs:double. xs:string and xs:untypedAtomic take
    /// the canonical lexical form.</li>
    /// <li>Other types derived from xs:string apply their whitespace facet to
    /// the lexical form and check its lexical space.</li>
    /// <li>From xs:untypedAtomic or the string family, the collapsed string is
    /// parsed in the lexical space of the target (XSD 1.0 or 1.1 rules, see
    /// the class description).</li>
    /// <li>From numeric or xs:boolean: truncation for integer targets, an exact
    /// conversion to xs:decimal, zero and NaN as <c>false</c>.</li>
    /// <li>Between date/time types and between duration types the cast is
    /// delegated to DateTimeOps.cast.</li>
    /// <li>Between xs:hexBinary and xs:base64Binary the bytes are kept.</li>
    /// <li>xs:NOTATION to xs:QName keeps the name.</li>
    /// <li>Every other combination is XPTY0004.</li>
    /// </ul>
    /// </summary>
    public static XdmAtomic Cast(XdmAtomic value, AtomicType target, StaticContext? staticCtx)
    {
        var source = value.Type;
        if (source == target)
            return value.WithSchemaType(null);
        switch (target)
        {
            case AtomicType.AnyAtomicType:
            case AtomicType.Notation:
                throw XPathException.Of("XPST0080", "Cannot cast to the abstract type " + target.QualifiedName);
            case AtomicType.Error:
                throw XPathException.InvalidValue("No value can be cast to xs:error");
            case AtomicType.Numeric:
                if (value.IsNumeric)
                    return value;
                return Cast(value, AtomicType.Double, staticCtx);
            case AtomicType.UntypedAtomic:
                return XdmAtomic.Untyped(value.Lexical);
            case AtomicType.String:
                return XdmAtomic.String(value.Lexical);
            default:
                break;
        }
        if (target.IsStringFamily)
            return CastToDerivedString(value.Lexical, target);

        if (IsStringSource(source))
            return CastFromStringLike(value.StringValue, target, staticCtx);

        if (source.IsNumeric || source == AtomicType.Boolean)
            return CastNumericOrBoolean(value, target);

        if ((source.IsDateTimeFamily && target.IsDateTimeFamily) ||
            (source.IsDurationFamily && target.IsDurationFamily))
            return DateTimeOps.Cast(value, target);

        if (source.IsBinary && target.IsBinary)
            return XdmAtomic.Of(target, value.Value);

        if (source == AtomicType.Notation && target == AtomicType.QName)
            return XdmAtomic.QName((XdmQName)value.Value);

        throw NotAllowed(source, target);
    }

    /// <summary>Check if a value can be cast to a target type.</summary>
    public static bool IsCastable(XdmAtomic value, AtomicType target, StaticContext? staticCtx)
    {
        try
        {
            Cast(value, target, staticCtx);
            return true;
        }
        catch (XPathException ex)
        {
            if ("XPST0080".Equals(ex.Code))
                throw;
            return false;
        }
    }

    /// <summary>
    /// Cast a string (as from xs:untypedAtomic or a constructor function) to the
    /// target type.
    /// </summary>
    /// <summary>
    /// Cast a string (as from xs:untypedAtomic) to xs:double: the result of
    /// StaticContext) of an xs:untypedAtomic value with this
    /// string to xs:double, without the dispatch on source and target type.
    /// </summary>
    public static XdmAtomic CastStringToDouble(string value, StaticContext? staticCtx)
    {
        return CastCollapsedToDouble(value, XsdLexical.CollapseWhitespace(value), staticCtx);
    }

    /// <summary>Cast a string to a target type, as a cast of an xs:string value.</summary>
    public static XdmAtomic CastFromString(string value, AtomicType target, StaticContext? staticCtx)
    {
        return Cast(XdmAtomic.String(value), target, staticCtx);
    }
}
