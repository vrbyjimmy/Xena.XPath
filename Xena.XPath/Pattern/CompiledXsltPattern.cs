// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Xdm;

namespace Xena.XPath.Pattern;

/// <summary>
/// The implementation of XsltPattern created by
/// XsltPatternParser. Immutable and thread-safe.
/// <para/>
/// Dynamic errors during matching make the item not match (XSLT 3.0 section
/// 5.5.4), except a circularity (XTDE0640), a limit violation (XPDY0130) and a
/// cancellation, which propagate.
/// </summary>
public sealed class CompiledXsltPattern : XsltPattern
{
    private readonly string source;
    private readonly IExpr expr;
    private readonly double defaultPriority;
    private readonly List<CompiledXsltPattern> alternatives;
    private readonly HashSet<IExpr> positionalPredicates;
    // The static context the pattern was parsed with, for its variables bound by
    // slot; null if unknown
    private readonly StaticContext? staticCtx;
    // The compiled expressions the matcher evaluates, by identity
    private Dictionary<IExpr, AbstractCompiledExpr> compiled;
    // The paths of a pattern that is a union of paths, for the quick test of
    // canMatch, with boolean predicates of parenthesised unions distributed
    // over their paths; null for any other pattern
    private readonly List<IExpr.PathExpr>? unionPaths;
    // Parallel to m_aUnionPaths: the precomputed last step of each path, null
    // for a path the pre-test does not decide
    private readonly PatternMatcher.LastStep?[]? lastSteps;
    // Parallel to m_aUnionPaths: the direct matcher of each path, null for a
    // path that needs the general search
    private readonly PatternMatcher.DirectPath?[]? directPaths;
    // Parallel to m_aUnionPaths: the pre-test of the last step of a path without a direct matcher,
    // null if it has none
    private readonly PatternMatcher.LastStepPredicates?[]? lastStepPredicates;
    // See getFinalNames; null if not every path ends in an exact name test
    private readonly PatternFinalNames? finalNames;
    // See getNodeKinds; null if a path is not decided by its last step
    private readonly HashSet<XdmNodeKind>? nodeKinds;
    // See getParentNames; null if not every path names the parent of the node
    private readonly List<XdmQName>? parentNames;
    // See isMatchedByNodeKind
    private readonly bool matchedByNodeKind;

    /// <summary>
    /// Compile the expressions of a pattern that the matcher evaluates (the predicate pattern
    /// <c>.[...]</c>, the start expressions and the predicates of the steps of its paths), by
    /// identity. The pattern tree is walked iteratively through set operators and the postfix
    /// expressions of parenthesised steps.
    /// </summary>
    private static void CompileEvaluated(IExpr pattern, StaticContext? staticCtx, Dictionary<IExpr, AbstractCompiledExpr> @out)
    {
        List<IExpr> stack = [pattern];
        while (stack.Count != 0)
        {
            var cur = stack.RemoveLast();
            if (cur is IExpr.SetExpr set)
            {
                stack.Add(set.Left);
                stack.Add(set.Right);
            }
            else
                if (cur is IExpr.FilterExpr)
                    @out.ComputeIfAbsent(cur, x => PatternMatcher.Compile(x, staticCtx));
                else
                    if (cur is IExpr.PathExpr path)
                    {
                        if (path.Start != null)
                            @out.ComputeIfAbsent(path.Start, x => PatternMatcher.Compile(x, staticCtx));
                        foreach (var step in path.Steps)
                        {
                            if (step.Postfix != null)
                                stack.Add(step.Postfix);
                            foreach (var pred in step.Predicates)
                                @out.ComputeIfAbsent(pred, x => PatternMatcher.Compile(x, staticCtx));
                        }
                    }
        }
    }

    /// <summary>
    /// Create the pattern and collect, once, its positional predicates (see
    /// Set)) for the matcher.
    /// </summary>
    internal CompiledXsltPattern(string source, IExpr expr, double defaultPriority, List<CompiledXsltPattern> alternatives, StaticContext? staticCtx)
    {
        this.staticCtx = staticCtx;
        this.source = source;
        this.expr = expr;
        this.defaultPriority = defaultPriority;
        this.alternatives = alternatives;
        HashSet<IExpr> positional = new(ReferenceEqualityComparer.Instance);
        CollectPositionalPredicates(expr, positional);
        this.positionalPredicates = positional;
        // Optimisation: a parenthesised union with boolean predicates is matched as a union of its
        // paths, so that it gets final names (rule and key indexes) and direct matchers
        var distributed = GetUnionPaths(expr, true);
        this.unionPaths = distributed != null ? distributed : GetUnionPaths(expr, false);
        if (this.unionPaths == null)
        {
            this.lastSteps = null;
            this.directPaths = null;
            this.lastStepPredicates = null;
        }
        else
        {
            this.lastSteps = new PatternMatcher.LastStep?[this.unionPaths.Count];
            this.directPaths = new PatternMatcher.DirectPath?[this.unionPaths.Count];
            this.lastStepPredicates = new PatternMatcher.LastStepPredicates?[this.unionPaths.Count];
            for (var i = 0; i < this.lastSteps.Length; ++i)
            {
                this.lastSteps[i] = PatternMatcher.GetLastStep(this.unionPaths[i]);
                this.directPaths[i] = PatternMatcher.GetDirectPath(this.unionPaths[i], staticCtx);
                if (this.directPaths[i] == null)
                    this.lastStepPredicates[i] = PatternMatcher.GetLastStepPredicates(this.unionPaths[i], staticCtx);
            }
        }
        this.finalNames = this.unionPaths == null ? null : GetFinalNames(this.unionPaths);
        this.nodeKinds = this.unionPaths == null ? null : GetNodeKinds(this.unionPaths, this.lastSteps!);
        this.parentNames = this.unionPaths == null ? null : GetParentNames(this.unionPaths);
        this.matchedByNodeKind = this.unionPaths != null && this.nodeKinds != null && IsMatchedByNodeKindImpl(this.unionPaths, this.directPaths!);
        Dictionary<IExpr, AbstractCompiledExpr> compiled = new(ReferenceEqualityComparer.Instance);
        CompileEvaluated(expr, staticCtx, compiled);
        if (this.unionPaths != null)
            foreach (var path in this.unionPaths)
                CompileEvaluated(path, staticCtx, compiled);
        this.compiled = compiled;
    }

    /// <summary>
    /// A part of a pattern still to be split into union paths, with the predicates of the enclosing
    /// parenthesised unions that are distributed over its paths (in the order they apply).
    /// </summary>
    private sealed record PendingPart(IExpr Expr, List<IExpr> Predicates)
    { }

    private static bool IsDistributable(IExpr.PathExpr path)
    {
        if (path.Start != null || path.Absolute || path.Steps.Count != 1)
            return false;
        var step = path.Steps[0];
        if (step.Postfix == null)
            return false;
        foreach (var pred in step.Predicates)
            if (!ExprWalker.IsFocusFreeBoolean(pred))
                return false;
        return true;
    }

    private static IExpr.PathExpr? GetWithPredicates(IExpr.PathExpr path, List<IExpr> predicates)
    {
        if (predicates.Count == 0)
            return path;
        var steps = path.Steps;
        if (steps.Count == 0)
            return null;
        var last = steps[^1];
        if (last.Postfix != null)
            return null;
        List<IExpr> allPredicates = new(last.Predicates);
        allPredicates.AddRange(predicates);
        List<IExpr.StepExpr> newSteps = new(steps);
        newSteps[newSteps.Count - 1] = new IExpr.StepExpr(last.Axis, last.AxisExplicit, last.Test, allPredicates, null);
        return new IExpr.PathExpr(path.Start, path.Absolute, newSteps);
    }

    /// <summary>
    /// The alternatives of a pattern that consists only of path patterns joined by top-level or
    /// nested unions, walked iteratively from left to right.
    /// <para/>
    /// With distribution, a path that is a parenthesised union with predicates that are never read as
    /// a position (see <c>IsDistributable</c>) is opened:
    /// <c>(P1 | ... | Pn)[q1]...[qk]</c> becomes <c>P1[q1]...[qk] | ... |
    /// Pn[q1]...[qk]</c>, the predicates appended to the last step of each path. Both select the
    /// nodes that some <c>Pi</c> selects and for which every <c>qj</c> is true with the
    /// node as context item, since such a predicate has the same value at every position.
    /// </summary>
    private static List<IExpr.PathExpr>? GetUnionPaths(IExpr pattern, bool distribute)
    {
        List<IExpr.PathExpr> ret = new();
        List<PendingPart> stack = [new PendingPart(pattern, [])];
        while (stack.Count != 0)
        {
            var cur = stack.RemoveLast();
            if (cur.Expr is IExpr.SetExpr set && set.Op == IExpr.SetExpr.SetOp.Union)
            {
                stack.Add(new PendingPart(set.Right, cur.Predicates));
                stack.Add(new PendingPart(set.Left, cur.Predicates));
            }
            else
                if (cur.Expr is IExpr.PathExpr path)
                {
                    if (distribute && IsDistributable(path))
                    {
                        // The predicates of the inner parentheses apply first
                        var step = path.Steps[0];
                        List<IExpr> predicates = new(step.Predicates);
                        predicates.AddRange(cur.Predicates);
                        stack.Add(new PendingPart(step.Postfix!, predicates));
                    }
                    else
                    {
                        var with = GetWithPredicates(path, cur.Predicates);
                        if (with == null)
                            return null;
                        ret.Add(with);
                    }
                }
                else
                    return null;
        }
        return ret;
    }

    /// <summary>
    /// The node kinds the paths of a union pattern can match (see <c>GetNodeKinds</c>): the kinds
    /// the last step of each path can select, and for the path <c>/</c> the document node.
    /// </summary>
    private static HashSet<XdmNodeKind>? GetNodeKinds(List<IExpr.PathExpr> paths, PatternMatcher.LastStep[] lastSteps)
    {
        var ret = new HashSet<XdmNodeKind>();
        for (var i = 0; i < lastSteps.Length; ++i)
        {
            var last = lastSteps[i];
            if (last != null)
                ret.UnionWith(last.SelectableKinds);
            else
            {
                var path = paths[i];
                // "/" only matches a parentless document node
                if (path.Start != null || !path.Absolute || path.Steps.Count != 0)
                    return null;
                ret.Add(XdmNodeKind.Document);
            }
        }
        return ret;
    }

    private static bool IsKindOnlyTest(NodeTest test)
    {
        return (test.Kind) switch
        {
            NodeTestKind.Name => test.AnyName,
            NodeTestKind.AnyNode or NodeTestKind.Text or NodeTestKind.Comment => true,
            NodeTestKind.ProcessingInstruction => test.Name == null,
            NodeTestKind.Element or NodeTestKind.Attribute => (test.AnyName || test.Name == null) &&
            test.TypeName == null &&
            test.TypeDefinition == null,
            _ => false,
        };
    }

    /// <summary>
    /// Whether a union pattern is decided by the node kind alone (see <c>IsMatchedByNodeKind</c>):
    /// every path is a single relative step without predicates with a direct matcher (so its effective
    /// axis is child or attribute) and a node test of <c>IsKindOnlyTest</c>. Its direct
    /// matcher then accepts every node its last step accepts: the parent, or for a parentless node the
    /// node itself, is the context node, and no predicate is evaluated.
    /// </summary>
    private static bool IsMatchedByNodeKindImpl(List<IExpr.PathExpr> paths, PatternMatcher.DirectPath[] directPaths)
    {
        for (var i = 0; i < directPaths.Length; ++i)
        {
            var path = paths[i];
            if (directPaths[i] == null || path.Start != null || path.Absolute || path.Steps.Count != 1)
                return false;
            var step = path.Steps[0];
            if (step.Postfix != null || step.Predicates.Count != 0 || !IsKindOnlyTest(step.Test!))
                return false;
        }
        return true;
    }

    /// <summary>
    /// The exact element names of the steps before the last steps of the paths (see
    /// <c>GetParentNames</c>): each last step must be an axis step (not parenthesised) on the
    /// child or attribute axis, and the step before it an axis step on the child axis with a name
    /// test without wildcard. Then the node the last step selects is a child or attribute of the
    /// element that step selected.
    /// </summary>
    private static List<XdmQName>? GetParentNames(List<IExpr.PathExpr> paths)
    {
        List<XdmQName> ret = new();
        foreach (var path in paths)
        {
            var steps = path.Steps;
            if (steps.Count < 2)
                return null;
            var last = steps[steps.Count - 1];
            if (last.Postfix != null || (last.Axis != Axis.Child && last.Axis != Axis.Attribute))
                return null;
            var parent = steps[steps.Count - 2];
            if (parent.Postfix != null || parent.Axis != Axis.Child)
                return null;
            var test = parent.Test;
            if (test!.Kind != NodeTestKind.Name ||
                test.AnyName ||
                test.AnyNamespace ||
                test.AnyLocalName ||
                test.Name == null)
                return null;
            if (!ret.Contains(test.Name))
                ret.Add(test.Name);
        }
        return ret;
    }

    /// <summary>
    /// The exact names of the last steps of the paths (see <c>GetFinalNames</c>): each last step
    /// must be an axis step (not parenthesised) with a name test without wildcard on an axis whose
    /// principal node kind is element (child, descendant, descendant-or-self, self) or attribute.
    /// </summary>
    private static PatternFinalNames? GetFinalNames(List<IExpr.PathExpr> paths)
    {
        List<XdmQName> elements = new();
        List<XdmQName> attributes = new();
        foreach (var path in paths)
        {
            var steps = path.Steps;
            if (steps.Count == 0)
                return null;
            var last = steps[steps.Count - 1];
            if (last.Postfix != null)
                return null;
            var test = last.Test;
            if (test!.Kind != NodeTestKind.Name ||
                test.AnyName ||
                test.AnyNamespace ||
                test.AnyLocalName ||
                test.Name == null)
                return null;
            List<XdmQName> target;
            switch (last.Axis)
            {
                case Axis.Child:
                case Axis.Descendant:
                case Axis.DescendantOrSelf:
                case Axis.Self:
                    target = elements;
                    break;
                case Axis.Attribute:
                    target = attributes;
                    break;
                default:
                    return null;
            }
            if (!target.Contains(test.Name))
                target.Add(test.Name);
        }
        return new PatternFinalNames(elements, attributes);
    }

    /// <summary>
    /// Collect the axis-step predicates of the pattern that may depend on the
    /// position or size of the focus.
    /// <para/>
    /// The pattern tree is walked iteratively through set operators and the
    /// postfix expressions of parenthesised steps; a predicate is collected
    /// (by identity) if it calls <c>fn:position</c> or
    /// <c>fn:last</c> anywhere.
    /// </summary>
    private static void CollectPositionalPredicates(IExpr pattern, HashSet<IExpr> @out)
    {
        List<IExpr> stack = [pattern];
        while (stack.Count != 0)
        {
            var cur = stack.RemoveLast();
            if (cur is IExpr.SetExpr set)
            {
                stack.Add(set.Left);
                stack.Add(set.Right);
            }
            else
                if (cur is IExpr.PathExpr path)
                    foreach (var step in path.Steps)
                        if (step.Postfix != null)
                            stack.Add(step.Postfix);
                        else
                            foreach (var pred in step.Predicates)
                                if (ExprWalker.ContainsFunction(pred, ExprWalker.IsPositionOrLast))
                                    @out.Add(pred);
        }
    }

    /// <summary>Get the static context of this pattern.</summary>
    public StaticContext? StaticContext => this.staticCtx;

    public string Source => this.source;

    /// <summary>Get the parsed pattern expression.</summary>
    public IExpr PatternExpr => this.expr;

    /// <summary>Check if this is a predicate pattern.</summary>
    public bool IsPredicatePattern
    {
        get
        {
            return this.expr is IExpr.ContextItemExpr ||
                (this.expr is IExpr.FilterExpr filter && filter.Primary is IExpr.ContextItemExpr);
        }
    }

    /// <summary>Check if the pattern refers to a function whose name passes a filter.</summary>
    public bool ContainsFunction(Predicate<XdmQName> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return ExprWalker.ContainsFunction(this.expr, filter);
    }

    /// <summary>
    /// The pre-test of IXdmNode) for the union path at the
    /// passed index, with the last step computed when the pattern was created.
    /// </summary>
    private bool CanLastStepSelect(int index, IXdmNode node)
    {
        var last = this.lastSteps![index];
        return last == null || last.CanSelect(node);
    }

    /// <summary>
    /// For a pattern that is a union of paths: <c>false</c> if the item is a node that the last
    /// step of no path can select (wrong node kind for the axis or failing node test), so that no
    /// path can match it; such a node would be rejected by the search of every path before anything
    /// is evaluated. <c>true</c> for every other pattern and item.
    /// </summary>
    public bool CanMatch(IXdmItem item)
    {
        if (this.unionPaths == null || !(item is IXdmNode node))
            return true;
        for (var i = 0; i < this.lastSteps!.Length; ++i)
            if (CanLastStepSelect(i, node))
                return true;
        return false;
    }


    public bool IsCanMatchTestedByMatches => this.unionPaths != null;


    public PatternFinalNames? FinalNames => this.finalNames;

    /// <summary>
    /// The kinds of the nodes a union pattern can match: the union of the kinds the last steps of its
    /// paths can select (<c>CanMatch</c> rejects every node of another kind). A union
    /// pattern matches no item that is not a node.
    /// </summary>
    public HashSet<XdmNodeKind>? NodeKinds => this.nodeKinds;


    public List<XdmQName>? ParentNames => this.parentNames;

    public bool IsMatchedByNodeKind => this.matchedByNodeKind;

    /// <summary>
    /// Match a node against a pattern that is a union of paths, as <c>PatternMatcher.matchesNode</c> does: the
    /// paths from left to right until one matches, each rejected by the pre-test of its precomputed last step before a
    /// search is allocated. A path with a direct matcher is decided by it without a search, unless a predicate returns
    /// a number. The context with the node as current item is only created for the first path that needs it: one that
    /// passes the pre-test and has predicates or needs the search.
    /// </summary>
    private bool MatchesUnionPaths(IXdmNode node, DynamicContext ctx)
    {
        DynamicContext? nodeCtx = null;
        DynamicContext? focusCtx = null;
        PatternMatcher? matcher = null;
        for (var i = 0; i < this.lastSteps!.Length; ++i)
        {
            if (!CanLastStepSelect(i, node))
            {
                // As the search would do before rejecting the node at its first step
                ctx.CheckInterrupt();
                continue;
            }
            // Optimisation for the common simple paths (a/b[@c = 'x'], /a/b): matched along the parents
            // without allocating a search
            var direct = this.directPaths![i];
            if (direct != null)
            {
                // Optimisation: a path without predicates evaluates nothing, so it needs no context with
                // the node as current item
                if (nodeCtx == null && direct.HasPredicates)
                    nodeCtx = ctx.WithCurrentItem(node);
                // The last step passed _canLastStepSelect above (a direct path always has a last step)
                var match = direct.Match(node, (direct.HasPredicates ? nodeCtx : ctx)!, true);
                if (match == PatternMatcher.DirectMatch.Match)
                    return true;
                if (match == PatternMatcher.DirectMatch.NoMatch)
                    continue;
                // UNDECIDED: a numeric predicate, the general search decides
            }
            // Optimisation for paths with a descendant step (a//*[b]): the predicates of the last step,
            // which the search would test first, reject most nodes without allocating a search; their
            // context (focus and current item) is created once for all paths, the context for the search
            // only for a node they do not reject
            var lastPreds = this.lastStepPredicates![i];
            if (lastPreds != null && node.Parent != null)
            {
                if (focusCtx == null)
                    focusCtx = ctx.WithFocusAndCurrentItem(node);
                if (lastPreds.Test(focusCtx) == PatternMatcher.DirectMatch.NoMatch)
                    continue;
            }
            if (nodeCtx == null)
                nodeCtx = ctx.WithCurrentItem(node);
            if (matcher == null)
                matcher = new PatternMatcher(nodeCtx, node, this.positionalPredicates, this.compiled, this.staticCtx);
            if (matcher.SearchPath(this.unionPaths![i], node))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Match an item (XSLT 3.0 section 5.5.3). The candidate becomes the current
    /// item. A plain <c>.</c> matches every item; a predicate pattern
    /// <c>.[...]</c> matches if the filter expression, evaluated with the
    /// item as context item at position 1 of 1, is non-empty. A selection pattern
    /// never matches an item that is not a node, and otherwise is decided by
    /// <c>PatternMatcher.matchesNode</c>.
    /// <para/>
    /// A dynamic error makes the item not match (XSLT 3.0 section 5.5.4), except
    /// XTDE0640 and XPDY0130, which are rethrown, and a pending cancellation,
    /// which DynamicContext.checkInterrupt() raises instead. A stack
    /// overflow becomes XPDY0130.
    /// </summary>
    public bool Matches(IXdmItem item, DynamicContext ctx)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(ctx);
        try
        {
            if (this.unionPaths != null && item is IXdmNode node)
                return MatchesUnionPaths(node, ctx);
            var realCtx = ctx.WithCurrentItem(item);
            if (this.expr is IExpr.ContextItemExpr)
                return true;
            if (this.expr is IExpr.FilterExpr filter && filter.Primary is IExpr.ContextItemExpr)
                return !XPathEvaluator.Evaluate(this.compiled.GetValueOrDefault(filter)!, realCtx.WithFocus(item, 1, 1)).IsEmpty;
            if (!(item is IXdmNode innerNode))
                return false;
            return new PatternMatcher(realCtx, innerNode, this.positionalPredicates, this.compiled, this.staticCtx).MatchesNode(this.expr, innerNode);
        }
        catch (XPathException ex)
        {
            var code = ex.Code;
            if ("XTDE0640".Equals(code) || "XPDY0130".Equals(code))
                throw;
            // A cancellation must not be mistaken for a non-match
            ctx.CheckInterrupt();
            return false;
        }
        catch (InsufficientExecutionStackException ex)
        {
            throw new XPathException("XPDY0130", "Pattern matching is nested too deeply", ex);
        }
    }

    public double DefaultPriority => this.defaultPriority;


    public List<XsltPattern> Alternatives
    {
        get
        {
            if (this.alternatives.Count == 0)
                return [this];
            return new(this.alternatives);
        }
    }

    public override string ToString()
    {
        return this.source;
    }


    private static string GetNameList(List<XdmQName> names)
    {
        var sb = new StringBuilder();
        foreach (var name in names)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(name.EQName);
        }
        return sb.ToString();
    }

    private static bool HasPredicatesImpl(IExpr.PathExpr path)
    {
        foreach (var step in path.Steps)
            if (step.Predicates.Count != 0)
                return true;
        return false;
    }

    private static bool HasPossiblyNumericPredicate(IExpr.PathExpr path)
    {
        foreach (var step in path.Steps)
            foreach (var predicate in step.Predicates)
                if (!ExprWalker.IsFocusFreeBoolean(predicate))
                    return true;
        return false;
    }

    /// <summary>
    /// Add the explanation of the compiled predicates (and the start and postfix expressions) of a
    /// pattern part, in the order of the steps. A pattern without a static context is explained
    /// with the default one.
    /// </summary>
    private void ExplainPredicates(IExpr part, ExplainNode node)
    {
        var staticCtx = this.staticCtx ?? new StaticContext();
        List<IExpr> stack = [part];
        while (stack.Count != 0)
        {
            var cur = stack.RemoveLast();
            var compiled = this.compiled.GetValueOrDefault(cur);
            if (compiled != null)
            {
                XPathEvaluator.Explain(compiled, staticCtx, node).SetAttribute("role", "predicate");
                continue;
            }
            if (cur is IExpr.SetExpr set)
            {
                stack.Add(set.Right);
                stack.Add(set.Left);
            }
            else
                if (cur is IExpr.PathExpr path)
                {
                    var steps = path.Steps;
                    // Pushed in reverse, so that they come out in the order of the steps
                    for (var i = steps.Count - 1; i >= 0; --i)
                    {
                        var step = steps[i];
                        for (var j = step.Predicates.Count - 1; j >= 0; --j)
                            stack.Add(step.Predicates[j]);
                        if (step.Postfix != null)
                            stack.Add(step.Postfix);
                    }
                    if (path.Start != null)
                        stack.Add(path.Start);
                }
        }
    }

    /// <summary>
    /// Explain how the pattern is matched: the names and node kinds the rule and key indexes use
    /// (<c>GetFinalNames</c>, <c>GetParentNames</c>, <c>GetNodeKinds</c>), and per path
    /// of a union of paths its matcher: <c>direct</c> (bottom-up along the parents, see
    /// PatternMatcher.DirectPath), <c>search, last step pre-tested</c>
    /// (PatternMatcher.LastStepPredicates) or <c>search</c>; with the explanation of
    /// the compiled predicates the matcher evaluates.
    /// </summary>
    public ExplainNode Explain(ExplainNode parent)
    {
        var ret = parent.AddChild("pattern");
        ret.SetAttribute("source", this.source);
        ret.SetAttribute("default-priority", AtomicLexical.FormatDouble(this.defaultPriority));
        if (this.finalNames != null)
        {
            if (this.finalNames.ElementNames.Count != 0)
                ret.SetAttribute("element-names", GetNameList(this.finalNames.ElementNames));
            if (this.finalNames.AttributeNames.Count != 0)
                ret.SetAttribute("attribute-names", GetNameList(this.finalNames.AttributeNames));
        }
        if (this.parentNames != null)
            ret.SetAttribute("parent-names", GetNameList(this.parentNames));
        if (this.nodeKinds != null)
        {
            var sb = new StringBuilder();
            foreach (var kind in this.nodeKinds)
            {
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(kind == XdmNodeKind.ProcessingInstruction ? "processing_instruction" : kind.ToString().ToLowerInvariant());
            }
            ret.SetAttribute("node-kinds", sb.ToString());
        }
        if (this.unionPaths == null)
        {
            ret.SetAttribute("matcher", "search");
            ExplainPredicates(this.expr, ret);
        }
        else
            for (var i = 0; i < this.unionPaths.Count; ++i)
            {
                var path = this.unionPaths[i];
                var pathNode = ret.AddChild("pattern-path");
                pathNode.SetAttribute("expr", ExprPrinter.GetAsString(path));
                string matcher;
                if (this.directPaths![i] != null)
                    matcher = HasPossiblyNumericPredicate(path) ? "direct, a numeric predicate value hands it to the search" : "direct";
                else
                    matcher = this.lastStepPredicates![i] != null ? "search, last step pre-tested" : "search";
                pathNode.SetAttribute("matcher", matcher);
                if (this.directPaths[i] != null && HasPredicatesImpl(path))
                    pathNode.SetAttribute("predicates", HasPossiblyNumericPredicate(path) ? "effective boolean value where they cannot be a number, else by value"
                        : "effective boolean value (early exit)");
                ExplainPredicates(path, pathNode);
            }
        return ret;
    }
}
