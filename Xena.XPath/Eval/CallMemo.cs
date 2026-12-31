// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;

namespace Xena.XPath.Eval;

/// <summary>
/// Memoisation of static calls of built-in functions and of filter expressions whose value is
/// determined by the context item and the variables they reference (loop-invariant hoisting,
/// evaluated on first use): such a call or filter in a predicate, in the body of a
/// <c>for</c>, <c>some</c> or <c>every</c> expression or in an XSLT loop is
/// computed once and reused while neither the bindings of its variables nor (if it reads the focus)
/// the context item change, e.g. <c>normalize-space($item/a/b)</c> in the predicate of
/// <c>//x[normalize-space(c) = normalize-space($item/a/b)]</c>,
/// <c>normalize-space(a/b)</c> in <c>some $p in //c satisfies normalize-space($p) =
/// normalize-space(a/b)</c>, or <c>$all[@name = $last]</c> and
/// <c>count($all[@name])</c> in the body of an <c>xsl:for-each</c> with
/// <c>$all</c> and <c>$last</c> bound outside it.
/// <ul>
/// <li>Only calls that java.util.function.Predicate)
/// accepts, with every static call inside resolving to the implementation of
/// FunctionLibrary.getDefault(), and with an argument that is more than a literal, a
/// variable or the context item (otherwise the lookup costs as much as the call). The same for a
/// filter expression with a predicate that is no literal.</li>
/// <li>Whether a call or filter reads the focus is decided by
/// java.util.function.Predicate): the predicates
/// of a filter read the focus of its items, not that of the expression.</li>
/// <li>A call or filter that does not read the focus is reused for the same bindings of its variables and the
/// same static context, wherever it is evaluated. A call that reads the focus only within the
/// innermost loop and with the loop's context item (DynamicContext.getLoopFocus()), where
/// the focus does not change between iterations; in a predicate inside the loop the focus is
/// another item and nothing is looked up.</li>
/// <li>One value is kept per call or filter expression and run (the last one); an error is not kept, so the
/// next evaluation raises it again.</li>
/// </ul>
/// </summary>
sealed class CallMemo
{
    /// <summary>What is known about one call site, for one function library state.</summary>
    internal sealed class Plan
    {
        internal readonly bool eligible;
        internal readonly bool usesFocus;

        internal Plan(bool eligible, bool usesFocus)
        {
            this.eligible = eligible;
            this.usesFocus = usesFocus;
        }

        internal bool IsEligible => this.eligible;

        internal bool IsUsesFocus => this.usesFocus;
    }

    /// <summary>
    /// The variables a call or filter references, resolved once when it is compiled: the name of each
    /// and its slot if it is bound by slot (<c>null</c> otherwise), so that the tokens are read
    /// without a lookup by name.
    /// </summary>
    internal sealed class Variables
    {
        internal readonly XdmQName[] names;
        internal readonly VariableSlot[] slots;

        private Variables(XdmQName[] names, VariableSlot[] slots)
        {
            this.names = names;
            this.slots = slots;
        }


        internal static Variables Of(XdmQName[] names, VariableSlot[] slots)
        {
            return new Variables(names, slots);
        }
    }

    /// <summary>
    /// The last value of a call, with what it was computed for and the number of evaluations in a row
    /// that did not find the value kept before it.
    /// </summary>
    private sealed record KeyValuePair(StaticContext StaticContext, IXdmItem? Item, object[] Tokens, XdmSequence Value, int Misses)
    { }

    private static readonly object[] NoTokens = new object[0];
    /// <summary>The plan of a call that is never memoised.</summary>
    private static readonly Plan NoPlan = new Plan(false, false);
    /// <summary>
    /// The evaluations in a row that do not find the kept value after which an expression is no longer
    /// memoised in the run: its variables change on every evaluation (a recursion over an index), and
    /// the bookkeeping costs more than it saves.
    /// </summary>
    internal const int MaxMisses = 32;
    /// <summary>The memo entry of an expression that is no longer memoised in the run.</summary>
    private static readonly object NotMemoised = new object();

    private CallMemo()
    { }

    private static bool IsBuiltIn(IExpr.FunctionCallExpr call, FunctionLibrary library)
    {
        var arity = call.Args.Count;
        var def = call.Site.GetFunction(library, call.Name, arity);
        if (def == null)
            return false;
        var @default = FunctionLibrary.Default.GetFunction(call.Name, arity);
        return @default != null && @default.Impl == def.Impl;
    }

    /// <summary>
    /// Whether a static call resolves to a pure host function (see <see cref="IXPathFunctionTraits.IsDeterministic"/>), such as a pure
    /// stylesheet function.
    /// </summary>
    internal static bool IsPureHostCall(IExpr.FunctionCallExpr call, FunctionLibrary library)
    {
        var def = call.Site.GetFunction(library, call.Name, call.Args.Count);
        return def != null && XPathFunctionTraits.IsDeterministic(def.Impl);
    }

    internal static bool IsConstantRecursive(IExpr expr)
    {
        if (expr is IExpr.LiteralExpr)
            return true;
        if (!(expr is IExpr.SequenceExpr sequence))
            return false;
        foreach (var item in sequence.Items)
            if (!IsConstantRecursive(item))
                return false;
        return true;
    }

    /// <summary>
    /// An argument that costs more than a lookup: anything but a literal, a sequence of literals, a
    /// variable or <c>.</c>.
    /// </summary>
    private static bool HasWork(IExpr.FunctionCallExpr call)
    {
        foreach (var arg in call.Args)
            if (!IsConstantRecursive(arg) && !(arg is IExpr.VarRefExpr) && !(arg is IExpr.ContextItemExpr))
                return true;
        return false;
    }

    /// <summary>The plan of an expression that is determined by the context item and its variables.</summary>
    private static Plan CreateEligiblePlan(IExpr expr, FunctionLibrary library)
    {
        var usesFocus = !ExprWalker.IsOuterFocusIndependent(expr, x => IsBuiltIn(x, library), x => IsPureHostCall(x, library));
        return new Plan(true, usesFocus);
    }

    private static Plan CreatePlan(IExpr.FunctionCallExpr call, FunctionLibrary library)
    {
        // The call of a pure host function is work of its own, also with literal arguments only
        var pureHost = IsPureHostCall(call, library);
        if ((!pureHost && (call.Args.Count == 0 || !HasWork(call))) ||
            call.Site.HasPlaceholder(call.Args) ||
            !ExprWalker.IsDeterminedByContextItem(call, x => IsBuiltIn(x, library), x => IsPureHostCall(x, library)))
            return NoPlan;
        return CreateEligiblePlan(call, library);
    }

    private static Plan CreateFilterPlan(IExpr.FilterExpr filter, FunctionLibrary library)
    {
        // Literal predicates ($x[1]) cost less than the lookup
        var work = false;
        foreach (var predicate in filter.Predicates)
            if (!(predicate is IExpr.LiteralExpr))
            {
                work = true;
                break;
            }
        if (!work ||
            !ExprWalker.IsDeterminedByContextItem(filter, x => IsBuiltIn(x, library), x => IsPureHostCall(x, library)))
            return NoPlan;
        return CreateEligiblePlan(filter, library);
    }


    internal static Func<FunctionLibrary, object> CreatePlanCreator(IExpr.FunctionCallExpr call)
    {
        return x => CreatePlan(call, x);
    }


    internal static Func<FunctionLibrary, object> CreatePlanCreator(IExpr.FilterExpr filter)
    {
        return x => CreateFilterPlan(filter, x);
    }


    private static Plan? GetIfApplicable(Plan plan, DynamicContext ctx)
    {
        if (!plan.eligible)
            return null;
        if (plan.usesFocus)
        {
            // Only where the focus stays the same between evaluations: the loop body at its own focus
            var item = ctx.ContextItem;
            if (item == null || item != ctx.LoopFocus)
                return null;
        }
        return plan;
    }


    internal static Plan? GetApplicablePlan(IExpr.FunctionCallExpr call, Func<FunctionLibrary, object> planCreator, DynamicContext ctx)
    {
        var plan = (Plan)call.Site.GetMemoPlan(ctx.StaticContext.FunctionLibrary, planCreator);
        return GetIfApplicable(plan, ctx);
    }


    internal static Plan? GetApplicablePlan(MemoPlanHolder holder, Func<FunctionLibrary, object> planCreator, DynamicContext ctx)
    {
        var plan = (Plan)holder.GetPlan(ctx.StaticContext.FunctionLibrary, planCreator);
        return GetIfApplicable(plan, ctx);
    }


    private static object GetToken(XdmQName name, VariableSlot? slot, DynamicContext ctx)
    {
        if (slot != null)
        {
            // A slot of the host frame or of the frame of the expression's own variables
            var frame = ctx.Frame;
            if (frame == null || frame.Layout != slot.Layout)
                frame = ctx.LocalFrame;
            if (frame != null && frame.Layout == slot.Layout)
            {
                var token = frame.GetToken(slot.Index);
                if (token != null)
                    return token;
            }
        }
        return ctx.GetVariableToken(name);
    }


    internal static bool IsMemoStopped(DynamicContext ctx, IExpr expr)
    {
        return ctx.RunMemo.GetValueOrDefault(expr) == NotMemoised;
    }

    /// <summary>
    /// Evaluate a call or filter with the memo: the kept value if it was computed for the same static
    /// context, variable bindings and (if it reads the focus) context item, otherwise the evaluation,
    /// which is then kept. After.MAX_MISSES evaluations in a row that do not find the kept
    /// value, the expression is evaluated without the memo for the rest of the run.
    /// </summary>
    internal static XdmSequence Evaluate(Plan plan, IExpr expr, Variables variables, DynamicContext ctx, Func<DynamicContext, XdmSequence> eval)
    {
        var memo = ctx.RunMemo;
        var kept = memo.GetValueOrDefault(expr);
        // Optimisation: an expression that keeps missing is evaluated without the bookkeeping
        if (kept == NotMemoised)
            return eval(ctx);
        var names = variables.names;
        var slots = variables.slots;
        var @static = ctx.StaticContext;
        var item = plan.usesFocus ? ctx.ContextItem : null;
        var entry = kept is KeyValuePair e ? e : null;
        if (entry != null && entry.StaticContext == @static && entry.Item == item)
        {
            // Optimisation: the tokens are compared as they are looked up, so a hit allocates nothing
            var same = true;
            for (var i = 0; i < names.Length; ++i)
                if (entry.Tokens[i] != GetToken(names[i], slots[i], ctx))
                {
                    same = false;
                    break;
                }
            if (same)
            {
                // A hit ends a row of misses
                if (entry.Misses > 0)
                    memo[expr] = new KeyValuePair(@static, item, entry.Tokens, entry.Value, 0);
                return entry.Value;
            }
        }
        var misses = entry == null ? 0 : entry.Misses + 1;
        if (misses >= MaxMisses)
        {
            memo[expr] = NotMemoised;
            return eval(ctx);
        }
        // Optimisation: an expression without variables shares one empty token array
        var tokens = names.Length == 0 ? NoTokens : new object[names.Length];
        for (var i = 0; i < names.Length; ++i)
            tokens[i] = GetToken(names[i], slots[i], ctx);
        var ret = eval(ctx);
        memo[expr] = new KeyValuePair(@static, item, tokens, ret, misses);
        return ret;
    }
}
