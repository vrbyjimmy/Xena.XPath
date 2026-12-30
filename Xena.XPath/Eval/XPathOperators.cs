// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;
using static Xena.XPath.Fn.FunctionLibrary;

namespace Xena.XPath.Eval;

/// <summary>
/// The XPath operators on already evaluated operands, with exactly the semantics of
/// XPathEvaluator, which uses these methods itself: comparisons, arithmetic, cast and
/// castable, and the static call of a library function with the function conversion rules. This is
/// the API for hosts that evaluate the structure of an expression themselves (generated code) and
/// need the operators of the interpreter. Everything that depends on the static context (default
/// collation, XPath 1.0 compatibility mode, schema types, the function library) comes from the
/// static context of the dynamic context passed in; run-wide caches (the index for general
/// equality against long sequences) come from its run cache.
/// </summary>
public sealed class XPathOperators
{
    private static readonly XdmSequence TrueSeq = XdmSequence.Of(XdmAtomic.True);
    private static readonly XdmSequence FalseSeq = XdmSequence.Of(XdmAtomic.False);

    /// <summary>Marks a sequence for which no equality index can be built.</summary>
    private static readonly object NoIndex = new object();
    private const string RunCacheEqIndex = "xpath:eq-index";
    /// <summary>The minimum size of a sequence for the equality index.</summary>
    internal const int EqualityIndexMinSize = 64;
    /// <summary>The number of sequences seen once that the equality index remembers.</summary>
    private const int EqualityIndexSeenOnce = 64;

    private static readonly XPathOperators Instance = new XPathOperators();

    private XPathOperators()
    { }

    private static XdmSequence BoolImpl(bool b)
    {
        return b ? TrueSeq : FalseSeq;
    }

    /// <summary>Atomise, without calling the atomiser for sequences that are atomic already.</summary>
    internal static XdmSequence Atomize(XdmSequence seq)
    {
        foreach (var item in seq)
            if (!(item is XdmAtomic))
                return Atomizer.Atomize(seq);
        return seq;
    }

    /// <summary>Atomise an operand that must be empty or one atomic value.</summary>
    internal static XdmAtomic? AtomizeOptional(XdmSequence seq, string what)
    {
        var atoms = Atomize(seq);
        if (atoms.IsEmpty)
            return null;
        if (atoms.Count > 1)
            throw XPathException.Type("The " + what + " is a sequence of " + atoms.Count + " items");
        return (XdmAtomic)atoms[0];
    }

    /// <summary>
    /// The operand conversion of arithmetic (XPath 3.1 section 3.5): an <c>xs:untypedAtomic</c>
    /// value is cast to <c>xs:double</c>, any other value is returned unchanged.
    /// </summary>
    internal static XdmAtomic UntypedToDouble(XdmAtomic value, DynamicContext ctx)
    {
        if (value.Type == AtomicType.UntypedAtomic)
            return AtomicCaster.CastFromString(value.StringValue, AtomicType.Double, ctx.StaticContext);
        return value;
    }


    internal static ICollation? GetDefaultCollation(DynamicContext ctx)
    {
        var uri = ctx.StaticContext.DefaultCollation;
        return CollationRegistry.CodepointUri.Equals(uri) ? null : CollationRegistry.GetCollationOrThrow(uri);
    }

    /// <summary>
    /// The equality indexes of one run (in its run cache): the indexes by sequence identity, and the
    /// long sequences seen only once so far. A sequence gets an index only when it is compared a
    /// second time (rent or buy): a sequence built anew for each comparison (a path in a predicate) is
    /// then neither indexed nor kept for the rest of the run, while a variable value compared again
    /// and again (a code list) is indexed on its second comparison.
    /// </summary>
    private sealed class EqualityIndexes
    {
        private readonly Dictionary<XdmSequence, object[]>? indexes = new(ReferenceEqualityComparer.Instance);
        // A ring of the sequences seen once, by identity; bounded, so that it keeps no sequence for long
        private readonly XdmSequence[] seenOnce = new XdmSequence[EqualityIndexSeenOnce];
        private int nextSeenOnce;


        internal object[]? GetSlots(XdmSequence seq)
        {
            var ret = this.indexes!.GetValueOrDefault(seq);
            if (ret != null)
                return ret;
            for (var i = 0; i < this.seenOnce.Length; ++i)
                if (this.seenOnce[i] == seq)
                {
                    // Seen before: from now on indexed
                    this.seenOnce[i] = null!;
                    var slots = new object[4];
                    this.indexes![seq] = slots;
                    return slots;
                }
            this.seenOnce[this.nextSeenOnce] = seq;
            this.nextSeenOnce = (this.nextSeenOnce + 1) % this.seenOnce.Length;
            return null;
        }
    }


    private static object[]? GetEqualityIndexSlots(XdmSequence seq, DynamicContext ctx)
    {
        var cache = ctx.RunCache;
        var indexes = (EqualityIndexes)cache.GetValueOrDefault(RunCacheEqIndex)!;
        if (indexes == null)
        {
            indexes = new EqualityIndexes();
            cache[RunCacheEqIndex] = indexes;
        }
        return indexes.GetSlots(seq);
    }

    /// <summary>
    /// Build (or get from the slots) a hash index of a long sequence for general equality: kind 0 =
    /// numbers as doubles (untypedAtomic cast to xs:double), 1 = integers exactly, 2 = strings by
    /// codepoints (any string-like value), 3 = strings by codepoints (only exactly xs:string and
    /// xs:untypedAtomic values). No index is built for a sequence whose atomisation raises an error,
    /// so that the comparison without the index raises it as before.
    /// </summary>
    private static HashSet<object>? GetEqualityIndex(XdmSequence seq, object[] slots, int kind, DynamicContext ctx)
    {
        if (slots[kind] == null)
        {
            XdmSequence? atoms;
            try
            {
                atoms = Atomize(seq);
            }
            catch (XPathException)
            {
                atoms = null;
            }
            HashSet<object> set = new();
            var result = atoms == null ? NoIndex : set;
            if (atoms != null)
                foreach (var item in atoms)
                {
                    var atom = (XdmAtomic)item;
                    var type = atom.Type;
                    if (kind == 0 && type == AtomicType.UntypedAtomic)
                    {
                        try
                        {
                            var d = AtomicCaster.CastFromString(atom.StringValue, AtomicType.Double, ctx.StaticContext).GetAsDouble();
                            // NaN equals nothing; +0 and -0 are equal
                            if (!double.IsNaN(d))
                                set.Add((d == 0 ? 0d : d));
                        }
                        catch (XPathException)
                        {
                            result = NoIndex;
                            break;
                        }
                    }
                    else
                        if (kind == 1 && type.IsIntegerFamily)
                            set.Add(atom.BigIntegerValue);
                        else
                            if ((kind == 2 && atom.IsStringLike) ||
                            (kind == 3 && (type == AtomicType.String || type == AtomicType.UntypedAtomic)))
                                set.Add(atom.StringValue);
                            else
                            {
                                result = NoIndex;
                                break;
                            }
                }
            slots[kind] = result;
        }
        return slots[kind] == NoIndex ? null : (HashSet<object>)slots[kind];
    }

    private static bool IsAllStringProbes(XdmSequence probes)
    {
        var size = probes.Count;
        for (var i = 0; i < size; ++i)
        {
            var item = probes[i];
            if (item is XdmAtomic atomic)
            {
                var type = atomic.Type;
                if (type != AtomicType.String && type != AtomicType.UntypedAtomic)
                    return false;
            }
            else
                if (!(item is IXdmNode node) || node.SchemaType != null || node.TypeAnnotation != null)
                    return false;
        }
        return true;
    }

    /// <summary>
    /// General equality of probes against a long sequence via a hash index of the long sequence (the
    /// same long sequence is typically compared many times, e.g. a code list in a predicate): one
    /// atomic value that is not xs:untypedAtomic, or any number of xs:string and xs:untypedAtomic
    /// values and untyped nodes against a sequence of only xs:string and xs:untypedAtomic values. The
    /// index answers only where no pair of atoms can raise an error, so the order in which the pairs
    /// would be compared does not matter. Only with the codepoint collation and outside XPath 1.0
    /// compatibility mode (the caller checks the mode).
    /// </summary>
    internal static bool? GetIndexedEquality(XdmSequence left, XdmSequence right, DynamicContext ctx)
    {
        var leftBig = left.Count >= EqualityIndexMinSize;
        var big = leftBig ? left : right;
        var probes = leftBig ? right : left;
        if (big.Count < EqualityIndexMinSize || probes.IsEmpty)
            return null;
        if (GetDefaultCollation(ctx) != null)
            return null;
        if (probes.IsSingleton &&
            probes[0] is XdmAtomic probe &&
            probe.Type != AtomicType.UntypedAtomic)
        {
            var type = probe.Type;
            if (!type.IsNumeric && !probe.IsStringLike)
                return null;
            var innerSlots = GetEqualityIndexSlots(big, ctx);
            if (innerSlots == null)
                return null;
            if (type.IsIntegerFamily)
            {
                var ints = GetEqualityIndex(big, innerSlots, 1, ctx);
                if (ints != null)
                    return (ints.Contains(probe.BigIntegerValue));
            }
            if (type.IsNumeric)
            {
                var doubles = GetEqualityIndex(big, innerSlots, 0, ctx);
                if (doubles != null)
                {
                    var d = probe.GetAsDouble();
                    return (!double.IsNaN(d) && doubles.Contains((d == 0 ? 0d : d)));
                }
                return null;
            }
            var innerStrings = GetEqualityIndex(big, innerSlots, 2, ctx);
            if (innerStrings != null)
                return (innerStrings.Contains(probe.StringValue));
            return null;
        }
        // Optimisation: untyped values and several probes (@currencyID = $codes, the S64 form "some $c
        // in $codes satisfies @currencyID = $c") against a list of strings: one lookup per probe
        // instead of one comparison per pair
        if (!IsAllStringProbes(probes))
            return null;
        var slots = GetEqualityIndexSlots(big, ctx);
        if (slots == null)
            return null;
        var strings = GetEqualityIndex(big, slots, 3, ctx);
        if (strings == null)
            return null;
        var size = probes.Count;
        for (var i = 0; i < size; ++i)
        {
            var item = probes[i];
            var value = item is XdmAtomic atomic ? atomic.StringValue : ((IXdmNode)item).StringValue;
            if (strings.Contains(value))
                return true;
        }
        return false;
    }

    /// <summary>
    /// A general comparison of operands that are atomised already, with the default collation and,
    /// in XPath 1.0 compatibility mode, its comparison rules; without the equality index.
    /// </summary>
    internal static bool GeneralCompareAtoms(ComparisonOp op, XdmSequence leftAtoms, XdmSequence rightAtoms, DynamicContext ctx)
    {
        return AtomicComparator.GeneralCompare(op, leftAtoms, rightAtoms, GetDefaultCollation(ctx), ctx);
    }

    /// <summary>
    /// An arithmetic operand in XPath 1.0 compatibility mode (XPath 3.1 section 3.5): only the first
    /// atomised item counts, an empty operand is NaN, and booleans, strings, untyped and numeric
    /// values are converted with fn:number.
    /// </summary>
    private static XdmAtomic ArithmeticOperand10(XdmSequence seq)
    {
        var atoms = Atomize(seq);
        if (atoms.IsEmpty)
            return XdmAtomic.Double(double.NaN);
        var value = (XdmAtomic)atoms[0];
        var type = value.Type;
        if (value.IsNumeric ||
            type == AtomicType.Boolean ||
            type.IsStringFamily ||
            type == AtomicType.UntypedAtomic)
            return XdmAtomic.Double(AtomicComparator.ToNumber(value));
        return value;
    }

    /// <summary>
    /// Cast to one of the built-in list types (<c>xs:IDREFS</c>, <c>xs:NMTOKENS</c>,
    /// <c>xs:ENTITIES</c>, XPath 3.1 section 3.14.2): the string value is split at XML
    /// whitespace and each token is cast to the item type of the list.
    /// </summary>
    private static XdmSequence CastToList(XdmAtomic value, AtomicType itemType, DynamicContext ctx)
    {
        if (!value.Type.IsStringFamily && value.Type != AtomicType.UntypedAtomic)
            throw XPathException.Type("Only strings can be cast to a list type, not " +
                value.Type.QualifiedName);
        var builder = new XdmSequence.Builder();
        foreach (var token in value.StringValue.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            if (token.Length != 0)
                builder.Add(AtomicCaster.CastFromString(token, itemType, ctx.StaticContext));
        if (builder.Count == 0)
            throw XPathException.InvalidValue("A value of a list type must have at least one item");
        return builder.Build();
    }

    /// <summary>
    /// Cast one atomic value to a built-in atomic type. The union target <c>xs:numeric</c>
    /// keeps a numeric value as it is and casts anything else to <c>xs:double</c>, its first
    /// member type.
    /// </summary>
    private static XdmAtomic CastAtomic(XdmAtomic value, AtomicType target, DynamicContext ctx)
    {
        if (target == AtomicType.Numeric)
        {
            // Casting to the union xs:numeric tries its members in order
            if (value.IsNumeric)
                return value;
            return AtomicCaster.Cast(value, AtomicType.Double, ctx.StaticContext);
        }
        return AtomicCaster.Cast(value, target, ctx.StaticContext);
    }

    /// <summary>
    /// The castable counterpart of DynamicContext): a
    /// numeric value is always castable to <c>xs:numeric</c>, anything else if it is castable
    /// to <c>xs:double</c>.
    /// </summary>
    private static bool IsCastableImpl(XdmAtomic value, AtomicType target, DynamicContext ctx)
    {
        if (target == AtomicType.Numeric)
            return value.IsNumeric || AtomicCaster.IsCastable(value, AtomicType.Double, ctx.StaticContext);
        return AtomicCaster.IsCastable(value, target, ctx.StaticContext);
    }

    /// <summary>Cast or castable to a user-defined simple type of the in-scope schema definitions.</summary>
    private static XdmSequence SchemaCast(XdmSequence value, SeqType type, IXdmTypeDefinition target, bool castable, DynamicContext ctx)
    {
        var atoms = Atomize(value);
        if (atoms.IsEmpty)
        {
            var allowEmpty = type.Occurrence.AllowsEmpty();
            if (castable)
                return BoolImpl(allowEmpty);
            if (allowEmpty)
                return XdmSequence.Empty;
            throw XPathException.Type("An empty sequence cannot be cast to a user-defined type");
        }
        if (atoms.Count > 1)
        {
            if (castable)
                return FalseSeq;
            throw XPathException.Type("A sequence of " + atoms.Count + " items cannot be cast");
        }
        var atomic = (XdmAtomic)atoms[0];
        if (!castable)
            return SchemaTypeOps.Cast(atomic, target, ctx.StaticContext);
        try
        {
            SchemaTypeOps.Cast(atomic, target, ctx.StaticContext);
            return TrueSeq;
        }
        catch (XPathException)
        {
            return FalseSeq;
        }
    }

    /// <summary>Cast or castable.</summary>
    private static XdmSequence CastImpl(XdmSequence value, SeqType type, bool castable, DynamicContext ctx)
    {
        var schemaTarget = type.ItemType!.SchemaType;
        if (schemaTarget != null)
            return SchemaCast(value, type, schemaTarget, castable, ctx);
        var target = type.ItemType.AtomicType ?? AtomicType.AnyAtomicType;
        if (target == AtomicType.AnyAtomicType || target == AtomicType.Notation)
            throw XPathException.Of("XPST0080", target.QualifiedName + " is not a valid cast target");
        var atoms = Atomize(value);
        if (atoms.IsEmpty)
        {
            var allowEmpty = type.Occurrence.AllowsEmpty();
            if (castable)
                return BoolImpl(allowEmpty);
            if (allowEmpty)
                return XdmSequence.Empty;
            throw XPathException.Type("An empty sequence cannot be cast to " + target.QualifiedName);
        }
        if (atoms.Count > 1)
        {
            if (castable)
                return FalseSeq;
            throw XPathException.Type("A sequence of " + atoms.Count + " items cannot be cast");
        }
        var atomic = (XdmAtomic)atoms[0];
        if (type.ListCast)
        {
            if (!castable)
                return CastToList(atomic, target, ctx);
            try
            {
                CastToList(atomic, target, ctx);
                return TrueSeq;
            }
            catch (XPathException)
            {
                return FalseSeq;
            }
        }
        if (castable)
            return BoolImpl(IsCastableImpl(atomic, target, ctx));
        return XdmSequence.Of(CastAtomic(atomic, target, ctx));
    }

    /// <summary>
    /// The name of a function for an error message: the conventional prefixes <c>fn:</c>,
    /// <c>math:</c>, <c>map:</c> and <c>array:</c> for the standard namespaces, the
    /// EQName (<c>Q{uri}local</c>) for any other namespace, and "function item" for an
    /// anonymous function (<c>null</c>).
    /// </summary>
    private static string FunctionDisplayName(XdmQName? name)
    {
        if (name == null)
            return "function item";
        var ns = name.NamespaceUri;
        if (XdmConstants.NsFn.Equals(ns))
            return "fn:" + name.LocalName;
        if (FunctionLibrary.NsMath.Equals(ns))
            return "math:" + name.LocalName;
        if (FunctionLibrary.NsMap.Equals(ns))
            return "map:" + name.LocalName;
        if (FunctionLibrary.NsArray.Equals(ns))
            return "array:" + name.LocalName;
        return name.EQName;
    }

    /// <summary>
    /// Apply the function conversion rules to one argument; a failure names the function and the
    /// argument position.
    /// </summary>
    internal static XdmSequence ConvertArgument(XdmSequence value, SeqType type, DynamicContext ctx, XdmQName? functionName, int argIndex)
    {
        try
        {
            return SequenceTypeMatcher.Convert(value, type, ctx, "XPTY0004");
        }
        catch (XPathException ex)
        {
            if (ex.GetType() != typeof(XPathException) || !XPathException.ErrorNamespace.Equals(ex.CodeName.NamespaceUri))
                throw;
            throw new XPathException(ex.Code, FunctionDisplayName(functionName) +
                ", argument " +
                (argIndex + 1) +
                ": " +
                ex.Description, ex);
        }
    }

    /// <summary>Call the static implementation of a library function with converted arguments.</summary>
    internal static XdmSequence InvokeBuiltIn(FunctionDef def, DynamicContext ctx, List<XdmSequence> args)
    {
        ctx.EnterCall();
        try
        {
            return def.Impl(ctx, args);
        }
        finally
        {
            ctx.LeaveCall();
        }
    }

    private static bool IsSingleBoolean(XdmSequence seq)
    {
        return seq.IsSingleton &&
            seq.First is XdmAtomic atomic &&
            atomic.Type == AtomicType.Boolean;
    }

    /// <summary>
    /// A general comparison (<c>=</c>, <c>!=</c>, <c>&lt;</c>, <c>&lt;=</c>,
    /// <c>&gt;</c>, <c>&gt;=</c>): both operands are atomised and compared pairwise with
    /// the default collation of the static context; true if any pair compares true. In XPath 1.0
    /// compatibility mode its comparison rules apply (XPath 3.1 section 3.7.2); its first rule, which
    /// turns the other operand of a single xs:boolean into its effective boolean value, is applied to
    /// the operand before atomisation, so that a node (also an empty element or document node) is
    /// <c>true</c>. For <c>=</c> against a long sequence (at least 64 items),
    /// one atomic value, or any number of strings, untyped values and untyped nodes against a sequence
    /// of strings and untyped values, is answered from a hash index of the long sequence kept in the
    /// run cache of the dynamic context: built when the same sequence object is compared a second
    /// time, and reused for it afterwards.
    /// </summary>
    public static bool GeneralCompare(ComparisonOp op, XdmSequence left, XdmSequence right, DynamicContext ctx)
    {
        if (!op.IsGeneral)
            throw new ArgumentException("Not a general comparison: " + op);
        if (ctx.StaticContext.IsXPath10Compatibility && (IsSingleBoolean(left) || IsSingleBoolean(right)))
            return GeneralCompareAtoms(op, XdmSequence.Of(XdmAtomic.Bool(Atomizer.GetEffectiveBooleanValue(left))), XdmSequence.Of(XdmAtomic.Bool(Atomizer.GetEffectiveBooleanValue(right))), ctx);
        if (op == ComparisonOp.GeneralEq && !ctx.StaticContext.IsXPath10Compatibility)
        {
            var fast = GetIndexedEquality(left, right, ctx);
            if (fast != null)
                return fast.Value;
        }
        return GeneralCompareAtoms(op, Atomize(left), Atomize(right), ctx);
    }

    /// <summary>
    /// A value comparison (<c>eq</c>, <c>ne</c>, <c>lt</c>, <c>le</c>,
    /// <c>gt</c>, <c>ge</c>): each operand is atomised to at most one value, an
    /// xs:untypedAtomic value is compared as xs:string, strings with the default collation of the
    /// static context.
    /// </summary>
    public static XdmSequence ValueCompare(ComparisonOp op, XdmSequence left, XdmSequence right, DynamicContext ctx)
    {
        if (!op.IsValue)
            throw new ArgumentException("Not a value comparison: " + op);
        var l = AtomizeOptional(left, "left operand of a value comparison");
        if (l == null)
            return XdmSequence.Empty;
        var r = AtomizeOptional(right, "right operand of a value comparison");
        if (r == null)
            return XdmSequence.Empty;
        if (l.Type == AtomicType.UntypedAtomic)
            l = XdmAtomic.String(l.StringValue);
        if (r.Type == AtomicType.UntypedAtomic)
            r = XdmAtomic.String(r.StringValue);
        return BoolImpl(AtomicComparator.ValueCompare(op, l, r, GetDefaultCollation(ctx), ctx));
    }

    /// <summary>A node comparison (<c>is</c>, <c>&lt;&lt;</c>, <c>&gt;&gt;</c>).</summary>
    public static XdmSequence NodeCompare(ComparisonOp op, XdmSequence left, XdmSequence right)
    {
        if (op.IsGeneral || op.IsValue)
            throw new ArgumentException("Not a node comparison: " + op);
        if (left.IsEmpty || right.IsEmpty)
            return XdmSequence.Empty;
        if (!left.IsSingleton ||
            !right.IsSingleton ||
            !(left[0] is IXdmNode l) ||
            !(right[0] is IXdmNode r))
            throw XPathException.Type("The operands of a node comparison must be single nodes");
        return (op) switch
        {
            ComparisonOp.NodeIs => BoolImpl(l == r),
            ComparisonOp.NodePrecedes => BoolImpl(IXdmNode.CompareDocumentOrder(l, r) < 0),
            _ => BoolImpl(IXdmNode.CompareDocumentOrder(l, r) > 0),
        };
    }

    /// <summary>
    /// Any comparison: DynamicContext),
    /// DynamicContext) or
    /// XdmSequence) by the kind of the operator.
    /// </summary>
    public static XdmSequence Compare(ComparisonOp op, XdmSequence left, XdmSequence right, DynamicContext ctx)
    {
        if (op.IsGeneral)
            return BoolImpl(GeneralCompare(op, left, right, ctx));
        if (op.IsValue)
            return ValueCompare(op, left, right, ctx);
        return NodeCompare(op, left, right);
    }

    /// <summary>
    /// A binary arithmetic operator (<c>+</c>, <c>-</c>, <c>*</c>,
    /// <c>div</c>, <c>idiv</c>, <c>mod</c>). Each operand is atomised to at most
    /// one value and an xs:untypedAtomic value is cast to xs:double. In XPath 1.0 compatibility mode
    /// only the first atomised item counts, an empty operand is NaN, and booleans, strings and
    /// untyped values are converted with fn:number.
    /// </summary>
    public static XdmSequence Arithmetic(BinaryOp op, XdmSequence left, XdmSequence right, DynamicContext ctx)
    {
        if (op == BinaryOp.And || op == BinaryOp.Or)
            throw new ArgumentException("Not an arithmetic operator: " + op);
        if (ctx.StaticContext.IsXPath10Compatibility)
            return XdmSequence.Of(AtomicArithmetic.Arithmetic(op, ArithmeticOperand10(left), ArithmeticOperand10(right), ctx));
        var l = AtomizeOptional(left, "left operand of an arithmetic expression");
        if (l == null)
            return XdmSequence.Empty;
        var r = AtomizeOptional(right, "right operand of an arithmetic expression");
        if (r == null)
            return XdmSequence.Empty;
        return XdmSequence.Of(AtomicArithmetic.Arithmetic(op, UntypedToDouble(l, ctx), UntypedToDouble(r, ctx), ctx));
    }

    /// <summary>
    /// Unary minus or plus, with the operand rules of
    /// DynamicContext).
    /// </summary>
    public static XdmSequence UnaryArithmetic(bool negate, XdmSequence operand, DynamicContext ctx)
    {
        XdmAtomic num;
        if (ctx.StaticContext.IsXPath10Compatibility)
            num = ArithmeticOperand10(operand);
        else
        {
            var value = AtomizeOptional(operand, "operand of a unary operator");
            if (value == null)
                return XdmSequence.Empty;
            num = UntypedToDouble(value, ctx);
        }
        if (negate)
            return XdmSequence.Of(AtomicArithmetic.Negate(num));
        if (!num.IsNumeric)
            throw XPathException.Type("The operand of unary plus must be numeric, not " +
                num.Type.QualifiedName);
        return XdmSequence.Of(num);
    }

    /// <summary>
    /// <c>cast as</c>: atomise the operand and cast it to an atomic type, a list type
    /// (<c>xs:NMTOKENS</c> etc.) or a user-defined simple type of the in-scope schema
    /// definitions.
    /// </summary>
    public static XdmSequence Cast(XdmSequence value, SeqType type, DynamicContext ctx)
    {
        return CastImpl(value, type, false, ctx);
    }

    /// <summary>
    /// <c>castable as</c>: would
    /// DynamicContext) succeed?
    /// </summary>
    public static bool Castable(XdmSequence value, SeqType type, DynamicContext ctx)
    {
        return ((XdmAtomic)CastImpl(value, type, true, ctx)[0]).BooleanValue;
    }

    /// <summary>
    /// Is a path known to be empty from the element index of its document, without evaluating it?
    /// This is the check the evaluator makes before it evaluates a path (and in the early exit of
    /// existence tests): the last step is a child, descendant or descendant-or-self step (or the
    /// fused <c>//name</c> step) with an exact element name that does not occur in the
    /// document, and everything before it is a start expression and steps that cannot raise an error
    /// (axis steps without predicates, unions of such paths), evaluated from a context item that is a
    /// node in a tree with a document root. A tree without numbering and a streamed document have no
    /// index. When this returns <c>false</c> the path has to be evaluated as usual.
    /// </summary>
    public static bool IsEmptyByNameIndex(IExpr.PathExpr expr, DynamicContext ctx)
    {
        return XPathEvaluator.IsEmptyByNameIndex(expr, ctx);
    }

    /// <summary>
    /// The error of a static call of a function the library does not have: the dynamic error of the
    /// fallback error function when the static context binds unknown functions to one (XSLT 3.0
    /// section 3.9.1, see setUnknownFunctionErrorCode(String))
    /// and the name is not in the standard function namespace, XPST0017 otherwise.
    /// </summary>
    private static XPathException CreateUnknownFunctionError(DynamicContext ctx, XdmQName name, int arity)
    {
        var fallbackCode = ctx.StaticContext.UnknownFunctionErrorCode;
        if (fallbackCode != null && !XdmConstants.NsFn.Equals(name.NamespaceUri))
            return XPathException.Of(fallbackCode, "No implementation of the extension function " + name.EQName + "#" + arity + " is available");
        return XPathException.Of("XPST0017", "Unknown function " + name.EQName + "#" + arity);
    }

    /// <summary>Resolve a static function call against the function library of the static context.</summary>
    public static FunctionDef GetFunctionDef(DynamicContext ctx, XdmQName name, int arity)
    {
        var ret = ctx.StaticContext.FunctionLibrary.GetFunction(name, arity);
        if (ret == null)
            throw CreateUnknownFunctionError(ctx, name, arity);
        return ret;
    }

    /// <summary>
    /// Resolve a static function call against the function library of the static context, through
    /// the resolution cache of the call site: the same definition as
    /// int), without building the lookup key again
    /// while the library and its registrations stay the same.
    /// </summary>
    public static FunctionDef GetFunctionDef(DynamicContext ctx, FunctionCallSite site, XdmQName name, int arity)
    {
        var ret = site.GetFunction(ctx.StaticContext.FunctionLibrary, name, arity);
        if (ret == null)
            throw CreateUnknownFunctionError(ctx, name, arity);
        return ret;
    }

    /// <summary>
    /// A static function call with evaluated arguments: the function conversion rules of the
    /// signature are applied to each argument in order (atomisation, xs:untypedAtomic casting,
    /// numeric promotion, the XPath 1.0 compatibility rules where the mode is on, cardinality), then
    /// the static implementation runs with the focus of the given context, within
    /// DynamicContext.enterCall()/DynamicContext.leaveCall(). The result is not
    /// checked against the declared return type, as for a static call in the evaluator.
    /// </summary>
    public static XdmSequence CallFunction(FunctionDef def, DynamicContext ctx, List<XdmSequence> args)
    {
        if (args.Count != def.Arity)
            throw new ArgumentException("The function " +
                def.Name.EQName +
                "#" +
                def.Arity +
                " is called with " +
                args.Count +
                " arguments");
        var paramTypes = def.ParamTypes;
        List<XdmSequence> converted = new(args.Count);
        for (var i = 0; i < args.Count; ++i)
            converted.Add(ConvertArgument(args[i], paramTypes[i], ctx, def.Name, i));
        return InvokeBuiltIn(def, ctx, converted);
    }
}
