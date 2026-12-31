// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;

namespace Xena.XPath.Eval;

/// <summary>
/// Evaluator for IExpr (a port of go-xslt's <c>eval.go</c> and <c>axes.go</c>):
/// an expression is compiled once into a tree of AbstractCompiledExpr nodes
/// (<c>Compile</c>), one node class per expression kind holding its compiled children, and
/// evaluated through them. Owner: evaluator workstream.
/// </summary>
public sealed class XPathEvaluator
{
    /// <summary>
    /// The largest integer range (<c>a to b</c>) that is materialised; longer ranges are an
    /// implementation limit (XPDY0130), as in go-xslt.
    /// </summary>
    public const long MaxRangeSize = 10_000_000L;

    private static readonly XdmSequence TrueSeq = XdmSequence.Of(XdmAtomic.True);
    private static readonly XdmSequence FalseSeq = XdmSequence.Of(XdmAtomic.False);
    // Results of _evalFocusIndependentPredicate besides a 1-based position
    private const int SelectAll = 0;
    private const int SelectNone = -1;
    /// <summary>The local names of the existence functions of the fn namespace (see _tryExistenceCall)</summary>
    private static readonly HashSet<string> ExistenceFunctionNames = ["not", "boolean", "exists", "empty"];
    /// <summary>The name accessors that take a node as argument (see _isCandidateInvariant)</summary>
    private static readonly HashSet<string> NameAccessors = ["name", "local-name", "namespace-uri"];
    /// <summary>
    /// The maximum nesting of <c>and</c> in a candidate predicate, and the maximum number of
    /// operands of one <c>and</c> less one
    /// </summary>
    private const int MaxCandidateComparisons = 8;
    private static readonly AbstractCompiledExpr[] NoExprs = new AbstractCompiledExpr[0];

    private static readonly XPathEvaluator Instance = new XPathEvaluator();

    private XPathEvaluator()
    { }

    private static XdmSequence Bool(bool b)
    {
        return b ? TrueSeq : FalseSeq;
    }

    private static bool EbvImpl(XdmSequence seq)
    {
        return Atomizer.GetEffectiveBooleanValue(seq);
    }


    private static IXdmItem GetContextItem(DynamicContext ctx)
    {
        var ret = ctx.ContextItem;
        if (ret == null)
            throw XPathException.NoContext("The context item is absent");
        return ret;
    }


    private static string GetStringValue(XdmAtomic value)
    {
        return value.IsStringLike ? value.StringValue : value.Lexical;
    }

    private static bool IsPosition(XdmAtomic value, int position)
    {
        var payload = value.Value;
        if (payload is BigInteger bigInt)
            return bigInt.GetBitLength() < 32 && bigInt.IntValue() == position;
        if (payload is BigDecimal bigDec)
            return bigDec.CompareTo(BigDecimal.ValueOf(position)) == 0;
        return value.GetAsDouble() == position;
    }

    private static int GetSelectedPosition(XdmAtomic value)
    {
        var payload = value.Value;
        if (payload is BigInteger bigInt)
            return bigInt.GetBitLength() < 32 ? bigInt.IntValue() : -1;
        if (payload is BigDecimal bigDec)
        {
            var stripped = bigDec.StripTrailingZeros();
            if (stripped.Scale > 0 ||
                stripped.CompareTo(BigDecimal.ValueOf(int.MaxValue)) > 0 ||
                stripped.CompareTo(BigDecimal.ValueOf(int.MinValue)) < 0)
                return -1;
            return stripped.IntValue();
        }
        var d = value.GetAsDouble();
        if (d != Math.Round(d) || d < 1 || d > int.MaxValue)
            return -1;
        return (int)d;
    }

    /// <summary>
    /// Evaluate a predicate for one item: a single number is compared with the context position,
    /// anything else gives its effective boolean value. A predicate that can only be a node
    /// sequence is evaluated with early exit (boolean)).
    /// </summary>
    private static bool IsPredicateTrue(AbstractCompiledExpr predicate, IXdmItem item, int position, int size, DynamicContext ctx)
    {
        return IsPredicateTrueInFocus(predicate, ctx.WithFocus(item, position, size), position);
    }

    /// <summary>
    /// Evaluate a predicate in a focus that is already set: a single number is compared with the
    /// context position, anything else gives its effective boolean value. A predicate that can only
    /// be a node sequence or a boolean is evaluated with early exit
    /// (boolean)).
    /// </summary>
    private static bool IsPredicateTrueInFocus(AbstractCompiledExpr predicate, DynamicContext focus, int position)
    {
        // Optimisation (early exit): a path predicate stops at its first node
        var early = predicate.TryEarlyEbv(focus, true);
        if (early != null)
            return early.Value;
        var value = predicate.Evaluate(focus);
        if (value.IsSingleton && value[0] is XdmAtomic atomic && atomic.IsNumeric)
            return IsPosition(atomic, position);
        return EbvImpl(value);
    }


    private static XPathFunction? GetImplementation(IExpr.FunctionCallExpr call, DynamicContext ctx)
    {
        var def = call.Site
            .GetFunction(ctx.StaticContext.FunctionLibrary, call.Name, call.Args.Count);
        return def == null ? null : def.Impl;
    }

    private static bool IsDefaultImplementation(IExpr.FunctionCallExpr call, DynamicContext ctx)
    {
        var impl = GetImplementation(call, ctx);
        if (impl == null)
            return false;
        var @default = FunctionLibrary.Default.GetFunction(call.Name, call.Args.Count);
        return @default != null && @default.Impl == impl;
    }

    /// <summary>
    /// java.util.function.Predicate)
    /// with the calls resolved in the function library of the static context: a listed built-in
    /// function must resolve to the implementation of the shared default library, and the call of a
    /// pure host function (a pure stylesheet function, see
    /// isDeterministic()) is accepted as well.
    /// </summary>
    private static bool IsFocusIndependentExpr(IExpr expr, DynamicContext ctx)
    {
        return ExprWalker.IsFocusIndependent(expr, call => IsDefaultImplementation(call, ctx), call => CallMemo.IsPureHostCall(call, ctx.StaticContext.FunctionLibrary));
    }

    /// <summary>
    /// Is a predicate's value the same for every candidate, so that one evaluation decides for all
    /// of them? See java.util.function.Predicate);
    /// every static function call in it must also resolve, in the function library of the static
    /// context, to the implementation of the shared default library, so that a host function
    /// registered under a built-in name is never assumed to be focus-free. A literal is left to the
    /// literal shortcut of the callers.
    /// </summary>
    private static bool IsFocusIndependentPredicate(AbstractCompiledExpr predicate, DynamicContext ctx)
    {
        var expr = predicate.Expression;
        if (expr is IExpr.LiteralExpr || expr is IExpr.PathExpr || expr is IExpr.ContextItemExpr)
            return false;
        return IsFocusIndependentExpr(expr, ctx);
    }


    private static XdmQName? GetExactName(NodeTest? test)
    {
        if (test == null ||
            test.Kind != NodeTestKind.Name ||
            test.AnyName ||
            test.AnyNamespace ||
            test.AnyLocalName)
            return null;
        return test.Name;
    }

    /// <summary>
    /// What a comparison of a candidate predicate (see
    /// DynamicContext)) reads from the
    /// candidate.
    /// </summary>
    private enum CandidateAccessorKind
    {
        /// <summary><c>fn:name()</c></summary>
        Name,
        /// <summary><c>fn:local-name()</c></summary>
        LocalName,
        /// <summary><c>fn:namespace-uri()</c></summary>
        NamespaceUri,
        /// <summary><c>@a</c>: the typed value of the attribute of an exact name</summary>
        Attribute,
        /// <summary><c>a</c>: the typed values of the child elements of an exact name</summary>
        Child,
        /// <summary><c>.</c>: the typed value of the candidate</summary>
        Self,
        /// <summary><c>string(@a)</c>: the string value of the attribute, "" without one</summary>
        StringOfAttribute,
        /// <summary><c>string()</c>, <c>string(.)</c>: the string value of the candidate</summary>
        StringOfSelf,
    }

    /// <summary>
    /// One comparison of a candidate predicate (see
    /// DynamicContext)): a name or a string of
    /// the candidate compared for equality with an expression that has the same value for every
    /// candidate. The strings of that value are computed on first use, so within one predicate
    /// application.
    /// </summary>
    private sealed class CandidateComparison
    {
        internal readonly AbstractCompiledExpr comparison;
        internal readonly CandidateAccessorKind accessor;
        // The node test of ATTRIBUTE, CHILD and STRING_OF_ATTRIBUTE, null otherwise
        internal readonly NodeTest? test;
        internal readonly AbstractCompiledExpr value;
        internal readonly bool valueComparison;
        internal bool evaluated;
        // Null if the value needs the generic comparison
        internal string[]? strings;

        internal CandidateComparison(ComparisonNode comparison, CandidateAccessorKind accessor, NodeTest? test, AbstractCompiledExpr value)
        {
            this.comparison = comparison;
            this.accessor = accessor;
            this.test = test;
            this.value = value;
            this.valueComparison = comparison.op == ComparisonOp.ValueEq;
        }
    }

    /// <summary>What a candidate predicate reads from the candidate (see CandidateComparison).</summary>
    private sealed record CandidateAccessor(CandidateAccessorKind Accessor, NodeTest? Test)
    { }


    private static NodeTest? GetSingleNamedStep(IExpr expr, Axis axis)
    {
        if (!(expr is IExpr.PathExpr path) ||
            path.Start != null ||
            path.Absolute ||
            path.Steps.Count != 1)
            return null;
        var step = path.Steps[0];
        if (step.Axis != axis || step.Postfix != null || step.Predicates.Count != 0)
            return null;
        return GetExactName(step.Test) == null ? null : step.Test;
    }

    /// <summary>
    /// Recognise what one side of a comparison reads from the candidate: a built-in name accessor
    /// without argument (<c>name()</c>, <c>local-name()</c>,
    /// <c>namespace-uri()</c>), the built-in <c>fn:string</c> of the context item or of
    /// one attribute (<c>string()</c>, <c>string(.)</c>, <c>string(@a)</c>), the
    /// context item (<c>.</c>), an attribute (<c>@a</c>) or, for a general comparison
    /// only (a value comparison would raise an error for two of them), the child elements of a name
    /// (<c>a</c>).
    /// </summary>
    private static CandidateAccessor? GetCandidateAccessor(IExpr expr, bool valueComparison, DynamicContext ctx)
    {
        if (expr is IExpr.ContextItemExpr)
            return new CandidateAccessor(CandidateAccessorKind.Self, null);
        if (expr is IExpr.FunctionCallExpr call)
        {
            if (!XdmConstants.NsFn.Equals(call.Name.NamespaceUri))
                return null;
            var localName = call.Name.LocalName;
            CandidateAccessorKind? accessor;
            NodeTest? innerTest = null;
            if (call.Args.Count == 0)
                accessor = (localName) switch
                {
                    "name" => CandidateAccessorKind.Name,
                    "local-name" => CandidateAccessorKind.LocalName,
                    "namespace-uri" => CandidateAccessorKind.NamespaceUri,
                    "string" => CandidateAccessorKind.StringOfSelf,
                    _ => null,
                };
            else
                if (call.Args.Count == 1 && localName.Equals("string"))
                {
                    var arg = call.Args[0];
                    innerTest = GetSingleNamedStep(arg, Axis.Attribute)!;
                    if (innerTest != null)
                        accessor = CandidateAccessorKind.StringOfAttribute;
                    else
                        accessor = arg is IExpr.ContextItemExpr ? CandidateAccessorKind.StringOfSelf : null;
                }
                else
                    accessor = null;
            if (accessor == null || !IsDefaultImplementation(call, ctx))
                return null;
            return new CandidateAccessor(accessor.Value, innerTest);
        }
        var test = GetSingleNamedStep(expr, Axis.Attribute);
        if (test != null)
            return new CandidateAccessor(CandidateAccessorKind.Attribute, test);
        test = valueComparison ? null : GetSingleNamedStep(expr, Axis.Child);
        if (test != null)
            return new CandidateAccessor(CandidateAccessorKind.Child, test);
        return null;
    }

    /// <summary>
    /// Has an expression the same value for every candidate of a predicate? True for
    /// <c>current()</c> (the XSLT implementation FnContext.XSLT_CURRENT, whose item
    /// the focus of the predicate does not change), for a built-in name accessor applied to it
    /// (<c>name(current())</c>) and for whatever ExprWalker.isFocusIndependent accepts
    /// with built-in functions only (<c>'x'</c>, <c>$name</c>,
    /// <c>substring($param, 2)</c>).
    /// </summary>
    private static bool IsCandidateInvariant(IExpr expr, DynamicContext ctx)
    {
        var inner = expr;
        if (expr is IExpr.FunctionCallExpr call &&
            call.Args.Count == 1 &&
            XdmConstants.NsFn.Equals(call.Name.NamespaceUri) &&
            NameAccessors.Contains(call.Name.LocalName) &&
            IsDefaultImplementation(call, ctx))
            inner = call.Args[0];
        if (inner is IExpr.FunctionCallExpr innerCall &&
            innerCall.Args.Count == 0 &&
            GetImplementation(innerCall, ctx) == FnContext.XsltCurrent)
            return true;
        return IsFocusIndependentExpr(expr, ctx);
    }

    /// <summary>
    /// Collect the comparisons of a candidate predicate, an <c>and</c> of comparisons
    /// (depth-limited).
    /// </summary>
    private static bool CollectCandidateComparisonsRecursive(AbstractCompiledExpr expr, DynamicContext ctx, int depth, List<CandidateComparison> target)
    {
        if (expr is LogicalNode and && and.and)
        {
            if (depth >= MaxCandidateComparisons || and.operands.Length > MaxCandidateComparisons + 1)
                return false;
            foreach (var operand in and.operands)
                if (!CollectCandidateComparisonsRecursive(operand, ctx, depth + 1, target))
                    return false;
            return true;
        }
        if (!(expr is ComparisonNode comp) ||
            (comp.op != ComparisonOp.GeneralEq && comp.op != ComparisonOp.ValueEq))
            return false;
        var valueComparison = comp.op == ComparisonOp.ValueEq;
        var accessor = GetCandidateAccessor(comp.left.Expression, valueComparison, ctx);
        var value = comp.right;
        if (accessor == null)
        {
            accessor = GetCandidateAccessor(comp.right.Expression, valueComparison, ctx);
            value = comp.left;
        }
        if (accessor == null || !IsCandidateInvariant(value.Expression, ctx))
            return false;
        target.Add(new CandidateComparison(comp, accessor.Accessor, accessor.Test, value));
        return true;
    }

    /// <summary>
    /// Recognise a candidate predicate: an <c>and</c> of <c>=</c> or <c>eq</c>
    /// comparisons, each of something read from the candidate (see
    /// DynamicContext)) with an expression of the same
    /// value for every candidate (see DynamicContext)), under
    /// the codepoint collation: <c>name() = name(current())</c>,
    /// <c>local-name() = local-name(current()) and namespace-uri() = namespace-uri(current())</c>,
    /// <c>local-name() eq 'x'</c>, <c>@name = substring($param, 2)</c>,
    /// <c>string(@id) = $s</c>, <c>. = $v</c> and the like. Such a predicate is tested
    /// per candidate by
    /// DynamicContext).
    /// </summary>
    private static List<CandidateComparison>? GetCandidateComparisons(AbstractCompiledExpr predicate, DynamicContext ctx)
    {
        if (!(predicate is ComparisonNode) && !(predicate is LogicalNode))
            return null;
        if (XPathOperators.GetDefaultCollation(ctx) != null)
            return null;
        var ret = new List<CandidateComparison>();
        return CollectCandidateComparisonsRecursive(predicate, ctx, 0, ret) ? ret : null;
    }


    private static string[]? GetComparedStrings(CandidateComparison comp, XdmSequence value)
    {
        var atoms = XPathOperators.Atomize(value);
        if (comp.valueComparison && atoms.Count > 1)
            return null;
        var name = comp.accessor is CandidateAccessorKind.Name or CandidateAccessorKind.LocalName or CandidateAccessorKind.NamespaceUri;
        var ret = new string[atoms.Count];
        for (var i = 0; i < ret.Length; ++i)
        {
            if (!(atoms[i] is XdmAtomic atomic))
                return null;
            var type = atomic.Type;
            if (name)
            {
                if (!atomic.IsStringLike)
                    return null;
                if (type == AtomicType.UntypedAtomic && comp.accessor == CandidateAccessorKind.NamespaceUri)
                    return null;
            }
            else
                if (type != AtomicType.String && type != AtomicType.UntypedAtomic)
                    return null;
            ret[i] = atomic.StringValue;
        }
        return ret;
    }

    private static bool IsUntyped(IXdmNode node)
    {
        return node.SchemaType == null && node.TypeAnnotation == null;
    }


    private static IXdmNode? FindAttribute(IXdmNode node, NodeTest test)
    {
        var count = node.AttributeCount;
        for (var i = 0; i < count; ++i)
        {
            var attr = node.GetAttributeAtIndex(i);
            if (NodeTestMatcher.Matches(test, attr, XdmNodeKind.Attribute))
                return attr;
        }
        return null;
    }

    private static bool ContainsString(string[]? strings, string value)
    {
        foreach (var s in strings!)
            if (s.Equals(value))
                return true;
        return false;
    }

    /// <summary>
    /// Test one comparison of a candidate predicate directly on a node with the strings of its
    /// compared value.
    /// </summary>
    private static bool? TestCandidateNode(CandidateComparison comp, IXdmNode node)
    {
        var strings = comp.strings;
        switch (comp.accessor)
        {
            case CandidateAccessorKind.Name:
                return (ContainsString(strings, FnAccessor.GetName(node)));
            case CandidateAccessorKind.LocalName:
                return (ContainsString(strings, FnAccessor.GetLocalName(node)));
            case CandidateAccessorKind.NamespaceUri:
                return (ContainsString(strings, FnAccessor.GetNamespaceUri(node)));
            case CandidateAccessorKind.Attribute:
                {
                    // No attribute is an empty operand, which equals nothing
                    var attr = FindAttribute(node, comp.test!);
                    if (attr == null)
                        return false;
                    if (!IsUntyped(attr))
                        return null;
                    return (ContainsString(strings, attr.StringValue));
                }
            case CandidateAccessorKind.Child:
                {
                    // The generic evaluation atomises all children first, so a typed one decides before any match
                    var count = node.ChildCount;
                    for (var i = 0; i < count; ++i)
                    {
                        var child = node.GetChildAtIndex(i);
                        if (NodeTestMatcher.Matches(comp.test!, child, XdmNodeKind.Element) && !IsUntyped(child))
                            return null;
                    }
                    for (var i = 0; i < count; ++i)
                    {
                        var child = node.GetChildAtIndex(i);
                        if (NodeTestMatcher.Matches(comp.test!, child, XdmNodeKind.Element) &&
                            ContainsString(strings, child.StringValue))
                            return true;
                    }
                    return false;
                }
            case CandidateAccessorKind.Self:
                if (!IsUntyped(node))
                    return null;
                return (ContainsString(strings, node.StringValue));
            case CandidateAccessorKind.StringOfAttribute:
                {
                    var attr = FindAttribute(node, comp.test!);
                    return (ContainsString(strings, attr == null ? "" : attr.StringValue));
                }
            case CandidateAccessorKind.StringOfSelf:
                return (ContainsString(strings, node.StringValue));
            default:
                throw new InvalidOperationException("Unknown accessor " + comp.accessor);
        }
    }

    /// <summary>
    /// Test a candidate predicate (see
    /// DynamicContext)) for one candidate, as
    /// the generic evaluation would: the comparisons left to right, each stopping the test when false.
    /// The compared value of a comparison is evaluated once, when the first candidate reaches it; the
    /// name or string of the candidate is then compared directly, without a focus, atomic values or
    /// the generic comparison per candidate. A candidate that is no node, a value that is no string
    /// and a typed node go through the generic evaluation of the comparison.
    /// </summary>
    private static bool IsCandidatePredicateTrue(List<CandidateComparison> comparisons, IXdmItem item, int position, int size, DynamicContext ctx)
    {
        // Indexed: the iterator of the list showed in the profile of the hot loop
        var comparisonsCount = comparisons.Count;
        for (var i = 0; i < comparisonsCount; ++i)
        {
            var comp = comparisons[i];
            if (!comp.evaluated)
            {
                comp.strings = GetComparedStrings(comp, comp.value.Evaluate(ctx.WithFocus(item, position, size)))!;
                comp.evaluated = true;
            }
            bool? direct = null;
            if (comp.strings != null && item is IXdmNode node)
                direct = TestCandidateNode(comp, node);
            var @true = direct != null ? direct.Value
                : comp.comparison.GetEbv(ctx.WithFocus(item, position, size));
            if (!@true)
                return false;
        }
        return true;
    }

    private static IExpr.StepExpr? GetExistenceStep(AbstractCompiledExpr predicate)
    {
        var expr = predicate.Expression;
        if (GetSingleNamedStep(expr, Axis.Attribute) == null && GetSingleNamedStep(expr, Axis.Child) == null)
            return null;
        return ((IExpr.PathExpr)expr).Steps[0];
    }

    /// <summary>
    /// Test an existence predicate (see <c>GetExistenceStep</c>) for one
    /// candidate: a node passes if it has an attribute or child element that passes the name test;
    /// anything else goes through the generic evaluation (which raises the error of a path over an
    /// atomic value).
    /// </summary>
    private static bool IsExistencePredicateTrue(IExpr.StepExpr step, AbstractCompiledExpr predicate, IXdmItem item, int position, int size, DynamicContext ctx)
    {
        if (!(item is IXdmNode node))
            return IsPredicateTrue(predicate, item, position, size, ctx);
        if (step.Axis == Axis.Attribute)
            return FindAttribute(node, step.Test!) != null;
        var count = node.ChildCount;
        for (var i = 0; i < count; ++i)
            if (NodeTestMatcher.Matches(step.Test!, node.GetChildAtIndex(i), XdmNodeKind.Element))
                return true;
        return false;
    }

    /// <summary>
    /// Evaluate a focus-independent predicate (see
    /// DynamicContext)) once, with the focus of
    /// the given candidate, exactly as
    /// DynamicContext) evaluates it, and
    /// say which candidates it keeps: a single number selects the one position it equals, anything
    /// else all candidates or none by its effective boolean value.
    /// </summary>
    private static int EvalFocusIndependentPredicate(AbstractCompiledExpr predicate, IXdmItem item, int position, int size, DynamicContext ctx)
    {
        var focus = ctx.WithFocus(item, position, size);
        // Optimisation (early exit): a path predicate stops at its first node
        var early = predicate.TryEarlyEbv(focus, true);
        if (early != null)
            return early.Value ? SelectAll : SelectNone;
        var value = predicate.Evaluate(focus);
        if (value.IsSingleton && value[0] is XdmAtomic atomic && atomic.IsNumeric)
        {
            var pos = GetSelectedPosition(atomic);
            return pos >= 1 ? pos : SelectNone;
        }
        return EbvImpl(value) ? SelectAll : SelectNone;
    }


    private static XdmAtomic? GetNumericLiteral(AbstractCompiledExpr predicate)
    {
        if (predicate.Expression is IExpr.LiteralExpr literal && literal.Value.IsNumeric)
            return literal.Value;
        return null;
    }

    /// <summary>
    /// The positions a position predicate (see
    /// DynamicContext)) keeps: 1-based,
    /// inclusive, within the sequence; empty if <c>nFirst &gt; nLast</c>.
    /// </summary>
    private sealed record PositionRange(int First, int Last)
    { }

    private static IExpr.FunctionCallExpr? GetPositionCall(IExpr expr)
    {
        if (expr is IExpr.FunctionCallExpr call &&
            call.Args.Count == 0 &&
            "position".Equals(call.Name.LocalName) &&
            XdmConstants.NsFn.Equals(call.Name.NamespaceUri))
            return call;
        return null;
    }

    private static bool IsOrderingOp(ComparisonOp op)
    {
        return (op) switch
        {
            ComparisonOp.GeneralLt or ComparisonOp.GeneralLe or ComparisonOp.GeneralGt or ComparisonOp.GeneralGe or ComparisonOp.ValueLt or ComparisonOp.ValueLe or ComparisonOp.ValueGt or ComparisonOp.ValueGe => true,
            _ => false,
        };
    }

    /// <summary>
    /// Compare one context position with the atomised other operand of a position predicate exactly
    /// as the comparison is written (operand order and operator).
    /// </summary>
    private static bool IsPositionComparisonTrue(ComparisonOp op, bool positionLeft, XdmSequence boundAtoms, int positionCount, DynamicContext ctx)
    {
        var position = XdmSequence.Of(XdmAtomic.Integer(positionCount));
        return EbvImpl(positionLeft ? XPathOperators.Compare(op, position, boundAtoms, ctx)
                                                              : XPathOperators.Compare(op, boundAtoms, position, ctx));
    }

    private static bool IsPositionRangeOfRange(ComparisonNode comparison, DynamicContext ctx)
    {
        return comparison.op == ComparisonOp.GeneralEq &&
            comparison.positionBound is RangeNode &&
            !ctx.StaticContext.IsXPath10Compatibility;
    }

    /// <summary>
    /// The part of DynamicContext) that
    /// depends only on the expression and the static context: is the predicate a comparison of the
    /// built-in <c>fn:position()</c> with a focus-independent operand of a shape that keeps one
    /// range of positions?
    /// </summary>
    private static bool IsPositionRangePredicate(AbstractCompiledExpr predicate, DynamicContext ctx)
    {
        if (!(predicate is ComparisonNode comparison) || comparison.positionBound == null)
            return false;
        var bound = comparison.positionBound;
        // A range compared by ordering would be materialised: leave it to the generic evaluation
        if (!IsPositionRangeOfRange(comparison, ctx) && (!IsOrderingOp(comparison.op) || bound is RangeNode))
            return false;
        return IsDefaultImplementation(comparison.positionCall!, ctx) &&
            IsFocusIndependentExpr(bound.Expression, ctx);
    }

    /// <summary>
    /// A position predicate compares the built-in <c>fn:position()</c> with an operand whose
    /// value is the same for every item (see
    /// java.util.function.Predicate)):
    /// <c>[position() &gt; $n]</c>, <c>[position() le 3]</c>, <c>[2 &lt;
    /// position()]</c> with numeric values, and <c>[position() = $a to $b]</c> (not in XPath
    /// 1.0 compatibility mode). The operand is evaluated once, with the focus of the first item, and
    /// the positions it keeps form one? range, so the predicate keeps a subsequence without a focus
    /// per item:
    /// <ul>
    /// <li>an ordering comparison of an integer with numeric values changes its result at most once
    /// while the integer grows (numeric promotion is monotone, NaN never compares true; a general
    /// comparison is true if one value compares true), so the first and last positions decide whether
    /// it keeps all, none, a prefix or a suffix, and a binary search with the comparison as written
    /// finds the bound;</li>
    /// <li><c>position() = $a to $b</c> keeps the positions from <c>$a</c> to
    /// <c>$b</c>, as the comparison with a range does without materialising it.</li>
    /// </ul>
    /// The errors of the operand are raised at the first item, as by the generic evaluation, and a
    /// comparison of an integer with numeric values raises none.
    /// </summary>
    private static PositionRange? GetPositionRange(AbstractCompiledExpr predicate, XdmSequence seq, DynamicContext ctx)
    {
        if (!IsPositionRangePredicate(predicate, ctx))
            return null;
        var comparison = (ComparisonNode)predicate;
        var op = comparison.op;
        var bound = comparison.positionBound;
        var rangeFlag = IsPositionRangeOfRange(comparison, ctx);
        var size = seq.Count;
        ctx.CheckInterrupt();
        var focus = ctx.WithFocus(seq[0], 1, size);
        if (rangeFlag)
        {
            var range = (RangeNode)bound!;
            var fromValue = GetRangeOperand(range!.from.Evaluate(focus), focus);
            var toValue = GetRangeOperand(range.to.Evaluate(focus), focus);
            if (fromValue is not { } from || toValue is not { } to)
                return new PositionRange(1, 0);
            // Clamp to the positions of the sequence, at any magnitude of the operands
            var firstCount = from.CompareTo(BigInteger.One) < 0 ? 1
                : from.CompareTo(new BigInteger(size)) > 0 ? size + 1
                : from.IntValue();
            var lastCount = to.CompareTo(new BigInteger(size)) > 0 ? size
                : to.CompareTo(BigInteger.Zero) < 0 ? 0 : to.IntValue();
            return new PositionRange(firstCount, lastCount);
        }
        var atoms = XPathOperators.Atomize(bound!.Evaluate(focus));
        // Several values are an error of a value comparison: the generic evaluation raises it
        if (op.IsValue && atoms.Count > 1)
            return null;
        foreach (var atom in atoms)
            if (!((XdmAtomic)atom).IsNumeric)
                return null;
        var positionLeft = comparison.positionLeft;
        var firstFlag = IsPositionComparisonTrue(op, positionLeft, atoms, 1, ctx);
        var lastFlag = size == 1 ? firstFlag : IsPositionComparisonTrue(op, positionLeft, atoms, size, ctx);
        if (firstFlag == lastFlag)
            return firstFlag ? new PositionRange(1, size) : new PositionRange(1, 0);
        // The result changes once between 1 and nSize: find the last position with the result of 1
        var low = 1;
        var high = size;
        while (high - low > 1)
        {
            var mid = (low + high) >>> 1;
            if (IsPositionComparisonTrue(op, positionLeft, atoms, mid, ctx) == firstFlag)
                low = mid;
            else
                high = mid;
        }
        return firstFlag ? new PositionRange(1, low) : new PositionRange(high, size);
    }

    /// <summary>
    /// Find the first item of a sequence (in its current order) for which a predicate is true, with
    /// the context positions and size of the whole sequence.
    /// </summary>
    private static int FindPassing(XdmSequence seq, AbstractCompiledExpr predicate, int from, DynamicContext ctx)
    {
        var size = seq.Count;
        var literal = GetNumericLiteral(predicate);
        if (literal != null)
        {
            var pos = GetSelectedPosition(literal);
            return pos > from && pos <= size ? pos - 1 : -1;
        }
        if (from < size)
        {
            var range = GetPositionRange(predicate, seq, ctx);
            if (range != null)
            {
                // Optimisation: a position predicate keeps a range of positions, decided without a focus per item
                var index = Math.Max(range.First - 1, from);
                return index < range.Last ? index : -1;
            }
        }
        if (size - from >= 2 && IsFocusIndependentPredicate(predicate, ctx))
        {
            ctx.CheckInterrupt();
            var selected = EvalFocusIndependentPredicate(predicate, seq[from], from + 1, size, ctx);
            if (selected == SelectAll)
                return from;
            return selected > from && selected <= size ? selected - 1 : -1;
        }
        var candidateComparisons = GetCandidateComparisons(predicate, ctx);
        if (candidateComparisons != null)
        {
            // Optimisation: a candidate predicate evaluates its compared values once and compares strings
            for (var i = from; i < size; ++i)
            {
                ctx.CheckInterrupt();
                if (IsCandidatePredicateTrue(candidateComparisons, seq[i], i + 1, size, ctx))
                    return i;
            }
            return -1;
        }
        var existenceStep = GetExistenceStep(predicate);
        if (existenceStep != null)
        {
            // Optimisation: [@a] and [a] look at the attributes or children without a focus per candidate
            for (var i = from; i < size; ++i)
            {
                ctx.CheckInterrupt();
                if (IsExistencePredicateTrue(existenceStep, predicate, seq[i], i + 1, size, ctx))
                    return i;
            }
            return -1;
        }
        for (var i = from; i < size; ++i)
        {
            ctx.CheckInterrupt();
            if (IsPredicateTrue(predicate, seq[i], i + 1, size, ctx))
                return i;
        }
        return -1;
    }

    /// <summary>Apply one predicate to a sequence in its current order (axis order for an axis step).</summary>
    private static XdmSequence ApplyPredicate(XdmSequence seq, AbstractCompiledExpr predicate, DynamicContext ctx)
    {
        var size = seq.Count;
        if (size == 0)
            return seq;
        var literal = GetNumericLiteral(predicate);
        if (literal != null)
        {
            // A numeric literal selects one position without evaluating per item
            var pos = GetSelectedPosition(literal);
            return pos >= 1 && pos <= size ? XdmSequence.Of(seq[pos - 1]) : XdmSequence.Empty;
        }
        var range = GetPositionRange(predicate, seq, ctx);
        if (range != null)
        {
            // Optimisation: a position predicate (such as [position() > 1]) keeps a subsequence, decided
            // without a focus per item
            return seq.SubSequence(range.First - 1, Math.Max(range.Last, range.First - 1));
        }
        if (size >= 2 && IsFocusIndependentPredicate(predicate, ctx))
        {
            // One evaluation decides for all candidates
            ctx.CheckInterrupt();
            var selected = EvalFocusIndependentPredicate(predicate, seq[0], 1, size, ctx);
            if (selected == SelectAll)
                return seq;
            return selected >= 1 && selected <= size ? XdmSequence.Of(seq[selected - 1]) : XdmSequence.Empty;
        }
        var builder = new XdmSequence.Builder();
        var candidateComparisons = GetCandidateComparisons(predicate, ctx);
        if (candidateComparisons != null)
        {
            // Optimisation: a candidate predicate evaluates its compared values once and compares strings
            for (var i = 0; i < size; ++i)
            {
                ctx.CheckInterrupt();
                var item = seq[i];
                if (IsCandidatePredicateTrue(candidateComparisons, item, i + 1, size, ctx))
                    builder.Add(item);
            }
            return builder.Build();
        }
        var existenceStep = GetExistenceStep(predicate);
        if (existenceStep != null)
        {
            // Optimisation: [@a] and [a] look at the attributes or children without a focus per candidate
            for (var i = 0; i < size; ++i)
            {
                ctx.CheckInterrupt();
                var item = seq[i];
                if (IsExistencePredicateTrue(existenceStep, predicate, item, i + 1, size, ctx))
                    builder.Add(item);
            }
            return builder.Build();
        }
        for (var i = 0; i < size; ++i)
        {
            ctx.CheckInterrupt();
            var item = seq[i];
            if (IsPredicateTrue(predicate, item, i + 1, size, ctx))
                builder.Add(item);
        }
        return builder.Build();
    }

    /// <summary>
    /// Apply the predicates one after the other (XPath 3.1 sections 3.2.1 and 3.3.3), each to the
    /// complete result of the one before, so that the positions of each predicate count within that
    /// result.
    /// </summary>
    private static XdmSequence ApplyPredicates(XdmSequence seq, AbstractCompiledExpr[] predicates, DynamicContext ctx)
    {
        var ret = seq;
        foreach (var predicate in predicates)
            ret = ApplyPredicate(ret, predicate, ctx);
        return ret;
    }

    /// <summary>
    /// Apply all predicates but the last one completely (the positions of a predicate depend on the
    /// full result of the one before).
    /// </summary>
    private static XdmSequence ApplyPredicatesButLast(XdmSequence seq, AbstractCompiledExpr[] predicates, DynamicContext ctx)
    {
        var ret = seq;
        for (var i = 0; i < predicates.Length - 1; ++i)
            ret = ApplyPredicate(ret, predicates[i], ctx);
        return ret;
    }

    /// <summary>
    /// Early exit: would the predicates keep at least one item? The last predicate stops at the first
    /// item that passes.
    /// </summary>
    private static bool HasPassingItem(XdmSequence seq, AbstractCompiledExpr[] predicates, DynamicContext ctx)
    {
        if (predicates.Length == 0)
            return !seq.IsEmpty;
        var candidates = ApplyPredicatesButLast(seq, predicates, ctx);
        return FindPassing(candidates, predicates[predicates.Length - 1], 0, ctx) >= 0;
    }


    private static XdmQName? GetIndexableName(IExpr.StepExpr step)
    {
        var axis = step.Axis;
        if (axis != Axis.Descendant && axis != Axis.DescendantOrSelf)
            return null;
        return GetExactName(step.Test);
    }

    /// <summary>
    /// For the explanation: how a predicate is applied to a sequence of two or more items, as
    /// DynamicContext) decides it.
    /// </summary>
    private static string GetPredicateEvaluation(AbstractCompiledExpr predicate, DynamicContext ctx)
    {
        if (GetNumericLiteral(predicate) != null)
            return "position literal";
        if (IsPositionRangePredicate(predicate, ctx))
            return "position range";
        if (IsFocusIndependentPredicate(predicate, ctx))
            return "once for all items";
        if (GetCandidateComparisons(predicate, ctx) != null)
            return "candidate comparison";
        if (GetExistenceStep(predicate) != null)
            return "attribute or child test";
        return "per item";
    }

    /// <summary>For the explanation: the predicates of a step or filter, each with its evaluation.</summary>
    private static void ExplainPredicates(ExplainContext ec, AbstractCompiledExpr[] predicates, ExplainNode node)
    {
        foreach (var predicate in predicates)
        {
            var child = ec.Add(predicate, node, "predicate");
            child.SetAttribute("evaluation", GetPredicateEvaluation(predicate, ec.DynamicContext));
        }
    }

    /// <summary>
    /// For the explanation: how the existence of the result of a last step is decided from one context
    /// node, as DynamicContext) does it.
    /// </summary>
    private static string GetLastStepExistence(CompiledStep step)
    {
        var axis = step.step.Axis;
        if (step.postfix == null && axis == Axis.Self)
            return "context node directly";
        if (step.postfix == null && axis == Axis.Parent)
            return "parent directly";
        if (step.postfix == null && step.predicates.Length == 0)
        {
            if (step.orderAxisName == null && (axis == Axis.Preceding || axis == Axis.Following))
                return "first node of the axis";
            if (axis == Axis.Attribute)
                return "attributes directly";
            if (axis == Axis.Child)
                return "children directly";
            return "first node";
        }
        return "first passing node";
    }

    /// <summary>For the explanation: one step of a path.</summary>
    private static void ExplainStep(ExplainContext ec, CompiledStep step, ExplainNode parent, bool depthFirst)
    {
        var node = parent.AddChild("step");
        if (step.postfix != null)
            ec.Add(step.postfix, node, "postfix");
        else
        {
            node.SetAttribute("axis", step.step.Axis!.Value.Name);
            node.SetAttribute("test", ExprPrinter.GetAsString(step.step.Test));
        }
        if (step.indexName != null)
            node.SetAttribute("name-index", step.indexName.EQName);
        if (step.childName != null)
            node.SetAttribute("child-index", step.childName.EQName + " (parents with many children)");
        if (step.orderAxisName != null)
            node.SetAttribute("name-index", step.orderAxisName.EQName);
        if (step.fused != null)
            node.SetAttribute("fused", "descendant::" + ExprPrinter.GetAsString(step.fused.step.Test));
        if (depthFirst && step.predicates.Length > 0)
            node.SetAttribute("predicates", step.focusFreePredicates ? "per node of the walk" : "per context node");
        ExplainPredicates(ec, step.predicates, node);
    }

    /// <summary>
    /// For the explanation: the memo of a call or filter expression, from its plan for the function
    /// library of the static context (computed again, not taken from the plan holder of the run).
    /// </summary>
    private static void ExplainMemo(Func<FunctionLibrary, object> planCreator, DynamicContext ctx, ExplainNode node)
    {
        var plan = (CallMemo.Plan)planCreator(ctx.StaticContext.FunctionLibrary);
        if (plan.IsEligible)
            node.SetAttribute("memo", plan.IsUsesFocus ? "per run, at the focus of the innermost loop" : "per run");
    }

    /// <summary>
    /// For the explanation: the function a static call or reference resolves to, looked up in the
    /// function library of the static context without the resolution cache of the call site.
    /// </summary>
    private static FunctionDef? ExplainFunction(XdmQName name, int arity, DynamicContext ctx, ExplainNode node)
    {
        var def = ctx.StaticContext.FunctionLibrary.GetFunction(name, arity);
        if (def == null)
        {
            node.SetAttribute("function", "not found");
            return null;
        }
        var @default = FunctionLibrary.Default.GetFunction(name, arity);
        var builtIn = @default != null && @default.Impl == def.Impl;
        node.SetAttribute("function", builtIn ? "built-in" : XPathFunctionTraits.GetExplainKind(def.Impl));
        if (XPathFunctionTraits.IsDeterministic(def.Impl))
            node.SetAttribute("pure", "true");
        return def;
    }

    /// <summary>For the explanation: the bindings of a for, let or quantified expression.</summary>
    private static void ExplainBindings(ExplainContext ec, CompiledBinding[] bindings, ExplainNode node)
    {
        foreach (var binding in bindings)
        {
            var child = node.AddChild("binding");
            child.SetAttribute("name", "$" + binding.Name.EQName);
            if (binding.Type != null)
                child.SetAttribute("as", ExprPrinter.GetAsString(binding.Type));
            child.SetAttribute("slot", Convert.ToString(binding.Slot.Index, CultureInfo.InvariantCulture));
            ec.Add(binding.Expr, child, null);
        }
    }

    /// <summary>
    /// Explain a compiled expression: add a node per compiled node to the parent, with the
    /// expression as text and what its compilation decided: which fast paths it takes (early exit,
    /// the name index, candidate and position predicates, the memo of calls and filters, kept
    /// values, slots of variables). The decisions that are made at run time are computed again from
    /// the static context; the explanation writes nothing that an evaluation reads, except possibly
    /// the resolution cache of a static call site, which every evaluation fills with the same value.
    /// The depth of the explanation is limited (ExplainContext.MAX_DEPTH).
    /// </summary>
    public static ExplainNode Explain(AbstractCompiledExpr expr, StaticContext staticCtx, ExplainNode parent)
    {
        return new ExplainContext(staticCtx).Add(expr, parent, null);
    }

    /// <summary>
    /// One step of a path, compiled: the step with its compiled predicates and postfix expression,
    /// the compiled fused step of a <c>//</c>, and what the step's shape decides once.
    /// </summary>
    private sealed class CompiledStep
    {
        internal readonly IExpr.StepExpr step;
        internal readonly AbstractCompiledExpr[] predicates;
        // Null for an axis step
        internal readonly AbstractCompiledExpr? postfix;
        // Null if there is none
        internal readonly CompiledStep? fused;
        // The exact name of a descendant(-or-self) step, null otherwise
        internal readonly XdmQName? indexName;
        // The exact name of a child step, null otherwise
        internal readonly XdmQName? childName;
        // The exact name of a preceding or following step, null otherwise
        internal readonly XdmQName? orderAxisName;
        // All predicates select the same nodes whatever the context position is
        internal readonly bool focusFreePredicates;

        internal CompiledStep(ExprCompiler c, IExpr.StepExpr step)
        {
            this.step = step;
            this.predicates = c.CompileAll(step.Predicates);
            this.postfix = step.Postfix == null ? null : c.Compile(step.Postfix);
            this.fused = step.Fused == null ? null : new CompiledStep(c, step.Fused);
            this.indexName = GetIndexableName(step);
            this.childName = step.Axis == Axis.Child ? GetExactName(step.Test) : null;
            this.orderAxisName = step.Axis == Axis.Preceding || step.Axis == Axis.Following ? GetExactName(step.Test)
                                                                                                                                                                                            : null;
            var focusFree = true;
            foreach (var predicate in step.Predicates)
                if (!ExprWalker.IsFocusFreeBoolean(predicate))
                {
                    focusFree = false;
                    break;
                }
            this.focusFreePredicates = focusFree;
        }
    }


    private static XdmSequence GetIndexListSequence(IReadOnlyList<IXdmNode> indexList, DynamicContext ctx)
    {
        if (indexList.Count == 0)
            return XdmSequence.Empty;
        var memo = ctx.RunMemo;
        if (memo.GetValueOrDefault(indexList) is XdmSequence known)
            return known;
        var ret = XdmSequence.Of(indexList);
        memo[indexList] = ret;
        return ret;
    }

    /// <summary>The nodes of the axis of an axis step from one context node that pass its node test.</summary>
    private static XdmSequence CollectAxisCandidates(CompiledStep step, IXdmNode node, DynamicContext ctx)
    {
        var axis = step.step.Axis;
        var test = step.step.Test;
        var indexName = step.indexName;
        var childName = step.childName;
        if (childName != null || indexName != null)
        {
            // Optimisation: a list of the name index that is the whole result becomes a sequence once
            // per run instead of being copied on every step (e.g. //name from the document node)
            var indexList = AxisNavigator.GetNamedIndexList(axis!.Value, node, childName != null ? childName : indexName!);
            if (indexList != null)
                return GetIndexListSequence(indexList, ctx);
        }
        // Filled in place, without the copy of XdmSequence.of (List)
        var nodes = new ListBuilder<IXdmNode>();
        // Optimisation for the common exact name steps: child elements by name, descendants and
        // preceding or following elements from the document's name index; any other step walks the axis
        if (childName != null)
            AxisNavigator.CollectNamedChildren(node, childName, nodes);
        else
            if ((indexName == null || !AxisNavigator.CollectNamedDescendants(axis!.Value, [node], indexName, nodes)) &&
            (step.orderAxisName == null ||
            !AxisNavigator.CollectNamedPrecedingOrFollowing(axis!.Value, node, step.orderAxisName, nodes)))
            {
                var principal = AxisNavigator.GetPrincipalNodeKind(axis!.Value);
                AxisNavigator.Collect(axis.Value, node, test == null ? null : x => NodeTestMatcher.Matches(test, x, principal), nodes);
            }
        return nodes.Build();
    }

    /// <summary>One axis step from one context node.</summary>
    private static XdmSequence EvalAxisStep(CompiledStep step, IXdmNode node, DynamicContext ctx)
    {
        var ret = ApplyPredicates(CollectAxisCandidates(step, node, ctx), step.predicates, ctx);
        if (step.step.Axis!.Value.IsReverse && ret.Count > 1)
        {
            // Positions were counted in reverse document order; the step result is
            // in document order
            var list = ret.GetAsList();
            list.Reverse();
            ret = XdmSequence.Of(list);
        }
        return ret;
    }


    private static IXdmNode GetStepContextNode(IXdmItem item, string code)
    {
        if (item is IXdmNode node)
            return node;
        throw XPathException.Of(code, "The context item of a path step is not a node");
    }

    private static bool IsAllNodes(XdmSequence seq, bool lastStep)
    {
        var nodes = 0;
        foreach (var item in seq)
            if (item is IXdmNode)
                nodes++;
        if (nodes > 0 && nodes < seq.Count && lastStep)
            throw XPathException.Of("XPTY0018", "The result of the last step of a path expression mixes nodes and non-node items");
        return nodes == seq.Count;
    }

    /// <summary>
    /// The candidates of a descendant step with an exact name test from many
    /// context nodes at once, through the name index of their document. Only for
    /// predicates that select the same nodes whatever the context position is,
    /// since the positions count among all selected nodes and not per context
    /// node.
    /// </summary>
    private static XdmSequence? GetIndexedCandidates(CompiledStep step, XdmSequence current, DynamicContext ctx)
    {
        var indexName = step.indexName;
        if (indexName == null || !step.focusFreePredicates)
            return null;
        var contextNodes = new List<IXdmNode>(current.Count);
        foreach (var item in current)
        {
            if (!(item is IXdmNode node))
                return null;
            contextNodes.Add(node);
        }
        ctx.CheckInterrupt();
        var nodes = new ListBuilder<IXdmNode>();
        if (!AxisNavigator.CollectNamedDescendants(step.step.Axis!.Value, contextNodes, indexName, nodes))
            return null;
        return nodes.Build();
    }

    private static bool IsDescendantOrSelfNode(IExpr.StepExpr step)
    {
        return step.Postfix == null &&
            step.Axis == Axis.DescendantOrSelf &&
            step.Test != null &&
            step.Test.Kind == NodeTestKind.AnyNode &&
            step.Predicates.Count == 0;
    }

    /// <summary>
    /// The steps <c>descendant-or-self::node()/attribute::N</c> (as in
    /// <c>//@N</c>) with an exact name N from many context nodes at once,
    /// through the attribute index of their document. Only for predicates that
    /// select the same nodes whatever the context position is, as for
    /// DynamicContext).
    /// </summary>
    private static XdmSequence? ApplySubtreeAttributeStep(CompiledStep attributeStep, XdmSequence current, DynamicContext ctx)
    {
        var step = attributeStep.step;
        if (step.Postfix != null || step.Axis != Axis.Attribute)
            return null;
        var name = GetExactName(step.Test);
        if (name == null || !attributeStep.focusFreePredicates)
            return null;
        var contextNodes = new List<IXdmNode>(current.Count);
        foreach (var item in current)
        {
            if (!(item is IXdmNode node))
                return null;
            contextNodes.Add(node);
        }
        ctx.CheckInterrupt();
        var nodes = new ListBuilder<IXdmNode>();
        if (!AxisNavigator.CollectNamedSubtreeAttributes(contextNodes, name, nodes))
            return null;
        return ApplyPredicates(nodes.Build(), attributeStep.predicates, ctx);
    }

    /// <summary>Apply a step (not the first of a relative path) to every item of the previous step.</summary>
    private static XdmSequence ApplyStep(CompiledStep step, XdmSequence current, DynamicContext ctx, bool lastStep)
    {
        var size = current.Count;
        if (size == 0)
            return current;
        if (step.postfix == null)
        {
            if (size == 1)
                return EvalAxisStep(step, GetStepContextNode(current[0], "XPTY0019"), ctx);
            var indexed = GetIndexedCandidates(step, current, ctx);
            if (indexed != null)
                return ApplyPredicates(indexed, step.predicates, ctx);
            var innerBuilder = new XdmSequence.Builder();
            foreach (var item in current)
            {
                ctx.CheckInterrupt();
                innerBuilder.AddAll(EvalAxisStep(step, GetStepContextNode(item, "XPTY0019"), ctx));
            }
            return NodeSorter.SortAndDeduplicate(innerBuilder.Build());
        }

        var builder = new XdmSequence.Builder();
        for (var i = 0; i < size; ++i)
        {
            ctx.CheckInterrupt();
            var item = current[i];
            GetStepContextNode(item, "XPTY0019");
            var sub = ctx.WithFocus(item, i + 1, size);
            builder.AddAll(ApplyPredicates(step.postfix.Evaluate(sub), step.predicates, sub));
        }
        var ret = builder.Build();
        if (IsAllNodes(ret, lastStep))
            return NodeSorter.SortAndDeduplicate(ret);
        return ret;
    }

    private static bool AreErrorFreeSteps(List<IExpr.StepExpr> steps, int end)
    {
        for (var i = 0; i < end; ++i)
        {
            var step = steps[i];
            if (step.Postfix != null || step.Predicates.Count != 0)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Is the expression of a shape that raises no error if the context item is a node whose tree
    /// has a document node as root, and that then selects only nodes of that tree? These are paths
    /// (relative or absolute) of axis steps without predicates, possibly starting with such an
    /// expression, unions of them, and one of them in parentheses. The recursion follows the
    /// expression nesting, not the input.
    /// </summary>
    private static bool IsErrorFreeNodeExpr(IExpr expr)
    {
        return (expr) switch
        {
            IExpr.PathExpr e => (e.Start == null || IsErrorFreeNodeExpr(e.Start)) &&
                AreErrorFreeSteps(e.Steps, e.Steps.Count),
            IExpr.SetExpr e => e.Op == IExpr.SetExpr.SetOp.Union &&
            IsErrorFreeNodeExpr(e.Left) &&
            IsErrorFreeNodeExpr(e.Right),
            IExpr.SequenceExpr e => e.Items.Count == 1 && IsErrorFreeNodeExpr(e.Items[0]),
            _ => false,
        };
    }

    /// <summary>
    /// The part of DynamicContext)
    /// that depends only on the expression: the element name whose absence from the document makes
    /// the path empty.
    /// </summary>
    private static XdmQName? GetEmptyByIndexName(IExpr.PathExpr expr, IExpr.StepExpr last, int prefix)
    {
        if (last.Postfix != null || (expr.Start == null && prefix == 0))
            return null;
        var axis = last.Axis;
        if (axis != Axis.Child && axis != Axis.Descendant && axis != Axis.DescendantOrSelf)
            return null;
        var name = GetExactName(last.Test);
        if (name == null)
            return null;
        if ((expr.Start != null && !IsErrorFreeNodeExpr(expr.Start)) || !AreErrorFreeSteps(expr.Steps, prefix))
            return null;
        return name;
    }

    /// <summary>
    /// The run-time part of the name index check: is the element name absent from the document of
    /// the context item?
    /// </summary>
    private static bool IsNameAbsent(XdmQName? name, bool buildIndex, DynamicContext ctx)
    {
        if (name == null)
            return false;
        if (!(ctx.ContextItem is IXdmNode node) || !(node.Root is XdmDocumentNode doc))
            return false;
        // null if the tree is not numbered, the document is streamed or (without bBuildIndex) the
        // index is not built yet
        var elements = buildIndex ? doc.GetElementsByName(name)
                                                                                                    : doc.GetElementsByNameWhenRepeated(name);
        return elements != null && elements.Count == 0;
    }

    /// <summary>
    /// Can a path be answered as empty from the element index of the document, without evaluating
    /// the steps before its last one? That is the case if the last step is a child, descendant or
    /// descendant-or-self step with an exact element name that does not occur in the document. To
    /// skip no error, only prefixes that cannot raise one qualify: a start expression and the steps
    /// before the last as in <c>IsErrorFreeNodeExpr</c>, from a context item that is a node
    /// whose root is a document node (anything else falls back to the evaluation, which raises
    /// XPDY0002, XPTY0020 or XPDY0050 as before). Paths without anything before the last step are
    /// left to the evaluation, which is as cheap. A tree that is not numbered or a streamed document
    /// has no index and is never answered here.
    /// </summary>
    private static bool IsEmptyByNameIndexImpl(IExpr.PathExpr expr, IExpr.StepExpr last, int prefix, DynamicContext ctx)
    {
        return IsNameAbsent(GetEmptyByIndexName(expr, last, prefix), last.Axis != Axis.Child, ctx);
    }

    /// <summary>
    /// The check of DynamicContext)
    /// for a whole path, as the evaluation of the path applies it: the last step is the fused step
    /// for <c>//name</c> if there is one.
    /// </summary>
    internal static bool IsEmptyByNameIndex(IExpr.PathExpr expr, DynamicContext ctx)
    {
        var steps = expr.Steps;
        var stepCount = steps.Count;
        if (stepCount == 0)
            return false;
        var fused = stepCount >= 2 && steps[stepCount - 2].Fused != null;
        var last = fused ? steps[stepCount - 2].Fused! : steps[stepCount - 1];
        return IsEmptyByNameIndexImpl(expr, last, fused ? stepCount - 2 : stepCount - 1, ctx);
    }

    /// <summary>
    /// Early exit: does an axis step select at least one node from one context node? A preceding or
    /// following step without predicates and without the name index stops at the first node of the
    /// axis that passes its test, without collecting the axis; any other step collects its candidates
    /// and stops at the first one that passes its predicates.
    /// </summary>
    private static bool SelectsFromNode(CompiledStep step, IXdmNode node, DynamicContext ctx)
    {
        var axis = step.step.Axis;
        if (step.postfix == null &&
            step.predicates.Length == 0 &&
            step.orderAxisName == null &&
            (axis == Axis.Preceding || axis == Axis.Following))
        {
            // Optimisation: exists(preceding::*) needs one node of the axis, not all of them
            var test = step.step.Test;
            var principal = AxisNavigator.GetPrincipalNodeKind(axis.Value);
            return AxisNavigator.ExistsOnPrecedingOrFollowing(axis.Value, node, test == null ? null : x => NodeTestMatcher.Matches(test, x, principal));
        }
        if (step.postfix == null && (axis == Axis.Self || axis == Axis.Parent))
        {
            // Optimisation for self::a and parent::a[...] (scope checks, parent chains): these axes
            // select at most one node, so the node is tested directly, without a sequence of the
            // candidates, and the predicates see it as item 1 of 1 in one focus
            var candidate = axis == Axis.Self ? node : node.Parent;
            if (candidate == null)
                return false;
            var test = step.step.Test;
            if (test != null && !NodeTestMatcher.Matches(test, candidate, XdmNodeKind.Element))
                return false;
            var predicates = step.predicates;
            if (predicates.Length == 0)
                return true;
            var focus = ctx.WithFocus(candidate, 1, 1);
            foreach (var predicate in predicates)
                if (!IsPredicateTrueInFocus(predicate, focus, 1))
                    return false;
            return true;
        }
        if (step.postfix == null && step.predicates.Length == 0)
        {
            // Optimisation: exists(@a), [b] and the like look at the attributes or children directly,
            // without collecting them
            var test = step.step.Test;
            if (axis == Axis.Attribute)
                return test == null ? node.AttributeCount > 0 : FindAttribute(node, test) != null;
            if (axis == Axis.Child)
            {
                var count = node.ChildCount;
                if (test == null)
                    return count > 0;
                for (var i = 0; i < count; ++i)
                    if (NodeTestMatcher.Matches(test, node.GetChildAtIndex(i), XdmNodeKind.Element))
                        return true;
                return false;
            }
        }
        return HasPassingItem(CollectAxisCandidates(step, node, ctx), step.predicates, ctx);
    }

    /// <summary>
    /// Early exit: does an axis step select at least one node from the context items? Every context
    /// item is checked to be a node first, as in the full evaluation; then the context nodes are
    /// tried one by one until one of them selects a node. Document order and duplicates do not
    /// matter for the answer.
    /// </summary>
    private static bool ExistsInStep(CompiledStep step, XdmSequence current, DynamicContext ctx, string code)
    {
        var size = current.Count;
        if (size == 0)
            return false;
        foreach (var item in current)
            GetStepContextNode(item, code);
        if (size > 1)
        {
            var indexed = GetIndexedCandidates(step, current, ctx);
            if (indexed != null)
                return HasPassingItem(indexed, step.predicates, ctx);
        }
        foreach (var item in current)
        {
            ctx.CheckInterrupt();
            if (SelectsFromNode(step, (IXdmNode)item, ctx))
                return true;
        }
        return false;
    }

    /// <summary>
    /// The steps before the last one of a path whose existence can be answered depth-first (see
    /// <c>PathNode._existsDepthFirst</c>): a path without start expression, without a filter
    /// expression as step and without an unfused <c>descendant-or-self::node()</c> (which keeps
    /// the shortcut through the attribute index), whose steps after the first one take the child,
    /// attribute or self axis. Those axes give distinct nodes for distinct context nodes, so the walk
    /// visits every node of the full evaluation once; the first step has one context node.
    /// </summary>
    private static CompiledStep[]? GetDepthFirstSteps(CompiledStep[] steps, int prefix)
    {
        if (prefix == 0)
            return null;
        var ret = new List<CompiledStep>(prefix);
        for (var i = 0; i < prefix; ++i)
        {
            var step = steps[i];
            if (step.postfix != null)
                return null;
            if (step.fused != null)
            {
                step = step.fused;
                i++;
            }
            else
                if (IsDescendantOrSelfNode(step.step))
                    return null;
            if (ret.Count != 0)
            {
                var axis = step.step.Axis;
                if (axis != Axis.Child && axis != Axis.Attribute && axis != Axis.Self)
                    return null;
            }
            ret.Add(step);
        }
        return ret.ToArray();
    }

    /// <summary>
    /// A path expression (XPath 3.1 section 3.3) with its compiled start expression and steps, and
    /// what its shape decides once: the last step (the fused step for <c>//name</c>), the
    /// element name whose absence from the document makes the path empty, and whether it is a
    /// <c>//@name</c> path.
    /// </summary>
    private sealed class PathNode : AbstractCompiledExpr
    {
        private readonly IExpr.PathExpr path;
        // Null for a pure location path
        private readonly AbstractCompiledExpr? start;
        private readonly CompiledStep[] steps;
        // Null for a path without steps
        private readonly CompiledStep? last;
        // The number of steps before the last one
        private readonly int prefix;
        // Null if the name index cannot answer the path
        private readonly XdmQName? emptyByIndexName;
        // True if the check may build the element index (a last descendant step, which uses it anyway)
        private readonly bool emptyByIndexBuild;
        // "//@name": the full evaluation answers it from the attribute index
        private readonly bool subtreeAttributes;
        // The steps before the last one if the existence is answered depth-first, null otherwise
        private readonly CompiledStep[]? depthFirstSteps;

        internal PathNode(ExprCompiler c, IExpr.PathExpr path)
            : base(path)
        {
            this.path = path;
            this.start = path.Start == null ? null : c.Compile(path.Start);
            var steps = path.Steps;
            var stepsCount = steps.Count;
            this.steps = new CompiledStep[stepsCount];
            for (var i = 0; i < stepsCount; ++i)
                this.steps[i] = new CompiledStep(c, steps[i]);
            if (stepsCount == 0)
            {
                this.last = null;
                this.prefix = 0;
                this.emptyByIndexName = null;
                this.emptyByIndexBuild = false;
                this.subtreeAttributes = false;
                this.depthFirstSteps = null;
            }
            else
            {
                // The fused "//name" step replaces the last two steps
                var fused = stepsCount >= 2 && this.steps[stepsCount - 2].fused != null;
                this.last = fused ? this.steps[stepsCount - 2].fused : this.steps[stepsCount - 1];
                this.prefix = fused ? stepsCount - 2 : stepsCount - 1;
                this.emptyByIndexName = GetEmptyByIndexName(path, this.last!.step, this.prefix)!;
                this.emptyByIndexBuild = this.last.step.Axis != Axis.Child;
                this.subtreeAttributes = this.prefix == stepsCount - 1 &&
                    stepsCount >= 2 &&
                    IsDescendantOrSelfNode(steps[stepsCount - 2]) &&
                    this.last.step.Axis == Axis.Attribute &&
                    GetExactName(this.last.step.Test) != null;
                this.depthFirstSteps = this.start == null && this.last.postfix == null ? GetDepthFirstSteps(this.steps, this.prefix) : null;
            }
        }

        /// <summary>Evaluate the path up to a step.</summary>
        private XdmSequence EvalPrefix(DynamicContext ctx, int end)
        {
            var steps = this.steps.Length;
            XdmSequence current;
            var firstCount = 0;
            if (this.start != null)
                current = this.start.Evaluate(ctx);
            else
                if (this.path.Absolute)
                {
                    var item = GetContextItem(ctx);
                    if (!(item is IXdmNode node))
                        throw XPathException.Of("XPTY0020", "The context item for '/' is not a node");
                    var root = node.Root;
                    if (!root.IsDocument)
                        throw XPathException.Of("XPDY0050", "The root of the tree containing the context item is not a document node");
                    current = XdmSequence.Of(root);
                }
                else
                {
                    if (steps == 0 || end == 0)
                        return XdmSequence.Of(GetContextItem(ctx));
                    var first = this.steps[0];
                    if (first.postfix != null)
                    {
                        // A filter expression as first step keeps its own order
                        current = ApplyPredicates(first.postfix.Evaluate(ctx), first.predicates, ctx);
                    }
                    else
                    {
                        var item = GetContextItem(ctx);
                        if (!(item is IXdmNode node))
                            throw XPathException.Of("XPTY0020", "The context item for an axis step is not a node");
                        current = EvalAxisStep(first, node, ctx);
                    }
                    firstCount = 1;
                }
            for (var i = firstCount; i < end; ++i)
            {
                var step = this.steps[i];
                // Only within the prefix asked for: the attribute step may be the one
                // the caller evaluates itself (_existsInPath)
                if (i + 1 < end && step.fused == null && IsDescendantOrSelfNode(step.step))
                {
                    // Optimisation for "//@name": the attributes from the index in place of all nodes of
                    // the subtrees and the attribute step after them
                    var attributes = ApplySubtreeAttributeStep(this.steps[i + 1], current, ctx);
                    if (attributes != null)
                    {
                        current = attributes;
                        i++;
                        continue;
                    }
                }
                if (step.fused != null)
                {
                    // Optimisation for "//name": one descendant step in place of descendant-or-self::node()
                    // and the child step after it
                    step = step.fused;
                    i++;
                }
                current = ApplyStep(step, current, ctx, i == steps - 1);
            }
            return current;
        }

        /// <summary>
        /// Early exit for a path whose last step is an axis step: its value is a node sequence, so its
        /// effective boolean value and its existence are the same question. The steps before the last
        /// one are walked depth-first for a path of <c>depthFirstSteps</c>, and evaluated
        /// completely otherwise, unless the element index of the document shows that the last step
        /// selects nothing.
        /// </summary>
        /// <summary>
        /// The start node of a path without start expression: the root of the context node for an
        /// absolute path, the context node otherwise, with the errors of int).
        /// </summary>
        private IXdmNode GetStartNode(DynamicContext ctx)
        {
            var item = GetContextItem(ctx);
            if (this.path.Absolute)
            {
                if (!(item is IXdmNode innerNode))
                    throw XPathException.Of("XPTY0020", "The context item for '/' is not a node");
                var root = innerNode.Root;
                if (!root.IsDocument)
                    throw XPathException.Of("XPDY0050", "The root of the tree containing the context item is not a document node");
                return root;
            }
            if (!(item is IXdmNode node))
                throw XPathException.Of("XPTY0020", "The context item for an axis step is not a node");
            return node;
        }

        private static bool IsFilteredLazily(CompiledStep step)
        {
            return step.predicates.Length > 0 && step.focusFreePredicates;
        }

        private static bool PassesFocusFreePredicates(AbstractCompiledExpr[] predicates, IXdmNode node, int position, int size, DynamicContext ctx)
        {
            foreach (var predicate in predicates)
                if (!IsPredicateTrue(predicate, node, position, size, ctx))
                    return false;
            return true;
        }


        private static XdmSequence GetDepthFirstLevel(CompiledStep step, IXdmNode node, DynamicContext ctx)
        {
            // Optimisation: a boolean predicate such as [@cat = 'C'] is tested only on the candidates
            // the walk reaches before it finds a node
            if (IsFilteredLazily(step))
                return CollectAxisCandidates(step, node, ctx);
            return EvalAxisStep(step, node, ctx);
        }

        /// <summary>
        /// Early exit for a path of <c>depthFirstSteps</c>: the steps are walked depth-first from
        /// the start node, each step from one context node at a time (with its predicates, positions
        /// counted per context node as in the full evaluation), and the last step is tested for every
        /// node of the step before it until one selects a node. The intermediate results are neither
        /// sorted nor deduplicated, which the steps allowed here do not need, and boolean predicates
        /// that do not read the context position are tested on a node when it is visited. An error that a later
        /// context node would raise is not raised once a node is found (XPath 3.1 section 2.3.4). The
        /// walk is iterative, with one level per step of the expression.
        /// </summary>
        private bool ExistsDepthFirst(DynamicContext ctx)
        {
            var steps = this.depthFirstSteps;
            var levels = steps!.Length;
            var levelNodes = new XdmSequence[levels];
            var levelPos = new int[levels];
            levelNodes[0] = GetDepthFirstLevel(steps[0], GetStartNode(ctx), ctx);
            var level = 0;
            while (level >= 0)
            {
                var nodes = levelNodes[level];
                var pos = levelPos[level];
                if (pos >= nodes.Count)
                {
                    // This level is done: continue with the next node of the level above
                    level--;
                    continue;
                }
                levelPos[level] = pos + 1;
                var node = (IXdmNode)nodes[pos];
                ctx.CheckInterrupt();
                if (IsFilteredLazily(steps[level]) &&
                    !PassesFocusFreePredicates(steps[level].predicates, node, pos + 1, nodes.Count, ctx))
                    continue;
                if (level == levels - 1)
                {
                    if (SelectsFromNode(this.last!, node, ctx))
                        return true;
                }
                else
                {
                    level++;
                    levelNodes[level] = GetDepthFirstLevel(steps[level], node, ctx);
                    levelPos[level] = 0;
                }
            }
            return false;
        }

        private bool? ExistsInPath(DynamicContext ctx)
        {
            if (this.last == null || this.last.postfix != null)
                return null;
            // Optimisation: empty by the document's name index, without evaluating the prefix
            if (IsNameAbsent(this.emptyByIndexName, this.emptyByIndexBuild, ctx))
                return false;
            // "//@name": the full evaluation answers it from the attribute index,
            // which is cheaper than visiting every node of the subtrees here
            if (this.subtreeAttributes)
                return null;
            // Optimisation: a path of child steps (as /a/b/c/@d in a per-line assertion) stops at the
            // first node of the last step instead of evaluating all steps before it completely
            if (this.depthFirstSteps != null)
                return (ExistsDepthFirst(ctx));
            var fromContextItem = this.start == null && !this.path.Absolute && this.prefix == 0;
            if (fromContextItem)
            {
                // Optimisation: a single step from the context item ([@a], exists(b)) starts from that
                // node, without a sequence of it; the same checks as _existsInStep for one item
                var node = GetStepContextNode(GetContextItem(ctx), "XPTY0020");
                ctx.CheckInterrupt();
                return (SelectsFromNode(this.last, node, ctx));
            }
            var current = EvalPrefix(ctx, this.prefix);
            return (ExistsInStep(this.last, current, ctx, fromContextItem ? "XPTY0020" : "XPTY0019"));
        }

        /// <summary>
        /// Evaluate the whole path with all its steps. A path that selects elements by a name the
        /// document does not contain, after a prefix that cannot raise an error, is empty without
        /// evaluating the prefix.
        /// </summary>
        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            // Optimisation: a last element name the document does not contain makes the path empty
            // without evaluating its prefix
            if (this.last != null && IsNameAbsent(this.emptyByIndexName, this.emptyByIndexBuild, ctx))
                return XdmSequence.Empty;
            return EvalPrefix(ctx, this.steps.Length);
        }


        internal override bool? TryEarlyEbv(DynamicContext ctx, bool predicate)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return ExistsInPath(ctx);
        }

        internal override bool Exists(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var early = ExistsInPath(ctx);
            if (early != null)
                return early.Value;
            return !Evaluate(ctx).IsEmpty;
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            node.SetAttribute("exists", GetExistence());
            if (this.last != null && this.emptyByIndexName != null)
                node.SetAttribute("empty-by-name-index", this.emptyByIndexName.EQName + (this.emptyByIndexBuild ? "" : " (once the index exists)"));
            if (this.subtreeAttributes)
                node.SetAttribute("attribute-index", "true");
            if (this.start != null)
                ec.Add(this.start, node, "start");
            foreach (var step in this.steps)
                ExplainStep(ec, step, node, this.depthFirstSteps != null);
        }

        /// <summary>
        /// For the explanation: how <c>ExistsInPath</c> decides the existence of the
        /// result.
        /// </summary>
        private string GetExistence()
        {
            if (this.last == null || this.last.postfix != null)
                return "full evaluation";
            if (this.subtreeAttributes)
                return "full evaluation (attribute index)";
            if (this.depthFirstSteps != null)
                return "depth-first walk, " + GetLastStepExistence(this.last);
            if (this.start == null && !this.path.Absolute && this.prefix == 0)
                return "from the context node, " + GetLastStepExistence(this.last);
            return "prefix evaluated, then " + GetLastStepExistence(this.last);
        }
    }

    private static CallMemo.Variables GetMemoVariables(ExprCompiler c, IExpr expr)
    {
        var names = ExprWalker.GetAllVariableReferences(expr);
        var nameArray = names.ToArray();
        var slots = new VariableSlot[nameArray.Length];
        for (var i = 0; i < nameArray.Length; ++i)
            slots[i] = c.GetTokenSlot(nameArray[i])!;
        return CallMemo.Variables.Of(nameArray, slots);
    }

    /// <summary>A primary expression followed by predicates (XPath 3.1 section 3.2.1).</summary>
    private sealed class FilterNode : AbstractCompiledExpr
    {
        private readonly IExpr.FilterExpr filter;
        private readonly AbstractCompiledExpr primary;
        private readonly AbstractCompiledExpr[] predicates;
        // The memo plan per function library state (CallMemo), and what the memo needs without
        // creating objects per evaluation
        private readonly MemoPlanHolder memoPlan = new MemoPlanHolder();
        private Func<FunctionLibrary, object> planCreator;
        private Func<DynamicContext, XdmSequence> direct;
        // The variables of the filter with their slots, for the tokens of the memo
        private readonly CallMemo.Variables memoVariables;

        internal FilterNode(ExprCompiler c, IExpr.FilterExpr expr)
            : base(expr)
        {
            this.filter = expr;
            this.primary = c.Compile(expr.Primary);
            this.predicates = c.CompileAll(expr.Predicates);
            this.planCreator = CallMemo.CreatePlanCreator(expr);
            this.direct = this.EvalDirect;
            this.memoVariables = GetMemoVariables(c, expr);
        }

        /// <summary>The filter without the memo: the predicates applied to the primary expression.</summary>
        private XdmSequence EvalDirect(DynamicContext ctx)
        {
            return ApplyPredicates(this.primary.Evaluate(ctx), this.predicates, ctx);
        }

        /// <summary>
        /// The filter, memoised by CallMemo where its value is determined by the variables it
        /// references (and the context item): <c>$all[@name = $last]</c> in a loop is filtered
        /// once while <c>$all</c> and <c>$last</c> keep their bindings.
        /// </summary>
        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var plan = CallMemo.GetApplicablePlan(this.memoPlan, this.planCreator, ctx);
            if (plan == null)
                return EvalDirect(ctx);
            return CallMemo.Evaluate(plan, this.filter, this.memoVariables, ctx, this.direct);
        }

        /// <summary>
        /// Early exit for the effective boolean value: the last predicate stops at the first item that
        /// passes if that is a node; after an atomic value or a function a second passing item is
        /// looked for, which makes the value undefined (FORG0006). Not for a predicate, whose value
        /// could be a number.
        /// </summary>
        internal override bool? TryEarlyEbv(DynamicContext ctx, bool predicate)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (predicate)
                return null;
            var primary = this.primary.Evaluate(ctx);
            if (this.predicates.Length == 0)
                return (EbvImpl(primary));
            var candidates = ApplyPredicatesButLast(primary, this.predicates, ctx);
            var last = this.predicates[this.predicates.Length - 1];
            var firstCount = FindPassing(candidates, last, 0, ctx);
            if (firstCount < 0)
                return false;
            var first = candidates[firstCount];
            if (first is IXdmNode)
                return true;
            var second = FindPassing(candidates, last, firstCount + 1, ctx);
            if (second < 0)
                return (EbvImpl(XdmSequence.Of(first)));
            return (EbvImpl(XdmSequence.Of(first, candidates[second])));
        }

        internal override bool Exists(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return HasPassingItem(this.primary.Evaluate(ctx), this.predicates, ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ExplainMemo(this.planCreator, ec.DynamicContext, node);
            if (this.predicates.Length > 0)
                node.SetAttribute("exists", "first passing item");
            ec.Add(this.primary, node, "primary");
            ExplainPredicates(ec, this.predicates, node);
        }
    }

    /// <summary>
    /// The comma operator and parenthesised expressions (XPath 3.1 sections 3.1.3 and 3.4.1): the
    /// values of the items are concatenated in order; a single item is evaluated directly, also with
    /// early exit.
    /// </summary>
    private sealed class SequenceNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr[] items;
        // The value of a sequence of only literals (also nested), built once; null otherwise
        internal readonly XdmSequence? constant;

        internal SequenceNode(ExprCompiler c, IExpr.SequenceExpr expr)
            : base(expr)
        {
            this.items = c.CompileAll(expr.Items);
            this.constant = GetConstant(this.items)!;
        }


        private static XdmSequence? GetConstant(AbstractCompiledExpr[] items)
        {
            if (items.Length < 2)
                return null;
            var builder = new XdmSequence.Builder();
            foreach (var item in items)
                if (item is LiteralNode literal)
                    builder.AddAll(literal.value);
                else
                    if (item is SequenceNode sequence && sequence.constant != null)
                        builder.AddAll(sequence.constant);
                    else
                        return null;
            return builder.Build();
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            // Optimisation: a sequence of literals, such as ('info', 'warning'), is built once
            if (this.constant != null)
                return this.constant;
            if (this.items.Length == 1)
                return this.items[0].Evaluate(ctx);
            var builder = new XdmSequence.Builder();
            foreach (var item in this.items)
                builder.AddAll(item.Evaluate(ctx));
            return builder.Build();
        }


        internal override bool? TryEarlyEbv(DynamicContext ctx, bool predicate)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return this.items.Length == 1 ? items[0].TryEarlyEbv(ctx, predicate) : null;
        }

        internal override bool Exists(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (this.items.Length == 1)
                return this.items[0].Exists(ctx);
            return base.Exists(ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            if (this.constant != null)
                node.SetAttribute("constant", "built once");
            else
                foreach (var item in this.items)
                    ec.Add(item, node, null);
        }
    }

    /// <summary>A literal (XPath 3.1 section 3.1.1): its sequence, built once by the parser.</summary>
    private sealed class LiteralNode : AbstractCompiledExpr
    {
        internal readonly XdmSequence value;

        internal LiteralNode(IExpr.LiteralExpr expr)
            : base(expr)
        {
            this.value = expr.Sequence;
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return this.value;
        }
    }

    /// <summary>A variable reference (XPath 3.1 section 3.1.2): the value bound in the dynamic context.</summary>
    private sealed class VarRefNode : AbstractCompiledExpr
    {
        private readonly XdmQName name;

        internal VarRefNode(IExpr.VarRefExpr expr)
            : base(expr)
        {
            this.name = expr.Name;
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var ret = ctx.GetVariable(this.name);
            if (ret == null)
                throw XPathException.NoContext("No value is bound to the variable $" + this.name.EQName);
            return ret;
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            node.SetAttribute("lookup", "by name");
        }
    }

    /// <summary>The context item expression <c>.</c> (XPath 3.1 section 3.1.4).</summary>
    private sealed class ContextItemNode : AbstractCompiledExpr
    {
        internal ContextItemNode(IExpr.ContextItemExpr expr)
            : base(expr)
        {
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return XdmSequence.Of(GetContextItem(ctx));
        }
    }

    /// <summary>An argument placeholder outside a function call, which is an error when evaluated.</summary>
    private sealed class PlaceholderNode : AbstractCompiledExpr
    {
        internal PlaceholderNode(IExpr.PlaceholderExpr expr)
            : base(expr)
        {
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            throw XPathException.Syntax("An argument placeholder is only allowed in a function call");
        }
    }

    private static bool HasPlaceholderImpl(AbstractCompiledExpr[] args)
    {
        foreach (var arg in args)
            if (arg is PlaceholderNode)
                return true;
        return false;
    }

    /// <summary>Partial application: evaluate and convert the bound arguments now.</summary>
    private static XdmSequence PartialApply(IXdmFunction func, AbstractCompiledExpr[] args, DynamicContext ctx)
    {
        var paramTypes = func.ParamTypes;
        var bound = new XdmSequence[args.Length];
        for (var i = 0; i < bound.Length; ++i)
        {
            var arg = args[i];
            if (!(arg is PlaceholderNode))
                bound[i] = XPathOperators.ConvertArgument(arg.Evaluate(ctx), paramTypes[i], ctx, func.Name, i);
        }
        return XdmSequence.Of(new PartialFunctionItem(func, bound));
    }

    /// <summary>
    /// A static call of fn:exists, fn:empty, fn:boolean or fn:not (recognised by the implementation
    /// the name resolves to): only the existence or the effective boolean value of the argument
    /// matters, so it is evaluated with early exit. The parameter type <c>item()*</c> needs no
    /// conversion.
    /// </summary>
    private static XdmSequence? TryExistenceCall(FunctionDef def, AbstractCompiledExpr arg, DynamicContext ctx)
    {
        var impl = def.Impl;
        if (ReferenceEquals(impl, FnSequence.Exists))
            return Bool(arg.Exists(ctx));
        if (ReferenceEquals(impl, FnSequence.Empty))
            return Bool(!arg.Exists(ctx));
        if (ReferenceEquals(impl, FnBoolean.Boolean))
            return Bool(arg.GetEbv(ctx));
        if (ReferenceEquals(impl, FnBoolean.Not))
            return Bool(!arg.GetEbv(ctx));
        return null;
    }

    /// <summary>
    /// The literal arguments of a static call converted to the parameter types of the resolved
    /// definition, from the call site if it holds them for this definition and compatibility mode,
    /// otherwise converted now and stored there. A literal whose conversion fails gets no entry, so
    /// that the call converts it again and raises the error at the time it always did. The conversion
    /// of a literal depends only on its value, the parameter type and the XPath 1.0 compatibility
    /// mode, and has no side effects.
    /// </summary>
    private static FunctionCallSite.ConvertedLiterals? GetConvertedLiterals(IExpr.FunctionCallExpr expr, FunctionDef def, DynamicContext ctx)
    {
        var site = expr.Site;
        var argExprs = expr.Args;
        if (!site.HasLiteralArgument(argExprs))
            return null;
        var compat = ctx.StaticContext.IsXPath10Compatibility;
        var ret = site.GetConvertedLiterals(def, compat);
        if (ret == null)
        {
            var paramTypes = def.ParamTypes;
            var values = new XdmSequence[argExprs.Count];
            for (var i = 0; i < values.Length; ++i)
                if (argExprs[i] is IExpr.LiteralExpr literal)
                    try
                    {
                        values[i] = XPathOperators.ConvertArgument(literal.Sequence, paramTypes[i], ctx, def.Name, i);
                    }
                    catch (XPathException)
                    {
                        // Converted and raised again by the call itself
                    }
            ret = new FunctionCallSite.ConvertedLiterals(def, compat, values);
            site.SetConvertedLiterals(ret);
        }
        return ret;
    }

    /// <summary>
    /// The argument list of a static call for the implementation, which only reads it: the shared
    /// empty list, an immutable list of the one or two values without an array (the most frequent
    /// arities), otherwise a fixed-size list over the array, which nobody else holds.
    /// </summary>
    private static List<XdmSequence> GetArgumentList(XdmSequence[] args)
    {
        return (args.Length) switch
        {
            0 => [],
            1 => [args[0]],
            2 => [args[0], args[1]],
            _ => [.. args],
        };
    }

    /// <summary>
    /// The value of a call of a run-independent function kept by its call site, with the definition
    /// it was computed for and the XPath 1.0 compatibility mode the literal arguments were converted in.
    /// </summary>
    private sealed record KeptCall(FunctionDef Def, bool XPath10Compatibility, RunIndependentValue Value);

    /// <summary>
    /// A static function call (XPath 3.1 section 3.1.5), memoised by CallMemo where its
    /// value is determined by the context item and its variables (loop-invariant hoisting).
    /// </summary>
    private sealed class FunctionCallNode : AbstractCompiledExpr
    {
        internal readonly IExpr.FunctionCallExpr call;
        internal readonly AbstractCompiledExpr[] args;
        // Whether all arguments are literals or sequences of literals (also with no arguments)
        private readonly bool constantArguments;
        // Kept, so that the memo creates no function objects per evaluation
        private Func<FunctionLibrary, object> planCreator;
        private Func<DynamicContext, XdmSequence> direct;
        // The variables of the call with their slots (host or expression frame), for the tokens of
        // the memo
        private readonly CallMemo.Variables memoVariables;
        // A one-argument call named fn:not, fn:boolean, fn:exists or fn:empty (resolved at run time)
        private readonly bool existenceName;
        // The value of a call of a run-independent function with constant arguments, kept for all evaluations
        private volatile KeptCall? keptCall;

        internal FunctionCallNode(ExprCompiler c, IExpr.FunctionCallExpr call)
            : base(call)
        {
            this.call = call;
            this.args = c.CompileAll(call.Args);
            var constant = true;
            foreach (var arg in call.Args)
                if (!CallMemo.IsConstantRecursive(arg))
                {
                    constant = false;
                    break;
                }
            this.constantArguments = constant;
            this.planCreator = CallMemo.CreatePlanCreator(call);
            this.direct = this.EvalDirect;
            this.memoVariables = GetMemoVariables(c, call);
            this.existenceName = this.args.Length == 1 &&
                XdmConstants.NsFn.Equals(call.Name.NamespaceUri) &&
                ExistenceFunctionNames.Contains(call.Name.LocalName);
        }

        /// <summary>
        /// The call of the built-in <c>fn:sum</c>, <c>fn:avg</c>, <c>fn:min</c> or
        /// <c>fn:max</c> of arity 1 with its evaluated argument: an argument of untyped nodes and
        /// xs:untypedAtomic values is aggregated from the strings by
        /// DynamicContext) (within
        /// DynamicContext.enterCall() as the call), any other argument, or a string that is no
        /// double, takes the function conversion rules and the implementation, with the same errors.
        /// </summary>
        private static XdmSequence EvalAggregate(FunctionDef def, XdmSequence value, DynamicContext ctx)
        {
            if (!FnNumeric.IsUntypedAggregateInput(value))
                return XPathOperators.InvokeBuiltIn(def, ctx, [XPathOperators.ConvertArgument(value, def.ParamTypes[0], ctx, def.Name, 0)]);
            ctx.EnterCall();
            try
            {
                // Optimisation: the doubles of untyped values are read from their strings, without an
                // xs:untypedAtomic and an xs:double per item (sum(key('k', $c)/price))
                var fast = FnNumeric.GetUntypedAggregate(def.Impl, value, ctx);
                if (fast != null)
                    return fast;
                // A string that is no double: the implementation raises the error; converting such an
                // argument cannot fail, so the call is entered before the conversion here
                return def.Impl
                    (ctx, [XPathOperators.ConvertArgument(value, def.ParamTypes[0], ctx, def.Name, 0)]);
            }
            finally
            {
                ctx.LeaveCall();
            }
        }

        /// <summary>
        /// The call without the memo. The function is resolved by name and arity in the function
        /// library of the static context, through the resolution cache of the call site (see
        /// FunctionCallSite). With an argument placeholder the result is a partially applied
        /// BuiltInFunctionItem. A one-argument call of <c>fn:exists</c>,
        /// <c>fn:empty</c>, <c>fn:boolean</c> or <c>fn:not</c> is answered with early
        /// exit. Otherwise every argument is evaluated, converted to its parameter type with the
        /// function conversion rules (including the XPath 1.0 compatibility conversions) and the
        /// implementation is invoked; a literal argument is taken converted from the call site (see
        /// DynamicContext)).
        /// </summary>
        private XdmSequence EvalDirect(DynamicContext ctx)
        {
            var argExprs = this.args;
            var def = XPathOperators.GetFunctionDef(ctx, this.call.Site, this.call.Name, argExprs.Length);
            if (this.call.Site.HasPlaceholder(this.call.Args))
                return PartialApply(new BuiltInFunctionItem(def, ctx), argExprs, ctx);
            if (argExprs.Length == 1)
            {
                // Optimisation (early exit) for exists, empty, boolean and not: only existence matters
                var early = TryExistenceCall(def, argExprs[0], ctx);
                if (early != null)
                    return early;
            }

            var paramTypes = def.ParamTypes;
            var literals = GetConvertedLiterals(this.call, def, ctx);
            if (argExprs.Length == 1 && FnNumeric.IsUntypedAggregate(def.Impl) && (literals == null || literals.Get(0) == null))
                return EvalAggregate(def, argExprs[0].Evaluate(ctx), ctx);
            var args = new XdmSequence[argExprs.Length];
            for (var i = 0; i < args.Length; ++i)
            {
                var literal = literals == null ? null : literals.Get(i);
                if (literal != null)
                    args[i] = literal;
                else
                {
                    // XPath 1.0 compatibility rules are applied inside convert
                    var value = argExprs[i].Evaluate(ctx);
                    args[i] = XPathOperators.ConvertArgument(value, paramTypes[i], ctx, def.Name, i);
                }
            }
            return XPathOperators.InvokeBuiltIn(def, ctx, GetArgumentList(args));
        }



        /// <summary>
        /// The call of a run-independent function with constant arguments: the value kept by the call
        /// site if it was computed for the same definition, XPath 1.0 compatibility mode, implicit
        /// timezone and default language, otherwise the call, whose value is then kept if it consists
        /// of atomic values, maps and arrays only. An error is not kept.
        /// </summary>
        private XdmSequence EvalRunIndependent(FunctionDef def, DynamicContext ctx)
        {
            var compat = ctx.StaticContext.IsXPath10Compatibility;
            var kept = this.keptCall;
            if (kept != null && kept.Def == def && kept.XPath10Compatibility == compat && kept.Value.IsValidFor(ctx))
                return kept.Value.Value;
            var ret = EvalDirect(ctx);
            var @new = RunIndependentValue.CreateIfShareable(ret, ctx);
            if (@new != null)
                this.keptCall = new KeptCall(def, compat, @new);
            return ret;
        }

        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (this.constantArguments)
            {
                // Optimisation: a call of a run-independent function with constant arguments has the
                // same value in every evaluation with the same implicit timezone and default language,
                // so the call site keeps it
                var def = XPathOperators.GetFunctionDef(ctx, this.call.Site, this.call.Name, this.args.Length);
                if (XPathFunctionTraits.IsRunIndependent(def.Impl, ctx))
                    return EvalRunIndependent(def, ctx);
            }
            var plan = CallMemo.GetApplicablePlan(this.call, this.planCreator, ctx);
            if (plan == null)
                return EvalDirect(ctx);
            return CallMemo.Evaluate(plan, this.call, this.memoVariables, ctx, this.direct);
        }

        /// <summary>
        /// The effective boolean value of a call of <c>fn:not</c>, <c>fn:boolean</c>,
        /// <c>fn:exists</c> or <c>fn:empty</c> (resolved to the built-in implementation)
        /// without a boolean sequence, when.evaluate(DynamicContext) would take the early exit
        /// of DynamicContext)
        /// as well: no constant argument (a run-independent call), no memo plan and no placeholder.
        /// </summary>
        internal override bool? TryEarlyEbv(DynamicContext ctx, bool predicate)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (!this.existenceName || this.constantArguments)
                return null;
            if (CallMemo.GetApplicablePlan(this.call, this.planCreator, ctx) != null)
                return null;
            var def = XPathOperators.GetFunctionDef(ctx, this.call.Site, this.call.Name, 1);
            if (this.call.Site.HasPlaceholder(this.call.Args))
                return null;
            // Optimisation (early exit): not(...) in a predicate, a condition or an or without a boolean
            // sequence
            var impl = def.Impl;
            if (ReferenceEquals(impl, FnBoolean.Not))
                return (!this.args[0].GetEbv(ctx));
            if (ReferenceEquals(impl, FnBoolean.Boolean))
                return (this.args[0].GetEbv(ctx));
            if (ReferenceEquals(impl, FnSequence.Exists))
                return (this.args[0].Exists(ctx));
            if (ReferenceEquals(impl, FnSequence.Empty))
                return (!this.args[0].Exists(ctx));
            return null;
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            var ctx = ec.DynamicContext;
            var def = ExplainFunction(this.call.Name, this.args.Length, ctx, node);
            if (def != null)
            {
                var impl = def.Impl;
                if (this.call.Site.HasPlaceholder(this.call.Args))
                    node.SetAttribute("evaluation", "partial application");
                else
                    if (this.args.Length == 1 &&
                    (ReferenceEquals(impl, FnSequence.Exists) || ReferenceEquals(impl, FnSequence.Empty) || ReferenceEquals(impl, FnBoolean.Boolean) || ReferenceEquals(impl, FnBoolean.Not)))
                        node.SetAttribute("evaluation", "early exit");
                if (this.constantArguments && XPathFunctionTraits.IsRunIndependent(impl, ctx))
                    node.SetAttribute("kept", "across runs");
                else
                    ExplainMemo(this.planCreator, ctx, node);
            }
            foreach (var arg in this.args)
                ec.Add(arg, node, "arg");
        }
    }

    /// <summary>
    /// A dynamic function call (XPath 3.1 section 3.2.2): the base expression must give exactly one
    /// function item (a map or an array counts as a function of arity one) whose arity is the number
    /// of arguments. With an argument placeholder the function is partially applied; otherwise the
    /// arguments are evaluated and passed to
    /// List), which converts them.
    /// </summary>
    private sealed class DynamicCallNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr @base;
        private readonly AbstractCompiledExpr[] args;

        internal DynamicCallNode(ExprCompiler c, IExpr.DynamicCallExpr expr)
            : base(expr)
        {
            this.@base = c.Compile(expr.Base);
            this.args = c.CompileAll(expr.Args);
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var @base = this.@base.Evaluate(ctx);
            if (!@base.IsSingleton)
                throw XPathException.Type("The target of a dynamic function call must be a single item, but it has " +
                    @base.Count +
                                                                      " items");
            var funcItem = @base[0];
            var arity = GetFunctionArity(funcItem);
            if (arity < 0)
                throw XPathException.Type("The target of a dynamic function call is not a function");
            if (arity != this.args.Length)
                throw XPathException.Type("A function of arity " + arity + " is called with " + this.args.Length + " arguments");
            if (HasPlaceholderImpl(this.args))
                return PartialApply(AsFunction(funcItem), this.args, ctx);
            // Optimisation: a map or array lookup takes its single argument without an argument list
            if (funcItem is XdmMap || funcItem is XdmArray)
                return CallFunction(ctx, funcItem, [this.args[0].Evaluate(ctx)]);

            var args = new List<XdmSequence>(this.args.Length);
            foreach (var argExpr in this.args)
                args.Add(argExpr.Evaluate(ctx));
            return CallFunction(ctx, funcItem, args);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.@base, node, "function");
            foreach (var arg in this.args)
                ec.Add(arg, node, "arg");
        }
    }

    /// <summary>
    /// A named function reference <c>name#arity</c> (XPath 3.1 section 3.1.6): a
    /// BuiltInFunctionItem for the function of that name and arity. A focus-dependent
    /// function (such as <c>fn:name#0</c>) captures the current dynamic context, so that it is
    /// evaluated later with the focus of the reference.
    /// <para/>
    /// The function is resolved through the resolution cache of the call site of the expression (see
    /// FunctionCallSite), and the item of a function that is not focus-dependent is kept for
    /// its definition: such an item captures nothing of the evaluation, and function items have no
    /// identity, so every evaluation may return the same one.
    /// </summary>
    private sealed class NamedFunctionRefNode : AbstractCompiledExpr
    {
        private readonly XdmQName name;
        private readonly int arity;
        private readonly FunctionCallSite site;
        // The sequence of the item of the last resolved definition that is not focus-dependent; an immutable value
        // published through the volatile field, concurrent evaluations may each store one
        private volatile XdmSequence? item;

        internal NamedFunctionRefNode(IExpr.NamedFunctionRefExpr expr)
            : base(expr)
        {
            this.name = expr.Name;
            this.arity = expr.Arity;
            this.site = expr.Site;
        }


        internal FunctionDef GetFunctionDef(DynamicContext ctx)
        {
            return XPathOperators.GetFunctionDef(ctx, this.site, this.name, this.arity);
        }


        internal XdmSequence GetFunctionItem(FunctionDef def, DynamicContext ctx)
        {
            if (def.IsFocusDependent)
                return XdmSequence.Of(new BuiltInFunctionItem(def, ctx));
            var kept = this.item;
            // Optimisation: the item of the same definition captures nothing, so it is reused
            if (kept != null && ((BuiltInFunctionItem)kept.First).FunctionDef == def)
                return kept;
            var ret = XdmSequence.Of(new BuiltInFunctionItem(def, null));
            this.item = ret;
            return ret;
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return GetFunctionItem(GetFunctionDef(ctx), ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            var def = ExplainFunction(this.name, this.arity, ec.DynamicContext, node);
            if (def != null && !def.IsFocusDependent)
                node.SetAttribute("kept", "function item");
        }
    }

    /// <summary>An inline function expression (XPath 3.1 section 3.1.7) with its compiled body.</summary>
    private sealed class InlineFunctionNode : AbstractCompiledExpr
    {
        private readonly IExpr.InlineFunctionExpr function;
        private readonly InlineFunctionItem.Body body;

        internal InlineFunctionNode(ExprCompiler c, IExpr.InlineFunctionExpr expr)
            : base(expr)
        {
            this.function = expr;
            // The body has its own frame per call; the parameters are its first slots
            var boundary = c.EnterFunction();
            var @params = expr.Params;
            var paramSlots = new VariableSlot[@params.Count];
            for (var i = 0; i < paramSlots.Length; ++i)
                paramSlots[i] = c.BindLocal(@params[i].Name);
            var body = c.Compile(expr.Body);
            c.ExitFunction(boundary);
            var captures = boundary.captures.Count;
            var captureNames = boundary.captures.Keys.ToArray();
            var captureSlots = boundary.captures.Values.ToArray();
            this.body = new InlineFunctionItem.Body(body, boundary.layout, paramSlots, captureNames, captureSlots);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return XdmSequence.Of(new InlineFunctionItem(this.function, this.body, ctx));
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            node.SetAttribute("frame-size", Convert.ToString(body.Layout.Size, CultureInfo.InvariantCulture));
            if (this.body.CaptureNames.Length > 0)
            {
                var sb = new StringBuilder();
                foreach (var name in this.body.CaptureNames)
                {
                    if (sb.Length > 0)
                        sb.Append(' ');
                    sb.Append('$').Append(name.EQName);
                }
                node.SetAttribute("captures", sb.ToString());
            }
            ec.Add(this.body.Expr, node, "body");
        }
    }

    /// <summary>
    /// One operand of a range expression <c>a to b</c> (XPath 3.1 section 3.4.1): atomised,
    /// an <c>xs:untypedAtomic</c> value cast to <c>xs:integer</c>, and then required to
    /// be of an integer type. The operand is converted like an argument of type
    /// <c>xs:integer?</c>, so in XPath 1.0 compatibility mode only its first item counts
    /// (section 3.1.5.2).
    /// </summary>
    private static BigInteger? GetRangeOperand(XdmSequence seq, DynamicContext ctx)
    {
        var operand = seq.Count > 1 && ctx.StaticContext.IsXPath10Compatibility ? XdmSequence.Of(seq.First)
                                                                                                                                                                                                                  : seq;
        var value = XPathOperators.AtomizeOptional(operand, "operand of 'to'");
        if (value == null)
            return null;
        if (value.Type == AtomicType.UntypedAtomic)
            value = AtomicCaster.CastFromString(value.StringValue, AtomicType.Integer, ctx.StaticContext);
        if (!value.Type.IsIntegerFamily)
            throw XPathException.Type("The operands of 'to' must be integers, not " + value.Type.QualifiedName);
        return value.BigIntegerValue;
    }

    /// <summary>
    /// The range expression <c>a to b</c> (XPath 3.1 section 3.4.1), materialised as a
    /// sequence of <c>xs:integer</c> values in ascending order. An empty operand or
    /// <c>a &gt; b</c> gives the empty sequence. Interrupts are checked every 4096 items.
    /// </summary>
    private sealed class RangeNode : AbstractCompiledExpr
    {
        internal readonly AbstractCompiledExpr from;
        internal readonly AbstractCompiledExpr to;

        internal RangeNode(ExprCompiler c, IExpr.RangeExpr expr)
            : base(expr)
        {
            this.from = c.Compile(expr.From);
            this.to = c.Compile(expr.To);
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var fromSeq = this.from.Evaluate(ctx);
            var toSeq = this.to.Evaluate(ctx);
            var fromValue = GetRangeOperand(fromSeq, ctx);
            var toValue = GetRangeOperand(toSeq, ctx);
            if (fromValue is not { } from || toValue is not { } to || from.CompareTo(to) > 0)
                return XdmSequence.Empty;
            var span = to.Subtract(from);
            if (span.CompareTo(new BigInteger(MaxRangeSize)) >= 0)
                throw XPathException.Of("XPDY0130", "The integer range " + from + " to " + to + " is too large");
            var count = span.IntValue() + 1;
            var builder = new XdmSequence.Builder();
            if (from.GetBitLength() < 63 && to.GetBitLength() < 63)
            {
                var fromCount = from.LongValue();
                for (var i = 0; i < count; ++i)
                {
                    if ((i & 4095) == 0)
                        ctx.CheckInterrupt();
                    builder.Add(XdmAtomic.Integer(fromCount + i));
                }
            }
            else
                for (var i = 0; i < count; ++i)
                {
                    if ((i & 4095) == 0)
                        ctx.CheckInterrupt();
                    builder.Add(XdmAtomic.Integer(from.Add(new BigInteger(i))));
                }
            return builder.Build();
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.from, node, null);
            ec.Add(this.to, node, null);
        }
    }


    private static ComparisonOp SwapGeneralOp(ComparisonOp op)
    {
        return (op) switch
        {
            ComparisonOp.GeneralLt => ComparisonOp.GeneralGt,
            ComparisonOp.GeneralGt => ComparisonOp.GeneralLt,
            ComparisonOp.GeneralLe => ComparisonOp.GeneralGe,
            ComparisonOp.GeneralGe => ComparisonOp.GeneralLe,
            _ => op,
        };
    }

    private static bool IsRangeHitExact(ComparisonOp op, XdmAtomic value, BigInteger from, BigInteger to)
    {
        var v = value.Value is BigInteger bigInt ? new BigDecimal(bigInt)
                                                                                                                                                                  : value.BigDecimalValue;
        var lo = new BigDecimal(from);
        var hi = new BigDecimal(to);
        return (op) switch
        {
            ComparisonOp.GeneralEq => (v.Signum == 0 || v.StripTrailingZeros().Scale <= 0) &&
                v.CompareTo(lo) >= 0 &&
                v.CompareTo(hi) <= 0,
            ComparisonOp.GeneralNe => from.CompareTo(to) != 0 || v.CompareTo(lo) != 0,
            ComparisonOp.GeneralLt => v.CompareTo(hi) < 0,
            ComparisonOp.GeneralLe => v.CompareTo(hi) <= 0,
            ComparisonOp.GeneralGt => v.CompareTo(lo) > 0,
            _ => v.CompareTo(lo) >= 0,
        };
    }

    /// <summary>
    /// BigInteger) for an xs:double or
    /// xs:float value, to whose type every range member is promoted first. Promotion is monotonic, so
    /// the promoted bounds settle each operator; for "!=" some member differs from the value unless
    /// both promoted bounds (and so every member between them) equal it.
    /// </summary>
    private static bool IsRangeHitFloat(ComparisonOp op, XdmAtomic value, BigInteger from, BigInteger to)
    {
        var d = value.GetAsDouble();
        if (double.IsNaN(d))
            return op == ComparisonOp.GeneralNe;
        var @float = value.Type == AtomicType.Float;
        var lo = @float ? from.ToSingle() : from.ToDouble();
        var hi = @float ? to.ToSingle() : to.ToDouble();
        return (op) switch
        {
            ComparisonOp.GeneralEq => d >= lo && d <= hi && d == Math.Round(d),
            ComparisonOp.GeneralNe => lo != d || hi != d,
            ComparisonOp.GeneralLt => d < hi,
            ComparisonOp.GeneralLe => d <= hi,
            ComparisonOp.GeneralGt => d > lo,
            _ => d >= lo,
        };
    }

    /// <summary>
    /// A general comparison one of whose operands is a range expression, without materialising the
    /// range (<c>$c = (32 to 55295)</c> is a bounds test; RangeExpr-409c compares against a
    /// range of 10^13 integers). The existential semantics are exact: for a numeric v and the integers
    /// from..to, "v = range" holds iff v is an integer in [from, to], "v != range" iff some member
    /// differs from v, and the orderings compare v against the nearest bound. An empty range makes
    /// every comparison false.
    /// </summary>
    private static XdmSequence? EvalRangeComparison(ComparisonOp op, RangeNode range, XdmSequence otherAtoms, DynamicContext ctx)
    {
        var values = new List<XdmAtomic>(otherAtoms.Count);
        foreach (var item in otherAtoms)
        {
            var atomic = (XdmAtomic)item;
            if (atomic.IsNumeric)
                values.Add(atomic);
            else
                if (atomic.Type == AtomicType.UntypedAtomic)
                    values.Add(XPathOperators.UntypedToDouble(atomic, ctx));
                else
                    return null;
        }
        var fromValue = GetRangeOperand(range.from.Evaluate(ctx), ctx);
        var toValue = GetRangeOperand(range.to.Evaluate(ctx), ctx);
        if (fromValue is not { } from || toValue is not { } to || from.CompareTo(to) > 0 || values.Count == 0)
            return FalseSeq;
        foreach (var value in values)
        {
            var payload = value.Value;
            bool hit;
            if (payload is BigInteger || payload is BigDecimal)
                hit = IsRangeHitExact(op, value, from, to);
            else
                hit = IsRangeHitFloat(op, value, from, to);
            if (hit)
                return TrueSeq;
        }
        return FalseSeq;
    }


    private static FunctionCallNode? GetGenerateIdCall(AbstractCompiledExpr expr)
    {
        if (expr is FunctionCallNode call &&
            call.args.Length <= 1 &&
            "generate-id".Equals(call.call.Name.LocalName) &&
            XdmConstants.NsFn.Equals(call.call.Name.NamespaceUri) &&
            !call.call.Site.HasPlaceholder(call.call.Args))
            return call;
        return null;
    }


    private static FunctionDef? GetBuiltInGenerateId(FunctionCallNode call, DynamicContext ctx)
    {
        var def = call.call.Site
            .GetFunction(ctx.StaticContext.FunctionLibrary, call.call.Name, call.args.Length);
        return def != null && def.Impl == FnAccessor.GenerateId ? def : null;
    }

    /// <summary>
    /// The node a built-in <c>fn:generate-id</c> call would give the identifier of, with the
    /// errors of the call: the context item for the zero-argument form (XPDY0002 if absent, XPTY0004
    /// if it is no node), otherwise the argument converted to <c>node()?</c>.
    /// </summary>
    private static IXdmNode? GetGenerateIdNode(FunctionCallNode call, FunctionDef def, DynamicContext ctx)
    {
        if (call.args.Length == 0)
        {
            var item = ctx.ContextItem;
            if (item == null)
                throw XPathException.NoContext("The context item is absent");
            if (item is IXdmNode node)
                return node;
            throw XPathException.Type("The context item is not a node");
        }
        var arg = XPathOperators.ConvertArgument(call.args[0].Evaluate(ctx), def.ParamTypes[0], ctx, def.Name, 0);
        return arg.IsEmpty ? null : (IXdmNode)arg[0];
    }

    /// <summary>
    /// A value, general or node comparison (XPath 3.1 section 3.7). A general comparison with a range
    /// expression as one operand is first tried without materialising the range
    /// (DynamicContext));
    /// not in XPath 1.0 compatibility mode, which has its own general comparison rules. Everything
    /// else goes to
    /// DynamicContext). The
    /// left operand is evaluated before the right one.
    /// <para/>
    /// An equality or inequality (<c>=</c>, <c>!=</c>, <c>eq</c>, <c>ne</c>)
    /// of two calls of the built-in <c>fn:generate-id</c> under the codepoint collation (the
    /// Muenchian grouping of XSLT 1.0, <c>generate-id() = generate-id(key('k', @a)[1])</c>)
    /// compares the nodes: the identifiers are equal exactly for the same node or two empty
    /// arguments, so no identifier is created.
    /// </summary>
    private sealed class ComparisonNode : AbstractCompiledExpr
    {
        internal readonly ComparisonOp op;
        internal readonly AbstractCompiledExpr left;
        internal readonly AbstractCompiledExpr right;
        // Both operands as fn:generate-id calls for an (in)equality, otherwise null
        private readonly FunctionCallNode? leftGenerateId;
        private readonly FunctionCallNode? rightGenerateId;
        // For a position predicate: the fn:position() call, the other operand and whether the call is
        // the left operand; otherwise null
        internal readonly IExpr.FunctionCallExpr? positionCall;
        internal readonly AbstractCompiledExpr? positionBound;
        internal readonly bool positionLeft;
        // For a general = or != with one operand of only xs:string literals: their strings, and the
        // other operand; otherwise null
        private readonly string[]? literalStrings;
        // For a general = with at least XPathOperators.EQUALITY_INDEX_MIN_SIZE literal strings: the
        // strings as an unmodifiable set, otherwise null
        private readonly HashSet<string>? literalStringSet;
        private readonly AbstractCompiledExpr? literalOther;
        private readonly bool literalLeft;


        private static string[]? GetLiteralStrings(AbstractCompiledExpr operand)
        {
            var value = operand is LiteralNode literal ? literal.value
                : operand is SequenceNode sequence ? sequence.constant
                : null;
            if (value == null || value.IsEmpty)
                return null;
            var ret = new string[value.Count];
            for (var i = 0; i < ret.Length; ++i)
            {
                if (!(value[i] is XdmAtomic atomic) || atomic.Type != AtomicType.String)
                    return null;
                ret[i] = atomic.StringValue;
            }
            return ret;
        }

        internal ComparisonNode(ExprCompiler c, IExpr.ComparisonExpr expr)
            : base(expr)
        {
            this.op = expr.Op;
            this.left = c.Compile(expr.Left);
            this.right = c.Compile(expr.Right);
            var leftPosition = this.op.IsNode ? null : GetPositionCall(expr.Left);
            var rightPosition = this.op.IsNode || leftPosition != null ? null
                : GetPositionCall(expr.Right);
            this.positionCall = leftPosition != null ? leftPosition : rightPosition;
            this.positionBound = leftPosition != null ? right : rightPosition != null ? left : null;
            this.positionLeft = leftPosition != null;
            var equality = this.op == ComparisonOp.GeneralEq ||
                this.op == ComparisonOp.GeneralNe ||
                this.op == ComparisonOp.ValueEq ||
                this.op == ComparisonOp.ValueNe;
            var leftCall = equality ? GetGenerateIdCall(this.left) : null;
            var rightCall = leftCall != null ? GetGenerateIdCall(this.right) : null;
            this.leftGenerateId = rightCall != null ? leftCall : null;
            this.rightGenerateId = rightCall;
            var generalEquality = this.op == ComparisonOp.GeneralEq || this.op == ComparisonOp.GeneralNe;
            var rightStrings = generalEquality ? GetLiteralStrings(this.right) : null;
            var leftStrings = generalEquality && rightStrings == null ? GetLiteralStrings(this.left) : null;
            this.literalStrings = rightStrings != null ? rightStrings : leftStrings;
            this.literalStringSet = this.op == ComparisonOp.GeneralEq &&
                this.literalStrings != null &&
                this.literalStrings.Length >= XPathOperators.EqualityIndexMinSize ? [.. this.literalStrings]
                                                                                                                                                                                              : null;
            this.literalOther = rightStrings != null ? left : leftStrings != null ? right : null;
            this.literalLeft = leftStrings != null;
        }

        private static bool IsStringComparable(IXdmItem item)
        {
            if (item is XdmAtomic atomic)
            {
                var type = atomic.Type;
                return type == AtomicType.String || type == AtomicType.UntypedAtomic;
            }
            return item is IXdmNode node && IsUntyped(node);
        }

        private static bool IsAllStringComparable(XdmSequence value)
        {
            var size = value.Count;
            for (var i = 0; i < size; ++i)
                if (!IsStringComparable(value[i]))
                    return false;
            return true;
        }


        private static string GetComparisonString(IXdmItem item)
        {
            return item is XdmAtomic atomic ? atomic.StringValue : ((IXdmNode)item).StringValue;
        }

        /// <summary>
        /// Decide a general <c>=</c> or <c>!=</c> of two evaluated operands by
        /// comparing strings, as the generic comparison would under the codepoint collation, when one
        /// operand is exactly one item and that item and every item of the other operand are accepted
        /// by <c>IsStringComparable</c>: the comparison is true if the string of an item
        /// of the other operand is equal (or unequal for <c>!=</c>) to the string of the one
        /// item. No pair of such items raises an error, so the order of the pairs does not matter.
        /// </summary>
        private bool? TrySingleStringComparison(XdmSequence left, XdmSequence right)
        {
            IXdmItem single;
            XdmSequence other;
            if (left.IsSingleton && IsStringComparable(left.First))
            {
                single = left.First;
                other = right;
            }
            else
                if (right.IsSingleton && IsStringComparable(right.First))
                {
                    single = right.First;
                    other = left;
                }
                else
                    return null;
            var equal = this.op == ComparisonOp.GeneralEq;
            var size = other.Count;
            if ((equal && size >= XPathOperators.EqualityIndexMinSize) || !IsAllStringComparable(other))
                return null;
            var singleText = GetComparisonString(single);
            for (var i = 0; i < size; ++i)
                if (singleText.Equals(GetComparisonString(other[i]), StringComparison.Ordinal) == equal)
                    return true;
            return false;
        }

        /// <summary>
        /// Decide a general <c>=</c> or <c>!=</c> of a value with the literal strings by
        /// comparing strings, as the generic comparison would under the codepoint collation: an
        /// xs:untypedAtomic atom (also the typed value of an untyped node) is cast to xs:string, and the
        /// comparison is true if a pair of an item and a literal is equal (or unequal for
        /// <c>!=</c>).
        /// </summary>
        private bool? TryLiteralStringComparison(XdmSequence value)
        {
            // Every item first, so that a value the generic comparison rejects is never decided here
            if (!IsAllStringComparable(value))
                return null;
            var size = value.Count;
            var equal = this.op == ComparisonOp.GeneralEq;
            var literalSet = this.literalStringSet;
            for (var i = 0; i < size; ++i)
            {
                var valueText = GetComparisonString(value[i]);
                if (literalSet != null)
                {
                    // Optimisation: a long literal list (a code list written inline) is one hash lookup
                    if (literalSet.Contains(valueText))
                        return true;
                    continue;
                }
                foreach (var literal in this.literalStrings!)
                    if (literal.Equals(valueText) == equal)
                        return true;
            }
            return false;
        }

        /// <summary>
        /// Compare two built-in <c>fn:generate-id</c> calls by their nodes (see the class
        /// description), the left argument evaluated first, as the calls would be.
        /// </summary>
        private XdmSequence? TryGenerateIdComparison(DynamicContext ctx)
        {
            // Another collation might take different identifiers for equal
            if (!CollationRegistry.CodepointUri.Equals(ctx.StaticContext.DefaultCollation))
                return null;
            var leftDef = GetBuiltInGenerateId(this.leftGenerateId!, ctx);
            if (leftDef == null)
                return null;
            var rightDef = GetBuiltInGenerateId(this.rightGenerateId!, ctx);
            if (rightDef == null)
                return null;
            var left = GetGenerateIdNode(this.leftGenerateId!, leftDef, ctx);
            var right = GetGenerateIdNode(this.rightGenerateId!, rightDef, ctx);
            // Nodes have identity semantics, as in the identifier table of fn:generate-id
            var same = left == right;
            var equal = this.op == ComparisonOp.GeneralEq || this.op == ComparisonOp.ValueEq;
            return Bool(same == equal);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (this.leftGenerateId != null)
            {
                // Optimisation: two fn:generate-id calls are compared by their nodes, without creating the
                // identifiers (a run cache and a weak map lookup and a string per call)
                var fast = TryGenerateIdComparison(ctx);
                if (fast != null)
                    return fast;
            }
            // XPath 1.0 compatibility mode has its own general comparison rules
            if (this.op.IsGeneral && !ctx.StaticContext.IsXPath10Compatibility)
            {
                if (this.right is RangeNode range)
                {
                    var innerLeft = XPathOperators.Atomize(this.left.Evaluate(ctx));
                    var fast = EvalRangeComparison(this.op, range, innerLeft, ctx);
                    if (fast != null)
                        return fast;
                    return Bool(XPathOperators.GeneralCompareAtoms(this.op, innerLeft, XPathOperators.Atomize(range.Evaluate(ctx)), ctx));
                }
                if (this.left is RangeNode innerRange)
                {
                    var innerRight = XPathOperators.Atomize(this.right.Evaluate(ctx));
                    var fast = EvalRangeComparison(SwapGeneralOp(this.op), innerRange, innerRight, ctx);
                    if (fast != null)
                        return fast;
                    return Bool(XPathOperators.GeneralCompareAtoms(this.op, XPathOperators.Atomize(innerRange.Evaluate(ctx)), innerRight, ctx));
                }
            }
            if (this.literalStrings != null &&
                !ctx.StaticContext.IsXPath10Compatibility &&
                CollationRegistry.CodepointUri.Equals(ctx.StaticContext.DefaultCollation))
            {
                // Optimisation: a comparison with string literals (normalize-space(@a) = 'x', @a = ('x', 'y'))
                // compares strings, without the atomisation and the generic comparison of each pair
                var other = this.literalOther!.Evaluate(ctx);
                var fast = TryLiteralStringComparison(other);
                if (fast != null)
                    return Bool(fast.Value);
                var literals = this.literalLeft ? this.left.Evaluate(ctx) : this.right.Evaluate(ctx);
                return this.literalLeft ? XPathOperators.Compare(this.op, literals, other, ctx)
                                                            : XPathOperators.Compare(this.op, other, literals, ctx);
            }
            var left = this.left.Evaluate(ctx);
            var right = this.right.Evaluate(ctx);
            if ((this.op == ComparisonOp.GeneralEq || this.op == ComparisonOp.GeneralNe) &&
                !ctx.StaticContext.IsXPath10Compatibility &&
                CollationRegistry.CodepointUri.Equals(ctx.StaticContext.DefaultCollation))
            {
                // Optimisation: one string or untyped value against strings and untyped values (@type = $t,
                // @id = current()/@ref) compares strings, without the atomisation and the generic
                // comparison of each pair
                var fast = TrySingleStringComparison(left, right);
                if (fast != null)
                    return Bool(fast.Value);
            }
            return XPathOperators.Compare(this.op, left, right, ctx);
        }

        private static bool IsConstant(AbstractCompiledExpr operand)
        {
            return operand is LiteralNode || (operand is SequenceNode sequence && sequence.constant != null);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            if (this.leftGenerateId != null)
                node.SetAttribute("evaluation", "node identity (generate-id)");
            else
                if (this.positionBound != null)
                    node.SetAttribute("evaluation", "position comparison");
                else
                    if (this.literalStringSet != null)
                        node.SetAttribute("evaluation", "string comparison with literals by hash set (strings, untyped values; codepoint collation)");
                    else
                        if (this.literalStrings != null)
                            node.SetAttribute("evaluation", "string comparison with literals (strings, untyped values; codepoint collation)");
                        else
                            if ((this.op == ComparisonOp.GeneralEq || this.op == ComparisonOp.GeneralNe) &&
                            !IsConstant(this.left) &&
                            !IsConstant(this.right))
                                node.SetAttribute("evaluation", "string comparison if one operand is one string or untyped value (strings, untyped values; codepoint collation)");
            ec.Add(this.left, node, null);
            ec.Add(this.right, node, null);
        }
    }

    /// <summary>
    /// An arithmetic expression (XPath 3.1 section 3.5): both operands are evaluated and
    /// DynamicContext) is
    /// applied. <c>and</c> and <c>or</c> are a LogicalNode.
    /// </summary>
    private sealed class BinaryNode : AbstractCompiledExpr
    {
        private readonly BinaryOp op;
        private readonly AbstractCompiledExpr left;
        private readonly AbstractCompiledExpr right;

        internal BinaryNode(ExprCompiler c, IExpr.BinaryExpr expr)
            : base(expr)
        {
            this.op = expr.Op;
            this.left = c.Compile(expr.Left);
            this.right = c.Compile(expr.Right);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var left = this.left.Evaluate(ctx);
            var right = this.right.Evaluate(ctx);
            return XPathOperators.Arithmetic(this.op, left, right, ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.left, node, null);
            ec.Add(this.right, node, null);
        }
    }

    /// <summary>
    /// A test that the first operand of an <c>or</c> operand makes (see
    /// LogicalNode): <c>self::N</c> or <c>parent::N</c> with an exact element
    /// name, also with predicates and as the first operand of an <c>and</c>.
    /// </summary>
    private sealed record NameGuard(bool Parent, XdmQName Name)
    { }


    private static List<IExpr> GetFlattenedOperands(IExpr.BinaryExpr expr)
    {
        var op = expr.Op;
        var ret = new List<IExpr>();
        var stack = new Deque<IExpr>();
        stack.Push(expr);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            if (cur is IExpr.BinaryExpr binary && binary.Op == op)
            {
                // The left operand is evaluated first
                stack.Push(binary.Right);
                stack.Push(binary.Left);
            }
            else
                ret.Add(cur);
        }
        return ret;
    }

    /// <summary>
    /// The name test an operand of an <c>or</c> passes first: the operand is a single step
    /// <c>self::N</c> or <c>parent::N</c> from the context item with an exact element
    /// name (predicates allowed), or an <c>and</c> whose first operand is one. If the context
    /// item is a node, such an operand is false without an error when the context node (or its
    /// parent) is no element of that name: the step selects nothing and its predicates and the
    /// further operands of the <c>and</c> are not evaluated.
    /// </summary>
    private static NameGuard? GetNameGuard(IExpr operand)
    {
        var cur = operand;
        while (true)
        {
            if (cur is IExpr.BinaryExpr binary && binary.Op == BinaryOp.And)
                cur = binary.Left;
            else
                if (cur is IExpr.SequenceExpr seq && seq.Items.Count == 1)
                    cur = seq.Items[0];
                else
                    break;
        }
        if (!(cur is IExpr.PathExpr path) ||
            path.Start != null ||
            path.Absolute ||
            path.Steps.Count != 1)
            return null;
        var step = path.Steps[0];
        if (step.Postfix != null || step.Fused != null || (step.Axis != Axis.Self && step.Axis != Axis.Parent))
            return null;
        var name = GetExactName(step.Test);
        return name == null ? null : new NameGuard(step.Axis == Axis.Parent, name);
    }


    private static XdmQName? GetElementName(IXdmNode? node)
    {
        return node != null && NodeTestMatcher.GetKind(node) == XdmNodeKind.Element ? node.Name : null;
    }

    /// <summary>
    /// The logical expressions <c>and</c> and <c>or</c> (XPath 3.1 section 3.8): the
    /// effective boolean values of the operands are taken left to right, each with early exit, until
    /// one decides the result; the operands after it are not evaluated. A chain of one operator is one
    /// node with all its operands (flattened at compile time), so a long chain is a loop and no
    /// recursion, and the effective boolean value is answered without a boolean sequence.
    /// <para/>
    /// An <c>or</c> with at least.MIN_DISPATCH_OPERANDS operands that start with a
    /// name test on the context node or its parent (see <c>GetNameGuard</c>; the
    /// disjunctions of scope checks, <c>(self::C and parent::B[parent::A]) or ...</c>) keeps
    /// these operands by the name: for a node as context item only the operands of the names of the
    /// node and of its parent and the other operands are evaluated, in source order. The skipped
    /// operands would be false without an error. Any other context item takes all operands, so
    /// that its errors are the same.
    /// </summary>
    private sealed class LogicalNode : AbstractCompiledExpr
    {
        /// <summary>The least number of operands with a name test for which an <c>or</c> dispatches.</summary>
        internal const int MinDispatchOperands = 4;
        private static readonly int[] NoOperands = { };

        internal readonly bool and;
        internal readonly AbstractCompiledExpr[] operands;
        // The positions of the operands by the name of the context node and of its parent, and the
        // positions of all other operands, each ascending; all null without dispatch. The maps are
        // never changed after construction.
        private Dictionary<XdmQName, int[]>? selfOperands;
        private Dictionary<XdmQName, int[]>? parentOperands;
        private readonly int[]? otherOperands;

        internal LogicalNode(ExprCompiler c, IExpr.BinaryExpr expr)
            : base(expr)
        {
            this.and = expr.Op == BinaryOp.And;
            var operands = GetFlattenedOperands(expr);
            this.operands = c.CompileAll(operands);

            var count = operands.Count;
            var guards = new NameGuard?[count];
            var guarded = 0;
            if (!this.and)
                for (var i = 0; i < count; ++i)
                {
                    guards[i] = GetNameGuard(operands[i]);
                    if (guards[i] != null)
                        guarded++;
                }
            if (guarded >= MinDispatchOperands)
            {
                var self = new Dictionary<XdmQName, List<int>>();
                var parent = new Dictionary<XdmQName, List<int>>();
                var other = new List<int>();
                for (var i = 0; i < count; ++i)
                {
                    var guard = guards[i];
                    if (guard == null)
                        other.Add((i));
                    else
                        (guard.Parent ? parent : self).ComputeIfAbsent(guard.Name, k => new())
                                                                                                .Add((i));
                }
                this.selfOperands = ToPositionMap(self);
                this.parentOperands = ToPositionMap(parent);
                this.otherOperands = ToPositions(other);
            }
            else
            {
                this.selfOperands = null;
                this.parentOperands = null;
                this.otherOperands = null;
            }
        }

        private static int[] ToPositions(List<int> positions)
        {
            var ret = new int[positions.Count];
            for (var i = 0; i < ret.Length; ++i)
                ret[i] = positions[i];
            return ret;
        }

        private static Dictionary<XdmQName, int[]> ToPositionMap(Dictionary<XdmQName, List<int>> map)
        {
            var ret = new Dictionary<XdmQName, int[]>();
            foreach (var entry in map)
                ret[entry.Key] = ToPositions(entry.Value);
            return ret;
        }

        private static int[] GetPositions(Dictionary<XdmQName, int[]> map, XdmQName? name)
        {
            if (name == null || map.Count == 0)
                return NoOperands;
            var ret = map.GetValueOrDefault(name);
            return ret == null ? NoOperands : ret;
        }

        /// <summary>
        /// The <c>or</c> with dispatch by name: the operands of the name of the node, of the name
        /// of its parent and the other operands, merged in source order (the three lists are disjoint).
        /// </summary>
        private bool IsAnyDispatchedTrue(IXdmNode node, DynamicContext ctx)
        {
            var self = GetPositions(this.selfOperands!, GetElementName(node));
            var parent = this.parentOperands!.Count == 0 ? NoOperands
                : GetPositions(this.parentOperands, GetElementName(node.Parent));
            var other = this.otherOperands;
            var selfCount = 0;
            var parentCount = 0;
            var otherCount = 0;
            while (true)
            {
                var nextSelf = selfCount < self.Length ? self[selfCount] : int.MaxValue;
                var nextParent = parentCount < parent.Length ? parent[parentCount] : int.MaxValue;
                var nextOther = otherCount < other!.Length ? other[otherCount] : int.MaxValue;
                int next;
                if (nextSelf < nextParent && nextSelf < nextOther)
                {
                    next = nextSelf;
                    selfCount++;
                }
                else
                    if (nextParent < nextOther)
                    {
                        next = nextParent;
                        parentCount++;
                    }
                    else
                    {
                        if (nextOther == int.MaxValue)
                            return false;
                        next = nextOther;
                        otherCount++;
                    }
                if (this.operands[next].GetEbv(ctx))
                    return true;
            }
        }

        private bool GetValue(DynamicContext ctx)
        {
            var operands = this.operands;
            if (this.and)
            {
                foreach (var operand in operands)
                    if (!operand.GetEbv(ctx))
                        return false;
                return true;
            }
            // Optimisation for the disjunctions of scope checks: only the operands whose name test can
            // pass; any other context item takes all operands
            if (this.selfOperands != null && ctx.ContextItem is IXdmNode node)
                return IsAnyDispatchedTrue(node, ctx);
            foreach (var operand in operands)
                if (operand.GetEbv(ctx))
                    return true;
            return false;
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return Bool(GetValue(ctx));
        }


        internal override bool? TryEarlyEbv(DynamicContext ctx, bool predicate)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            // Optimisation: the effective boolean value without a boolean sequence (a predicate of only
            // a logical expression can never be a number)
            return (GetValue(ctx));
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            node.SetAttribute("operator", this.and ? "and" : "or");
            if (this.selfOperands != null)
                node.SetAttribute("dispatch", "by name: " +
                    this.selfOperands.Count +
                    " self names, " +
                    this.parentOperands!.Count +
                    " parent names, " +
                    this.otherOperands!.Length +
                    " other operands");
            foreach (var operand in this.operands)
                ec.Add(operand, node, null);
        }
    }

    /// <summary>The unary arithmetic operators (XPath 3.1 section 3.5).</summary>
    private sealed class UnaryNode : AbstractCompiledExpr
    {
        private readonly bool negate;
        private readonly AbstractCompiledExpr operand;

        internal UnaryNode(ExprCompiler c, IExpr.UnaryExpr expr)
            : base(expr)
        {
            this.negate = expr.Negate;
            this.operand = c.Compile(expr.Operand);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return XPathOperators.UnaryArithmetic(this.negate, this.operand.Evaluate(ctx), ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.operand, node, null);
        }
    }

    /// <summary>
    /// The string concatenation <c>a || b || ...</c> (XPath 3.1 section 3.6): each operand is
    /// atomised, an empty operand counts as the zero-length string, and the string values are joined.
    /// </summary>
    private sealed class StringConcatNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr[] parts;

        internal StringConcatNode(ExprCompiler c, IExpr.StringConcatExpr expr)
            : base(expr)
        {
            this.parts = c.CompileAll(expr.Parts);
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var sb = new StringBuilder();
            foreach (var part in this.parts)
            {
                var value = XPathOperators.AtomizeOptional(part.Evaluate(ctx), "operand of '||'");
                if (value != null)
                    sb.Append(GetStringValue(value));
            }
            return XdmSequence.Of(XdmAtomic.String(sb.ToString()));
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            foreach (var part in this.parts)
                ec.Add(part, node, null);
        }
    }


    private static XdmSequence CheckNodes(XdmSequence seq, IExpr.SetExpr.SetOp op)
    {
        foreach (var item in seq)
            if (!(item is IXdmNode))
                throw XPathException.Type("The operands of '" + op.ToString().ToLowerInvariant() + "' must be nodes");
        return seq;
    }

    private static bool MatchesAny(List<NodeTest> tests, IXdmNode node, XdmNodeKind principal)
    {
        foreach (var test in tests)
            if (NodeTestMatcher.Matches(test, node, principal))
                return true;
        return false;
    }

    /// <summary>
    /// The node kinds a list of node tests accepts on an axis, if each test depends on the kind
    /// alone: <c>*</c> (the principal node kind), <c>node()</c>, <c>text()</c>,
    /// <c>comment()</c>, <c>processing-instruction()</c> without a target,
    /// <c>namespace-node()</c> and <c>document-node()</c>.
    /// </summary>
    private static bool[]? GetKindMask(List<NodeTest> tests, XdmNodeKind principal)
    {
        var ret = new bool[Enum.GetValues<XdmNodeKind>().Length];
        foreach (var test in tests)
            switch (test.Kind)
            {
                case NodeTestKind.Name:
                    if (!test.AnyName)
                        return null;
                    ret[(int)principal] = true;
                    break;
                case NodeTestKind.AnyNode:
                    Array.Fill(ret, true);
                    break;
                case NodeTestKind.Text:
                    ret[(int)XdmNodeKind.Text] = true;
                    break;
                case NodeTestKind.Comment:
                    ret[(int)XdmNodeKind.Comment] = true;
                    break;
                case NodeTestKind.ProcessingInstruction:
                    if (test.Name != null)
                        return null;
                    ret[(int)XdmNodeKind.ProcessingInstruction] = true;
                    break;
                case NodeTestKind.NamespaceNode:
                    ret[(int)XdmNodeKind.Namespace] = true;
                    break;
                case NodeTestKind.Document:
                    if (test.Inner != null)
                        return null;
                    ret[(int)XdmNodeKind.Document] = true;
                    break;
                default:
                    return null;
            }
        return ret;
    }

    /// <summary>
    /// A union of attribute and child steps without predicates (see IExpr.StepUnion) from the
    /// context node: the attributes that pass one of the attribute tests, then the children that pass
    /// one of the child tests. Same result and errors as evaluating the operands.
    /// </summary>
    private static XdmSequence EvalStepUnion(IExpr.StepUnion union, bool[]? attributeKinds, bool[]? childKinds, DynamicContext ctx)
    {
        var item = GetContextItem(ctx);
        if (!(item is IXdmNode node))
            throw XPathException.Of("XPTY0020", "The context item for an axis step is not a node");
        var nodes = new ListBuilder<IXdmNode>();
        var attributeTests = union.AttributeTests;
        if (attributeTests.Count != 0)
        {
            var count = node.AttributeCount;
            for (var i = 0; i < count; ++i)
            {
                var attr = node.GetAttributeAtIndex(i);
                // Optimisation: tests that depend on the kind alone (@*, node()) are decided by the kind
                if (attributeKinds != null ? attributeKinds[(int)NodeTestMatcher.GetKind(attr)]
                    : MatchesAny(attributeTests, attr, XdmNodeKind.Attribute))
                    nodes.Add(attr);
            }
        }
        var childTests = union.ChildTests;
        if (childTests.Count != 0)
        {
            var count = node.ChildCount;
            for (var i = 0; i < count; ++i)
            {
                var child = node.GetChildAtIndex(i);
                // Optimisation: tests that depend on the kind alone (*|comment()|processing-instruction(),
                // node()) are decided by one kind check instead of a test call per node test
                if (childKinds != null ? childKinds[(int)NodeTestMatcher.GetKind(child)]
                    : MatchesAny(childTests, child, XdmNodeKind.Element))
                    nodes.Add(child);
            }
        }
        return nodes.Build();
    }

    /// <summary>
    /// <c>union</c>, <c>intersect</c> and <c>except</c> (XPath 3.1 section 3.4.2)
    /// on node identity: both operands must be node sequences, the result is in document order
    /// without duplicates.
    /// </summary>
    private sealed class SetNode : AbstractCompiledExpr
    {
        private readonly IExpr.SetExpr.SetOp op;
        private readonly AbstractCompiledExpr left;
        private readonly AbstractCompiledExpr right;
        // Null if the set expression is no union of single steps
        private readonly IExpr.StepUnion? stepUnion;
        // The node kinds the attribute and child tests of the step union accept, if they depend on the
        // kind alone; otherwise null
        private readonly bool[]? attributeKinds;
        private readonly bool[]? childKinds;

        internal SetNode(ExprCompiler c, IExpr.SetExpr expr)
            : base(expr)
        {
            this.op = expr.Op;
            this.left = c.Compile(expr.Left);
            this.right = c.Compile(expr.Right);
            this.stepUnion = expr.StepUnion!;
            this.attributeKinds = this.stepUnion == null ? null : GetKindMask(this.stepUnion.AttributeTests, XdmNodeKind.Attribute);
            this.childKinds = this.stepUnion == null ? null : GetKindMask(this.stepUnion.ChildTests, XdmNodeKind.Element);
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            // Optimisation for unions of single steps such as "@*|*|comment()": one scan per axis, no sort
            if (this.stepUnion != null)
                return EvalStepUnion(this.stepUnion, this.attributeKinds, this.childKinds, ctx);
            var op = this.op;
            var left = CheckNodes(this.left.Evaluate(ctx), op);
            var right = CheckNodes(this.right.Evaluate(ctx), op);
            if (op == IExpr.SetExpr.SetOp.Union)
                return NodeSorter.SortAndDeduplicate(XdmSequence.Concat(left, right));

            var rightSet = new HashSet<IXdmItem>(ReferenceEqualityComparer.Instance);
            foreach (var item in right)
                rightSet.Add(item);
            var intersect = op == IExpr.SetExpr.SetOp.Intersect;
            var builder = new XdmSequence.Builder();
            foreach (var item in left)
                if (rightSet.Contains(item) == intersect)
                    builder.Add(item);
            return NodeSorter.SortAndDeduplicate(builder.Build());
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            if (this.stepUnion != null)
                node.SetAttribute("evaluation", this.childKinds != null && this.attributeKinds != null ? "one pass per axis, tests by node kind"
                    : "one pass per axis");
            ec.Add(this.left, node, null);
            ec.Add(this.right, node, null);
        }
    }

    /// <summary>The conditional expression (XPath 3.1 section 3.12).</summary>
    private sealed class IfNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr condition;
        private readonly AbstractCompiledExpr then;
        private readonly AbstractCompiledExpr @else;

        internal IfNode(ExprCompiler c, IExpr.IfExpr expr)
            : base(expr)
        {
            this.condition = c.Compile(expr.Condition);
            this.then = c.Compile(expr.ThenExpr);
            this.@else = c.Compile(expr.ElseExpr);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return this.condition.GetEbv(ctx) ? then.Evaluate(ctx) : this.@else.Evaluate(ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.condition, node, "condition");
            ec.Add(this.then, node, "then");
            ec.Add(this.@else, node, "else");
        }
    }

    /// <summary>
    /// One binding of a <c>for</c>, <c>let</c>, <c>some</c> or <c>every</c>
    /// expression, with its compiled expression.
    /// </summary>
    private sealed record CompiledBinding(XdmQName Name, SeqType? Type, AbstractCompiledExpr Expr, VariableSlot Slot)
    { }


    private static VariableFrame GetLocalFrame(DynamicContext ctx, VariableSlot slot)
    {
        var ret = ctx.LocalFrame;
        if (ret == null || ret.Layout != slot.Layout)
            throw new InvalidOperationException("No frame for the variable $" + slot.Name.EQName);
        return ret;
    }


    private static XdmSequence BindingValue(CompiledBinding binding, XdmSequence value, DynamicContext ctx)
    {
        if (binding.Type == null)
            return value;
        return SequenceTypeMatcher.Convert(value, binding.Type, ctx, "XPTY0004");
    }

    /// <summary>The <c>for</c> expression (XPath 3.1 section 3.9).</summary>
    private sealed class ForNode : AbstractCompiledExpr
    {
        private readonly CompiledBinding[] bindings;
        private readonly AbstractCompiledExpr body;

        internal ForNode(ExprCompiler c, IExpr.ForExpr expr)
            : base(expr)
        {
            this.bindings = c.CompileBindings(expr.Bindings);
            this.body = c.Compile(expr.Body);
            c.Unbind(this.bindings.Length);
        }

        /// <summary>
        /// The iteration from the binding at <c>nIndex</c> on: the binding sequence is evaluated
        /// in the context of the outer variables, and for each of its items in order the variable is
        /// bound to that item and the next binding (finally the return expression) is evaluated. The
        /// recursion depth is the number of bindings in the expression.
        /// </summary>
        private void EvalFrom(int index, DynamicContext ctx, XdmSequence.Builder @out)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (index == this.bindings.Length)
            {
                @out.AddAll(this.body.Evaluate(ctx));
                return;
            }
            var binding = this.bindings[index];
            var seq = binding.Expr.Evaluate(ctx);
            var frame = GetLocalFrame(ctx, binding.Slot);
            foreach (var item in seq)
            {
                ctx.CheckInterrupt();
                // The slot is written in place: no context per iteration
                frame.Set(binding.Slot, BindingValue(binding, XdmSequence.Of(item), ctx));
                EvalFrom(index + 1, ctx, @out);
            }
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var builder = new XdmSequence.Builder();
            // The focus of the loop for the memo of calls that read it (CallMemo)
            var outerLoopFocus = ctx.SetLoopFocus(ctx.ContextItem);
            try
            {
                EvalFrom(0, ctx, builder);
            }
            finally
            {
                ctx.SetLoopFocus(outerLoopFocus);
            }
            return builder.Build();
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ExplainBindings(ec, this.bindings, node);
            ec.Add(this.body, node, "return");
        }
    }

    /// <summary>
    /// The <c>let</c> expression (XPath 3.1 section 3.10): the bindings are evaluated eagerly
    /// in order, each seeing the variables bound before it, then the return expression is evaluated
    /// with all of them.
    /// </summary>
    private sealed class LetNode : AbstractCompiledExpr
    {
        private readonly CompiledBinding[] bindings;
        private readonly AbstractCompiledExpr body;

        internal LetNode(ExprCompiler c, IExpr.LetExpr expr)
            : base(expr)
        {
            this.bindings = c.CompileBindings(expr.Bindings);
            this.body = c.Compile(expr.Body);
            c.Unbind(this.bindings.Length);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            foreach (var binding in this.bindings)
            {
                var value = BindingValue(binding, binding.Expr.Evaluate(ctx), ctx);
                GetLocalFrame(ctx, binding.Slot).Set(binding.Slot, value);
            }
            return this.body.Evaluate(ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ExplainBindings(ec, this.bindings, node);
            ec.Add(this.body, node, "return");
        }
    }

    /// <summary>
    /// The quantified expression <c>some</c>/<c>every</c> (XPath 3.1 section 3.13), over
    /// all combinations of the binding items in order.
    /// </summary>
    private sealed class QuantifiedNode : AbstractCompiledExpr
    {
        private readonly bool every;
        private readonly CompiledBinding[] bindings;
        private readonly AbstractCompiledExpr satisfies;
        // For "some $v in S satisfies $v op E" (or "E op $v") with a general comparison and an E that
        // does not reference $v: E, else null
        private readonly AbstractCompiledExpr? comparedOperand;
        // The operator of the comparison
        private readonly ComparisonOp? comparisonOp;
        // Whether $v is the left operand
        private readonly bool variableLeft;

        internal QuantifiedNode(ExprCompiler c, IExpr.QuantifiedExpr expr)
            : base(expr)
        {
            this.every = expr.Every;
            this.bindings = c.CompileBindings(expr.Bindings);
            this.satisfies = c.Compile(expr.Satisfies);
            c.Unbind(this.bindings.Length);
            var variableLeft = GetSequenceComparisonSide(expr);
            if (variableLeft != null && this.satisfies is ComparisonNode cmp)
            {
                this.variableLeft = variableLeft.Value;
                this.comparedOperand = this.variableLeft ? cmp.right : cmp.left;
                this.comparisonOp = cmp.op;
            }
            else
            {
                this.variableLeft = false;
                this.comparedOperand = null;
                this.comparisonOp = null;
            }
        }

        /// <summary>
        /// Check for the shape <c>some $v in S satisfies $v op E</c> (or <c>E op $v</c>):
        /// one binding without a type, a general comparison as test, and an operand E that does not
        /// reference <c>$v</c>. Since a general comparison is true if any pair of atoms compares
        /// true, the test is true for some item of S if and only if <c>S op E</c> (or
        /// <c>E op S</c>) is true.
        /// </summary>
        private static bool? GetSequenceComparisonSide(IExpr.QuantifiedExpr expr)
        {
            if (expr.Every || expr.Bindings.Count != 1)
                return null;
            var binding = expr.Bindings[0];
            if (binding.Type != null ||
                !(expr.Satisfies is IExpr.ComparisonExpr cmp) ||
                !cmp.Op.IsGeneral)
                return null;
            var name = binding.Name;
            if (cmp.Left is IExpr.VarRefExpr @ref &&
                @ref.Name.Equals(name) &&
                    !ExprWalker.GetFreeVariables(cmp.Right).Contains(name))
                return true;
            if (cmp.Right is IExpr.VarRefExpr rightRef &&
                rightRef.Name.Equals(name) &&
                    !ExprWalker.GetFreeVariables(cmp.Left).Contains(name))
                return false;
            return null;
        }

        /// <summary>
        /// Evaluate <c>some $v in S satisfies $v op E</c> as one general comparison of S with E:
        /// E is evaluated once instead of once per item of S, and not at all for an empty S, as in the
        /// loop. The pairs of atoms are compared in the order of the loop (each item of S with every
        /// atom of E), so the same pair decides or raises an error. <c>E op $v</c> compares E with
        /// one item of S after the other, since there the atoms of E come first per item.
        /// </summary>
        private bool EvalSequenceComparison(DynamicContext ctx)
        {
            ctx.CheckInterrupt();
            var seq = this.bindings[0].Expr.Evaluate(ctx);
            if (seq.IsEmpty)
                return false;
            var operand = this.comparedOperand!.Evaluate(ctx);
            if (this.variableLeft)
                return XPathOperators.GeneralCompare(this.comparisonOp!.Value, seq, operand, ctx);
            if (this.comparisonOp == ComparisonOp.GeneralEq)
            {
                // Optimisation: E = $v over a long S (a code list) from the equality index of S, one lookup
                // per atom of E; the index answers only where no pair can raise an error, so the order of
                // the pairs does not matter
                var fast = XPathOperators.GetIndexedEquality(operand, seq, ctx);
                if (fast != null)
                    return fast.Value;
            }
            foreach (var item in seq)
            {
                ctx.CheckInterrupt();
                if (XPathOperators.GeneralCompare(this.comparisonOp!.Value, operand, XdmSequence.Of(item), ctx))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The combinations from the binding at <c>nIndex</c> on. <c>some</c> stops at the
        /// first combination whose test is true, <c>every</c> at the first one whose test is
        /// false, so later combinations and their errors are not evaluated.
        /// </summary>
        private bool EvalFrom(int index, DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (index == this.bindings.Length)
                return this.satisfies.GetEbv(ctx);
            var binding = this.bindings[index];
            var every = this.every;
            var seq = binding.Expr.Evaluate(ctx);
            var frame = GetLocalFrame(ctx, binding.Slot);
            foreach (var item in seq)
            {
                ctx.CheckInterrupt();
                // The slot is written in place: no context per combination
                frame.Set(binding.Slot, BindingValue(binding, XdmSequence.Of(item), ctx));
                var b = EvalFrom(index + 1, ctx);
                if (every && !b)
                    return false;
                if (!every && b)
                    return true;
            }
            return every;
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            // The focus of the loop for the memo of calls that read it (CallMemo)
            var outerLoopFocus = ctx.SetLoopFocus(ctx.ContextItem);
            try
            {
                // Optimisation: "some $code in $codes satisfies $code = @unitCode" (Schematron code list
                // checks) is one general comparison, without a binding and a test per code. XPath 1.0
                // compatibility mode converts a whole sequence compared with a boolean, so it keeps the loop
                if (this.comparedOperand != null && !ctx.StaticContext.IsXPath10Compatibility)
                    return Bool(EvalSequenceComparison(ctx));
                return Bool(EvalFrom(0, ctx));
            }
            finally
            {
                ctx.SetLoopFocus(outerLoopFocus);
            }
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            if (this.comparedOperand != null)
                node.SetAttribute("evaluation", "one general comparison");
            ExplainBindings(ec, this.bindings, node);
            ec.Add(this.satisfies, node, "satisfies");
        }
    }

    /// <summary>
    /// The simple map operator <c>a ! b ! ...</c> (XPath 3.1 section 3.15): each step is
    /// evaluated once per item of the result before it, with that item, its position and the size
    /// as focus, and the results are concatenated in order. Unlike a path, nothing is sorted or
    /// deduplicated and atomic values are allowed.
    /// </summary>
    private sealed class SimpleMapNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr[] steps;

        internal SimpleMapNode(ExprCompiler c, IExpr.SimpleMapExpr expr)
            : base(expr)
        {
            this.steps = c.CompileAll(expr.Steps);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var cur = this.steps[0].Evaluate(ctx);
            for (var stepCount = 1; stepCount < this.steps.Length; ++stepCount)
            {
                var step = this.steps[stepCount];
                var size = cur.Count;
                var builder = new XdmSequence.Builder();
                for (var i = 0; i < size; ++i)
                {
                    ctx.CheckInterrupt();
                    builder.AddAll(step.Evaluate(ctx.WithFocus(cur[i], i + 1, size)));
                }
                cur = builder.Build();
            }
            return cur;
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            foreach (var step in this.steps)
                ec.Add(step, node, null);
        }
    }

    /// <summary><c>instance of</c> (XPath 3.1 section 3.14.1).</summary>
    private sealed class InstanceOfNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr operand;
        private readonly SeqType type;

        internal InstanceOfNode(ExprCompiler c, IExpr.InstanceOfExpr expr)
            : base(expr)
        {
            this.operand = c.Compile(expr.Operand);
            this.type = expr.Type;
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return Bool(SequenceTypeMatcher.Matches(this.operand.Evaluate(ctx), this.type));
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.operand, node, null);
        }
    }

    /// <summary>
    /// <c>treat as</c> (XPath 3.1 section 3.14.5): the value is returned unchanged if it
    /// matches the sequence type, without any conversion.
    /// </summary>
    private sealed class TreatNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr operand;
        private readonly SeqType type;

        internal TreatNode(ExprCompiler c, IExpr.TreatExpr expr)
            : base(expr)
        {
            this.operand = c.Compile(expr.Operand);
            this.type = expr.Type;
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var value = this.operand.Evaluate(ctx);
            if (!SequenceTypeMatcher.Matches(value, this.type))
                throw XPathException.Of("XPDY0050", "The value does not match the type " + SequenceTypeMatcher.GetAsString(this.type));
            return value;
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.operand, node, null);
        }
    }

    /// <summary>
    /// <c>cast as</c> (XPath 3.1 section 3.14.2) or <c>castable as</c> (section 3.14.3),
    /// delegated to XPathOperators: the cast value, or for <c>castable as</c> a single
    /// boolean.
    /// </summary>
    private sealed class CastNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr operand;
        private readonly SeqType type;
        private readonly bool castable;

        internal CastNode(ExprCompiler c, IExpr.CastExpr expr)
            : base(expr)
        {
            this.operand = c.Compile(expr.Operand);
            this.type = expr.Type;
            this.castable = expr.Castable;
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var value = this.operand.Evaluate(ctx);
            if (this.castable)
                return Bool(XPathOperators.Castable(value, this.type, ctx));
            return XPathOperators.Cast(value, this.type, ctx);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            ec.Add(this.operand, node, null);
        }
    }

    /// <summary>
    /// The map constructor <c>map { k : v, ... }</c> (XPath 3.1 section 3.11.1.1): the entries
    /// are evaluated in order, each key atomised to exactly one atomic value.
    /// <para/>
    /// A map whose keys are literals and whose values are literals or named function references
    /// (<c>map { 'UP' : rm:up#2, ... }</c>, a dispatch table) has the same value for the same
    /// resolved functions, so its last value is kept with the definitions the references resolved to
    /// and returned while every reference resolves to the same definition again. A focus-dependent
    /// function or a failed construction keeps nothing.
    /// </summary>
    private sealed class MapConstructorNode : AbstractCompiledExpr
    {
        /// <summary>A built map with the definitions its function references resolved to, in value order.</summary>
        private sealed record ConstantMap(FunctionDef[] Defs, XdmSequence Map)
        { }

        private readonly AbstractCompiledExpr[] keys;
        private readonly AbstractCompiledExpr[] values;
        // The function references among the values, in value order; null if the map is not built only from literals
        // and function references
        private readonly NamedFunctionRefNode[]? constantRefs;
        private volatile ConstantMap? constant;

        internal MapConstructorNode(ExprCompiler c, IExpr.MapConstructorExpr expr)
            : base(expr)
        {
            this.keys = c.CompileAll(expr.Keys);
            this.values = c.CompileAll(expr.Values);
            this.constantRefs = GetConstantRefs(this.keys, this.values)!;
        }


        private static NamedFunctionRefNode[]? GetConstantRefs(AbstractCompiledExpr[] keys, AbstractCompiledExpr[] values)
        {
            foreach (var key in keys)
                if (!(key is LiteralNode))
                    return null;
            var refs = new List<NamedFunctionRefNode>();
            foreach (var value in values)
            {
                if (value is NamedFunctionRefNode @ref)
                    refs.Add(@ref);
                else
                    if (!(value is LiteralNode))
                        return null;
            }
            return refs.ToArray();
        }


        private FunctionDef[]? ResolveConstantRefs(DynamicContext ctx)
        {
            var ret = new FunctionDef[this.constantRefs!.Length];
            for (var i = 0; i < ret.Length; ++i)
            {
                var def = this.constantRefs[i].GetFunctionDef(ctx);
                if (def.IsFocusDependent)
                    return null;
                ret[i] = def;
            }
            return ret;
        }

        private bool IsKeptFor(ConstantMap kept, DynamicContext ctx)
        {
            var keptDefs = kept.Defs;
            for (var i = 0; i < keptDefs.Length; ++i)
                if (this.constantRefs![i].GetFunctionDef(ctx) != keptDefs[i])
                    return false;
            return true;
        }

        /// <summary>Build the map: the entries in order, each key atomised to exactly one atomic value.</summary>
        private XdmSequence BuildImpl(DynamicContext ctx)
        {
            var map = new XdmMap.Builder(this.keys.Length);
            for (var i = 0; i < this.keys.Length; ++i)
            {
                var keySeq = XPathOperators.Atomize(this.keys[i].Evaluate(ctx));
                if (!keySeq.IsSingleton)
                    throw XPathException.Type("A map key must be a single atomic value, but it has " + keySeq.Count + " items");
                var key = (XdmAtomic)keySeq[0];
                var value = this.values[i].Evaluate(ctx);
                if (!map.PutIfAbsent(key, value))
                    throw XPathException.Of("XQDY0137", "Duplicate key in a map constructor");
            }
            return XdmSequence.Of(map.Build());
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (this.constantRefs == null)
                return BuildImpl(ctx);
            // Optimisation: the map of the same resolved functions is the same value, so it is not built again
            var kept = this.constant;
            if (kept != null && IsKeptFor(kept, ctx))
                return kept.Map;
            var defs = ResolveConstantRefs(ctx);
            var ret = BuildImpl(ctx);
            if (defs != null)
                this.constant = new ConstantMap(defs, ret);
            return ret;
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            if (this.constantRefs != null)
                node.SetAttribute("constant", "built once");
            for (var i = 0; i < this.keys.Length; ++i)
            {
                ec.Add(this.keys[i], node, "key");
                ec.Add(this.values[i], node, "value");
            }
        }
    }

    /// <summary>
    /// The array constructors (XPath 3.1 section 3.11.2): the square form <c>[a, b]</c> makes
    /// the value of each expression one member; the curly form <c>array { a, b }</c> makes each
    /// item of the concatenated values one member.
    /// </summary>
    private sealed class ArrayConstructorNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr[] items;
        private readonly bool curly;

        internal ArrayConstructorNode(ExprCompiler c, IExpr.ArrayConstructorExpr expr)
            : base(expr)
        {
            this.items = c.CompileAll(expr.Items);
            this.curly = expr.Curly;
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var members = new List<XdmSequence>();
            foreach (var itemExpr in this.items)
            {
                var value = itemExpr.Evaluate(ctx);
                if (this.curly)
                {
                    foreach (var item in value)
                        members.Add(XdmSequence.Of(item));
                }
                else
                    members.Add(value);
            }
            return XdmSequence.Of(XdmArray.Of(members));
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            foreach (var item in this.items)
                ec.Add(item, node, null);
        }
    }

    /// <summary>
    /// The member of an array at a 1-based position given as an atomic key, as an array lookup or a
    /// call of an array as function does it. An <c>xs:untypedAtomic</c> key is cast to
    /// <c>xs:integer</c> first.
    /// </summary>
    private static XdmSequence GetArrayMember(XdmArray array, XdmAtomic key, DynamicContext ctx)
    {
        var index = key;
        if (index.Type == AtomicType.UntypedAtomic)
            index = AtomicCaster.CastFromString(index.StringValue, AtomicType.Integer, ctx.StaticContext);
        if (!index.Type.IsIntegerFamily)
            throw XPathException.Type("An array index must be an xs:integer, not " + index.Type.QualifiedName);
        var bigIndex = index.BigIntegerValue;
        if (bigIndex.Signum <= 0 || bigIndex.CompareTo(new BigInteger(array.Count)) > 0)
            throw XPathException.Of("FOAY0001", "Array index " + bigIndex + " is out of bounds (1.." + array.Count + ")");
        return array.Get(bigIndex.IntValue() - 1);
    }

    /// <summary>
    /// The lookup operator (XPath 3.1 section 3.11.3): postfix <c>E?K</c> with a base
    /// expression, unary <c>?K</c> on the context item without one. The key specifier is
    /// atomised once; a wildcard (<c>?*</c>, no key expression) selects all values of a map (in
    /// the map's iteration order) or all members of an array (in order). For each base item in order,
    /// each key is looked up: a key absent from a map contributes nothing, an array is indexed with
    /// DynamicContext). The results are
    /// concatenated.
    /// </summary>
    private sealed class LookupNode : AbstractCompiledExpr
    {
        // Null for a unary lookup
        private readonly AbstractCompiledExpr? @base;
        // Null for a wildcard
        private readonly AbstractCompiledExpr? key;

        internal LookupNode(ExprCompiler c, IExpr.LookupExpr expr)
            : base(expr)
        {
            this.@base = expr.Base == null ? null : c.Compile(expr.Base)!;
            this.key = expr.Key == null ? null : c.Compile(expr.Key);
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var @base = this.@base == null ? XdmSequence.Of(GetContextItem(ctx)) : this.@base.Evaluate(ctx);
            var keys = this.key == null ? null : XPathOperators.Atomize(this.key.Evaluate(ctx));
            var builder = new XdmSequence.Builder();
            foreach (var item in @base)
            {
                if (item is XdmMap map)
                {
                    if (keys == null)
                    {
                        foreach (var entry in map.AllEntries)
                            builder.AddAll(entry.Value);
                    }
                    else
                        foreach (var key in keys)
                        {
                            var value = map.Get((XdmAtomic)key);
                            if (value != null)
                                builder.AddAll(value);
                        }
                }
                else
                    if (item is XdmArray array)
                    {
                        if (keys == null)
                        {
                            for (var i = 0; i < array.Count; ++i)
                                builder.AddAll(array.Get(i));
                        }
                        else
                            foreach (var key in keys)
                                builder.AddAll(GetArrayMember(array, (XdmAtomic)key, ctx));
                    }
                    else
                        throw XPathException.Type("The lookup operator requires a map or an array");
            }
            return builder.Build();
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            if (this.@base != null)
                ec.Add(this.@base, node, "base");
            if (this.key != null)
                ec.Add(this.key, node, "key");
        }
    }

    /// <summary>
    /// A variable reference to a variable the host binds by slot (see
    /// <c>StaticContext.DeclareFrameVariable</c>): the value is read from the frame of
    /// the dynamic context, without a lookup by name.
    /// </summary>
    private sealed class FrameVarRefNode : AbstractCompiledExpr
    {
        private readonly VariableSlot slot;

        internal FrameVarRefNode(IExpr.VarRefExpr expr, VariableSlot slot)
            : base(expr)
        {
            this.slot = slot;
        }



        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var frame = ctx.Frame;
            if (frame == null || frame.Layout != this.slot.Layout)
                throw XPathException.NoContext("No value is bound to the variable $" + this.slot.Name.EQName);
            return frame.Get(this.slot.Index);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            node.SetAttribute("lookup", "host frame slot " + this.slot.Index);
        }
    }

    /// <summary>
    /// A variable reference to a variable the expression binds itself (<c>for</c>,
    /// <c>let</c>, quantifiers, inline function parameters): the value is read from the frame of
    /// the expression (see DynamicContext.getLocalFrame()), without a lookup by name.
    /// </summary>
    private sealed class LocalVarRefNode : AbstractCompiledExpr
    {
        private readonly VariableSlot slot;

        internal LocalVarRefNode(IExpr.VarRefExpr expr, VariableSlot slot)
            : base(expr)
        {
            this.slot = slot;
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return GetLocalFrame(ctx, this.slot).Get(this.slot.Index);
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            node.SetAttribute("lookup", "expression frame slot " + this.slot.Index);
        }
    }

    /// <summary>
    /// The root of a compiled expression that binds variables itself: every evaluation gets a new
    /// frame for them, so that an evaluation that starts again before the first one ended (a
    /// recursive function call that evaluates the same expression) does not see or change its
    /// bindings.
    /// </summary>
    private sealed class LocalFrameNode : AbstractCompiledExpr
    {
        private readonly AbstractCompiledExpr root;
        private readonly VariableFrameLayout layout;

        internal LocalFrameNode(AbstractCompiledExpr root, VariableFrameLayout layout)
            : base(root.Expression)
        {
            this.root = root;
            this.layout = layout;
        }

        private DynamicContext WithFrame(DynamicContext ctx)
        {
            return ctx.WithNewLocalFrame(this.layout);
        }


        internal override XdmSequence Evaluate(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return this.root.Evaluate(WithFrame(ctx));
        }


        internal override bool? TryEarlyEbv(DynamicContext ctx, bool predicate)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var frameCtx = WithFrame(ctx);
            var ret = this.root.TryEarlyEbv(frameCtx, predicate);
            if (ret != null || predicate)
                return ret;
            // The complete evaluation with the same frame, instead of a second one from getEbv
            return (Atomizer.GetEffectiveBooleanValue(this.root.Evaluate(frameCtx)));
        }

        internal override bool Exists(DynamicContext ctx)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return this.root.Exists(WithFrame(ctx));
        }

        internal override void ExplainContent(ExplainContext ec, ExplainNode node)
        {
            node.SetAttribute("frame-size", Convert.ToString(layout.Size, CultureInfo.InvariantCulture));
            ec.Add(this.root, node, null);
        }
    }

    /// <summary>A variable the expression binds itself, in the scope of the compilation.</summary>
    private sealed record LocalBinding(XdmQName Name, VariableSlot Slot)
    { }

    /// <summary>
    /// The start of the body of an inline function in the scope of the compilation: the body has its
    /// own layout, and the variables of the enclosing expression it references are captured by name
    /// when the function item is created.
    /// </summary>
    private sealed class FunctionBoundary
    {
        // The layout of the enclosing scope, restored at the end of the body; null if none yet
        internal readonly VariableFrameLayout? outerLayout;
        internal readonly VariableFrameLayout layout = new VariableFrameLayout();
        // The variables of the directly enclosing scope that the body references, by name
        internal Dictionary<XdmQName, VariableSlot> captures = new();

        internal FunctionBoundary(VariableFrameLayout? outerLayout)
        {
            this.outerLayout = outerLayout;
        }
    }

    /// <summary>
    /// The state of one compilation: the static context whose frame variables the references read by
    /// slot (if any), and the variables the expression itself binds around the part being compiled
    /// (<c>for</c>, <c>let</c>, quantifiers, inline function parameters), each with its
    /// slot in the frame of the expression or of the inline function body around it. They shadow the
    /// variables of the static context.
    /// </summary>
    private sealed class ExprCompiler
    {
        private readonly StaticContext @static;
        // LocalBinding and FunctionBoundary entries around the current position, innermost last
        private readonly List<object> scope = new();
        // The layout of the current scope (expression or inline function body); null until the first
        // binding of the expression
        private VariableFrameLayout? layout;

        internal ExprCompiler(StaticContext? @static)
        {
            this.@static = @static!;
        }


        internal VariableFrameLayout? RootLayout => this.layout;

        /// <summary>Bring a variable the expression binds into scope.</summary>
        internal VariableSlot BindLocal(XdmQName name)
        {
            if (this.layout == null)
                this.layout = new VariableFrameLayout();
            var ret = this.layout.AllocateSlot(name);
            this.scope.Add(new LocalBinding(name, ret));
            return ret;
        }

        internal void Unbind(int count)
        {
            for (var i = 0; i < count; ++i)
                this.scope.RemoveLast();
        }

        internal FunctionBoundary EnterFunction()
        {
            var ret = new FunctionBoundary(this.layout);
            this.scope.Add(ret);
            this.layout = ret.layout;
            return ret;
        }

        internal void ExitFunction(FunctionBoundary boundary)
        {
            // Removes the bindings of the body (the parameters) and the boundary itself
            object removed;
            do
            {
                removed = this.scope.RemoveLast();
            } while (removed != boundary);
            this.layout = boundary.outerLayout!;
        }

        /// <summary>Resolve a reference against the variables the expression binds.</summary>
        private VariableSlot? ResolveLocal(XdmQName name, bool capture)
        {
            FunctionBoundary? crossed = null;
            for (var i = this.scope.Count - 1; i >= 0; --i)
            {
                var entry = this.scope[i];
                if (entry is FunctionBoundary boundary)
                    crossed = boundary;
                else
                    if (entry is LocalBinding binding && binding.Name.Equals(name))
                    {
                        if (crossed == null)
                            return binding.Slot;
                        if (capture)
                            crossed.captures.TryAdd(name, binding.Slot);
                        return null;
                    }
            }
            return null;
        }

        private bool IsBoundByExpression(XdmQName name)
        {
            foreach (var entry in this.scope)
                if (entry is LocalBinding binding && binding.Name.Equals(name))
                    return true;
            return false;
        }


        internal VariableSlot? GetFrameVariable(XdmQName name)
        {
            if (this.@static == null || IsBoundByExpression(name))
                return null;
            return this.@static.GetFrameVariable(name);
        }


        internal VariableSlot? GetTokenSlot(XdmQName name)
        {
            if (IsBoundByExpression(name))
                return ResolveLocal(name, false);
            return GetFrameVariable(name);
        }

        internal AbstractCompiledExpr[] CompileAll(List<IExpr> exprs)
        {
            if (exprs.Count == 0)
                return NoExprs;
            var ret = new AbstractCompiledExpr[exprs.Count];
            for (var i = 0; i < ret.Length; ++i)
                ret[i] = Compile(exprs[i]);
            return ret;
        }

        /// <summary>
        /// Compile the bindings of a <c>for</c>, <c>let</c> or quantified expression, each
        /// seeing the ones before it and getting its own slot. The names stay bound for the body; the
        /// caller unbinds them afterwards.
        /// </summary>
        internal CompiledBinding[] CompileBindings(List<IExpr.Binding> bindings)
        {
            var ret = new CompiledBinding[bindings.Count];
            for (var i = 0; i < ret.Length; ++i)
            {
                var binding = bindings[i];
                var expr = Compile(binding.Expr);
                ret[i] = new CompiledBinding(binding.Name, binding.Type, expr, BindLocal(binding.Name));
            }
            return ret;
        }

        private AbstractCompiledExpr CompileVarRef(IExpr.VarRefExpr expr)
        {
            var name = expr.Name;
            if (IsBoundByExpression(name))
            {
                var local = ResolveLocal(name, true);
                // Captured by an inline function body: bound by name in its closure
                return local != null ? new LocalVarRefNode(expr, local) : new VarRefNode(expr);
            }
            var slot = GetFrameVariable(name);
            return slot != null ? new FrameVarRefNode(expr, slot) : new VarRefNode(expr);
        }

        internal AbstractCompiledExpr Compile(IExpr expr)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return (expr) switch
            {
                IExpr.LiteralExpr e => new LiteralNode(e),
                IExpr.VarRefExpr e => CompileVarRef(e),
                IExpr.ContextItemExpr e => new ContextItemNode(e),
                IExpr.FunctionCallExpr e => new FunctionCallNode(this, e),
                IExpr.PlaceholderExpr e => new PlaceholderNode(e),
                IExpr.NamedFunctionRefExpr e => new NamedFunctionRefNode(e),
                IExpr.InlineFunctionExpr e => new InlineFunctionNode(this, e),
                IExpr.DynamicCallExpr e => new DynamicCallNode(this, e),
                IExpr.SequenceExpr e => new SequenceNode(this, e),
                IExpr.BinaryExpr e => e.Op == BinaryOp.And || e.Op == BinaryOp.Or ? new LogicalNode(this, e)
                                                                                                                                                                                      : new BinaryNode(this, e),
                IExpr.UnaryExpr e => new UnaryNode(this, e),
                IExpr.ComparisonExpr e => new ComparisonNode(this, e),
                IExpr.SetExpr e => new SetNode(this, e),
                IExpr.RangeExpr e => new RangeNode(this, e),
                IExpr.StringConcatExpr e => new StringConcatNode(this, e),
                IExpr.IfExpr e => new IfNode(this, e),
                IExpr.ForExpr e => new ForNode(this, e),
                IExpr.LetExpr e => new LetNode(this, e),
                IExpr.QuantifiedExpr e => new QuantifiedNode(this, e),
                IExpr.SimpleMapExpr e => new SimpleMapNode(this, e),
                IExpr.PathExpr e => new PathNode(this, e),
                IExpr.FilterExpr e => new FilterNode(this, e),
                IExpr.InstanceOfExpr e => new InstanceOfNode(this, e),
                IExpr.TreatExpr e => new TreatNode(this, e),
                IExpr.CastExpr e => new CastNode(this, e),
                IExpr.MapConstructorExpr e => new MapConstructorNode(this, e),
                IExpr.ArrayConstructorExpr e => new ArrayConstructorNode(this, e),
                IExpr.LookupExpr e => new LookupNode(this, e),
                _ => throw new InvalidOperationException("Unknown expression " + expr.GetType().Name),
            };
        }
    }

    /// <summary>
    /// Compile with the recursion of the expression nesting; a nesting the stack of the calling thread
    /// cannot take is compiled again on a large stack, as the parser does.
    /// </summary>
    private static AbstractCompiledExpr CompileImpl(StaticContext? @static, IExpr expr)
    {
        // A nesting the parser took (on its large stack, if needed) is compiled the same way
        return Parser.XPathParserImpl.RunWithStackGuard(
            () =>
            {
                // A new compiler per attempt: a failed attempt leaves its scopes behind
                var compiler = new ExprCompiler(@static);
                var ret = compiler.Compile(expr);
                var layout = compiler.RootLayout;
                // Only an expression that binds variables itself needs a frame per evaluation
                return layout != null && layout.Size > 0 ? new LocalFrameNode(ret, layout) : ret;
            },
            () => new XPathException("XPDY0130", "The expression is nested too deeply"));
    }

    /// <summary>
    /// Compile an expression into a tree of evaluation nodes, one per expression node. The result
    /// keeps no state of a run: compile once and evaluate as often as needed, also concurrently.
    /// The variables the expression binds itself (<c>for</c>, <c>let</c>, quantifiers,
    /// inline function parameters) are read by slot from a frame created per evaluation (inline
    /// function bodies: per call); other variable references are looked up by name.
    /// </summary>
    public static AbstractCompiledExpr Compile(IExpr expr)
    {
        return CompileImpl(null, expr);
    }

    /// <summary>
    /// Compile an expression as <c>Compile</c> does, reading the variables that the static
    /// context declares with a slot (<c>StaticContext.DeclareFrameVariable</c>) from
    /// the VariableFrame of the dynamic context, unless the expression binds the name itself.
    /// The static context must be the one the expression was parsed with.
    /// </summary>
    public static AbstractCompiledExpr Compile(IExpr expr, StaticContext @static)
    {
        return CompileImpl(@static, expr);
    }

    /// <summary>Evaluate a compiled expression in a dynamic context.</summary>
    public static XdmSequence Evaluate(AbstractCompiledExpr expr, DynamicContext ctx)
    {
        try
        {
            return expr.Evaluate(ctx);
        }
        catch (InsufficientExecutionStackException ex)
        {
            throw new XPathException("XPDY0130", "The evaluation is nested too deeply", ex);
        }
    }

    /// <summary>
    /// The effective boolean value of an expression (XPath 3.1 section 2.4.3), for hosts that need
    /// one (<c>xsl:if</c>, <c>xsl:when</c>, assertions). Paths and filter expressions stop
    /// at the first decisive item (section 2.3.4), so a dynamic error in a part that does not change
    /// the result is not raised; other expressions are evaluated completely.
    /// </summary>
    public static bool EvaluateEffectiveBooleanValue(AbstractCompiledExpr expr, DynamicContext ctx)
    {
        try
        {
            return expr.GetEbv(ctx);
        }
        catch (InsufficientExecutionStackException ex)
        {
            throw new XPathException("XPDY0130", "The evaluation is nested too deeply", ex);
        }
    }

    /// <summary>
    /// Compile and evaluate an expression once. Callers that evaluate an expression more than once
    /// compile it with <c>Compile</c> and use
    /// DynamicContext).
    /// </summary>
    public static XdmSequence Evaluate(IExpr expr, DynamicContext ctx)
    {
        return Evaluate(Compile(expr), ctx);
    }

    /// <summary>
    /// Compile an expression and take its effective boolean value once (see
    /// DynamicContext)).
    /// </summary>
    public static bool EvaluateEffectiveBooleanValue(IExpr expr, DynamicContext ctx)
    {
        return EvaluateEffectiveBooleanValue(Compile(expr), ctx);
    }

    /// <summary>Get the arity of an item when it is used as a function.</summary>
    public static int GetFunctionArity(IXdmItem item)
    {
        if (item is IXdmFunction func)
            return func.Arity;
        if (item is XdmMap || item is XdmArray)
            return 1;
        return -1;
    }

    /// <summary>Get an item as a function item.</summary>
    public static IXdmFunction AsFunction(IXdmItem item)
    {
        if (item is IXdmFunction func)
            return func;
        if (item is XdmMap || item is XdmArray)
            return new MapArrayFunctionItem(item);
        throw XPathException.Type("The item is not a function");
    }

    /// <summary>
    /// Call a function item dynamically: check the arity, apply the function conversion rules to the
    /// arguments, invoke the function within
    /// DynamicContext.enterCall()/DynamicContext.leaveCall(), and convert the result
    /// to the declared return type. Maps and arrays are functions of arity one. This is the entry
    /// point for higher-order functions in other packages.
    /// </summary>
    public static XdmSequence CallFunction(DynamicContext ctx, IXdmItem funcItem, List<XdmSequence> args)
    {
        var arity = GetFunctionArity(funcItem);
        if (arity < 0)
            throw XPathException.Type("The item is not a function");
        if (args.Count != arity)
            throw XPathException.Type("A function of arity " + arity + " is called with " + args.Count + " arguments");

        if (funcItem is XdmMap map)
        {
            var key = SequenceTypeMatcher.Convert(args[0], SequenceTypeMatcher.AnyAtomicOne, ctx, "XPTY0004");
            var ret = map.Get((XdmAtomic)key[0]);
            return ret == null ? XdmSequence.Empty : ret;
        }
        if (funcItem is XdmArray array)
        {
            var index = SequenceTypeMatcher.Convert(args[0], SequenceTypeMatcher.IntegerOne, ctx, "XPTY0004");
            return GetArrayMember(array, (XdmAtomic)index[0], ctx);
        }

        var func = (IXdmFunction)funcItem;
        var paramTypes = func.ParamTypes;
        var converted = new List<XdmSequence>(arity);
        for (var i = 0; i < arity; ++i)
            converted.Add(XPathOperators.ConvertArgument(args[i], paramTypes[i], ctx, func.Name, i));
        ctx.CheckInterrupt();
        XdmSequence result;
        ctx.EnterCall();
        try
        {
            result = func.Call(ctx, converted);
        }
        finally
        {
            ctx.LeaveCall();
        }
        if (func is AbstractFunctionItem own && own.IsResultTrusted)
            return result;
        return SequenceTypeMatcher.Convert(result, func.ReturnType, ctx, "XPTY0004");
    }
}
