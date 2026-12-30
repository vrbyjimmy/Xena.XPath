// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Fn;
using Xena.XPath.Xdm;

namespace Xena.XPath.Ast;

/// <summary>
/// Iterative walker over an expression tree, used for static questions about
/// expressions and patterns.
/// </summary>
public sealed class ExprWalker
{
    // Functions of the fn namespace that always return an xs:boolean
    private static readonly HashSet<string> BooleanFunctions = ["not", "exists", "empty", "boolean", "true", "false", "contains", "starts-with", "ends-with", "matches", "deep-equal", "lang"];

    // Functions of the fn namespace that read neither the focus nor anything
    // that changes between two calls of one run, with any number of arguments
    /// <summary>Accepts no call as a pure host function call.</summary>
    private static readonly Predicate<IExpr.FunctionCallExpr> NoPureCalls = x => false;

    private static readonly HashSet<string> FocusFreeFunctions = ["true", "false", "not", "boolean", "exists", "empty", "abs", "ceiling", "floor", "round", "round-half-to-even", "format-integer", "format-number", "concat", "string-join", "substring", "upper-case", "lower-case", "translate", "contains", "starts-with", "ends-with", "substring-before", "substring-after", "matches", "replace", "tokenize", "codepoints-to-string", "string-to-codepoints", "compare", "codepoint-equal", "normalize-unicode", "encode-for-uri", "iri-to-uri", "escape-html-uri", "contains-token", "head", "tail", "insert-before", "remove", "reverse", "subsequence", "distinct-values", "index-of", "deep-equal", "zero-or-one", "one-or-more", "exactly-one", "count", "avg", "max", "min", "sum", "year-from-dateTime", "month-from-dateTime", "day-from-dateTime", "hours-from-dateTime", "minutes-from-dateTime", "seconds-from-dateTime", "timezone-from-dateTime", "year-from-date", "month-from-date", "day-from-date", "timezone-from-date", "hours-from-time", "minutes-from-time", "seconds-from-time", "timezone-from-time", "years-from-duration", "months-from-duration", "days-from-duration", "hours-from-duration", "minutes-from-duration", "seconds-from-duration", "dateTime", "adjust-dateTime-to-timezone", "adjust-date-to-timezone", "adjust-time-to-timezone", "current-dateTime", "current-date", "current-time", "implicit-timezone", "default-collation", "default-language", "static-base-uri", "QName", "error"];
    // Functions of the fn namespace that read the context item without an
    // argument, but are focus-free with at least one
    private static readonly HashSet<string> FocusFreeWithArgument = ["string", "data", "number", "string-length", "normalize-space", "name", "local-name", "namespace-uri"];

    private static readonly ExprWalker Instance = new ExprWalker();

    private ExprWalker()
    { }

    /// <summary>
    /// Push the direct operand expressions of a node onto the work stack: the
    /// arguments of calls, the body of an inline function, the binding
    /// expressions and the body of <c>for</c>/<c>let</c>/quantified
    /// expressions, the start, predicates and postfix expressions of the steps of
    /// a path, the primary and predicates of a filter expression, and so on. The
    /// <c>fused</c> step of a IExpr.StepExpr is not visited, as it
    /// repeats the following step. The order is not significant for the callers,
    /// which only ask whether any node matches.
    /// </summary>
    private static void PushChildren(IExpr expr, Deque<IExpr> stack)
    {
        switch (expr)
        {
            case IExpr.LiteralExpr e:
                {
                    // no children
                }
                break;
            case IExpr.VarRefExpr e:
                {
                    // no children
                }
                break;
            case IExpr.ContextItemExpr e:
                {
                    // no children
                }
                break;
            case IExpr.PlaceholderExpr e:
                {
                    // no children
                }
                break;
            case IExpr.NamedFunctionRefExpr e:
                {
                    // no children
                }
                break;
            case IExpr.FunctionCallExpr e:
                {
                    stack.AddAll(e.Args);
                }
                break;
            case IExpr.InlineFunctionExpr e:
                {
                    stack.Push(e.Body);
                }
                break;
            case IExpr.DynamicCallExpr e:
                {
                    stack.Push(e.Base);
                    stack.AddAll(e.Args);
                }
                break;
            case IExpr.SequenceExpr e:
                {
                    stack.AddAll(e.Items);
                }
                break;
            case IExpr.BinaryExpr e:
                {
                    stack.Push(e.Left);
                    stack.Push(e.Right);
                }
                break;
            case IExpr.UnaryExpr e:
                {
                    stack.Push(e.Operand);
                }
                break;
            case IExpr.ComparisonExpr e:
                {
                    stack.Push(e.Left);
                    stack.Push(e.Right);
                }
                break;
            case IExpr.SetExpr e:
                {
                    stack.Push(e.Left);
                    stack.Push(e.Right);
                }
                break;
            case IExpr.RangeExpr e:
                {
                    stack.Push(e.From);
                    stack.Push(e.To);
                }
                break;
            case IExpr.StringConcatExpr e:
                {
                    stack.AddAll(e.Parts);
                }
                break;
            case IExpr.IfExpr e:
                {
                    stack.Push(e.Condition);
                    stack.Push(e.ThenExpr);
                    stack.Push(e.ElseExpr);
                }
                break;
            case IExpr.ForExpr e:
                {
                    foreach (var binding in e.Bindings)
                        stack.Push(binding.Expr);
                    stack.Push(e.Body);
                }
                break;
            case IExpr.LetExpr e:
                {
                    foreach (var binding in e.Bindings)
                        stack.Push(binding.Expr);
                    stack.Push(e.Body);
                }
                break;
            case IExpr.QuantifiedExpr e:
                {
                    foreach (var binding in e.Bindings)
                        stack.Push(binding.Expr);
                    stack.Push(e.Satisfies);
                }
                break;
            case IExpr.SimpleMapExpr e:
                {
                    stack.AddAll(e.Steps);
                }
                break;
            case IExpr.PathExpr e:
                {
                    if (e.Start != null)
                        stack.Push(e.Start);
                    foreach (var step in e.Steps)
                    {
                        stack.AddAll(step.Predicates);
                        if (step.Postfix != null)
                            stack.Push(step.Postfix);
                    }
                }
                break;
            case IExpr.FilterExpr e:
                {
                    stack.Push(e.Primary);
                    stack.AddAll(e.Predicates);
                }
                break;
            case IExpr.InstanceOfExpr e:
                {
                    stack.Push(e.Operand);
                }
                break;
            case IExpr.TreatExpr e:
                {
                    stack.Push(e.Operand);
                }
                break;
            case IExpr.CastExpr e:
                {
                    stack.Push(e.Operand);
                }
                break;
            case IExpr.MapConstructorExpr e:
                {
                    stack.AddAll(e.Keys);
                    stack.AddAll(e.Values);
                }
                break;
            case IExpr.ArrayConstructorExpr e:
                {
                    stack.AddAll(e.Items);
                }
                break;
            case IExpr.LookupExpr e:
                {
                    if (e.Base != null)
                        stack.Push(e.Base);
                    if (e.Key != null)
                        stack.Push(e.Key);
                }
                break;
        }
    }

    /// <summary>
    /// Get the direct operand expressions of a node: the arguments of calls, the
    /// body of an inline function, the binding expressions and the body of
    /// <c>for</c>/<c>let</c>/quantified expressions, the start,
    /// predicates and postfix expressions of the steps of a path, and so on. The
    /// steps of a path are no expressions of their own and are not returned.
    /// </summary>
    public static List<IExpr> GetAllChildren(IExpr expr)
    {
        ArgumentNullException.ThrowIfNull(expr);
        Deque<IExpr> children = new();
        PushChildren(expr, children);
        return new(children);
    }

    /// <summary>
    /// Check whether an expression tree contains a function call or reference
    /// whose name passes a filter.
    /// </summary>
    public static bool ContainsFunction(IExpr expr, Predicate<XdmQName> filter)
    {
        Deque<IExpr> stack = new();
        stack.Push(expr);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            if (cur is IExpr.FunctionCallExpr call && filter(call.Name))
                return true;
            if (cur is IExpr.NamedFunctionRefExpr @ref && filter(@ref.Name))
                return true;
            PushChildren(cur, stack);
        }
        return false;
    }

    /// <summary>
    /// Check whether a function name is <c>fn:position</c> or
    /// <c>fn:last</c>.
    /// </summary>
    public static bool IsPositionOrLast(XdmQName name)
    {
        return XdmConstants.NsFn.Equals(name.NamespaceUri) &&
            (name.LocalName.Equals("position") || name.LocalName.Equals("last"));
    }

    private static bool IsBooleanOrNodes(IExpr expr)
    {
        Deque<IExpr> stack = new();
        stack.Push(expr);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            switch (cur)
            {
                case IExpr.ComparisonExpr e:
                    {
                        // always a boolean
                    }
                    break;
                case IExpr.BinaryExpr e:
                    {
                        if (e.Op != BinaryOp.And && e.Op != BinaryOp.Or)
                            return false;
                    }
                    break;
                case IExpr.SetExpr e:
                    {
                        stack.Push(e.Left);
                        stack.Push(e.Right);
                    }
                    break;
                case IExpr.PathExpr e:
                    {
                        if (e.Start != null)
                            return false;
                        foreach (var step in e.Steps)
                            if (step.Postfix != null)
                                return false;
                    }
                    break;
                case IExpr.FunctionCallExpr e:
                    {
                        if (!XdmConstants.NsFn.Equals(e.Name.NamespaceUri) ||
                            !BooleanFunctions.Contains(e.Name.LocalName))
                            return false;
                    }
                    break;
                default:
                    {
                        return false;
                    }
            }
        }
        return true;
    }

    /// <summary>
    /// A predicate passing this test selects the same nodes whatever the context
    /// position and size are, and is never read as a position: it can only be a
    /// boolean or a node sequence and does not call or reference
    /// <c>fn:position</c>, <c>fn:last</c> or
    /// <c>fn:function-lookup</c> (which can return either) anywhere
    /// inside.
    /// </summary>
    public static bool IsFocusFreeBoolean(IExpr predicate)
    {
        return IsBooleanOrNodes(predicate) &&
            !ContainsFunction(predicate, name => IsPositionOrLast(name) ||
            (XdmConstants.NsFn.Equals(name.NamespaceUri) &&
            name.LocalName.Equals("function-lookup")));
    }

    private static bool IsFocusFreeFunction(XdmQName name, int arity)
    {
        var namespaceUri = name.NamespaceUri;
        if (XdmConstants.NsFn.Equals(namespaceUri))
            return FocusFreeFunctions.Contains(name.LocalName) ||
                (arity >= 1 && FocusFreeWithArgument.Contains(name.LocalName));
        if (FunctionLibrary.NsMath.Equals(namespaceUri))
            return true;
        return XdmConstants.NsXs.Equals(namespaceUri) && arity == 1;
    }

    /// <summary>
    /// The walk of Predicate) and
    /// Predicate).
    /// </summary>
    private static bool IsFocusIndependentImpl(IExpr expr, Predicate<IExpr.FunctionCallExpr> callFilter, Predicate<IExpr.FunctionCallExpr> pureCallFilter, bool innerFocus)
    {
        Deque<IExpr> stack = new();
        stack.Push(expr);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            switch (cur)
            {
                case IExpr.ContextItemExpr e:
                    {
                        return false;
                    }
                case IExpr.PlaceholderExpr e:
                    {
                        return false;
                    }
                case IExpr.NamedFunctionRefExpr e:
                    {
                        return false;
                    }
                case IExpr.InlineFunctionExpr e:
                    {
                        return false;
                    }
                case IExpr.DynamicCallExpr e:
                    {
                        return false;
                    }
                case IExpr.FunctionCallExpr e:
                    {
                        // A pure host function (a stylesheet function) has no focus of its own
                        if (!pureCallFilter(e) && (!IsFocusFreeFunction(e.Name, e.Args.Count) || !callFilter(e)))
                            return false;
                        stack.AddAll(e.Args);
                    }
                    break;
                case IExpr.PathExpr e:
                    {
                        if (e.Start == null || e.Absolute)
                            return false;
                        foreach (var step in e.Steps)
                            if (innerFocus)
                            {
                                // The steps have the focus of the nodes of the start expression
                                if (step.Postfix != null && !IsDeterminedByContextItem(step.Postfix, callFilter, pureCallFilter))
                                    return false;
                                foreach (var predicate in step.Predicates)
                                    if (!IsDeterminedByContextItem(predicate, callFilter, pureCallFilter))
                                        return false;
                            }
                            else
                                if (step.Postfix != null || step.Predicates.Count != 0)
                                    return false;
                        stack.Push(e.Start);
                    }
                    break;
                case IExpr.FilterExpr e:
                    {
                        if (innerFocus)
                        {
                            // The predicates have the focus of the items of the primary expression
                            foreach (var predicate in e.Predicates)
                                if (!IsDeterminedByContextItem(predicate, callFilter, pureCallFilter))
                                    return false;
                            stack.Push(e.Primary);
                        }
                        else
                            PushChildren(e, stack);
                    }
                    break;
                case IExpr.LookupExpr e:
                    {
                        if (e.Base == null)
                            return false;
                        PushChildren(e, stack);
                    }
                    break;
                default:
                    PushChildren(cur, stack);
                    break;
            }
        }
        return true;
    }

    /// <summary>
    /// Is the value of an expression the same whatever the focus is, and the same
    /// on every evaluation within one run? This fails closed: it is
    /// <c>true</c> only if the tree contains no context item expression, no
    /// unary lookup, no path other than one hanging off a start expression through
    /// axis steps without predicates (<c>$x/a/@b</c>), no function item
    /// (inline function, named function reference, dynamic call, argument
    /// placeholder), and only static calls of the built-in functions of
    /// int) that the caller also accepts.
    /// Variables are fine, whether bound outside or inside the expression. An
    /// expression inside a nested predicate is held to the same rules, so a nested
    /// <c>$s[. gt 1]</c> makes the whole expression not focus-free.
    /// </summary>
    public static bool IsFocusIndependent(IExpr expr, Predicate<IExpr.FunctionCallExpr> callFilter)
    {
        return IsFocusIndependentImpl(expr, callFilter, NoPureCalls, false);
    }

    /// <summary>
    /// Predicate) that also accepts the static calls of pure host
    /// functions (deterministic within a run, no focus of their own, no side effects, no new nodes,
    /// such as a pure stylesheet function), whatever their name; their arguments are checked as any
    /// other subexpression.
    /// </summary>
    public static bool IsFocusIndependent(IExpr expr, Predicate<IExpr.FunctionCallExpr> callFilter, Predicate<IExpr.FunctionCallExpr> pureCallFilter)
    {
        return IsFocusIndependentImpl(expr, callFilter, pureCallFilter, false);
    }

    /// <summary>
    /// Is the value of an expression the same whatever the focus of the
    /// expression is, and the same on every evaluation within one run with the
    /// same variable bindings? Like Predicate),
    /// but the predicates of a filter expression and the predicates and postfix
    /// expressions of the steps of a path with a start expression may read their
    /// own focus, an item of the primary or start expression, as far as
    /// Predicate) accepts them (so not
    /// <c>fn:position</c> and <c>fn:last</c>):
    /// <c>$all[@name = $s]</c>, <c>count($all[@name])</c> and
    /// <c>$doc/a/b[c = $s]</c> are accepted, <c>$all[position() = 1]</c>,
    /// <c>$all[@name = current()/@name]</c> (the XSLT <c>current()</c>
    /// is no built-in function) and <c>@name[. = $s]</c> are not. This fails
    /// closed in the same way.
    /// </summary>
    public static bool IsOuterFocusIndependent(IExpr expr, Predicate<IExpr.FunctionCallExpr> callFilter)
    {
        return IsFocusIndependentImpl(expr, callFilter, NoPureCalls, true);
    }

    /// <summary>
    /// Predicate) that also accepts the static calls of pure
    /// host functions, as Predicate) does.
    /// </summary>
    public static bool IsOuterFocusIndependent(IExpr expr, Predicate<IExpr.FunctionCallExpr> callFilter, Predicate<IExpr.FunctionCallExpr> pureCallFilter)
    {
        return IsFocusIndependentImpl(expr, callFilter, pureCallFilter, true);
    }

    /// <summary>
    /// Is the value of an expression determined by the context item, the values
    /// of the variables it references and the static context alone, the same on
    /// every evaluation within one run with these? Like
    /// Predicate) this fails closed, but the
    /// context item and paths of any shape are allowed: it is <c>true</c>
    /// only if the tree contains no unary or postfix lookup, no function item
    /// (inline function, named function reference, dynamic call, argument
    /// placeholder), no call of <c>fn:position</c> or <c>fn:last</c>
    /// (also not in a nested predicate), and only static calls of the built-in
    /// functions of int) or of the
    /// functions that read the context item without an argument (such as
    /// <c>fn:normalize-space()</c>), that the caller also accepts.
    /// </summary>
    public static bool IsDeterminedByContextItem(IExpr expr, Predicate<IExpr.FunctionCallExpr> callFilter)
    {
        return IsDeterminedByContextItem(expr, callFilter, NoPureCalls);
    }

    /// <summary>
    /// Predicate) that also accepts the static calls of
    /// pure host functions, as Predicate) does.
    /// </summary>
    public static bool IsDeterminedByContextItem(IExpr expr, Predicate<IExpr.FunctionCallExpr> callFilter, Predicate<IExpr.FunctionCallExpr> pureCallFilter)
    {
        Deque<IExpr> stack = new();
        stack.Push(expr);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            switch (cur)
            {
                case IExpr.PlaceholderExpr e:
                    {
                        return false;
                    }
                case IExpr.NamedFunctionRefExpr e:
                    {
                        return false;
                    }
                case IExpr.InlineFunctionExpr e:
                    {
                        return false;
                    }
                case IExpr.DynamicCallExpr e:
                    {
                        return false;
                    }
                case IExpr.LookupExpr e:
                    {
                        return false;
                    }
                case IExpr.FunctionCallExpr e:
                    {
                        var arity = e.Args.Count;
                        var known = IsFocusFreeFunction(e.Name, arity) ||
                            (arity == 0 &&
                            XdmConstants.NsFn.Equals(e.Name.NamespaceUri) &&
                            FocusFreeWithArgument.Contains(e.Name.LocalName));
                        if (!pureCallFilter(e) && (!known || !callFilter(e)))
                            return false;
                        stack.AddAll(e.Args);
                    }
                    break;
                default:
                    PushChildren(cur, stack);
                    break;
            }
        }
        return true;
    }

    /// <summary>Collect the names of all variables referenced in an expression tree.</summary>
    public static HashSet<XdmQName> GetAllVariableReferences(IExpr expr)
    {
        HashSet<XdmQName> ret = new();
        Deque<IExpr> stack = new();
        stack.Push(expr);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            if (cur is IExpr.VarRefExpr var)
                ret.Add(var.Name);
            PushChildren(cur, stack);
        }
        return ret;
    }

    /// <summary>
    /// The local variables in scope of a subexpression, innermost first: a
    /// persistent list shared by the subexpressions of one scope.
    /// </summary>
    private sealed record LocalScope(XdmQName Name, LocalScope? Next)
    {
        internal static bool Contains(LocalScope? scope, XdmQName name)
        {
            for (var cur = scope; cur != null; cur = cur.Next)
                if (cur.Name.Equals(name))
                    return true;
            return false;
        }
    }

    /// <summary>A subexpression still to visit, with the local variables in its scope.</summary>
    private sealed record ScopedExpr(IExpr Expr, LocalScope? Scope)
    { }

    /// <summary>
    /// Push the binding expressions of a <c>for</c>, <c>let</c> or
    /// quantified expression, each with the variables of the bindings before it
    /// in scope, and its body with all of them, so that the bindings are popped
    /// first and in order.
    /// </summary>
    private static void PushBindings(List<IExpr.Binding> bindings, IExpr body, LocalScope? outer, Deque<ScopedExpr> stack)
    {
        var scopes = new LocalScope?[bindings.Count + 1];
        scopes[0] = outer;
        for (var i = 0; i < bindings.Count; ++i)
            scopes[i + 1] = new LocalScope(bindings[i].Name, scopes[i]);
        stack.Push(new ScopedExpr(body, scopes[bindings.Count]));
        for (var i = bindings.Count - 1; i >= 0; --i)
            stack.Push(new ScopedExpr(bindings[i].Expr, scopes[i]));
    }

    /// <summary>
    /// The free variables of an expression: the names of the variables it
    /// references that it does not bind itself, i.e. that refer to the
    /// variables of the static context. A variable bound by
    /// <c>for</c>, <c>let</c>, <c>some</c>/<c>every</c>
    /// or as parameter of an inline function is local in the expressions in its
    /// scope (the return or satisfies expression and the following bindings,
    /// the function body); a reference outside that scope, or to the same name
    /// before it is bound, is free. Walks the tree iteratively.
    /// </summary>
    public static HashSet<XdmQName> GetFreeVariables(IExpr expr)
    {
        HashSet<XdmQName> ret = new();
        Deque<ScopedExpr> stack = new();
        Deque<IExpr> children = new();
        stack.Push(new ScopedExpr(expr, null));
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            var scope = cur.Scope;
            switch (cur.Expr)
            {
                case IExpr.VarRefExpr e:
                    {
                        if (!LocalScope.Contains(scope, e.Name))
                            ret.Add(e.Name);
                    }
                    break;
                case IExpr.ForExpr e:
                    PushBindings(e.Bindings, e.Body, scope, stack);
                    break;
                case IExpr.LetExpr e:
                    PushBindings(e.Bindings, e.Body, scope, stack);
                    break;
                case IExpr.QuantifiedExpr e:
                    PushBindings(e.Bindings, e.Satisfies, scope, stack);
                    break;
                case IExpr.InlineFunctionExpr e:
                    {
                        var inner = scope;
                        foreach (var param in e.Params)
                            inner = new LocalScope(param.Name, inner);
                        stack.Push(new ScopedExpr(e.Body, inner));
                    }
                    break;
                default:
                    {
                        // Moved over from the end, so that they are popped in the same order as from the stack _pushChildren filled
                        PushChildren(cur.Expr, children);
                        while (children.Count != 0)
                            stack.Push(new ScopedExpr(children.PollLast(), scope));
                    }
                    break;
            }
        }
        return ret;
    }
}
