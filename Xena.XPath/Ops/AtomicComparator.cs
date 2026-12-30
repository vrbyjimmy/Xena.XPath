// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Ops;

/// <summary>
/// Comparison of atomic values: value comparisons, general comparisons,
/// ordering for sort/min/max, the eq-equality of distinct-values and index-of,
/// op:same-key for maps, and fn:deep-equal. Owner: atomic-values workstream.
/// </summary>
public sealed class AtomicComparator
{
    /// <summary>The comparison classes; only values of the same class are comparable.</summary>
    private enum CmpClass
    {
        Numeric,
        String,
        Boolean,
        Datetime,
        Duration,
        QName,
        Notation,
        HexBinary,
        Base64Binary
    }

    /// <summary>Result of a comparison involving NaN: unordered.</summary>
    private static readonly int Unordered = int.MinValue;
    private const double TwoPow63 = 9.223372036854775808E18;
    private static readonly double? NanKey = (double.NaN);

    /// <summary>
    /// Map key of a numeric value; the value is the canonical form of
    /// <c>AtomicComparator.GetCanonicalNumber</c>, so record equality is
    /// equality of the exact mathematical value.
    /// </summary>
    private sealed record NumericKey(object Value)
    { }

    /// <summary>
    /// Map key of a string, xs:anyURI or xs:untypedAtomic value: equal by
    /// codepoints, whatever the type.
    /// </summary>
    private sealed record StringKey(string Value)
    { }

    /// <summary>Map key of an xs:boolean value.</summary>
    private sealed record BooleanKey(bool Value)
    { }

    /// <summary>
    /// Map key of an xs:QName or xs:NOTATION value: equal by namespace URI and
    /// local name, as defined by XdmQName; a QName never equals a
    /// NOTATION.
    /// </summary>
    private sealed record QNameKey(bool Notation, XdmQName Name)
    { }

    /// <summary>
    /// Map key of a duration value: months and seconds, the seconds with
    /// trailing zeros stripped, so that durations of any duration type with the
    /// same value are equal.
    /// </summary>
    private sealed record DurationKey(long Months, BigDecimal Seconds)
    { }

    /// <summary>
    /// Map key of a binary value: equal by content, but an xs:hexBinary never
    /// equals an xs:base64Binary.
    /// </summary>
    private sealed class BinaryKey
    {
        private readonly bool base64;
        private readonly byte[] bytes;

        internal BinaryKey(bool base64, byte[] bytes)
        {
            this.base64 = base64;
            this.bytes = bytes;
        }


        public override bool Equals(object? o)
        {
            return o is BinaryKey other && this.base64 == other.base64 && this.bytes.AsSpan().SequenceEqual(other.bytes);
        }

        public override int GetHashCode()
        {
            return Arith.GetArrayHashCode(this.bytes) * 31 + (this.base64 ? 1 : 0);
        }
    }

    /// <summary>
    /// Date/time map key. Equality is eq with timezone presence taken into
    /// account. The payload class offers no normalised form, so the hash code is
    /// only per type and timezone presence.
    /// </summary>
    private sealed class DateTimeKey
    {
        private readonly AtomicType prim;
        private readonly bool hasTZ;
        private readonly XdmDateTimeValue value;

        internal DateTimeKey(AtomicType prim, bool hasTZ, XdmDateTimeValue value)
        {
            this.prim = prim;
            this.hasTZ = hasTZ;
            this.value = value;
        }


        public override bool Equals(object? o)
        {
            if (this == o)
                return true;
            if (!(o is DateTimeKey other))
                return false;
            // Both with or both without timezone: the implicit timezone cancels out
            return this.prim == other.prim &&
                this.hasTZ == other.hasTZ &&
                this.value.CompareTo(other.value, this.prim, 0) == 0;
        }

        public override int GetHashCode()
        {
            return this.prim.GetHashCode() * 31 + (this.hasTZ ? 1 : 0);
        }
    }

    /// <summary>Bucket key of a numeric value, see getDistinctBucketKey.</summary>
    private sealed record NumericBucket(double Value)
    { }

    /// <summary>Bucket key of a string-like value, see getDistinctBucketKey.</summary>
    private sealed record StringBucket(object Key)
    { }

    /// <summary>A pair of items or sequences still to compare in fn:deep-equal.</summary>
    private sealed record DeepPair(object Left, object Right)
    { }

    private static readonly AtomicComparator Instance = new AtomicComparator();

    private AtomicComparator()
    { }

    /// <summary>
    /// Map an atomic type to its comparison class. All numeric types share one
    /// class, and so do the string family, xs:untypedAtomic and xs:anyURI (which
    /// compare as strings; XPath 3.1 appendix B.1 promotes xs:anyURI to
    /// xs:string). All date/time types share one class; whether two of them are
    /// comparable is checked in <c>IsComparable</c>.
    /// </summary>
    private static CmpClass GetClass(AtomicType type)
    {
        if (type.IsNumeric)
            return CmpClass.Numeric;
        if (type.IsStringFamily || type == AtomicType.UntypedAtomic || type == AtomicType.AnyUri)
            return CmpClass.String;
        if (type.IsDateTimeFamily)
            return CmpClass.Datetime;
        if (type.IsDurationFamily)
            return CmpClass.Duration;
        return (type) switch
        {
            AtomicType.Boolean => CmpClass.Boolean,
            AtomicType.QName => CmpClass.QName,
            AtomicType.Notation => CmpClass.Notation,
            AtomicType.HexBinary => CmpClass.HexBinary,
            AtomicType.Base64Binary => CmpClass.Base64Binary,
            _ => throw new InvalidOperationException("No comparison class for " + type),
        };
    }


    private static AtomicType GetDateTimePrimitive(AtomicType type)
    {
        return type == AtomicType.DateTimeStamp ? AtomicType.DateTime : type;
    }

    private static bool IsOrdering(ComparisonOp op)
    {
        return (op) switch
        {
            ComparisonOp.ValueLt or ComparisonOp.ValueLe or ComparisonOp.ValueGt or ComparisonOp.ValueGe or ComparisonOp.GeneralLt or ComparisonOp.GeneralLe or ComparisonOp.GeneralGt or ComparisonOp.GeneralGe => true,
            _ => false,
        };
    }

    private static bool IsComparable(XdmAtomic left, XdmAtomic right, bool order)
    {
        var leftType = left.Type;
        var rightType = right.Type;
        var @class = GetClass(leftType);
        if (@class != GetClass(rightType))
            return false;
        switch (@class)
        {
            case CmpClass.Datetime:
                {
                    var prim = GetDateTimePrimitive(leftType);
                    if (prim != GetDateTimePrimitive(rightType))
                        return false;
                    return !order || prim == AtomicType.DateTime || prim == AtomicType.Date || prim == AtomicType.Time;
                }
            case CmpClass.Duration:
                return !order ||
                    (leftType == AtomicType.YearMonthDuration && rightType == AtomicType.YearMonthDuration) ||
                    (leftType == AtomicType.DayTimeDuration && rightType == AtomicType.DayTimeDuration);
            case CmpClass.QName:
            case CmpClass.Notation:
                return !order;
            default:
                return true;
        }
    }

    private static int CompareDoubles(double a, double b)
    {
        if (double.IsNaN(a) || double.IsNaN(b))
            return Unordered;
        // Not Double.compare: -0 and 0 are equal
        return a < b ? -1 : a > b ? 1 : 0;
    }


    private static BigDecimal ToBigDecimal(object payload)
    {
        return payload is BigDecimal bd ? bd : new BigDecimal((BigInteger)payload);
    }

    /// <summary>
    /// Compare two numeric values after numeric type promotion (XPath 3.1
    /// appendix B.1): integers and decimals are compared exactly, otherwise as
    /// xs:double if either value is a double, else in float space (each value
    /// rounded to xs:float once).
    /// </summary>
    private static int CompareNumeric(XdmAtomic left, XdmAtomic right)
    {
        var l = left.Value;
        var r = right.Value;
        if (l is BigInteger li && r is BigInteger ri)
        {
            // Optimisation: integers that fit into an int (positions, string lengths, counts) or a long
            // are compared as such; BigInteger.compareTo compares the magnitude arrays
            var lBits = li.GetBitLength();
            var rBits = ri.GetBitLength();
            if (lBits < 32 && rBits < 32)
                return li.LongValue().CompareTo(ri.LongValue());
            if (lBits < 64 && rBits < 64)
                return li.LongValue().CompareTo(ri.LongValue());
            return li.CompareTo(ri);
        }
        var lExact = l is BigInteger || l is BigDecimal;
        var rExact = r is BigInteger || r is BigDecimal;
        if (lExact && rExact)
            return ToBigDecimal(l).CompareTo(ToBigDecimal(r));
        if (l is double || r is double)
            return CompareDoubles(left.GetAsDouble(), right.GetAsDouble());
        // At least one float and no double: compare in float space
        return CompareDoubles(AtomicCaster.ToFloat(left), AtomicCaster.ToFloat(right));
    }

    private static int CompareStrings(string left, string right, ICollation? collation)
    {
        return (collation == null ? CollationRegistry.Codepoint : collation).Compare(left, right);
    }

    private static bool StringsEqual(string left, string right, ICollation? collation)
    {
        if (collation == null || collation == CollationRegistry.Codepoint)
            return left.Equals(right);
        return collation.Compare(left, right) == 0;
    }

    /// <summary>
    /// Compare two durations (F&amp;O 3.1 section 8.2). Two
    /// xs:yearMonthDuration values are ordered by months, two
    /// xs:dayTimeDuration values by seconds. Any other pair (involving
    /// xs:duration or mixing the two subtypes) only has equality: months and
    /// seconds both equal.
    /// </summary>
    private static int CompareDurations(XdmAtomic left, XdmAtomic right)
    {
        var l = (XdmDurationValue)left.Value;
        var r = (XdmDurationValue)right.Value;
        var leftType = left.Type;
        var rightType = right.Type;
        if (leftType == AtomicType.YearMonthDuration && rightType == AtomicType.YearMonthDuration)
            return l.Months.CompareTo(r.Months);
        if (leftType == AtomicType.DayTimeDuration && rightType == AtomicType.DayTimeDuration)
            return l.Seconds.CompareTo(r.Seconds);
        // Only equality is defined
        return l.Months == r.Months && l.Seconds.CompareTo(r.Seconds) == 0 ? 0 : 1;
    }

    /// <summary>Compare two values already known to be comparable.</summary>
    private static int CompareComparable(XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        switch (GetClass(left.Type))
        {
            case CmpClass.Numeric:
                return CompareNumeric(left, right);
            case CmpClass.String:
                return CompareStrings(left.StringValue, right.StringValue, collation);
            case CmpClass.Boolean:
                return left.BooleanValue.CompareTo(right.BooleanValue);
            case CmpClass.Datetime:
                return ((XdmDateTimeValue)left.Value).CompareTo((XdmDateTimeValue)right.Value, GetDateTimePrimitive(left.Type), ctx.ImplicitTimezoneMinutes);
            case CmpClass.Duration:
                return CompareDurations(left, right);
            case CmpClass.QName:
            case CmpClass.Notation:
                return left.Value.Equals(right.Value) ? 0 : 1;
            case CmpClass.HexBinary:
            case CmpClass.Base64Binary:
                return Arith.CompareUnsigned((byte[])left.Value, (byte[])right.Value);
            default:
                throw new InvalidOperationException();
        }
    }

    /// <summary>
    /// Turn a comparison result into the boolean of an operator. An unordered
    /// result (NaN involved) makes every operator <c>false</c> except
    /// <c>ne</c> and <c>!=</c>, as IEEE 754 requires.
    /// </summary>
    private static bool ApplyOp(ComparisonOp op, int cmp)
    {
        if (cmp == Unordered)
            return op == ComparisonOp.ValueNe || op == ComparisonOp.GeneralNe;
        return (op) switch
        {
            ComparisonOp.ValueEq or ComparisonOp.GeneralEq => cmp == 0,
            ComparisonOp.ValueNe or ComparisonOp.GeneralNe => cmp != 0,
            ComparisonOp.ValueLt or ComparisonOp.GeneralLt => cmp < 0,
            ComparisonOp.ValueLe or ComparisonOp.GeneralLe => cmp <= 0,
            ComparisonOp.ValueGt or ComparisonOp.GeneralGt => cmp > 0,
            ComparisonOp.ValueGe or ComparisonOp.GeneralGe => cmp >= 0,
            _ => throw new ArgumentException("Not a value or general comparison: " + op),
        };
    }


    private static XPathException NotComparable(XdmAtomic left, XdmAtomic right, string what)
    {
        return XPathException.Type("Values of type " +
            left.Type.QualifiedName +
            " and " +
            right.Type.QualifiedName +
            " cannot be compared " +
            what);
    }

    private static bool IsEqualityOp(ComparisonOp op)
    {
        return op == ComparisonOp.ValueEq || op == ComparisonOp.GeneralEq;
    }

    private static bool IsInequalityOp(ComparisonOp op)
    {
        return op == ComparisonOp.ValueNe || op == ComparisonOp.GeneralNe;
    }

    /// <summary>
    /// Value comparison of two atomic values, any operator flavour. Equality and inequality of two
    /// strings are decided by ICollation) (for the codepoint
    /// collation String.equals(Object)), which gives the same result as an order of 0 under
    /// the collation.
    /// </summary>
    private static bool CompareAtomics(ComparisonOp op, XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        if (!IsComparable(left, right, IsOrdering(op)))
            throw NotComparable(left, right, "with " + op);
        if (GetClass(left.Type) == CmpClass.String)
        {
            // Optimisation for the common string (in)equality: String.equals instead of the code point
            // order loop of the collation
            if (IsEqualityOp(op))
                return StringsEqual(left.StringValue, right.StringValue, collation);
            if (IsInequalityOp(op))
                return !StringsEqual(left.StringValue, right.StringValue, collation);
        }
        return ApplyOp(op, CompareComparable(left, right, collation, ctx));
    }


    private static AtomicType GetUntypedTarget(AtomicType other)
    {
        if (other.IsNumeric)
            return AtomicType.Double;
        if (other.IsDerivedFrom(AtomicType.DayTimeDuration))
            return AtomicType.DayTimeDuration;
        if (other.IsDerivedFrom(AtomicType.YearMonthDuration))
            return AtomicType.YearMonthDuration;
        var e = other;
        while (e.Parent is { } parent && parent != AtomicType.AnyAtomicType)
            e = parent;
        return e;
    }

    /// <summary>
    /// Cast an xs:untypedAtomic operand of a general comparison to the type
    /// chosen for it, using the static context for xs:QName prefixes.
    /// </summary>
    private static XdmAtomic CastUntyped(XdmAtomic untyped, AtomicType target, DynamicContext ctx)
    {
        try
        {
            return AtomicCaster.Cast(untyped, target, ctx.StaticContext);
        }
        catch (XPathException ex)
        {
            // A prefix not bound in the static context stays FONS0004 (F&O 3.1, casting to xs:QName)
            if ("FORG0001".Equals(ex.Code) || "FONS0004".Equals(ex.Code))
                throw;
            throw new XPathException("FORG0001", "Cannot convert '" +
                untyped.StringValue +
                "' to " +
                target.QualifiedName +
                " for a general comparison", ex);
        }
    }

    /// <summary>One pair of a general comparison, XPath 3.1 rules.</summary>
    private static bool GeneralPair(ComparisonOp op, XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        var l = left;
        var r = right;
        var lu = l.Type == AtomicType.UntypedAtomic;
        var ru = r.Type == AtomicType.UntypedAtomic;
        if (lu != ru)
        {
            // Exactly one is untyped; two untyped values compare as strings
            if (lu)
            {
                var target = GetUntypedTarget(r.Type);
                if (target != AtomicType.String)
                    l = CastUntyped(l, target, ctx);
            }
            else
            {
                var target = GetUntypedTarget(l.Type);
                if (target != AtomicType.String)
                    r = CastUntyped(r, target, ctx);
            }
        }
        return CompareAtomics(op, l, r, collation, ctx);
    }

    /// <summary>fn:number on an atomic value.</summary>
    private static double ToNumberImpl(XdmAtomic value)
    {
        if (value.IsNumeric)
            return value.GetAsDouble();
        var type = value.Type;
        if (type == AtomicType.Boolean)
            return value.BooleanValue ? 1 : 0;
        if (value.IsStringLike)
        {
            var s = XsdLexical.CollapseWhitespace(value.StringValue);
            if (XsdLexical.IsDoubleLexical(s))
                return AtomicCaster.Cast(XdmAtomic.String(s), AtomicType.Double, null).GetAsDouble();
        }
        return double.NaN;
    }

    private static bool ApplyDoubleOp(ComparisonOp op, double a, double b)
    {
        return ApplyOp(op, CompareDoubles(a, b));
    }

    /// <summary>
    /// One pair of a general comparison for = and != in XPath 1.0 compatibility
    /// mode.
    /// </summary>
    private static bool GeneralPair10(ComparisonOp op, XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        if (left.IsNumeric || right.IsNumeric)
            return ApplyDoubleOp(op, ToNumberImpl(left), ToNumberImpl(right));
        var leftType = left.Type;
        var rightType = right.Type;
        var lu = leftType == AtomicType.UntypedAtomic;
        var ru = rightType == AtomicType.UntypedAtomic;
        if (leftType.IsStringFamily || rightType.IsStringFamily || (lu && ru))
        {
            // Optimisation: (in)equality without the order, as in _compareAtomics
            if (IsEqualityOp(op))
                return StringsEqual(left.Lexical, right.Lexical, collation);
            if (IsInequalityOp(op))
                return !StringsEqual(left.Lexical, right.Lexical, collation);
            return ApplyOp(op, CompareStrings(left.Lexical, right.Lexical, collation));
        }
        if (lu)
            return CompareAtomics(op, CastUntyped(left, rightType, ctx), right, collation, ctx);
        if (ru)
            return CompareAtomics(op, left, CastUntyped(right, leftType, ctx), collation, ctx);
        return CompareAtomics(op, left, right, collation, ctx);
    }

    private static bool IsSingleBoolean(XdmSequence seq)
    {
        return seq.Count == 1 &&
            seq[0] is XdmAtomic atomic &&
            atomic.Type == AtomicType.Boolean;
    }

    /// <summary>
    /// The boolean value of an operand in rule 1 of the XPath 1.0 compatibility
    /// rules. A sequence of more than one item can only stem from a node-set
    /// (whose boolean value is <c>true</c> when non-empty), so it is not
    /// treated as an error.
    /// </summary>
    private static bool ToBoolean10(XdmSequence seq)
    {
        if (seq.Count > 1)
            return true;
        return Atomizer.GetEffectiveBooleanValue(seq);
    }

    /// <summary>
    /// General comparison in XPath 1.0 compatibility mode (XPath 3.1 section
    /// 3.7.2). If either operand is a single xs:boolean, both operands are
    /// reduced to booleans (see <c>ToBoolean10</c>) and compared once
    /// (<c>false</c> before <c>true</c>). Otherwise the ordering
    /// operators convert every item with <c>ToNumber</c> and compare
    /// as doubles; <c>=</c> and <c>!=</c> compare the pairs with
    /// <c>GeneralPair10</c>. The result is <c>true</c> as soon as one
    /// pair satisfies the operator.
    /// </summary>
    private static bool GeneralCompare10(ComparisonOp op, XdmSequence left, XdmSequence right, ICollation? collation, DynamicContext ctx)
    {
        if (IsSingleBoolean(left) || IsSingleBoolean(right))
        {
            var lFlag = ToBoolean10(left);
            var rFlag = ToBoolean10(right);
            return ApplyOp(op, lFlag.CompareTo(rFlag));
        }
        if (IsOrdering(op))
        {
            var rightNums = new double[right.Count];
            for (var j = 0; j < rightNums.Length; ++j)
                rightNums[j] = ToNumberImpl((XdmAtomic)right[j]);
            foreach (var l in left)
            {
                var lDouble = ToNumberImpl((XdmAtomic)l);
                foreach (var rDouble in rightNums)
                    if (ApplyDoubleOp(op, lDouble, rDouble))
                        return true;
            }
            return false;
        }
        var pairs = 0;
        foreach (var l in left)
            foreach (var r in right)
            {
                if ((++pairs & 0x3ff) == 0)
                    ctx.CheckInterrupt();
                if (GeneralPair10(op, (XdmAtomic)l, (XdmAtomic)r, collation, ctx))
                    return true;
            }
        return false;
    }


    private static object GetCanonicalNumber(object payload)
    {
        if (payload is BigInteger bi)
            return bi;
        BigDecimal bd;
        if (payload is BigDecimal dec)
            bd = dec;
        else
        {
            var d = Convert.ToDouble(payload, CultureInfo.InvariantCulture);
            if (double.IsNaN(d))
                return NanKey!;
            if (double.IsInfinity(d))
                return (d);
            if (d == Math.Round(d) && d > -TwoPow63 && d < TwoPow63)
                return new BigInteger((long)d);
            bd = BigDecimal.FromDouble(d);
        }
        if (bd.Signum == 0)
            return BigInteger.Zero;
        var stripped = bd.StripTrailingZeros();
        return stripped.Scale <= 0 ? stripped.ToBigInteger() : stripped;
    }

    /// <summary>Get the comparison key of a map key.</summary>
    public static object GetMapKey(XdmAtomic key)
    {
        var payload = key.Value;
        switch (GetClass(key.Type))
        {
            case CmpClass.Numeric:
                return new NumericKey(GetCanonicalNumber(payload));
            case CmpClass.String:
                return new StringKey((string)payload);
            case CmpClass.Boolean:
                return new BooleanKey(((bool?)payload).Value);
            case CmpClass.QName:
                return new QNameKey(false, (XdmQName)payload);
            case CmpClass.Notation:
                return new QNameKey(true, (XdmQName)payload);
            case CmpClass.HexBinary:
                return new BinaryKey(false, (byte[])payload);
            case CmpClass.Base64Binary:
                return new BinaryKey(true, (byte[])payload);
            case CmpClass.Duration:
                {
                    var dur = (XdmDurationValue)payload;
                    var secs = dur.Seconds;
                    return new DurationKey(dur.Months, secs.Signum == 0 ? BigDecimal.Zero : secs.StripTrailingZeros());
                }
            case CmpClass.Datetime:
                {
                    var dt = (XdmDateTimeValue)payload;
                    return new DateTimeKey(GetDateTimePrimitive(key.Type), dt.HasTimezone, dt);
                }
            default:
                throw new InvalidOperationException();
        }
    }

    /// <summary>
    /// Value comparison (eq, ne, lt, le, gt, ge) of two atomic values after
    /// untypedAtomic was cast to xs:string.
    /// </summary>
    public static bool ValueCompare(ComparisonOp op, XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        return CompareAtomics(op, left, right, collation, ctx);
    }

    /// <summary>
    /// General comparison (=, !=, &lt;, ...) of two already atomised sequences,
    /// with the XPath 3.1 rules for untypedAtomic operands (and the XPath 1.0
    /// rules when the static context asks for compatibility mode).
    /// <para/>
    /// Note for compatibility mode: rule 1 (an xs:boolean operand turns the other
    /// operand into its effective boolean value) is applied to the atomised
    /// operand here. A caller that has the original operand at hand and it
    /// contains nodes should apply that rule itself before atomising, since the
    /// effective boolean value of a node is always <c>true</c>.
    /// </summary>
    public static bool GeneralCompare(ComparisonOp op, XdmSequence left, XdmSequence right, ICollation? collation, DynamicContext ctx)
    {
        if (ctx.StaticContext.IsXPath10Compatibility)
            return GeneralCompare10(op, left, right, collation, ctx);
        var pairs = 0;
        foreach (var l in left)
            foreach (var r in right)
            {
                if ((++pairs & 0x3ff) == 0)
                    ctx.CheckInterrupt();
                if (GeneralPair(op, (XdmAtomic)l, (XdmAtomic)r, collation, ctx))
                    return true;
            }
        return false;
    }

    /// <summary>
    /// Order for fn:sort, fn:min, fn:max and order-by: like lt, with NaN sorting
    /// before every other number (and equal to NaN).
    /// </summary>
    public static int CompareForOrder(XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        if (!IsComparable(left, right, true))
            throw NotComparable(left, right, "for ordering");
        var cmp = CompareComparable(left, right, collation, ctx);
        if (cmp != Unordered)
            return Math.Sign(cmp);
        var leftNaN = double.IsNaN(left.GetAsDouble());
        var rightNaN = double.IsNaN(right.GetAsDouble());
        if (leftNaN && rightNaN)
            return 0;
        return leftNaN ? -1 : 1;
    }

    private static bool IsNaNImpl(XdmAtomic value)
    {
        var payload = value.Value;
        return (payload is double d && double.IsNaN(d)) || (payload is float f && double.IsNaN(f));
    }

    /// <summary>
    /// Equality as used by fn:distinct-values and fn:index-of (eq, but NaN equals
    /// NaN and incomparable types are simply unequal, never an error).
    /// </summary>
    public static bool IsEqualForDistinct(XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        if (!IsComparable(left, right, false))
            return false;
        // Optimisation for strings (fn:index-of, fn:distinct-values): String.equals instead of the
        // code point order loop of the collation
        if (GetClass(left.Type) == CmpClass.String)
            return StringsEqual(left.StringValue, right.StringValue, collation);
        var cmp = CompareComparable(left, right, collation, ctx);
        if (cmp == Unordered)
            return IsNaNImpl(left) && IsNaNImpl(right);
        return cmp == 0;
    }

    /// <summary>
    /// A hash key to confine the search for equal values with
    /// DynamicContext)
    /// to the values that can match.
    /// </summary>
    public static object? GetDistinctBucketKey(XdmAtomic value, ICollation? collation, bool narrow)
    {
        if (value.IsNumeric)
        {
            var d = value.GetAsDouble();
            if (double.IsNaN(d))
                return new NumericBucket(double.NaN);
            // A comparison with an xs:float happens in float space, where eq rounds
            // each value to xs:float once (not first to xs:double)
            if (narrow)
                d = AtomicCaster.ToFloat(value);
            if (d == 0)
                d = 0;
            return new NumericBucket(d);
        }
        if (value.IsStringLike)
            return new StringBucket(collation == null ? value.StringValue
                : collation.GetCollationKey(value.StringValue));
        return null;
    }

    /// <summary>
    /// Fail with FOTY0015 if a function item (other than a map or array) occurs
    /// anywhere in the sequence, including inside maps and arrays.
    /// </summary>
    private static void CheckNoFunctionItems(XdmSequence seq)
    {
        Deque<XdmSequence> stack = new();
        stack.Push(seq);
        while (stack.Count != 0)
            foreach (var item in stack.Pop())
                if (item is XdmArray array)
                {
                    for (var i = 0; i < array.Count; ++i)
                        stack.Push(array.Get(i));
                }
                else
                    if (item is XdmMap map)
                    {
                        foreach (var entry in map.AllEntries)
                            stack.Push(entry.Value);
                    }
                    else
                        if (item is IXdmFunction)
                            throw XPathException.Of("FOTY0015", "fn:deep-equal cannot compare function items");
    }


    private static List<IXdmNode> GetDeepEqualChildren(IXdmNode node)
    {
        var count = node.ChildCount;
        List<IXdmNode> ret = new(count);
        for (var i = 0; i < count; ++i)
        {
            var child = node.GetChildAtIndex(i);
            if (child.Kind == XdmNodeKind.Element || child.Kind == XdmNodeKind.Text)
                ret.Add(child);
        }
        return ret;
    }

    /// <summary>
    /// The attribute part of fn:deep-equal for two elements (F&amp;O 3.1 section
    /// 14.2.1): the same number of attributes, and for each attribute of the
    /// left element one with the same expanded name on the right whose string
    /// value is equal under the collation. Typed values are not compared.
    /// </summary>
    private static bool AttributesDeepEqual(IXdmNode left, IXdmNode right, ICollation? collation)
    {
        var count = left.AttributeCount;
        if (count != right.AttributeCount)
            return false;
        for (var i = 0; i < count; ++i)
        {
            var attr = left.GetAttributeAtIndex(i);
            var name = attr.Name;
            var other = right.GetAttribute(name!.NamespaceUri, name.LocalName);
            if (other == null || !StringsEqual(attr.StringValue, other.StringValue, collation))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Compare two nodes locally; child pairs that still need comparing are
    /// pushed onto the stack.
    /// </summary>
    private static bool NodesDeepEqual(IXdmNode left, IXdmNode right, ICollation? collation, Deque<DeepPair> stack)
    {
        if (left == right)
            return true;
        var kind = left.Kind;
        if (kind != right.Kind)
            return false;
        switch (kind)
        {
            case XdmNodeKind.Element:
                if (!left.Name!.Equals(right.Name) || !AttributesDeepEqual(left, right, collation))
                    return false;
                goto case XdmNodeKind.Document;
            case XdmNodeKind.Document:
                {
                    var lc = GetDeepEqualChildren(left);
                    var rc = GetDeepEqualChildren(right);
                    if (lc.Count != rc.Count)
                        return false;
                    for (var i = 0; i < lc.Count; ++i)
                        stack.Push(new DeepPair(lc[i], rc[i]));
                    return true;
                }
            case XdmNodeKind.Attribute:
            case XdmNodeKind.ProcessingInstruction:
            case XdmNodeKind.Namespace:
                return Equals(left.Name, right.Name) &&
                    StringsEqual(left.StringValue, right.StringValue, collation);
            default:
                // text, comment
                return StringsEqual(left.StringValue, right.StringValue, collation);
        }
        throw new System.Diagnostics.UnreachableException();
    }

    /// <summary>
    /// Atomic value equality of fn:deep-equal: like eq, but values that are not
    /// comparable are simply unequal, NaN equals NaN, and string-like values
    /// (including xs:anyURI and xs:untypedAtomic) are compared with the
    /// collation.
    /// </summary>
    private static bool AtomicsDeepEqual(XdmAtomic left, XdmAtomic right, ICollation? collation, DynamicContext ctx)
    {
        if (!IsComparable(left, right, false))
            return false;
        if (GetClass(left.Type) == CmpClass.String)
            return StringsEqual(left.StringValue, right.StringValue, collation);
        var cmp = CompareComparable(left, right, collation, ctx);
        if (cmp == Unordered)
            return IsNaNImpl(left) && IsNaNImpl(right);
        return cmp == 0;
    }

    /// <summary>Compare two items locally; nested pairs are pushed onto the stack.</summary>
    private static bool ItemsDeepEqual(IXdmItem left, IXdmItem right, ICollation? collation, DynamicContext ctx, Deque<DeepPair> stack)
    {
        if (left is XdmAtomic la)
            return right is XdmAtomic ra && AtomicsDeepEqual(la, ra, collation, ctx);
        if (left is IXdmNode ln)
            return right is IXdmNode rn && NodesDeepEqual(ln, rn, collation, stack);
        if (left is XdmMap lm)
        {
            if (!(right is XdmMap rm) || lm.Count != rm.Count)
                return false;
            foreach (var entry in lm.AllEntries)
            {
                var other = rm.Get(entry.Key);
                if (other == null)
                    return false;
                stack.Push(new DeepPair(entry.Value, other));
            }
            return true;
        }
        if (left is XdmArray lArr)
        {
            if (!(right is XdmArray rArr) || lArr.Count != rArr.Count)
                return false;
            for (var i = 0; i < lArr.Count; ++i)
                stack.Push(new DeepPair(lArr.Get(i), rArr.Get(i)));
            return true;
        }
        throw XPathException.Of("FOTY0015", "fn:deep-equal cannot compare function items");
    }

    /// <summary>fn:deep-equal (F&amp;O 3.1 section 14.2.1) over items of any kind.</summary>
    public static bool DeepEqual(XdmSequence left, XdmSequence right, ICollation? collation, DynamicContext ctx)
    {
        CheckNoFunctionItems(left);
        CheckNoFunctionItems(right);
        Deque<DeepPair> stack = new();
        stack.Push(new DeepPair(left, right));
        var steps = 0;
        while (stack.Count != 0)
        {
            if ((++steps & 0x3ff) == 0)
                ctx.CheckInterrupt();
            var pair = stack.Pop();
            if (pair.Left is XdmSequence ls)
            {
                var rs = (XdmSequence)pair.Right;
                if (ls.Count != rs.Count)
                    return false;
                for (var i = 0; i < ls.Count; ++i)
                    if (!ItemsDeepEqual(ls[i], rs[i], collation, ctx, stack))
                        return false;
            }
            else
                if (!NodesDeepEqual((IXdmNode)pair.Left, (IXdmNode)pair.Right, collation, stack))
                    return false;
        }
        return true;
    }

    /// <summary>
    /// The fn:number conversion of XPath 1.0 compatibility mode: numbers as
    /// double, booleans as 0 or 1, strings and untyped values by their double
    /// lexical form, everything else (and every invalid string) NaN.
    /// </summary>
    public static double ToNumber(XdmAtomic value)
    {
        return ToNumberImpl(value);
    }
}
