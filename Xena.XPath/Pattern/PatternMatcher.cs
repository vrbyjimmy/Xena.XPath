// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using System.Runtime.CompilerServices;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Ast.IExpr;

namespace Xena.XPath.Pattern;

/// <summary>
/// Matches one item against a parsed pattern (XSLT 3.0 section 5.5.3). One
/// instance serves one match call. Selection patterns are matched right to
/// left: starting at the candidate node, each step determines the context
/// nodes from which it could have selected the node, up to the anchor nodes
/// of the path. A node matches if some anchor exists in the tree of the node
/// (the <c>root(.)//</c> of the formal definition). The first step of a
/// relative path uses the child-or-top, attribute-or-top and namespace-or-top
/// axes and takes a document-node() test without explicit axis on the self
/// axis. Intersections and differences work on the anchor sets, so
/// <c>descendant::a except child::a</c> means what the formal
/// definition says.
/// <para/>
/// One deliberate reading of the formal definition: the child axis of a step
/// still selects the children of a parentless element. Taken literally,
/// child-or-top would select only the parentless element itself, and a pattern
/// like <c>item</c> would not match the children of a parentless
/// element (a common case for temporary trees).
/// </summary>
sealed class PatternMatcher
{
    /// <summary>How the anchors of a path are accepted.</summary>
    private enum PathMode
    {
        /// <summary>A relative path: every node of the tree that is the root or not an attribute or namespace node.</summary>
        Relative,
        /// <summary>An absolute path: only the root, and only if it is a document node.</summary>
        Absolute,
        /// <summary>A rooted path: the nodes the leading variable or function call returns.</summary>
        Rooted
    }

    private readonly DynamicContext ctx;
    private readonly IXdmNode candidate;
    private readonly HashSet<IExpr> positionalPredicates;
    private Dictionary<IExpr, AbstractCompiledExpr> compiled;
    private readonly StaticContext? staticCtx;

    internal PatternMatcher(DynamicContext ctx, IXdmNode candidate, HashSet<IExpr> positionalPredicates, Dictionary<IExpr, AbstractCompiledExpr> compiled, StaticContext? staticCtx)
    {
        this.staticCtx = staticCtx;
        this.ctx = ctx;
        this.candidate = candidate;
        this.positionalPredicates = positionalPredicates;
        this.compiled = compiled;
    }

    /// <summary>
    /// Evaluate an expression of the pattern through its compiled form from the
    /// pattern, or compiled now if the pattern has none (a filter expression
    /// created while matching).
    /// </summary>
    private XdmSequence EvaluateImpl(IExpr expr, DynamicContext ctx)
    {
        var compiled = this.compiled.GetValueOrDefault(expr);
        return XPathEvaluator.Evaluate(compiled != null ? compiled : Compile(expr, this.staticCtx), ctx);
    }

    /// <summary>
    /// Compile an expression of a pattern, reading the variables its static
    /// context binds by slot from the frame.
    /// </summary>
    internal static AbstractCompiledExpr Compile(IExpr expr, StaticContext? staticCtx)
    {
        return staticCtx == null ? XPathEvaluator.Compile(expr) : XPathEvaluator.Compile(expr, staticCtx);
    }

    private static bool IsEligibleAnchor(IXdmNode node)
    {
        if (node.Parent == null)
            return true;
        var kind = node.Kind;
        return kind != XdmNodeKind.Attribute && kind != XdmNodeKind.Namespace;
    }

    private bool IsNonEmpty(AnchorSet set)
    {
        if (!set.IsComplement)
            return set.Nodes.Count != 0;
        var excluded = set.Nodes;
        var root = this.candidate.Root;
        if (!excluded.Contains(root))
            return true;
        Deque<IXdmNode> stack = new();
        stack.Push(root);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            if (!excluded.Contains(cur))
                return true;
            for (var i = cur.ChildCount - 1; i >= 0; --i)
                stack.Push(cur.GetChildAtIndex(i));
        }
        return false;
    }

    private static bool ContainsImpl(XdmSequence seq, IXdmNode node)
    {
        foreach (var item in seq)
            if (item == node)
                return true;
        return false;
    }

    /// <summary>
    /// The numeric predicate rule of XPath 3.1 section 3.3.2: the item is kept if
    /// the number equals its position. An integer is compared exactly (a value
    /// outside the int range never matches), a decimal by value, any other
    /// numeric type as double (NaN never matches).
    /// </summary>
    private static bool IsPosition(XdmAtomic value, int position)
    {
        var payload = value.Value;
        if (payload is BigInteger bigInt)
            return bigInt.GetBitLength() < 32 && bigInt.IntValue() == position;
        if (payload is BigDecimal bigDec)
            return bigDec.CompareTo(BigDecimal.ValueOf(position)) == 0;
        return value.GetAsDouble() == position;
    }


    private static XdmAtomic? GetNumericSingleton(XdmSequence value)
    {
        if (value.IsSingleton && value[0] is XdmAtomic atomic && atomic.IsNumeric)
            return atomic;
        return null;
    }

    private static bool IsKept(XdmSequence value, int position)
    {
        var num = GetNumericSingleton(value);
        if (num != null)
            return IsPosition(num, position);
        return Atomizer.GetEffectiveBooleanValue(value);
    }

    /// <summary>
    /// Check the predicates of an axis step: would the step, evaluated from the
    /// context node, keep the node?
    /// </summary>
    private bool PredicatesMatch(StepExpr step, Axis axis, IXdmNode context, bool top, IXdmNode node)
    {
        var preds = step.Predicates;
        if (preds.Count == 0)
            return true;
        // Fast path: predicates that do not depend on the position and do not
        // return a number only need the node itself
        var needPositions = false;
        foreach (var pred in preds)
        {
            if (this.positionalPredicates.Contains(pred))
            {
                needPositions = true;
                break;
            }
            var value = EvaluateImpl(pred, this.ctx.WithFocus(node, 1, 1));
            if (GetNumericSingleton(value) != null)
            {
                needPositions = true;
                break;
            }
            if (!Atomizer.GetEffectiveBooleanValue(value))
                return false;
        }
        if (!needPositions)
            return true;

        // The candidate list: the nodes of the axis passing the node test
        List<IXdmNode> cands = new();
        if (top)
            cands.Add(node);
        else
        {
            var test = step.Test;
            var principal = AxisNavigator.GetPrincipalNodeKind(axis);
            AxisNavigator.Collect(axis, context, x => NodeTestMatcher.Matches(test!, x, principal), cands);
        }
        if (preds.Count == 1)
        {
            var pos = cands.IndexOf(node) + 1;
            if (pos == 0)
                return false;
            var value = EvaluateImpl(preds[0], this.ctx.WithFocus(node, pos, cands.Count));
            return IsKept(value, pos);
        }
        // Several predicates: filter the whole list predicate by predicate
        var cur = cands;
        foreach (var pred in preds)
        {
            List<IXdmNode> kept = new();
            var size = cur.Count;
            for (var i = 0; i < size; ++i)
            {
                this.ctx.CheckInterrupt();
                var item = cur[i];
                var value = EvaluateImpl(pred, this.ctx.WithFocus(item, i + 1, size));
                if (IsKept(value, i + 1))
                    kept.Add(item);
            }
            cur = kept;
            if (!cur.Contains(node))
                return false;
        }
        return true;
    }

    /// <summary>
    /// The context nodes from which a postfix (parenthesised) step selects the
    /// node.
    /// </summary>
    private AnchorSet GetPostfixContexts(StepExpr step, IXdmNode node)
    {
        var inner = step.Postfix;
        var innerAnchors = GetAnchors(inner!, node);
        if (step.Predicates.Count == 0 || innerAnchors.IsDefinitelyEmpty)
            return innerAnchors;
        // The predicates apply to the result of the parenthesised pattern
        IExpr filtered = new IExpr.FilterExpr(inner!, step.Predicates);
        if (innerAnchors.IsComplement)
        {
            // Independent of the context node
            return ContainsImpl(EvaluateImpl(filtered, this.ctx.WithFocus(node, 1, 1)), node) ? innerAnchors
                : AnchorSet.CreateEmpty();
        }
        var ret = AnchorSet.CreateEmpty();
        foreach (var context in innerAnchors.Nodes)
            if (ContainsImpl(EvaluateImpl(filtered, this.ctx.WithFocus(context, 1, 1)), node))
                ret.Add(context);
        return ret;
    }

    /// <summary>
    /// The effective axis of a non-parenthesised step: the self axis for a <c>document-node()</c> test without
    /// explicit axis in the first step of a relative path, else the axis of the step.
    /// </summary>
    private static Axis GetEffectiveAxis(StepExpr step, bool firstRelative)
    {
        if (firstRelative && !step.AxisExplicit && step.Test!.Kind == NodeTestKind.Document)
            return Axis.Self;
        return step.Axis!.Value;
    }

    /// <summary>
    /// The test of an effective axis and node test on the node alone, before the context nodes are looked at: the node
    /// kinds the axis can select (no attribute or namespace node on the child or descendant axis, no document node on
    /// the child axis, no parentless node on the descendant axis, only attributes on the attribute axis and only
    /// namespace nodes on the namespace axis) and the node test with the principal node kind of the axis.
    /// </summary>
    private static bool CanAxisSelect(Axis axis, NodeTest test, XdmNodeKind principalKind, IXdmNode node)
    {
        // Optimisation: the kind of the common nodes by a type check instead of getKind (), an interface method over all
        // node classes (megamorphic); this test runs for every step of every pattern a node is matched against
        var kind = NodeTestMatcher.GetKind(node);
        var attrOrNs = kind == XdmNodeKind.Attribute || kind == XdmNodeKind.Namespace;
        switch (axis)
        {
            case Axis.Attribute:
                if (kind != XdmNodeKind.Attribute)
                    return false;
                break;
            case Axis.Namespace:
                if (kind != XdmNodeKind.Namespace)
                    return false;
                break;
            case Axis.Child:
                if (attrOrNs || kind == XdmNodeKind.Document)
                    return false;
                break;
            case Axis.Descendant:
                if (attrOrNs || node.Parent == null)
                    return false;
                break;
            default:
                break;
        }
        return NodeTestMatcher.Matches(test, node, principalKind);
    }

    /// <summary>
    /// The node kinds that IXdmNode) can accept for an effective
    /// axis and a node test: the kinds of its axis condition intersected with those of the node test, without names,
    /// parents and types, so that the set contains the kind of every node the step can select. Keep it in line with
    /// <c>CanAxisSelect</c> and ENodeKind).
    /// </summary>
    internal static HashSet<XdmNodeKind> GetSelectableKinds(Axis axis, NodeTest test, XdmNodeKind principalKind)
    {
        HashSet<XdmNodeKind> ret = axis switch
        {
            Axis.Attribute => [XdmNodeKind.Attribute],
            Axis.Namespace => [XdmNodeKind.Namespace],
            Axis.Child => [XdmNodeKind.Element, XdmNodeKind.Text, XdmNodeKind.Comment, XdmNodeKind.ProcessingInstruction],
            Axis.Descendant => [.. Enum.GetValues<XdmNodeKind>().Where(k => k != XdmNodeKind.Attribute && k != XdmNodeKind.Namespace)],
            _ => [.. Enum.GetValues<XdmNodeKind>()],
        };
        HashSet<XdmNodeKind> testKinds = (test.Kind) switch
        {
            NodeTestKind.Name => [principalKind],
            NodeTestKind.Text => [XdmNodeKind.Text],
            NodeTestKind.Comment => [XdmNodeKind.Comment],
            NodeTestKind.ProcessingInstruction => [XdmNodeKind.ProcessingInstruction],
            NodeTestKind.Element => [XdmNodeKind.Element],
            NodeTestKind.Attribute => [XdmNodeKind.Attribute],
            NodeTestKind.Document => [XdmNodeKind.Document],
            NodeTestKind.NamespaceNode => [XdmNodeKind.Namespace],
            // node() and the schema tests decide nothing here
            NodeTestKind.AnyNode or NodeTestKind.SchemaElement or NodeTestKind.SchemaAttribute => [.. Enum.GetValues<XdmNodeKind>()],
            _ => throw new InvalidOperationException(),
        };
        ret.IntersectWith(testKinds);
        return ret;
    }

    /// <summary>
    /// The precomputed node-only part of the last step of a path pattern (see
    /// <c>PatternMatcher.GetLastStep</c>): the effective axis, the node test and the principal node
    /// kind of the axis. Immutable, so a compiled pattern can share it between threads.
    /// </summary>
    internal sealed class LastStep
    {
        private readonly Axis axis;
        private readonly NodeTest test;
        private readonly XdmNodeKind principalKind;

        internal LastStep(Axis axis, NodeTest test)
        {
            this.axis = axis;
            this.test = test;
            this.principalKind = AxisNavigator.GetPrincipalNodeKind(axis);
        }

        internal bool CanSelect(IXdmNode node)
        {
            return CanAxisSelect(this.axis, this.test, this.principalKind, node);
        }


        internal HashSet<XdmNodeKind> SelectableKinds => PatternMatcher.GetSelectableKinds(this.axis, this.test, this.principalKind);
    }

    /// <summary>
    /// The test of a non-parenthesised step on the node alone, before the context nodes are looked
    /// at (see IXdmNode)).
    /// </summary>
    private static Axis? GetSelectingAxis(StepExpr step, bool firstRelative, IXdmNode node)
    {
        var axis = GetEffectiveAxis(step, firstRelative);
        if (!CanAxisSelect(axis, step.Test!, AxisNavigator.GetPrincipalNodeKind(axis), node))
            return null;
        return axis;
    }

    /// <summary>
    /// The node-only part of the test of IXdmNode), computed once for a
    /// path.
    /// </summary>
    internal static LastStep? GetLastStep(IExpr.PathExpr path)
    {
        var steps = path.Steps;
        var last = steps.Count - 1;
        if (last < 0)
            return null;
        var step = steps[last];
        if (step.Postfix != null)
            return null;
        var firstRelative = last == 0 && path.Start == null && !path.Absolute;
        return new LastStep(GetEffectiveAxis(step, firstRelative), step.Test!);
    }

    /// <summary>
    /// A test of a path pattern on the node alone, without allocating a search: can the last step
    /// of the path select the node at all (see
    /// IXdmNode))? <c>false</c> means that the
    /// path cannot match the node; then the search of IXdmNode)
    /// would reject it at its first step without evaluating anything. A path without steps or
    /// ending in a parenthesised step is not decided here (<c>true</c>).
    /// </summary>
    internal static bool CanLastStepSelect(IExpr.PathExpr path, IXdmNode node)
    {
        var steps = path.Steps;
        var last = steps.Count - 1;
        if (last < 0)
            return true;
        var step = steps[last];
        if (step.Postfix != null)
            return true;
        var firstRelative = last == 0 && path.Start == null && !path.Absolute;
        return GetSelectingAxis(step, firstRelative, node) != null;
    }

    private static bool IsPositionFunction(XdmQName name)
    {
        return ExprWalker.IsPositionOrLast(name) ||
            (XdmConstants.NsFn.Equals(name.NamespaceUri) && name.LocalName.Equals("function-lookup"));
    }

    /// <summary>The outcome of DynamicContext).</summary>
    internal enum DirectMatch
    {
        /// <summary>The path matches the node.</summary>
        Match,
        /// <summary>The path does not match the node.</summary>
        NoMatch,
        /// <summary>A predicate returned a number: the general search must decide.</summary>
        Undecided
    }

    /// <summary>
    /// A path pattern matched bottom-up without a search (see <c>PatternMatcher.GetDirectPath</c>):
    /// every step is a <c>child</c> or <c>attribute</c> step, so each step has exactly one candidate
    /// context node, the parent of the node it must have selected (or, for the first step of a relative path, a
    /// parentless node itself: child-or-top, attribute-or-top). Immutable, so a compiled pattern can share it between
    /// threads.
    /// </summary>
    internal sealed class DirectPath
    {
        private readonly bool absolute;
        private readonly List<StepExpr> steps;
        private readonly XdmNodeKind[] principalKinds;
        private readonly bool hasPredicates;
        // The compiled predicates per step
        private readonly AbstractCompiledExpr[][] predicates;
        // Per step and predicate: true if it can only be a boolean or nodes (ExprWalker.isFocusFreeBoolean)
        private readonly bool[][] neverNumeric;

        internal DirectPath(bool absolute, List<StepExpr> steps, StaticContext? staticCtx)
        {
            this.absolute = absolute;
            this.steps = steps;
            this.principalKinds = new XdmNodeKind[steps.Count];
            this.predicates = new AbstractCompiledExpr[steps.Count][];
            this.neverNumeric = new bool[steps.Count][];
            var hasPredicates = false;
            for (var i = 0; i < this.principalKinds.Length; ++i)
            {
                this.principalKinds[i] = AxisNavigator.GetPrincipalNodeKind(steps[i].Axis!.Value);
                var preds = steps[i].Predicates;
                if (preds.Count != 0)
                    hasPredicates = true;
                this.predicates[i] = new AbstractCompiledExpr[preds.Count];
                this.neverNumeric[i] = new bool[preds.Count];
                for (var j = 0; j < preds.Count; ++j)
                {
                    this.predicates[i][j] = Compile(preds[j], staticCtx);
                    this.neverNumeric[i][j] = ExprWalker.IsFocusFreeBoolean(preds[j]);
                }
            }
            this.hasPredicates = hasPredicates;
        }

        internal bool HasPredicates => this.hasPredicates;

        /// <summary>
        /// Match the node as the search of IXdmNode) would: from the
        /// last step to the first, test the node kind and node test of the step, take the parent as context node,
        /// evaluate the predicates with the node as context item at position 1 of 1, and go on with the parent. An
        /// absolute path then requires a parentless document node; for a relative path every context node of the first
        /// step is an eligible anchor (an element or document node with a child, or a parentless node).
        /// </summary>
        internal DirectMatch Match(IXdmNode node, DynamicContext ctx, bool lastStepTested)
        {
            if (this.steps.Count == 0)
            {
                // The pattern "/": the cancellation check of the search, which accepts a parentless
                // document node
                ctx.CheckInterrupt();
                return node.Parent == null && node.IsDocument ? DirectMatch.Match : DirectMatch.NoMatch;
            }
            var cur = node;
            for (var i = this.steps.Count - 1; i >= 0; --i)
            {
                ctx.CheckInterrupt();
                var step = this.steps[i];
                // Optimisation: the last step was tested on the candidate by the caller's pre-test
                if ((!lastStepTested || i < this.steps.Count - 1) &&
                    !CanAxisSelect(step.Axis!.Value, step.Test!, this.principalKinds[i], cur))
                    return DirectMatch.NoMatch;
                var context = cur.Parent;
                if (context == null)
                {
                    // Only the first step of a relative path selects a parentless node (child-or-top, attribute-or-top)
                    if (i > 0 || this.absolute)
                        return DirectMatch.NoMatch;
                    context = cur;
                }
                // Position 1 of 1 is enough: no predicate reads the position, and a number (which would be
                // read as a position) hands the path back to the search
                var preds = this.predicates[i];
                if (preds.Length > 0)
                {
                    // Optimisation: one context with the node as focus for all predicates of the step
                    var focusCtx = ctx.WithFocus(cur, 1, 1);
                    for (var j = 0; j < preds.Length; ++j)
                    {
                        if (this.neverNumeric[i][j])
                        {
                            // Optimisation: a predicate that cannot be a number ([b], [@x = '1']) is decided by its
                            // effective boolean value, which stops at the first node instead of building the sequence
                            if (!XPathEvaluator.EvaluateEffectiveBooleanValue(preds[j], focusCtx))
                                return DirectMatch.NoMatch;
                            continue;
                        }
                        var value = XPathEvaluator.Evaluate(preds[j], focusCtx);
                        if (GetNumericSingleton(value) != null)
                            return DirectMatch.Undecided;
                        if (!Atomizer.GetEffectiveBooleanValue(value))
                            return DirectMatch.NoMatch;
                    }
                }
                cur = context;
            }
            if (this.absolute && (cur.Parent != null || !cur.IsDocument))
                return DirectMatch.NoMatch;
            return DirectMatch.Match;
        }
    }

    /// <summary>
    /// The direct matcher of a path pattern, computed once for a path: only for a path without a leading variable or
    /// function call, with at least one step (or the absolute path without steps, the pattern <c>/</c>), whose
    /// steps are all axis steps on the effective <c>child</c> or <c>attribute</c> axis and whose predicates
    /// call neither <c>fn:position</c>, <c>fn:last</c> nor <c>fn:function-lookup</c>.
    /// </summary>
    internal static DirectPath? GetDirectPath(IExpr.PathExpr path, StaticContext? staticCtx)
    {
        var steps = path.Steps;
        if (path.Start != null)
            return null;
        // Optimisation: the pattern "/" is tested against every node a mode with it sees (the main
        // template of a Schematron XSLT in the walk of the built-in rules), so it gets a direct matcher
        // too, which only checks for a parentless document node, as the search does
        if (steps.Count == 0 && !path.Absolute)
            return null;
        for (var i = 0; i < steps.Count; ++i)
        {
            var step = steps[i];
            if (step.Postfix != null)
                return null;
            var axis = GetEffectiveAxis(step, i == 0 && !path.Absolute);
            if (axis != Axis.Child && axis != Axis.Attribute)
                return null;
            foreach (var pred in step.Predicates)
                if (ExprWalker.ContainsFunction(pred, PatternMatcher.IsPositionFunction))
                    return null;
        }
        return new DirectPath(path.Absolute, steps, staticCtx);
    }

    /// <summary>
    /// The predicates of the last step of a path pattern that needs the general search, tested on the
    /// candidate before a search is allocated (see StaticContext)). The search evaluates them first too, for the node with its parent as context node; since they
    /// read no position, a value that is no number does not depend on it. Immutable, so a compiled pattern can share it
    /// between threads.
    /// </summary>
    internal sealed class LastStepPredicates
    {
        private readonly AbstractCompiledExpr[] predicates;
        // Per predicate: true if it can only be a boolean or nodes (ExprWalker.isFocusFreeBoolean)
        private readonly bool[] neverNumeric;

        internal LastStepPredicates(List<IExpr> predicates, StaticContext? staticCtx)
        {
            this.predicates = new AbstractCompiledExpr[predicates.Count];
            this.neverNumeric = new bool[this.predicates.Length];
            for (var i = 0; i < this.predicates.Length; ++i)
            {
                this.predicates[i] = Compile(predicates[i], staticCtx);
                this.neverNumeric[i] = ExprWalker.IsFocusFreeBoolean(predicates[i]);
            }
        }

        /// <summary>
        /// Test the predicates on a node with a parent, as the direct matcher does: with the node as context item at
        /// position 1 of 1.
        /// </summary>
        internal DirectMatch Test(DynamicContext focusCtx)
        {
            for (var i = 0; i < this.predicates.Length; ++i)
            {
                var pred = this.predicates[i];
                if (this.neverNumeric[i])
                {
                    // Optimisation: a predicate that cannot be a number ([b], [@x = '1']) is decided by its
                    // effective boolean value, which stops at the first node instead of building the sequence
                    if (!XPathEvaluator.EvaluateEffectiveBooleanValue(pred, focusCtx))
                        return DirectMatch.NoMatch;
                    continue;
                }
                var value = XPathEvaluator.Evaluate(pred, focusCtx);
                if (GetNumericSingleton(value) != null)
                    return DirectMatch.Undecided;
                if (!Atomizer.GetEffectiveBooleanValue(value))
                    return DirectMatch.NoMatch;
            }
            return DirectMatch.Match;
        }
    }

    /// <summary>
    /// The pre-test of the last step of a path pattern, computed once for a path: only for a path with at least two steps
    /// (so the last one is not the first step of a relative path) whose last step is an axis step on the
    /// <c>child</c> or <c>attribute</c> axis with predicates that call neither <c>fn:position</c>,
    /// <c>fn:last</c> nor <c>fn:function-lookup</c>.
    /// </summary>
    internal static LastStepPredicates? GetLastStepPredicates(IExpr.PathExpr path, StaticContext? staticCtx)
    {
        var steps = path.Steps;
        if (steps.Count < 2)
            return null;
        var last = steps[^1];
        if (last.Postfix != null ||
            last.Predicates.Count == 0 ||
            (last.Axis != Axis.Child && last.Axis != Axis.Attribute))
            return null;
        foreach (var pred in last.Predicates)
            if (ExprWalker.ContainsFunction(pred, PatternMatcher.IsPositionFunction))
                return null;
        return new LastStepPredicates(last.Predicates, staticCtx);
    }

    /// <summary>The search of one path for one candidate.</summary>
    private sealed class PathSearch
    {
        private readonly PatternMatcher outer;
        private readonly IExpr.PathExpr path;
        private readonly PathMode mode;
        private readonly bool firstOnly;
        private readonly AnchorSet result = AnchorSet.CreateEmpty();
        private AnchorSet? mergedResult;
        private HashSet<IXdmNode>? startNodes;
        private bool found;
        /// <summary>
        /// Per step the nodes already searched, so that paths with several
        /// descendant steps do not explore the same (step, node) pair twice;
        /// <c>null</c> if the path cannot reach a pair twice.
        /// </summary>
        private readonly List<HashSet<IXdmNode>>? visited;

        /// <summary>
        /// Prepare the search: the path mode follows from the path (a leading
        /// variable or function call is ROOTED, a leading <c>/</c>
        /// ABSOLUTE, otherwise RELATIVE). Only a path with more than one
        /// branching step (a descendant or descendant-or-self axis, or a
        /// parenthesised step) remembers the visited (step, node) pairs, since
        /// only then can the search reach a pair twice.
        /// </summary>
        internal PathSearch(PatternMatcher outer, IExpr.PathExpr path, bool firstOnly)
        {
            this.outer = outer;
            this.path = path;
            this.mode = path.Start != null ? PathMode.Rooted : path.Absolute ? PathMode.Absolute : PathMode.Relative;
            this.firstOnly = firstOnly;
            var branching = 0;
            foreach (var step in path.Steps)
                if (step.Postfix != null ||
                    step.Axis == Axis.Descendant ||
                    step.Axis == Axis.DescendantOrSelf)
                    branching++;
            if (branching > 1)
            {
                this.visited = new();
                for (var i = 0; i < path.Steps.Count; ++i)
                    this.visited.Add(new());
            }
            else
                this.visited = null;
        }

        private bool IsDone()
        {
            return this.firstOnly && this.found;
        }


        private HashSet<IXdmNode> GetStartNodes()
        {
            var ret = this.startNodes;
            if (ret == null)
            {
                ret = new();
                foreach (var item in this.outer.EvaluateImpl(this.path.Start!, this.outer.ctx.WithFocus(this.outer.candidate, 1, 1)))
                    if (item is IXdmNode node)
                        ret.Add(node);
                this.startNodes = ret;
            }
            return ret;
        }

        /// <summary>The node is a context node of the first step.</summary>
        private void Accept(IXdmNode node)
        {
            switch (this.mode)
            {
                case PathMode.Relative:
                    if (IsEligibleAnchor(node))
                    {
                        this.result.Add(node);
                        this.found = true;
                    }
                    break;
                case PathMode.Absolute:
                    if (node.Parent == null && node.IsDocument)
                        this.found = true;
                    break;
                case PathMode.Rooted:
                    if (GetStartNodes().Contains(node))
                        this.found = true;
                    break;
            }
        }

        /// <summary>Every node except the given ones is a context node of the first step.</summary>
        private void AcceptAllExcept(HashSet<IXdmNode> excluded)
        {
            switch (this.mode)
            {
                case PathMode.Relative:
                    {
                        var co = AnchorSet.CreateComplementOf(excluded);
                        if (this.outer.IsNonEmpty(co))
                        {
                            this.found = true;
                            this.mergedResult = this.mergedResult == null ? co : this.mergedResult.GetUnion(co);
                        }
                        break;
                    }
                case PathMode.Absolute:
                    {
                        var root = this.outer.candidate.Root;
                        if (root.IsDocument && !excluded.Contains(root))
                            this.found = true;
                        break;
                    }
                case PathMode.Rooted:
                    foreach (var node in GetStartNodes())
                        if (!excluded.Contains(node))
                        {
                            this.found = true;
                            break;
                        }
                    break;
            }
        }


        internal AnchorSet Result => this.mergedResult == null ? result : this.mergedResult.GetUnion(this.result);

        internal bool IsFound => this.found;

        /// <summary>
        /// Go on with the context node a step selected the node from: for the
        /// first step it is a candidate anchor (<c>Accept</c>),
        /// otherwise the previous step must have selected it.
        /// </summary>
        private void ContinueImpl(int step, IXdmNode context)
        {
            if (step == 0)
                Accept(context);
            else
                Search(step - 1, context);
        }

        /// <summary>
        /// A postfix step whose pattern does not depend on its context node: try
        /// every node of the tree as context node, except the given ones.
        /// </summary>
        private void SearchAllNodesExcept(int step, IXdmNode node, HashSet<IXdmNode> excluded)
        {
            Deque<IXdmNode> stack = new();
            stack.Push(node.Root);
            while (stack.Count != 0 && !IsDone())
            {
                this.outer.ctx.CheckInterrupt();
                var cur = stack.Pop();
                if (!excluded.Contains(cur))
                    Search(step, cur);
                if (cur.IsElement)
                {
                    foreach (var ns in cur.GetNamespaceNodes())
                        stack.Push(ns);
                    for (var i = cur.AttributeCount - 1; i >= 0; --i)
                        stack.Push(cur.GetAttributeAtIndex(i));
                }
                for (var i = cur.ChildCount - 1; i >= 0; --i)
                    stack.Push(cur.GetChildAtIndex(i));
            }
        }

        internal void Search(int stepIndex, IXdmNode node)
        {
            if (IsDone())
                return;
            this.outer.ctx.CheckInterrupt();
            var steps = this.path.Steps;
            if (stepIndex < 0)
            {
                // A rooted path without steps or the lone "/"
                Accept(node);
                return;
            }
            // The outcome only depends on the pair, and the search state only grows
            if (this.visited != null && !this.visited[stepIndex].Add(node))
                return;
            var step = steps[stepIndex];
            var firstRelative = stepIndex == 0 && this.mode == PathMode.Relative;
            if (step.Postfix != null)
            {
                var contexts = this.outer.GetPostfixContexts(step, node);
                if (contexts.IsComplement)
                {
                    if (stepIndex == 0)
                        AcceptAllExcept(contexts.Nodes);
                    else
                        SearchAllNodesExcept(stepIndex - 1, node, contexts.Nodes);
                }
                else
                    foreach (var context in new List<IXdmNode>(contexts.Nodes))
                    {
                        if (IsDone())
                            return;
                        ContinueImpl(stepIndex, context);
                    }
                return;
            }

            var axis = GetSelectingAxis(step, firstRelative, node);
            if (axis == null)
                return;
            var kind = node.Kind;
            var attrOrNs = kind == XdmNodeKind.Attribute || kind == XdmNodeKind.Namespace;
            var parent = node.Parent;
            switch (axis)
            {
                case Axis.Child:
                case Axis.Attribute:
                case Axis.Namespace:
                    if (parent != null)
                    {
                        if (this.outer.PredicatesMatch(step, axis.Value, parent, false, node))
                            ContinueImpl(stepIndex, parent);
                    }
                    else
                        if (firstRelative)
                        {
                            // child-or-top, attribute-or-top, namespace-or-top
                            if (this.outer.PredicatesMatch(step, axis.Value, node, true, node))
                                ContinueImpl(stepIndex, node);
                        }
                    break;
                case Axis.Self:
                    if (this.outer.PredicatesMatch(step, axis.Value, node, false, node))
                        ContinueImpl(stepIndex, node);
                    break;
                case Axis.DescendantOrSelf:
                    if (this.outer.PredicatesMatch(step, axis.Value, node, false, node))
                        ContinueImpl(stepIndex, node);
                    if (!attrOrNs)
                        for (var anc = parent; anc != null && !IsDone(); anc = anc.Parent)
                        {
                            this.outer.ctx.CheckInterrupt();
                            if (this.outer.PredicatesMatch(step, axis.Value, anc, false, node))
                                ContinueImpl(stepIndex, anc);
                        }
                    break;
                case Axis.Descendant:
                    for (var anc = parent; anc != null && !IsDone(); anc = anc.Parent)
                    {
                        this.outer.ctx.CheckInterrupt();
                        if (this.outer.PredicatesMatch(step, axis.Value, anc, false, node))
                            ContinueImpl(stepIndex, anc);
                    }
                    break;
                default:
                    // Other axes are rejected by the parser
                    break;
            }
        }

    }


    internal AnchorSet GetAnchors(IExpr pattern, IXdmNode node)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (pattern is IExpr.SetExpr set)
        {
            var left = GetAnchors(set.Left, node);
            var right = GetAnchors(set.Right, node);
            return (set.Op) switch
            {
                IExpr.SetExpr.SetOp.Union => left.GetUnion(right),
                IExpr.SetExpr.SetOp.Intersect => left.GetIntersection(right),
                SetExpr.SetOp.Except => left.GetDifference(right),
                _ => throw new InvalidOperationException(),
            };
        }
        if (pattern is IExpr.PathExpr path)
        {
            if (path.Start != null || path.Absolute)
                return MatchesPath(path, node) ? AnchorSet.CreateAll() : AnchorSet.CreateEmpty();
            var search = new PathSearch(this, path, false);
            search.Search(path.Steps.Count - 1, node);
            return search.Result;
        }
        throw new InvalidOperationException("Unexpected pattern node " + pattern);
    }

    internal bool MatchesPath(IExpr.PathExpr path, IXdmNode node)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (!CanLastStepSelect(path, node))
        {
            // The search would reject the node at its first step
            this.ctx.CheckInterrupt();
            return false;
        }
        return SearchPath(path, node);
    }

    /// <summary>
    /// The search of IXdmNode) without its pre-test, for a caller that has already
    /// made it with the LastStep of the path.
    /// </summary>
    internal bool SearchPath(IExpr.PathExpr path, IXdmNode node)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        var search = new PathSearch(this, path, true);
        search.Search(path.Steps.Count - 1, node);
        return search.IsFound;
    }

    internal bool MatchesNode(IExpr pattern, IXdmNode node)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (pattern is IExpr.SetExpr set)
        {
            if (set.Op == IExpr.SetExpr.SetOp.Union)
                return MatchesNode(set.Left, node) || MatchesNode(set.Right, node);
            return IsNonEmpty(GetAnchors(pattern, node));
        }
        if (pattern is IExpr.PathExpr path)
            return MatchesPath(path, node);
        throw new InvalidOperationException("Unexpected pattern node " + pattern);
    }
}
