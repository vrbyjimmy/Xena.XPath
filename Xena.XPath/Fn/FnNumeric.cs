// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using System.Text;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:abs, ceiling, floor, round, round-half-to-even, number,
/// random-number-generator, and the aggregate functions count, sum, avg, min,
/// max.
/// </summary>
public sealed class FnNumeric
{
    private const long GoldenGamma = unchecked((long)0x9e3779b97f4a7c15UL);
    private const string SigNext = "() as map(xs:string, item())";
    private const string SigPermute = "(item()*) as item()*";

    /// <summary>The implementation of <c>fn:sum#1</c>, known by identity (see <c>GetUntypedAggregate</c>)</summary>
    public static readonly XPathFunction Sum = FnNumeric.SumImpl;
    /// <summary>The implementation of <c>fn:avg#1</c>, known by identity</summary>
    public static readonly XPathFunction Avg = FnNumeric.AvgImpl;
    /// <summary>The implementation of <c>fn:min#1</c>, known by identity</summary>
    public static readonly XPathFunction Min = (ctx, args) => MinMax(ctx, args, false);
    /// <summary>The implementation of <c>fn:max#1</c>, known by identity</summary>
    public static readonly XPathFunction Max = (ctx, args) => MinMax(ctx, args, true);

    private static readonly FnNumeric Instance = new FnNumeric();

    private FnNumeric()
    { }

    private static XdmSequence One(XdmAtomic value)
    {
        return XdmSequence.Of(value);
    }


    private static XdmAtomic? OptAtomic(XdmSequence seq)
    {
        return seq.IsEmpty ? null : (XdmAtomic)seq[0];
    }

    /// <summary>
    /// <c>fn:abs($arg as xs:numeric?) as xs:numeric?</c> (F&amp;O 3.1
    /// section 4.4.1): the absolute value in the type of the argument (an
    /// xs:integer stays xs:integer, and so on).
    /// </summary>
    private static XdmSequence AbsImpl(List<XdmSequence> args)
    {
        var arg = OptAtomic(args[0]);
        if (arg == null)
            return XdmSequence.Empty;
        var payload = arg.Value;
        if (payload is BigInteger bi)
            return One(XdmAtomic.Integer(bi.Abs()));
        if (payload is BigDecimal bd)
            return One(XdmAtomic.Decimal(bd.Abs()));
        if (payload is float f)
            return One(XdmAtomic.Float(Math.Abs(f)));
        return One(XdmAtomic.Double(Math.Abs(arg.GetAsDouble())));
    }

    /// <summary>
    /// <c>fn:floor</c> and <c>fn:ceiling</c> (F&amp;O 3.1 sections
    /// 4.4.3 and 4.4.2): an xs:integer is returned unchanged, an xs:decimal is
    /// rounded to scale 0, a float or double keeps its type (NaN, the infinities
    /// and negative zero stay as they are).
    /// </summary>
    private static XdmSequence FloorCeiling(List<XdmSequence> args, bool floor)
    {
        var arg = OptAtomic(args[0]);
        if (arg == null)
            return XdmSequence.Empty;
        var payload = arg.Value;
        if (payload is BigInteger bi)
            return One(XdmAtomic.Integer(bi));
        if (payload is BigDecimal bd)
            return One(XdmAtomic.Decimal(bd.SetScale(0, floor ? RoundingMode.Floor : RoundingMode.Ceiling)));
        if (payload is float f)
        {
            double innerD = f;
            return One(XdmAtomic.Float((float)(floor ? Math.Floor(innerD) : Math.Ceiling(innerD))));
        }
        var d = arg.GetAsDouble();
        return One(XdmAtomic.Double(floor ? Math.Floor(d) : Math.Ceiling(d)));
    }

    /// <summary>
    /// Round an exact decimal to the given number of fraction digits (negative:
    /// to a power of ten).
    /// </summary>
    private static BigDecimal RoundDecimal(BigDecimal value, long precision, bool halfEven)
    {
        if (value.Signum == 0 || value.Scale <= precision)
            return value;
        // Number of integer digits (may be negative for values below 0.1)
        var magnitude = (long)value.Precision - value.Scale;
        if (-precision > magnitude)
        {
            // |value| < 10^-precision / 10: always rounds to zero
            return BigDecimal.Zero;
        }
        RoundingMode mode;
        if (halfEven)
            mode = RoundingMode.HalfEven;
        else
            mode = value.Signum > 0 ? RoundingMode.HalfUp : RoundingMode.HalfDown;
        return value.SetScale((int)precision, mode);
    }

    /// <summary>
    /// Round a double for <c>fn:round</c> or
    /// <c>fn:round-half-to-even</c>. NaN, the infinities, zero and integral
    /// values with a non-negative precision are returned unchanged, as is any
    /// value for a precision above 1100 (more fraction digits than a double has).
    /// Otherwise the exact binary value is rounded as a decimal with
    /// boolean), except the common case
    /// of <c>fn:round</c> to precision 0, which is computed directly. A
    /// zero result keeps the sign of the input.
    /// </summary>
    private static double RoundDouble(double d, long precision, bool halfEven)
    {
        if (double.IsNaN(d) || double.IsInfinity(d) || d == 0)
            return d;
        if (precision >= 0 && d == Math.Round(d))
            return d;
        if (precision > 1100)
            return d;
        double ret;
        if (precision == 0 && !halfEven)
        {
            // d is not integral here, so floor(d) and the fraction are both exact
            var floor = Math.Floor(d);
            ret = d - floor >= 0.5 ? floor + 1 : floor;
        }
        else
            ret = RoundDecimal(BigDecimal.FromDouble(d), precision, halfEven).ToDouble();
        // A zero result keeps the sign of the input
        return ret == 0 ? Math.CopySign(0.0, d) : ret;
    }

    /// <summary>
    /// Round a float like boolean): NaN, the
    /// infinities, zero, integral values with a non-negative precision and any
    /// precision above 200 return the value unchanged; otherwise its exact binary
    /// value is rounded as a decimal. A zero result keeps the sign of the input.
    /// </summary>
    private static float RoundFloat(float f, long precision, bool halfEven)
    {
        if (float.IsNaN(f) || float.IsInfinity(f) || f == 0)
            return f;
        if (precision >= 0 && f == Math.Round(f))
            return f;
        if (precision > 200)
            return f;
        var ret = RoundDecimal(BigDecimal.FromDouble(f), precision, halfEven).ToSingle();
        return ret == 0 ? MathF.CopySign(0.0f, f) : ret;
    }

    private static long GetPrecision(List<XdmSequence> args)
    {
        if (args.Count < 2)
            return 0;
        var bi = ((XdmAtomic)args[1][0]).BigIntegerValue;
        // Clamp: no value has more digits than this, so the result is the same
        if (bi.CompareTo(new BigInteger(100_000)) > 0)
            return 100_000;
        if (bi.CompareTo(new BigInteger(-100_000)) < 0)
            return -100_000;
        return bi.LongValue();
    }

    /// <summary>
    /// <c>fn:round($arg as xs:numeric?[, $precision as xs:integer]) as
    /// xs:numeric?</c> and <c>fn:round-half-to-even</c> with the same
    /// signature (F&amp;O 3.1 sections 4.4.4 and 4.4.5). The result has the type
    /// of the argument; an xs:integer only changes with a negative precision.
    /// </summary>
    private static XdmSequence Round(List<XdmSequence> args, bool halfEven)
    {
        var arg = OptAtomic(args[0]);
        if (arg == null)
            return XdmSequence.Empty;
        var precision = GetPrecision(args);
        var payload = arg.Value;
        if (payload is BigInteger bi)
        {
            if (precision >= 0)
                return One(XdmAtomic.Integer(bi));
            return One(XdmAtomic.Integer(RoundDecimal(new BigDecimal(bi), precision, halfEven).ToBigInteger()));
        }
        if (payload is BigDecimal bd)
            return One(XdmAtomic.Decimal(RoundDecimal(bd, precision, halfEven)));
        if (payload is float f)
            return One(XdmAtomic.Float(RoundFloat(f, precision, halfEven)));
        return One(XdmAtomic.Double(RoundDouble(arg.GetAsDouble(), precision, halfEven)));
    }

    /// <summary>
    /// <c>fn:number([$arg as xs:anyAtomicType?]) as xs:double</c> (F&amp;O
    /// 3.1 section 4.5.1). Without an argument the context item is atomised. A
    /// numeric, string-like (except xs:anyURI) or boolean value is cast to
    /// xs:double; an empty sequence, any other type and a failed cast give NaN.
    /// </summary>
    private static XdmSequence Number(DynamicContext ctx, List<XdmSequence> args)
    {
        XdmSequence value;
        if (args.Count == 0)
        {
            var ctxItem = ctx.ContextItem;
            if (ctxItem == null)
                throw XPathException.NoContext("fn:number() has no context item");
            value = Atomizer.Atomize(XdmSequence.Of(ctxItem));
            if (value.Count > 1)
                throw XPathException.Type("fn:number() requires at most one atomic value");
        }
        else
            value = args[0];
        if (value.IsEmpty)
            return One(XdmAtomic.Double(double.NaN));
        var atomic = (XdmAtomic)value[0];
        var type = atomic.Type;
        if (atomic.IsNumeric || (atomic.IsStringLike && type != AtomicType.AnyUri) || type == AtomicType.Boolean)
        {
            try
            {
                return One(AtomicCaster.Cast(atomic, AtomicType.Double, null));
            }
            catch (XPathException)
            {
                // fall through to NaN
            }
        }
        return One(XdmAtomic.Double(double.NaN));
    }

    /// <summary>
    /// One step of the SplitMix64 generator: advance the state by the golden
    /// gamma and mix it.
    /// </summary>
    private static long SplitMix64(long state)
    {
        var z = state + GoldenGamma;
        z = (z ^ (z >>> 30)) * unchecked((long)0xbf58476d1ce4e5b9UL);
        z = (z ^ (z >>> 27)) * unchecked((long)0x94d049bb133111ebUL);
        return z ^ (z >>> 31);
    }

    private static long HashString(string s)
    {
        // FNV-1a over the UTF-8 bytes: stable across runs and platforms
        var h = unchecked((long)0xcbf29ce484222325UL);
        foreach (var b in Encoding.UTF8.GetBytes(s))
        {
            h ^= b & 0xff;
            h *= 0x100000001b3L;
        }
        return h;
    }

    /// <summary>The signatures of the generator's functions, parsed on first use.</summary>
    private sealed class RngSignatures
    {
        internal static readonly XPathParser.FunctionSignature Next = XPathParser.ParseFunctionSignature(SigNext, new StaticContext());
        internal static readonly XPathParser.FunctionSignature Permute = XPathParser.ParseFunctionSignature(SigPermute, new StaticContext());
    }

    /// <summary>The <c>next</c> and <c>permute</c> functions of a generator.</summary>
    private sealed class RngFunction : IXdmFunction
    {
        private readonly long seed;
        private readonly bool permute;
        private readonly List<SeqType> paramTypes;
        private readonly SeqType returnType;

        internal RngFunction(long seed, bool permute)
        {
            this.seed = seed;
            this.permute = permute;
            var sig = permute ? RngSignatures.Permute : RngSignatures.Next;
            this.paramTypes = sig.ParamTypes;
            this.returnType = sig.ReturnType;
        }

        public XdmQName? Name => null;

        public int Arity => this.permute ? 1 : 0;

        public List<SeqType> ParamTypes => this.paramTypes;

        public SeqType ReturnType => this.returnType;

        /// <summary>
        /// <c>next</c> returns a new generator for the seed plus the golden
        /// gamma; <c>permute</c> returns the items of its argument shuffled
        /// with Fisher-Yates, driven by SplitMix64 from the seed. Both are
        /// deterministic: the same generator always gives the same result.
        /// </summary>
        public XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
        {
            if (!this.permute)
                return XdmSequence.Of(CreateGenerator(this.seed + GoldenGamma));
            var items = args[0].GetAsList().ToArray();
            // Fisher-Yates driven by a stream derived from this generator's seed
            var state = this.seed;
            for (var i = items.Length - 1; i > 0; --i)
            {
                state = SplitMix64(state);
                var j = (int)(long)((ulong)state % (ulong)(i + 1L));
                var tmp = items[i];
                items[i] = items[j];
                items[j] = tmp;
            }
            return XdmSequence.Of(items);
        }
    }

    /// <summary>
    /// Create the result map of <c>fn:random-number-generator</c>:
    /// <c>number</c> is a double in [0, 1) from the upper 53 bits of
    /// SplitMix64 of the seed, <c>next</c> and <c>permute</c> are
    /// anonymous function items over the same seed.
    /// </summary>
    private static XdmMap CreateGenerator(long seed)
    {
        var number = (SplitMix64(seed) >>> 11) / (double)(1L << 53);
        return XdmMap.Empty.Put(XdmAtomic.String("number"), XdmSequence.Of(XdmAtomic.Double(number)))
                                              .Put(XdmAtomic.String("next"), XdmSequence.Of(new RngFunction(seed, false)))
                                              .Put(XdmAtomic.String("permute"), XdmSequence.Of(new RngFunction(seed, true)));
    }

    /// <summary>
    /// <c>fn:random-number-generator([$seed as xs:anyAtomicType?]) as
    /// map(xs:string, item())</c> (F&amp;O 3.1 section 4.9.1). The seed is the
    /// hash of the type name and the lexical form of the seed value, so equal
    /// seeds give equal sequences in every run. Without a seed (or with an empty
    /// one) it is the hash of the current date/time of the run, which stays fixed
    /// for the whole execution.
    /// </summary>
    private static XdmSequence RandomNumberGenerator(DynamicContext ctx, List<XdmSequence> args)
    {
        long seedCount;
        if (args.Count == 0 || args[0].IsEmpty)
        {
            // Implementation-dependent, but fixed for the whole execution
            seedCount = HashString(ctx.CurrentDateTime.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        }
        else
        {
            var seed = (XdmAtomic)args[0][0];
            seedCount = HashString(seed.Type.LocalName + "|" + seed.Lexical);
        }
        return XdmSequence.Of(CreateGenerator(seedCount));
    }

    /// <summary>
    /// Apply rule 1 of the aggregate functions: xs:untypedAtomic becomes
    /// xs:double.
    /// </summary>
    private static XdmAtomic[] GetAggregateInput(XdmSequence seq)
    {
        var ret = new XdmAtomic[seq.Count];
        for (var i = 0; i < ret.Length; ++i)
        {
            var atomic = (XdmAtomic)seq[i];
            // Optimisation: the untyped values of an untyped tree are cast without the type dispatch of AtomicCaster.cast
            ret[i] = atomic.Type == AtomicType.UntypedAtomic ? AtomicCaster.CastStringToDouble(atomic.StringValue, null) : atomic;
        }
        return ret;
    }

    /// <summary>
    /// Check the input of sum and avg: all numeric, or all xs:yearMonthDuration,
    /// or all xs:dayTimeDuration.
    /// </summary>
    private static void CheckSummable(XdmAtomic[] values, string func)
    {
        var first = values[0];
        if (first.IsNumeric)
        {
            foreach (var value in values)
                if (!value.IsNumeric)
                    throw XPathException.Of("FORG0006", "fn:" + func + " cannot mix numeric and non-numeric values");
            return;
        }
        var type = first.Type;
        if (!type.IsDerivedFrom(AtomicType.YearMonthDuration) && !type.IsDerivedFrom(AtomicType.DayTimeDuration))
            throw XPathException.Of("FORG0006", "fn:" + func + " is not defined for " + type.QualifiedName);
        var family = type.IsDerivedFrom(AtomicType.YearMonthDuration) ? AtomicType.YearMonthDuration
            : AtomicType.DayTimeDuration;
        foreach (var value in values)
            if (!value.Type.IsDerivedFrom(family))
                throw XPathException.Of("FORG0006", "fn:" +
                    func +
                    " cannot mix " +
                    family.QualifiedName +
                    " and " +
                    value.Type.QualifiedName);
    }

    /// <summary>
    /// The sum of at least two numeric values of one kind in one loop, with the result the additions
    /// of XdmAtomic[]) give: all xs:double (added in double
    /// precision from left to right, which is what the pairwise <c>+</c> does), all integers
    /// (in a <c>long</c> while it does not overflow, then as BigInteger; xs:integer) or
    /// integers and decimals (exact; xs:decimal). Checks for interruption every 1024 values.
    /// </summary>
    private static XdmAtomic? SumOfOneKind(DynamicContext ctx, XdmAtomic[] values)
    {
        var allDouble = true;
        var allInteger = true;
        var allDecimal = true;
        foreach (var value in values)
        {
            var payload = value.Value;
            if (value.Type != AtomicType.Double)
                allDouble = false;
            if (!(payload is BigInteger))
            {
                allInteger = false;
                if (!(payload is BigDecimal))
                    allDecimal = false;
            }
            if (!allDouble && !allDecimal)
                return null;
        }
        var count = values.Length;
        if (allDouble)
        {
            var sumDouble = (double)values[0].Value;
            for (var i = 1; i < count; ++i)
            {
                if ((i & 0x3ff) == 0)
                    ctx.CheckInterrupt();
                sumDouble += (double)values[i].Value;
            }
            return XdmAtomic.Double(sumDouble);
        }
        if (allInteger)
        {
            long sumCount = 0;
            BigInteger? bigSum = null;
            for (var i = 0; i < count; ++i)
            {
                if ((i & 0x3ff) == 0x3ff)
                    ctx.CheckInterrupt();
                var @int = (BigInteger)values[i].Value;
                if (bigSum == null && @int.GetBitLength() < 64)
                {
                    var valueCount = @int.LongValue();
                    var @new = sumCount + valueCount;
                    // Overflow if both operands have the sign opposite to the result
                    if (((sumCount ^ @new) & (valueCount ^ @new)) >= 0)
                    {
                        sumCount = @new;
                        continue;
                    }
                }
                if (bigSum == null)
                    bigSum = new BigInteger(sumCount);
                bigSum = bigSum.Value.Add(@int);
            }
            return bigSum == null ? XdmAtomic.Integer(sumCount) : XdmAtomic.Integer(bigSum.Value);
        }
        var sum = BigDecimal.Zero;
        for (var i = 0; i < count; ++i)
        {
            if ((i & 0x3ff) == 0x3ff)
                ctx.CheckInterrupt();
            var payload = values[i].Value;
            sum = sum.Add(payload is BigDecimal dec ? dec : new BigDecimal((BigInteger)payload));
        }
        return XdmAtomic.Decimal(sum);
    }

    /// <summary>
    /// Add the values from left to right with the <c>+</c> operator; checks
    /// for interruption every 1024 values.
    /// </summary>
    private static XdmAtomic SumOf(DynamicContext ctx, XdmAtomic[] values)
    {
        // Optimisation: values of one numeric kind are added in one loop, without an atomic value and
        // the type dispatch of the operator per value
        if (values.Length >= 2 && values[0].IsNumeric)
        {
            var sum = SumOfOneKind(ctx, values);
            if (sum != null)
                return sum;
        }
        var ret = values[0];
        for (var i = 1; i < values.Length; ++i)
        {
            if ((i & 0x3ff) == 0)
                ctx.CheckInterrupt();
            ret = AtomicArithmetic.Arithmetic(BinaryOp.Add, ret, values[i], ctx);
        }
        return ret;
    }

    /// <summary>
    /// <c>fn:sum($arg as xs:anyAtomicType*[, $zero as
    /// xs:anyAtomicType?])</c> (F&amp;O 3.1 section 14.4.5). xs:untypedAtomic
    /// values are cast to xs:double first. An empty input gives the zero argument
    /// (possibly the empty sequence) or the xs:integer 0.
    /// </summary>
    private static XdmSequence SumImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var values = GetAggregateInput(args[0]);
        if (values.Length == 0)
            return args.Count > 1 ? args[1] : One(XdmAtomic.Integer(0));
        CheckSummable(values, "sum");
        return One(SumOf(ctx, values));
    }

    /// <summary>
    /// <c>fn:avg($arg as xs:anyAtomicType*) as xs:anyAtomicType?</c>
    /// (F&amp;O 3.1 section 14.4.2): the sum divided by the count with the
    /// <c>div</c> operator, so an average of integers is an xs:decimal.
    /// </summary>
    private static XdmSequence AvgImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var values = GetAggregateInput(args[0]);
        if (values.Length == 0)
            return XdmSequence.Empty;
        CheckSummable(values, "avg");
        var sum = SumOf(ctx, values);
        return One(AtomicArithmetic.Arithmetic(BinaryOp.Divide, sum, XdmAtomic.Integer(values.Length), ctx));
    }

    private static bool IsNaNImpl(XdmAtomic value)
    {
        var payload = value.Value;
        return (payload is double d && double.IsNaN(d)) || (payload is float f && double.IsNaN(f));
    }

    /// <summary>
    /// <c>fn:min</c> and <c>fn:max</c> (<c>($arg as
    /// xs:anyAtomicType*[, $collation as xs:string]) as xs:anyAtomicType?</c>,
    /// F&amp;O 3.1 sections 14.4.3 and 14.4.4). xs:untypedAtomic values are cast
    /// to xs:double; the values are compared with
    /// AtomicComparator.compareForOrder under the collation (resolved
    /// even for an empty input), and the first of equal extremes wins. For
    /// numbers, any NaN gives NaN (xs:double if any value is a double, else
    /// xs:float), and the result is promoted to xs:double or xs:float if any
    /// value has that type. An xs:anyURI result among strings is returned as
    /// xs:string.
    /// </summary>
    private static XdmSequence MinMax(DynamicContext ctx, List<XdmSequence> args, bool max)
    {
        var func = max ? "max" : "min";
        var values = GetAggregateInput(args[0]);
        var collation = args.Count > 1 ? FnSequence.GetCollation(ctx, args[1])
                                                                                                        : FnSequence.GetDefaultCollation(ctx);
        if (values.Length == 0)
            return XdmSequence.Empty;

        var allNumeric = true;
        var anyDouble = false;
        var anyFloat = false;
        var anyNaN = false;
        var anyString = false;
        foreach (var value in values)
        {
            var type = value.Type;
            if (value.IsNumeric)
            {
                if (type == AtomicType.Double)
                    anyDouble = true;
                else
                    if (type == AtomicType.Float)
                        anyFloat = true;
                if (IsNaNImpl(value))
                    anyNaN = true;
            }
            else
                allNumeric = false;
            if (type.IsStringFamily)
                anyString = true;
        }

        var best = values[0];
        try
        {
            // Checks that the type is ordered at all (e.g. xs:duration is not)
            AtomicComparator.CompareForOrder(best, best, collation, ctx);
            for (var i = 1; i < values.Length; ++i)
            {
                if ((i & 0x3ff) == 0)
                    ctx.CheckInterrupt();
                var value = values[i];
                var cmp = AtomicComparator.CompareForOrder(value, best, collation, ctx);
                if (max ? cmp > 0 : cmp < 0)
                    best = value;
            }
        }
        catch (XPathException ex)
        {
            if ("XPTY0004".Equals(ex.Code))
                throw XPathException.Of("FORG0006", "fn:" + func + ": " + ex.Description);
            throw;
        }

        if (allNumeric)
        {
            if (anyNaN)
                return One(anyDouble ? XdmAtomic.Double(double.NaN) : XdmAtomic.Float(float.NaN));
            if (anyDouble)
                return One(AtomicCaster.Cast(best, AtomicType.Double, null));
            if (anyFloat)
                return One(AtomicCaster.Cast(best, AtomicType.Float, null));
            return One(best);
        }
        if (best.Type == AtomicType.AnyUri && anyString)
            return One(XdmAtomic.String(best.StringValue));
        return One(best);
    }

    private static bool IsUntypedValueNode(IXdmNode node)
    {
        if (node.SchemaType != null || node.TypeAnnotation != null)
            return false;
        var kind = node.Kind;
        return kind == XdmNodeKind.Element || kind == XdmNodeKind.Attribute || kind == XdmNodeKind.Text || kind == XdmNodeKind.Document;
    }

    public static bool IsUntypedAggregate(XPathFunction impl)
    {
        return ReferenceEquals(impl, Sum) || ReferenceEquals(impl, Avg) || ReferenceEquals(impl, Min) || ReferenceEquals(impl, Max);
    }

    /// <summary>
    /// Check whether the argument of an aggregate function (see
    /// <c>IsUntypedAggregate</c>), before the function conversion rules, is one
    /// DynamicContext) takes: at least one
    /// item, and only xs:untypedAtomic values and untyped document, element, attribute and text
    /// nodes. The function conversion rules cannot fail for such a value (they atomise it to
    /// xs:untypedAtomic values and keep them).
    /// </summary>
    public static bool IsUntypedAggregateInput(XdmSequence value)
    {
        var count = value.Count;
        if (count == 0)
            return false;
        for (var i = 0; i < count; ++i)
        {
            var item = value[i];
            if (item is XdmAtomic atomic)
            {
                if (atomic.Type != AtomicType.UntypedAtomic)
                    return false;
            }
            else
                if (!(item is IXdmNode node) || !IsUntypedValueNode(node))
                    return false;
        }
        return true;
    }

    /// <summary>
    /// <c>fn:sum</c>, <c>fn:avg</c>, <c>fn:min</c> or <c>fn:max</c> of
    /// arity 1 over an argument that <c>IsUntypedAggregateInput</c> accepts, with the
    /// doubles read from the strings (whitespace collapsed, the lexical space of the cast to
    /// xs:double) instead of an xs:untypedAtomic and an xs:double value per item: the same result
    /// as the general path, which casts every value to xs:double (rule 1 of the aggregate
    /// functions) and then adds from left to right starting with the first value (so that a single
    /// <c>-0</c> stays <c>-0</c>), divides the sum by the count with the
    /// <c>div</c> operator, or keeps the first of equal extremes, NaN if any value is NaN. The
    /// interruption checks of the general path (one per 1024 values after the first) are made after
    /// the loop, and only if every string is a double, so that their number is the same on every
    /// path.
    /// </summary>
    public static XdmSequence? GetUntypedAggregate(XPathFunction impl, XdmSequence value, DynamicContext ctx)
    {
        var max = ReferenceEquals(impl, Max);
        var count = value.Count;
        double sum = 0;
        double best = 0;
        var anyNaN = false;
        for (var i = 0; i < count; ++i)
        {
            var item = value[i];
            var valueText = item is XdmAtomic atomic ? atomic.StringValue : ((IXdmNode)item).StringValue;
            var s = XsdLexical.CollapseWhitespace(valueText);
            if (!XsdLexical.IsDoubleLexical(s))
                return null;
            var d = AtomicCaster.ParseDoubleLexical(s);
            if (double.IsNaN(d))
                anyNaN = true;
            if (i == 0)
            {
                sum = d;
                best = d;
            }
            else
            {
                sum += d;
                // Equal values (also 0 and -0) keep the first one
                if (max ? d > best : d < best)
                    best = d;
            }
        }
        for (var i = 0x400; i < count; i += 0x400)
            ctx.CheckInterrupt();
        if (ReferenceEquals(impl, Sum))
            return One(XdmAtomic.Double(sum));
        if (ReferenceEquals(impl, Avg))
            return One(AtomicArithmetic.Arithmetic(BinaryOp.Divide, XdmAtomic.Double(sum), XdmAtomic.Integer(count), ctx));
        return One(XdmAtomic.Double(anyNaN ? double.NaN : best));
    }

    /// <summary>
    /// Register <c>fn:abs</c>, <c>fn:ceiling</c>,
    /// <c>fn:floor</c>, <c>fn:round</c> and
    /// <c>fn:round-half-to-even</c> (arity 1 and 2), <c>fn:number</c>
    /// (arity 0 focus-dependent, and 1), <c>fn:random-number-generator</c>
    /// (arity 0 and 1) and the aggregate functions <c>fn:count</c>,
    /// <c>fn:sum</c> (arity 1 and 2), <c>fn:avg</c>,
    /// <c>fn:max</c> and <c>fn:min</c> (arity 1 and 2).
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "abs", "(xs:numeric?) as xs:numeric?", (ctx, args) => AbsImpl(args));
        lib.Register(ns, "ceiling", "(xs:numeric?) as xs:numeric?", (ctx, args) => FloorCeiling(args, false));
        lib.Register(ns, "floor", "(xs:numeric?) as xs:numeric?", (ctx, args) => FloorCeiling(args, true));
        lib.Register(ns, "round", "(xs:numeric?) as xs:numeric?", (ctx, args) => Round(args, false));
        lib.Register(ns, "round", "(xs:numeric?, xs:integer) as xs:numeric?", (ctx, args) => Round(args, false));
        lib.Register(ns, "round-half-to-even", "(xs:numeric?) as xs:numeric?", (ctx, args) => Round(args, true));
        lib.Register(ns, "round-half-to-even", "(xs:numeric?, xs:integer) as xs:numeric?", (ctx, args) => Round(args, true));
        lib.Register(ns, "number", "() as xs:double", FnNumeric.Number, true);
        lib.Register(ns, "number", "(xs:anyAtomicType?) as xs:double", FnNumeric.Number);
        lib.Register(ns, "random-number-generator", "() as map(xs:string, item())", FnNumeric.RandomNumberGenerator);
        lib.Register(ns, "random-number-generator", "(xs:anyAtomicType?) as map(xs:string, item())", FnNumeric.RandomNumberGenerator);
        lib.Register(ns, "count", "(item()*) as xs:integer", (ctx, args) => One(XdmAtomic.Integer(args[0].Count)));
        lib.Register(ns, "sum", "(xs:anyAtomicType*) as xs:anyAtomicType", Sum);
        lib.Register(ns, "sum", "(xs:anyAtomicType*, xs:anyAtomicType?) as xs:anyAtomicType?", FnNumeric.SumImpl);
        lib.Register(ns, "avg", "(xs:anyAtomicType*) as xs:anyAtomicType?", Avg);
        lib.Register(ns, "max", "(xs:anyAtomicType*) as xs:anyAtomicType?", Max);
        lib.Register(ns, "max", "(xs:anyAtomicType*, xs:string) as xs:anyAtomicType?", (ctx, args) => MinMax(ctx, args, true));
        lib.Register(ns, "min", "(xs:anyAtomicType*) as xs:anyAtomicType?", Min);
        lib.Register(ns, "min", "(xs:anyAtomicType*, xs:string) as xs:anyAtomicType?", (ctx, args) => MinMax(ctx, args, false));
    }
}
