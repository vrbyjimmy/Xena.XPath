// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Runtime.CompilerServices;
using Xena.XPath.Ast;
using Xena.XPath.Fn;
using Xena.XPath.Pattern;
using Xena.XPath.Xdm;

namespace Xena.XPath.Streaming;

/// <summary>
/// Guaranteed-streamability analysis for XPath expressions and XSLT match
/// patterns (XSLT 3.0 section 19 "Streamability" and appendix J), a port of
/// go-xslt's <code>internal/xpath/streamability.go</code>. It classifies an
/// expression by posture (EPosture) and sweep (ESweep); a
/// pattern is either motionless or free-ranging.
/// <para/>
/// <b>Safety direction</b>: the analysis fails closed. Over-conservative is
/// merely incomplete; an unsound "streamable" is the one unacceptable outcome,
/// because the engine would then evaluate the construct in one forward pass and
/// silently produce wrong output. Every place where the analysis lacks the
/// static type information the specification assumes is resolved towards the
/// wider sweep, and every unknown function is roaming and free-ranging.
/// <para/>
/// <b>Entry points</b> for the instruction-level analysis of the XSLT layer:
/// <ul>
/// <li>StreamContext) - posture and sweep of
/// an expression evaluated in the given context.</li>
/// <li>StreamContext) - a match pattern
/// (section 19.8.10): grounded/motionless or roaming/free-ranging.</li>
/// <li>StreamContext) - the general rules of
/// section 19.8.1 over the already classified operands
/// (StreamOperand) of an instruction, shared with the expression walk
/// so that both obey one implementation.</li>
/// <li>.getTypeDeterminedUsage(SeqType) - the usage implied by a
/// required type (section 19.4).</li>
/// <li>StreamContext),
/// .isPatternChildless(IExpr) - the static "cannot have children" test
/// that downgrades absorption to inspection.</li>
/// <li>String),
/// StreamFunctionResolver) -
/// call searches for the grouping-function boundary rule and for scoping
/// XTSE3430.</li>
/// </ul>
/// The hooks the XSLT layer supplies live on StreamContext: the context
/// posture and item type, the posture of <code>fn:current()</code>, the
/// streaming parameter of a stylesheet function, variables known to hold maps
/// or arrays, the accumulator rule phase, the population of the containing
/// <code>xsl:for-each-group</code>, the stylesheet function resolver
/// (StreamFunctionResolver) and the "definite verdict" flag.
/// <para/>
/// <b>Recursion</b>: the walk recurses over the expression tree like the
/// evaluator does, at most .MAX_DEPTH expressions deep per thread; a
/// deeper expression makes the public entry points fail closed (roaming and
/// free-ranging, never a definite verdict). As a last resort they do the same
/// if the walk still overflows the stack of the calling thread. The searches
/// over the tree are iterative.
/// </summary>
public sealed class XPathStreamability
{
    private static readonly PostureSweep Gm = PostureSweep.GroundedMotionless;
    private static readonly PostureSweep Rf = PostureSweep.RoamingFreeRanging;

    /// <summary>
    /// The maximum nesting of expressions the walk descends into, as the
    /// stylesheet walk of the XSLT layer does. A deeper expression is roaming
    /// and free-ranging.
    /// </summary>
    public const int MaxDepth = 1000;

    /// <summary>The current nesting of the walk on this thread.</summary>
    [ThreadStatic]
    private static int depth;

    /// <summary>Thrown when the walk would go deeper than .MAX_DEPTH.</summary>
    private sealed class DepthExceededException : Exception
    {
        internal DepthExceededException()
            : base("Expression nested more than " + MaxDepth + " levels deep")
        {
        }
    }

    private static readonly StreamUsage A = StreamUsage.Absorption;
    private static readonly StreamUsage I = StreamUsage.Inspection;
    private static readonly StreamUsage T = StreamUsage.Transmission;
    private static readonly StreamUsage N = StreamUsage.Navigation;

    /// <summary>A function whose short form defaults an argument to "." or to "/".</summary>
    private sealed record ContextDefault(int Arity, bool Root)
    {}

    /// <summary>Every entry of section 19.8.9 whose usages are not all absorption.</summary>
    private static Dictionary<string, StreamUsage[]> FuncUsages = new();
    /// <summary>The entries of section 19.8.9 whose arguments are all absorption.</summary>
    private static readonly HashSet<string> AbsorbingFuncs = new();
    /// <summary>Function name to the arity at which an argument defaults.</summary>
    private static Dictionary<string, ContextDefault> ContextDefaults = new();
    /// <summary>The built-ins that can return nodes.</summary>
    private static readonly HashSet<string> NodeReturningFuncs = new() { "fn:copy-of", "fn:snapshot", "fn:doc", "fn:root", "fn:id", "fn:idref", "fn:element-with-id", "fn:key", "fn:collection", "fn:parse-xml", "fn:parse-xml-fragment", "fn:json-to-xml", "fn:head", "fn:tail", "fn:subsequence", "fn:remove", "fn:insert-before", "fn:reverse", "fn:unordered", "fn:outermost", "fn:innermost", "fn:for-each", "fn:filter", "fn:fold-left", "fn:fold-right", "fn:for-each-pair", "fn:trace", "fn:exactly-one", "fn:zero-or-one", "fn:one-or-more", "fn:current-group", "fn:current-merge-group", "fn:function-lookup", "fn:accumulator-before", "fn:accumulator-after" };
    /// <summary>The built-ins whose result is statically numeric.</summary>
    private static readonly HashSet<string> NumericFuncs = new() { "fn:position", "fn:last", "fn:count", "fn:number", "fn:sum", "fn:avg", "fn:min", "fn:max", "fn:abs", "fn:floor", "fn:ceiling", "fn:round", "fn:round-half-to-even", "fn:string-length", "fn:index-of", "fn:function-arity" };
    /// <summary>The built-ins that read the focus whatever their arity.</summary>
    private static readonly HashSet<string> FocusFuncs = new() { "fn:position", "fn:last", "fn:current", "fn:current-group", "fn:current-grouping-key", "fn:current-merge-group", "fn:current-merge-key", "fn:regex-group", "fn:function-lookup", "fn:static-base-uri", "fn:default-collation", "fn:accumulator-before", "fn:accumulator-after" };

    static XPathStreamability()
    {
        FuncUsages["fn:base-uri"] = new StreamUsage[] { I };
        FuncUsages["fn:boolean"] = new StreamUsage[] { I };
        FuncUsages["fn:count"] = new StreamUsage[] { I };
        FuncUsages["fn:document"] = new StreamUsage[] { A, I };
        FuncUsages["fn:document-uri"] = new StreamUsage[] { I };
        FuncUsages["fn:element-with-id"] = new StreamUsage[] { A, N };
        FuncUsages["fn:empty"] = new StreamUsage[] { I };
        FuncUsages["fn:error"] = new StreamUsage[] { A, A, N };
        FuncUsages["fn:exactly-one"] = new StreamUsage[] { T };
        FuncUsages["fn:exists"] = new StreamUsage[] { I };
        FuncUsages["fn:filter"] = new StreamUsage[] { N, I };
        FuncUsages["fn:fold-left"] = new StreamUsage[] { N, A, I };
        FuncUsages["fn:fold-right"] = new StreamUsage[] { N, A, I };
        FuncUsages["fn:for-each"] = new StreamUsage[] { N, I };
        FuncUsages["fn:for-each-pair"] = new StreamUsage[] { N, N, I };
        FuncUsages["fn:function-lookup"] = new StreamUsage[] { A, A };
        FuncUsages["fn:generate-id"] = new StreamUsage[] { I };
        FuncUsages["fn:has-children"] = new StreamUsage[] { I };
        FuncUsages["fn:head"] = new StreamUsage[] { T };
        FuncUsages["fn:id"] = new StreamUsage[] { A, N };
        FuncUsages["fn:idref"] = new StreamUsage[] { A, N };
        FuncUsages["fn:in-scope-prefixes"] = new StreamUsage[] { I };
        FuncUsages["fn:innermost"] = new StreamUsage[] { N };
        FuncUsages["fn:insert-before"] = new StreamUsage[] { T, A, T };
        FuncUsages["fn:key"] = new StreamUsage[] { A, A, N };
        FuncUsages["fn:lang"] = new StreamUsage[] { A, I };
        FuncUsages["fn:local-name"] = new StreamUsage[] { I };
        FuncUsages["fn:name"] = new StreamUsage[] { I };
        FuncUsages["fn:namespace-uri"] = new StreamUsage[] { I };
        FuncUsages["fn:namespace-uri-for-prefix"] = new StreamUsage[] { A, I };
        FuncUsages["fn:nilled"] = new StreamUsage[] { I };
        FuncUsages["fn:node-name"] = new StreamUsage[] { I };
        FuncUsages["fn:not"] = new StreamUsage[] { I };
        FuncUsages["fn:one-or-more"] = new StreamUsage[] { T };
        FuncUsages["fn:path"] = new StreamUsage[] { N };
        FuncUsages["fn:remove"] = new StreamUsage[] { T, A };
        FuncUsages["fn:resolve-QName"] = new StreamUsage[] { A, I };
        FuncUsages["fn:reverse"] = new StreamUsage[] { N };
        FuncUsages["fn:subsequence"] = new StreamUsage[] { T, A, A };
        FuncUsages["fn:tail"] = new StreamUsage[] { T };
        FuncUsages["fn:trace"] = new StreamUsage[] { T, A };
        FuncUsages["fn:unordered"] = new StreamUsage[] { T };
        FuncUsages["fn:unparsed-entity-public-id"] = new StreamUsage[] { A, I };
        FuncUsages["fn:unparsed-entity-uri"] = new StreamUsage[] { A, I };
        FuncUsages["fn:zero-or-one"] = new StreamUsage[] { T };
        // The map and array functions, exactly as the proformas of section 19.8.9
        // give them: a map or array operand is function(*)-typed, so its usage is
        // inspection (type-determined usage of section 19.4), never absorption. An
        // arity-dependent entry lists the longest form.
        FuncUsages["map:contains"] = new StreamUsage[] { I, A };
        FuncUsages["map:entry"] = new StreamUsage[] { A, N };
        FuncUsages["map:find"] = new StreamUsage[] { I, A };
        FuncUsages["map:for-each"] = new StreamUsage[] { I, I };
        FuncUsages["map:get"] = new StreamUsage[] { I, A };
        FuncUsages["map:keys"] = new StreamUsage[] { I };
        FuncUsages["map:merge"] = new StreamUsage[] { I, I };
        FuncUsages["map:put"] = new StreamUsage[] { I, A, N };
        FuncUsages["map:remove"] = new StreamUsage[] { I, A };
        FuncUsages["map:size"] = new StreamUsage[] { I };
        FuncUsages["array:append"] = new StreamUsage[] { I, N };
        FuncUsages["array:filter"] = new StreamUsage[] { I, I };
        FuncUsages["array:flatten"] = new StreamUsage[] { A };
        FuncUsages["array:fold-left"] = new StreamUsage[] { I, N, I };
        FuncUsages["array:fold-right"] = new StreamUsage[] { I, N, I };
        FuncUsages["array:for-each"] = new StreamUsage[] { I, I };
        FuncUsages["array:for-each-pair"] = new StreamUsage[] { I, I, I };
        FuncUsages["array:get"] = new StreamUsage[] { I, A };
        FuncUsages["array:head"] = new StreamUsage[] { I };
        FuncUsages["array:insert-before"] = new StreamUsage[] { I, A, N };
        FuncUsages["array:join"] = new StreamUsage[] { I };
        FuncUsages["array:put"] = new StreamUsage[] { I, I, N };
        FuncUsages["array:remove"] = new StreamUsage[] { I, A };
        FuncUsages["array:reverse"] = new StreamUsage[] { I };
        FuncUsages["array:size"] = new StreamUsage[] { I };
        FuncUsages["array:sort"] = new StreamUsage[] { I, A, I };
        FuncUsages["array:subarray"] = new StreamUsage[] { I, A, A };
        FuncUsages["array:tail"] = new StreamUsage[] { I };

        foreach (var s in new string[] { "QName", "abs", "adjust-date-to-timezone", "adjust-dateTime-to-timezone", "adjust-time-to-timezone", "analyze-string", "available-environment-variables", "avg", "ceiling", "codepoint-equal", "codepoints-to-string", "collation-key", "collection", "compare", "concat", "contains", "copy-of", "current-date", "current-dateTime", "current-output-uri", "current-time", "data", "dateTime", "day-from-date", "day-from-dateTime", "days-from-duration", "deep-equal", "default-collation", "distinct-values", "doc", "doc-available", "element-available", "encode-for-uri", "ends-with", "environment-variable", "escape-html-uri", "false", "floor", "format-date", "format-dateTime", "format-integer", "format-number", "format-time", "function-arity", "function-available", "function-name", "hours-from-dateTime", "hours-from-duration", "hours-from-time", "implicit-timezone", "index-of", "iri-to-uri", "json-to-xml", "json-doc", "parse-json", "local-name-from-QName", "lower-case", "matches", "max", "min", "minutes-from-dateTime", "minutes-from-duration", "minutes-from-time", "month-from-date", "month-from-dateTime", "months-from-duration", "namespace-uri-from-QName", "normalize-space", "normalize-unicode", "number", "parse-xml", "parse-xml-fragment", "prefix-from-QName",
                                                                                    // fn:random-number-generator($seed as xs:anyAtomicType?) takes an
                                                                                    // atomic seed, so its one argument is absorption (section 19.4)
                                                                                    "random-number-generator", "regex-group", "replace", "resolve-uri", "round", "round-half-to-even", "seconds-from-dateTime", "seconds-from-duration", "seconds-from-time", "serialize", "snapshot", "starts-with", "static-base-uri", "stream-available", "string", "string-join", "string-length", "string-to-codepoints", "substring", "substring-after", "substring-before", "sum", "system-property", "timezone-from-date", "timezone-from-dateTime", "timezone-from-time", "tokenize", "translate", "true", "type-available", "unparsed-text", "unparsed-text-available", "unparsed-text-lines", "upper-case", "uri-collection", "xml-to-json", "year-from-date", "year-from-dateTime", "years-from-duration" })
            AbsorbingFuncs.Add("fn:" + s);
        foreach (var s in new string[] { "acos", "asin", "atan", "atan2", "cos", "exp", "exp10", "log", "log10", "pi", "pow", "sin", "sqrt", "tan" })
            AbsorbingFuncs.Add("math:" + s);

        foreach (var s in new string[] { "base-uri", "copy-of", "data", "document-uri", "generate-id", "has-children", "local-name", "name", "namespace-uri", "nilled", "node-name", "number", "path", "snapshot", "string", "string-length" })
            ContextDefaults["fn:" + s] = new ContextDefault(0, false);
        ContextDefaults["fn:element-with-id"] = new ContextDefault(1, false);
        ContextDefaults["fn:id"] = new ContextDefault(1, false);
        ContextDefaults["fn:idref"] = new ContextDefault(1, false);
        ContextDefaults["fn:lang"] = new ContextDefault(1, false);
        ContextDefaults["fn:key"] = new ContextDefault(2, true);
        ContextDefaults["fn:unparsed-entity-public-id"] = new ContextDefault(1, true);
        ContextDefaults["fn:unparsed-entity-uri"] = new ContextDefault(1, true);
    }

    private static readonly XPathStreamability Instance = new XPathStreamability();

    private XPathStreamability()
    {}


    internal static string? GetBuiltinName(XdmQName name)
    {
        string ns = name.NamespaceUri;
        string prefix;
        if (XdmConstants.NsFn.Equals(ns))
            prefix = "fn:";
        else
            if (FunctionLibrary.NsMap.Equals(ns))
                prefix = "map:";
            else
                if (FunctionLibrary.NsArray.Equals(ns))
                    prefix = "array:";
                else
                    if (FunctionLibrary.NsMath.Equals(ns))
                        prefix = "math:";
                    else
                        if (XdmConstants.NsXs.Equals(ns))
                            prefix = "xs:";
                        else
                            return null;
        return prefix + name.LocalName;
    }

    private static bool IsFocusDependentImpl(XdmQName name, int arity)
    {
        var nameText = GetBuiltinName(name);
        if (nameText == null)
            return false;
        if (FocusFuncs.Contains(nameText))
            return true;
        // Short forms on the context item that the call rules handle themselves
        if (arity == 0 && nameText is "fn:root" or "fn:normalize-space")
            return true;
        ContextDefault? @default = ContextDefaults.GetValueOrDefault(nameText);
        return @default != null && @default.Arity == arity;
    }

    internal static StreamUsage[]? GetFunctionUsages(string name, int arity)
    {
        var sig = FuncUsages.GetValueOrDefault(name);
        if (sig != null)
        {
            StreamUsage[] ret = new StreamUsage[arity];
            for (int i = 0; i < arity; ++i)
            {
                // Variadic tails repeat the last declared usage
                ret[i] = i < sig.Length ? sig[i] : sig[sig.Length - 1];
            }
            return ret;
        }
        if (AbsorbingFuncs.Contains(name))
        {
            StreamUsage[] ret = new StreamUsage[arity];
            for (int i = 0; i < arity; ++i)
                ret[i] = A;
            return ret;
        }
        if (name.StartsWith("xs:", StringComparison.Ordinal))
        {
            // A constructor function: section 19.8.8.13 gives its single argument
            // absorption
            return arity == 1 ? new StreamUsage[] { A } : null;
        }
        return null;
    }

    private static bool IsPlaceholder(IExpr expr)
    {
        return expr is IExpr.PlaceholderExpr;
    }

    private static bool HasPlaceholder(List<IExpr> args)
    {
        foreach (var arg in args)
            if (IsPlaceholder(arg))
                return true;
        return false;
    }

    private static bool IsStepChildless(Axis? axis, NodeTest? test)
    {
        if (axis == Axis.Attribute || axis == Axis.Namespace)
            return true;
        return (test!.Kind) switch
        {
            NodeTestKind.Text or NodeTestKind.Comment or NodeTestKind.ProcessingInstruction or NodeTestKind.Attribute or NodeTestKind.NamespaceNode => true,
                _ => false,
        };
    }

    private static bool IsStepSelectingElements(Axis? axis, NodeTest? test)
    {
        if (axis == Axis.Attribute || axis == Axis.Namespace)
            return false;
        return (test!.Kind) switch
        {
            NodeTestKind.Text or NodeTestKind.Comment or NodeTestKind.ProcessingInstruction or NodeTestKind.Attribute or NodeTestKind.NamespaceNode or NodeTestKind.SchemaAttribute or NodeTestKind.Document => false,
                _ => true,
        };
    }

    private static bool IsStepSelectingElements(IExpr.StepExpr step)
    {
        if (step.Postfix != null)
            return true;
        return IsStepSelectingElements(step.Axis, step.Test);
    }

    private static bool IsDocElementTestImpl(SeqType type)
    {
        var itemType = type.ItemType;
        if (type.Empty || itemType == null || itemType.Kind != ItemType.ItemKind.Node)
            return false;
        var test = itemType.NodeTest;
        return test != null && test.Kind == NodeTestKind.Document && test.Inner != null;
    }



    internal static bool IsFocusDependent(XdmQName name, int arity)
    {
        return IsFocusDependentImpl(name, arity);
    }


    internal static List<IExpr> GetArgumentsWithDefault(string name, List<IExpr> args)
    {
        ContextDefault? @default = ContextDefaults.GetValueOrDefault(name);
        if (@default == null || args.Count != @default.Arity)
            return args;
        List<IExpr> ret = new(args);
        ret.Add(@default.Root ? new IExpr.PathExpr(null, true, new())
                                                            : new IExpr.ContextItemExpr());
        return ret;
    }

    internal static bool IsDocElementTest(SeqType type)
    {
        return IsDocElementTestImpl(type);
    }

    /// <summary>
    /// Push the direct operand expressions of a node onto the work stack of
    /// boolean): the arguments of a
    /// call, the body of an inline function, the binding expressions and the
    /// body of <code>for</code>/<code>let</code>/quantified expressions, the
    /// start, predicates and postfix expressions of the steps of a path (the
    /// steps themselves carry no expression otherwise), and so on. The order in
    /// which they are pushed is not significant for the search.
    /// </summary>
    private static void PushChildren(IExpr expr, Stack<IExpr> stack, bool skipPredicates)
    {
        switch (expr)
        {
            case IExpr.LiteralExpr e :
            {
                // no children
            }
break;
            case IExpr.VarRefExpr e :
            {
                // no children
            }
break;
            case IExpr.ContextItemExpr e :
            {
                // no children
            }
break;
            case IExpr.PlaceholderExpr e :
            {
                // no children
            }
break;
            case IExpr.NamedFunctionRefExpr e :
            {
                // no children
            }
break;
            case IExpr.FunctionCallExpr e : foreach (var pushed in e.Args) stack.Push(pushed);
break;
            case IExpr.InlineFunctionExpr e : stack.Push(e.Body);
break;
            case IExpr.DynamicCallExpr e :
            {
                stack.Push(e.Base);
                foreach (var pushed in e.Args) stack.Push(pushed);
            }
break;
            case IExpr.SequenceExpr e : foreach (var pushed in e.Items) stack.Push(pushed);
break;
            case IExpr.BinaryExpr e :
            {
                stack.Push(e.Left);
                stack.Push(e.Right);
            }
break;
            case IExpr.UnaryExpr e : stack.Push(e.Operand);
break;
            case IExpr.ComparisonExpr e :
            {
                stack.Push(e.Left);
                stack.Push(e.Right);
            }
break;
            case IExpr.SetExpr e :
            {
                stack.Push(e.Left);
                stack.Push(e.Right);
            }
break;
            case IExpr.RangeExpr e :
            {
                stack.Push(e.From);
                stack.Push(e.To);
            }
break;
            case IExpr.StringConcatExpr e : foreach (var pushed in e.Parts) stack.Push(pushed);
break;
            case IExpr.IfExpr e :
            {
                stack.Push(e.Condition);
                stack.Push(e.ThenExpr);
                stack.Push(e.ElseExpr);
            }
break;
            case IExpr.ForExpr e :
            {
                foreach (var binding in e.Bindings)
                    stack.Push(binding.Expr);
                stack.Push(e.Body);
            }
break;
            case IExpr.LetExpr e :
            {
                foreach (var binding in e.Bindings)
                    stack.Push(binding.Expr);
                stack.Push(e.Body);
            }
break;
            case IExpr.QuantifiedExpr e :
            {
                foreach (var binding in e.Bindings)
                    stack.Push(binding.Expr);
                stack.Push(e.Satisfies);
            }
break;
            case IExpr.SimpleMapExpr e : foreach (var pushed in e.Steps) stack.Push(pushed);
break;
            case IExpr.PathExpr e :
            {
                if (e.Start != null)
                    stack.Push(e.Start);
                foreach (var step in e.Steps)
                {
                    if (!skipPredicates)
                        foreach (var pushed in step.Predicates) stack.Push(pushed);
                    if (step.Postfix != null)
                        stack.Push(step.Postfix);
                }
            }
break;
            case IExpr.FilterExpr e :
            {
                stack.Push(e.Primary);
                if (!skipPredicates)
                    foreach (var pushed in e.Predicates) stack.Push(pushed);
            }
break;
            case IExpr.InstanceOfExpr e : stack.Push(e.Operand);
break;
            case IExpr.TreatExpr e : stack.Push(e.Operand);
break;
            case IExpr.CastExpr e : stack.Push(e.Operand);
break;
            case IExpr.MapConstructorExpr e :
            {
                foreach (var pushed in e.Keys) stack.Push(pushed);
                foreach (var pushed in e.Values) stack.Push(pushed);
            }
break;
            case IExpr.ArrayConstructorExpr e : foreach (var pushed in e.Items) stack.Push(pushed);
break;
            case IExpr.LookupExpr e :
            {
                if (e.Base != null)
                    stack.Push(e.Base);
                if (e.Key != null)
                    stack.Push(e.Key);
            }
break;
        }
    }

    /// <summary>Iterative search over an expression tree.</summary>
    private static bool ContainsMatch(IExpr expr, Predicate<IExpr> test, bool skipPredicates)
    {
        Stack<IExpr> stack = new();
        stack.Push(expr);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            if (test(cur))
                return true;
            PushChildren(cur, stack, skipPredicates);
        }
        return false;
    }

    private static bool IsChildlessImpl(IExpr expr, StreamContext? env)
    {
        Stack<IExpr> stack = new();
        stack.Push(expr);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            var leafOK = IsLeafChildless(cur, stack, env);
            if (!leafOK)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Decide one expression of the childless walk: false if it is not childless, true if it is or if its
    /// relevant operands were pushed onto the stack to be decided.
    /// </summary>
    private static bool IsLeafChildless(IExpr cur, Stack<IExpr> stack, StreamContext? env)
    {
        switch (cur)
        {
            case IExpr.ContextItemExpr:
                return env != null && env.IsContextChildless;
            case IExpr.LiteralExpr:
                return true;
            // The flag only decides whether absorbing a streamed operand has to read
            // the input, and a variable not bound to a streaming parameter is
            // grounded - nothing it holds can move the stream
            case IExpr.VarRefExpr e:
                return env == null || !env.IsStreamingParam(e.Name);
            case IExpr.PathExpr e:
            {
                if (e.Steps.Count == 0)
                    return false;
                var last = e.Steps[e.Steps.Count - 1];
                return last.Postfix == null && IsStepChildless(last.Axis, last.Test);
            }
            case IExpr.FilterExpr e:
                stack.Push(e.Primary);
                return true;
            case IExpr.SimpleMapExpr e:
                // The value of A!B is the value of the last step
                if (e.Steps.Count == 0)
                    return false;
                stack.Push(e.Steps[e.Steps.Count - 1]);
                return true;
            case IExpr.SetExpr e:
                // intersect and except yield a subset of the left operand
                stack.Push(e.Left);
                if (e.Op == IExpr.SetExpr.SetOp.Union)
                    stack.Push(e.Right);
                return true;
            case IExpr.IfExpr e:
                stack.Push(e.ThenExpr);
                stack.Push(e.ElseExpr);
                return true;
            case IExpr.SequenceExpr e:
                if (e.Items.Count == 0)
                    return false;
                foreach (var item in e.Items)
                    stack.Push(item);
                return true;
            case IExpr.BinaryExpr or IExpr.UnaryExpr or IExpr.ComparisonExpr or IExpr.StringConcatExpr or IExpr.RangeExpr
                or IExpr.CastExpr or IExpr.InstanceOfExpr or IExpr.MapConstructorExpr or IExpr.ArrayConstructorExpr
                or IExpr.InlineFunctionExpr or IExpr.NamedFunctionRefExpr:
                return true;
            case IExpr.FunctionCallExpr e:
            {
                var name = GetBuiltinName(e.Name);
                // Stylesheet and extension functions may return streamed nodes: section 19.8.1
                // only permits the downgrade on a static type, so those calls are not childless.
                if (name == null)
                    return false;
                if (NodeReturningFuncs.Contains(name))
                    return false;
                if (name == "fn:current")
                    return env != null && env.IsCurrentChildless;
                // Everything else in the catalogue is atomic
                return true;
            }
            default:
                return false;
        }
    }

    private static bool IsStaticNumeric(IExpr expr)
    {
        IExpr cur = expr;
        while (cur is IExpr.FilterExpr filter)
            cur = filter.Primary;
          switch (cur)
        {
            case IExpr.LiteralExpr e : return e.Value.IsNumeric;
            case IExpr.BinaryExpr e : return e.Op != BinaryOp.And && e.Op != BinaryOp.Or;
            case IExpr.UnaryExpr e : return true;
            case IExpr.RangeExpr e : return true;
            case IExpr.FunctionCallExpr e :
            {
                var nameText = GetBuiltinName(e.Name);
                return nameText != null && NumericFuncs.Contains(nameText);
            }
            default : return false;
        }
    }

    private static bool IsStaticNumericLoose(IExpr expr)
    {
        if (IsStaticNumeric(expr))
            return true;
        if (expr is IExpr.FunctionCallExpr call)
        {
            var nameText = GetBuiltinName(call.Name);
            if ("fn:data".Equals(nameText) || "fn:string-to-codepoints".Equals(nameText))
                return true;
        }
        return expr is IExpr.VarRefExpr;
    }

    private static bool IsFocusFree(IExpr expr)
    {
        return !ContainsMatch(expr, x =>(x) switch
        {
            IExpr.ContextItemExpr e => true,
            // A relative path is rooted at the context item; an absolute one still
            // needs the focus to find its root
            IExpr.PathExpr e => true, IExpr.FunctionCallExpr e => IsFocusDependentImpl(e.Name, e.Args .Count), IExpr.NamedFunctionRefExpr e => IsFocusDependentImpl(e.Name, e.Arity), _ => false, }, false);
    }

    /// <summary>
    /// The "static type is numeric and the predicate does not depend on the focus"
    /// test of sections 19.8.8.8 and 19.8.8.9: a predicate such as
    /// <code>[1]</code> or <code>[$i+1]</code> selects at most one node.
    /// </summary>
    private static bool IsNumericFocusFree(IExpr predicate)
    {
        return IsStaticNumeric(predicate) && IsFocusFree(predicate);
    }

    private static bool IsPositionalCall(XdmQName name)
    {
        var nameText = GetBuiltinName(name);
        return "fn:position".Equals(nameText) || "fn:last".Equals(nameText) || "fn:function-lookup".Equals(nameText);
    }

    /// <summary>
    /// The non-positional predicate test of section 19.8.10: no call to
    /// <code>position</code>, <code>last</code> or <code>function-lookup</code>
    /// outside a nested predicate, and a static type that cannot be numeric.
    /// </summary>
    private static bool IsNonPositional(IExpr predicate)
    {
        if (IsStaticNumericLoose(predicate))
            return false;
        return !ContainsMatch(predicate, x =>(x) switch
        {
            IExpr.FunctionCallExpr e => IsPositionalCall(e.Name), IExpr.NamedFunctionRefExpr e => IsPositionalCall(e.Name), _ => false, }, true);
    }

    private static bool MentionsStreamingParam(IExpr expr, StreamContext env)
    {
        if (!env.HasStreamingParams)
            return false;
        return ContainsMatch(expr, x => x is IExpr.VarRefExpr @ref && env.IsStreamingParam(@ref.Name), false);
    }

    private static bool IsBaseMapOrArray(IExpr @base, StreamContext env)
    {
        return (@base) switch
        {
            IExpr.MapConstructorExpr e => true,
                IExpr.ArrayConstructorExpr e => true,
                IExpr.VarRefExpr e => env.IsMapArrayVariable(e.Name),
                _ => false,
        };
    }

    private static bool IsStartRootedPath(IExpr start)
    {
        Stack<IExpr> stack = new();
        stack.Push(start);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            // A function call is either a FunctionCallP (doc/id/element-with-id/key/
            // root), which is a RootedPath, or a name the pattern grammar cannot
            // derive at all
            if (cur is IExpr.VarRefExpr || cur is IExpr.FunctionCallExpr)
                return true;
            if (cur is IExpr.FilterExpr filter)
                stack.Push(filter.Primary);
            else
                if (cur is IExpr.SetExpr set)
                {
                    stack.Push(set.Left);
                    stack.Push(set.Right);
                }
                else
                    if (cur is IExpr.PathExpr path && path.Start != null)
                        stack.Push(path.Start);
        }
        return false;
    }

    private static bool IsStartNeverPattern(IExpr start)
    {
        return (start) switch
        {
            IExpr.SequenceExpr e => true,
                IExpr.RangeExpr e => true,
                IExpr.BinaryExpr e => true,
                IExpr.UnaryExpr e => true,
                IExpr.ComparisonExpr e => true,
                IExpr.StringConcatExpr e => true,
                IExpr.IfExpr e => true,
                IExpr.ForExpr e => true,
                IExpr.LetExpr e => true,
                IExpr.QuantifiedExpr e => true,
                IExpr.MapConstructorExpr e => true,
                IExpr.ArrayConstructorExpr e => true,
                IExpr.InlineFunctionExpr e => true,
                IExpr.SimpleMapExpr e => true,
                IExpr.CastExpr e => true,
                IExpr.InstanceOfExpr e => true,
                IExpr.TreatExpr e => true,
            // go-xslt lists the arrow expression here; the parser of phoxtrot
            // desugars "x => $f()" to a dynamic call, and the pattern grammar has
            // no dynamic call either
            IExpr.DynamicCallExpr e => true,
                _ => false,
        };
    }

    /// <summary>
    /// The general streamability rules of section 19.8.1.
    /// <para/>
    /// The distinction drawn throughout this analysis is between "the
    /// Recommendation says no" and "this analysis could not prove yes", and it is
    /// drawn here by a single structural fact: the first loop returns early for
    /// any operand that is itself roaming or free-ranging, which is how an
    /// inconclusive sub-analysis propagates. Every clause reached after that loop
    /// has a fully classified operand list in hand, and the verdict it reaches is
    /// a positive finding about the stylesheet. Only the clauses whose text is
    /// likewise unconditional mark the context as definite.
    /// </summary>
    private static PostureSweep ApplyGeneralRulesImpl(List<StreamOperand> operands, bool maxCardOne, StreamContext? env)
    {
        if ((operands.Count == 0))
            return Gm;

        // The potentially consuming operands with their adjusted sweep
        List<StreamOperand> pc = new();
        List<Sweep> pCSweeps = new();
        foreach (var op in operands)
        {
            if (op.Sweep == Sweep.FreeRanging || op.Posture == Posture.Roaming)
                return Rf;
            Sweep sweep;
            if (op.Posture == Posture.Grounded)
                sweep = op.Sweep;
            else
            {
                StreamUsage usage = op.Usage;
                if (usage == StreamUsage.Absorption && op.Childless)
                    usage = StreamUsage.Inspection;
                switch (usage)
                {
                    case StreamUsage.Absorption:
                        // Climbing+absorption is free-ranging: reading the subtree of an
                        // ancestor means re-reading what the stream already passed. That is
                        // the Climbing/Absorption cell of the "adjusted sweep" table of
                        // section 19.8.1, which has no escape clause.
                        if (op.Posture == Posture.Climbing)
                        {
                            if (env != null)
                                env.MarkDefinite();
                            return Rf;
                        }
                        sweep = Sweep.Consuming;
                        break;
                    case StreamUsage.Inspection:
                    case StreamUsage.Transmission:
                        sweep = op.Sweep;
                        break;
                    default:
                        // Navigation over a streamed node: the Navigation column of the
                        // table is free-ranging for every non-grounded posture. Reported as
                        // the verdict of the Recommendation only when the navigation usage is
                        // one it states (fn:reverse, fn:innermost, map entry values, ...);
                        // navigation reached any other way is this analysis declining to
                        // guess.
                        if (op.RecUsage && env != null)
                            env.MarkDefinite();
                        return Rf;
                }
            }
            if (sweep == Sweep.Consuming ||
                (op.Usage == StreamUsage.Transmission && op.Posture != Posture.Grounded))
            {
                pc.Add(op);
                pCSweeps.Add(sweep);
            }
        }

        if ((pc.Count == 0))
            return Gm;

        if (pc.Count == 1)
        {
            var op = pc[0];
            Sweep sweep = pCSweeps.FirstOrDefault();
            if (op.HigherOrder)
            {
                // "If exactly one operand o is potentially consuming: if o is a
                // higher-order operand of C, then roaming and free-ranging."
                if (env != null)
                    env.MarkDefinite();
                return Rf;
            }
            if (op.Usage == StreamUsage.Absorption || op.Usage == StreamUsage.Inspection)
                return new PostureSweep(Posture.Grounded, Sweep.Consuming);
            if (maxCardOne && op.Posture == Posture.Crawling)
                return new PostureSweep(Posture.Striding, sweep);
            return new PostureSweep(op.Posture, sweep);
        }

        int choice = pc.FirstOrDefault()!.Choice;
        if (choice != 0)
        {
            bool allSame = true;
            foreach (var op in pc)
                if (op.Choice != choice)
                {
                    allSame = false;
                    break;
                }
            if (allSame)
            {
                List<PostureSweep> items = new();
                for (int i = 0; i < pc.Count; ++i)
                    items.Add(new PostureSweep(pc[i].Posture, pCSweeps[i]));
                return CombineChoice(items);
            }
        }

        // All motionless with one common posture: e.g. (@a, @b), which can only
        // happen when every one of them has usage transmission
        Posture firstType = pc[0].Posture;
        for (int i = 0; i < pc.Count; ++i)
            if (pCSweeps[i] != Sweep.Motionless || pc[i].Posture != firstType)
            {
                // The last bullet of "If more than one operand is potentially
                // consuming", reached only after the choice-group and the
                // all-motionless bullets declined: two operands were proven to move
                // the stream
                if (env != null)
                    env.MarkDefinite();
                return Rf;
            }
        return new PostureSweep(firstType, Sweep.Motionless);
    }

    /// <summary>
    /// The choice-operand-group clause: the posture is the combined posture of the
    /// group and the sweep its widest. Grounded members contribute no streamed
    /// nodes, so they do not conflict with a streamed posture; two different
    /// streamed postures do (section 19.8.1 note: "if (X) then @name else name is
    /// guaranteed streamable").
    /// </summary>
    private static PostureSweep CombineChoice(List<PostureSweep> items)
    {
        Posture posture = Posture.Grounded;
        bool seen = false;
        Sweep sweep = Sweep.Motionless;
        foreach (var item in items)
        {
            sweep = sweep.GetWider(item.Sweep);
            if (item.Posture == Posture.Grounded)
                continue;
            if (!seen)
            {
                posture = item.Posture;
                seen = true;
            }
            else
                if (posture != item.Posture)
                    return Rf;
        }
        return new PostureSweep(posture, sweep);
    }


    private static StreamContext FocusOn(IExpr @base, StreamContext env)
    {
        StreamContext ret = env.Clone;
        ret.SetContextChildless(IsChildlessImpl(@base, env));
        ret.SetContextDocument(false);
        ret.SetFocusReset(true);
        return ret;
    }

    /// <summary>
    /// Classify an expression as an operand in a given usage, with the
    /// childless flag set where the expression can be proven to yield only
    /// childless items.
    /// </summary>
    private static StreamOperand OpImpl(IExpr expr, Posture cp, StreamContext env, StreamUsage usage)
    {
        return StreamOperand.Of(ExprImpl(expr, cp, env), usage).WithChildless(IsChildlessImpl(expr, env));
    }

    /// <summary>
    /// The general rules (section 19.8.1) for a construct with one operand of
    /// the given usage.
    /// </summary>
    private static PostureSweep One(IExpr expr, Posture cp, StreamContext env, StreamUsage usage)
    {
        return ApplyGeneralRulesImpl([OpImpl(expr, cp, env, usage)], false, env);
    }

    /// <summary>
    /// The general rules (section 19.8.1) for a construct with two operands of
    /// the same usage, e.g. an arithmetic or comparison expression.
    /// </summary>
    private static PostureSweep Pair(IExpr left, IExpr right, Posture cp, StreamContext env, StreamUsage usage)
    {
        return ApplyGeneralRulesImpl([OpImpl(left, cp, env, usage), OpImpl(right, cp, env, usage)], false, env);
    }

    /// <summary>
    /// The general rules (section 19.8.1) for a construct whose operands all
    /// have the same usage. An empty list gives grounded and motionless.
    /// </summary>
    private static PostureSweep List(List<IExpr> exprs, Posture cp, StreamContext env, StreamUsage usage)
    {
        List<StreamOperand> ops = new();
        foreach (var expr in exprs)
            ops.Add(OpImpl(expr, cp, env, usage));
        return ApplyGeneralRulesImpl(ops, false, env);
    }

    /// <summary>Section 19.8.8.4 for union, intersect and except.</summary>
    private static PostureSweep UnionLike(IExpr left, IExpr right, Posture cp, StreamContext env, bool subset)
    {
        PostureSweep l = ExprImpl(left, cp, env);
        PostureSweep r = ExprImpl(right, cp, env);
        Posture lp = l.Posture;
        Posture rp = r.Posture;
        if (!l.IsStreamable || !r.IsStreamable)
            return Rf;
        if (lp == Posture.Grounded && l.Sweep == Sweep.Motionless)
        {
            if (subset)
            {
                // Nothing streamed survives a subset of a grounded sequence
                return new PostureSweep(lp, l.Sweep .GetWider(r.Sweep));
            }
            return r;
        }
        if (rp == Posture.Grounded && r.Sweep == Sweep.Motionless)
            return l;
        Sweep wider = l.Sweep .GetWider(r.Sweep);
        if (subset)
            return new PostureSweep(lp, wider);
        if (lp == Posture.Climbing && rp == Posture.Climbing)
            return new PostureSweep(Posture.Climbing, wider);
        if ((lp == Posture.Striding || lp == Posture.Crawling) &&
            (rp == Posture.Striding || rp == Posture.Crawling))
            return new PostureSweep(Posture.Crawling, wider);
        return Rf;
    }

    /// <summary>The predicate clause of a scanning expression: motionless (with a striding focus) and non-positional.</summary>
    private static bool IsPredicateScanning(IExpr predicate, StreamContext env)
    {
        if (!IsNonPositional(predicate))
            return false;
        PostureSweep ps = ExprImpl(predicate, Posture.Striding, env.AsInHigherOrder);
        return ps.Sweep == Sweep.Motionless && ps.Posture != Posture.Roaming;
    }

    /// <summary>The AxisStep clause of section 19.8.8.7: a downward axis whose every predicate is motionless and non-positional.</summary>
    private static bool IsStepScanning(IExpr.StepExpr step, StreamContext env)
    {
        if (step.Postfix != null)
            return false;
        switch (step.Axis)
        {
            case Axis.Child:
            case Axis.Descendant:
            case Axis.DescendantOrSelf:
            case Axis.Self:
                break;
            default:
                return false;
        }
        foreach (var predicate in step.Predicates)
            if (!IsPredicateScanning(predicate, env))
                return false;
        return true;
    }

    private static bool IsStartUnionScanning(IExpr start, StreamContext env)
    {
        Stack<IExpr> stack = new();
        stack.Push(start);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            if (cur is IExpr.SetExpr set && set.Op == IExpr.SetExpr.SetOp.Union)
            {
                stack.Push(set.Left);
                stack.Push(set.Right);
                continue;
            }
            if (!(cur is IExpr.PathExpr path))
                return false;
            // A RootedPath, or a shape the grammar cannot derive
            if (path.Start != null)
                return false;
            // With a non-document context item the leading "/" is root(self::node()),
            // which section 19.8.9.18 rewrites to a climb, and the rewritten
            // expression is no longer syntactically a pattern
            if (path.Absolute && !env.IsContextDocument)
                return false;
            foreach (var step in path.Steps)
                if (!IsStepScanning(step, env))
                    return false;
        }
        return true;
    }

    private static bool IsPrefixScanning(IExpr. PathExpr path, int upTo, StreamContext env)
    {
        if (path.Absolute && !env.IsContextDocument)
            return false;
        var start = path.Start;
        if (start != null &&
            !(start is IExpr.ContextItemExpr) &&
            !(start is IExpr.VarRefExpr) &&
            !IsStartUnionScanning(start, env))
            return false;
        for (int i = 0; i <= upTo; ++i)
            if (!IsStepScanning(path.Steps[i], env))
                return false;
        return true;
    }

    /// <summary>The table of section 19.8.8.8 plus its preceding special clauses.</summary>
    private static PostureSweep AxisStep(Posture cp, IExpr.StepExpr step, StreamContext env)
    {
        if (cp == Posture.Grounded)
            return Gm;
        if (cp == Posture.Roaming)
            return Rf;

        var axis = step.Axis!.Value;
        var test = step.Test!;
        bool selectsElements = IsStepSelectingElements(axis, test);

        // A numeric, focus-independent predicate on the descendant axis picks at
        // most one node, so the result strides instead of crawling - provided the
        // other predicates are motionless (checked below)
        var picksOne = false;
        if (cp == Posture.Striding && (axis == Axis.Descendant || axis == Axis.DescendantOrSelf))
            foreach (var predicate in step.Predicates)
                if (IsNumericFocusFree(predicate))
                    picksOne = true;

        Posture posture;
        Sweep sweep;
        switch (cp)
        {
            case Posture.Climbing:
                switch (axis)
                {
                    case Axis.Self:
                    case Axis.Parent:
                    case Axis.AncestorOrSelf:
                    case Axis.Ancestor:
                        posture = Posture.Climbing;
                        sweep = Sweep.Motionless;
                        break;
                    case Axis.Attribute:
                    case Axis.Namespace:
                        posture = Posture.Striding;
                        sweep = Sweep.Motionless;
                        break;
                    default:
                        return Rf;
                }
                break;
            case Posture.Striding:
                switch (axis)
                {
                    case Axis.Parent:
                    case Axis.AncestorOrSelf:
                    case Axis.Ancestor:
                        posture = Posture.Climbing;
                        sweep = Sweep.Motionless;
                        break;
                    case Axis.Self:
                    case Axis.Attribute:
                    case Axis.Namespace:
                        posture = Posture.Striding;
                        sweep = Sweep.Motionless;
                        break;
                    case Axis.Child:
                        posture = Posture.Striding;
                        sweep = Sweep.Consuming;
                        break;
                    case Axis.Descendant:
                    case Axis.DescendantOrSelf:
                        posture = selectsElements ? Posture.Crawling : Posture.Striding;
                        sweep = Sweep.Consuming;
                        break;
                    default:
                        return Rf;
                }
                break;
            case Posture.Crawling:
                switch (axis)
                {
                    case Axis.Parent:
                    case Axis.AncestorOrSelf:
                    case Axis.Ancestor:
                        posture = Posture.Climbing;
                        sweep = Sweep.Motionless;
                        break;
                    case Axis.Attribute:
                    case Axis.Namespace:
                        posture = Posture.Striding;
                        sweep = Sweep.Motionless;
                        break;
                    case Axis.Self:
                        posture = selectsElements ? Posture.Crawling : Posture.Striding;
                        sweep = Sweep.Motionless;
                        break;
                    default:
                        return Rf;
                }
                break;
            default:
                return Rf;
        }

        // Predicates on an axis step are assessed with the posture and node kind of
        // the step as context; any that is not motionless makes the step roam (the
        // rule of section 19.8.8.8, not the filter-expression rule)
        if (!(step.Predicates.Count == 0))
        {
            StreamContext predCtx = env.Clone;
            predCtx.SetContextPosture(posture);
            predCtx.SetContextDocument(false);
            predCtx.SetContextChildless(IsStepChildless(axis, test));
            // A predicate runs once per node of the step: a higher-order operand
            predCtx.SetInHigherOrder(true);
            foreach (var predicate in step.Predicates)
            {
                PostureSweep ps = ExprImpl(predicate, posture, predCtx);
                if (ps.Sweep != Sweep.Motionless || ps.Posture == Posture.Roaming)
                {
                    // "If the PredicateList contains a Predicate that is not motionless,
                    // then the sweep is free-ranging and the posture is roaming" - stated
                    // flatly, with no escape clause
                    env.MarkDefinite();
                    return Rf;
                }
            }
        }
        if (picksOne)
            return new PostureSweep(Posture.Striding, Sweep.Consuming);
        return new PostureSweep(posture, sweep);
    }

    /// <summary>Section 19.8.8.10 for a filter expression.</summary>
    private static PostureSweep ApplyPredicates(PostureSweep @base, List<IExpr> predicates, StreamContext env)
    {
        // A predicate runs once per item of the base: a higher-order operand
        env = env.AsInHigherOrder;
        Posture posture = @base.Posture;
        foreach (var predicate in predicates)
        {
            if (posture == Posture.Crawling && IsNumericFocusFree(predicate))
            {
                posture = Posture.Striding;
                continue;
            }
            PostureSweep ps = ExprImpl(predicate, posture, env);
            if (ps.Sweep != Sweep.Motionless || ps.Posture == Posture.Roaming)
            {
                // The last bullet of section 19.8.8.10, reached only after the two
                // recovering bullets declined
                env.MarkDefinite();
                return Rf;
            }
            // Posture and sweep of the base are unchanged by a motionless predicate
        }
        return new PostureSweep(posture, @base.Sweep);
    }

    private static bool IsDocumentElementStep(IExpr. PathExpr path, IExpr.StepExpr step, Posture posture, StreamContext env)
    {
        if (!env.IsDocumentElementAncestor ||
            !path.Absolute ||
            path.Start != null ||
            posture != Posture.Climbing ||
            step.Axis != Axis.Child ||
            step.Fused != null ||
            step.Test == null)
            return false;
        // Only the document element: a comment or processing instruction after
        // it has not been read yet
        NodeTestKind kind = step.Test.Kind;
        return kind == NodeTestKind.Name || kind == NodeTestKind.Element;
    }

    /// <summary>Path expressions (section 19.8.8.7) and axis steps (section 19.8.8.8).</summary>
    private static PostureSweep Path(IExpr. PathExpr path, Posture cp, StreamContext env)
    {
        var start = path.Start;
        List<IExpr.StepExpr> steps = path.Steps;
        Posture posture = cp;
        Sweep sweep = Sweep.Motionless;
        // A leading "/" resolved to the context item rather than to an upward
        // climb, which is what lets the remaining steps still qualify as a scanning
        // expression (//a inside xsl:source-document)
        bool rootCollapsed = !path.Absolute;
        Posture baseType = cp;

        if (start != null)
        {
            PostureSweep ps = ExprImpl(start, cp, env);
            posture = ps.Posture;
            sweep = ps.Sweep;
            baseType = posture;
        }
        else
            if (path.Absolute)
            {
                // Sections 19.8.8.7 and 19.8.9.18: "/" becomes root(self::node()),
                // which collapses to the context item when that is statically a
                // document node in a striding posture, and otherwise to
                // head(ancestor-or-self::node()) - climbing, so any following downward
                // step is roaming. That is the note of the specification that //a
                // streams only when the context item type is document-node().
                if (env.IsContextDocument && (cp == Posture.Striding || cp == Posture.Grounded))
                    rootCollapsed = true;
                else
                    if (cp == Posture.Grounded)
                        rootCollapsed = true;
                    else
                        posture = Posture.Climbing;
            }

        // "a/b/c" is a tree of binary expressions, (a/b)/c. Each binary level gets
        // its own provisional posture and its own scanning-expression
        // reassessment, so the walk reassesses after every step rather than once
        // over the whole path.
        for (int i = 0; i < steps.Count; ++i)
        {
            IExpr.StepExpr step = steps[i];
            PostureSweep stepPS;
            if (step.Postfix != null)
            {
                // A postfix step is evaluated with each item the preceding step
                // delivered as its focus, not with the outer focus of the path
                StreamContext stepEnv = i > 0 ? FocusOn(new IExpr.PathExpr(null, false, steps.GetRange(0, i)), env)
                                                                                          : env;
                PostureSweep postfixPS = ExprImpl(step.Postfix, posture, stepEnv);
                // In go-xslt the predicates of a postfix step are part of the postfix
                // expression (a filter expression); the AST of phoxtrot keeps them on the
                // step, so the filter-expression rule (section 19.8.8.10) is applied
                // here
                stepPS = (step.Predicates.Count == 0) ? postfixPS
                    : ApplyPredicates(postfixPS, step.Predicates, FocusOn(step.Postfix, stepEnv));
            }
            else
                if (i == 0 && IsDocumentElementStep(path, step, posture, env))
                {
                    // Not a rule of the specification: the document element of a
                    // streamed node that is no document node is one of its ancestors
                    // or itself
                    stepPS = AxisStep(posture, new IExpr.StepExpr(Axis.AncestorOrSelf, true, step.Test, step.Predicates, null), env);
                }
                else
                    stepPS = AxisStep(posture, step, env);
            posture = stepPS.Posture;
            sweep = sweep.GetWider(stepPS.Sweep);

            // Scanning-expression reassessment (section 19.8.8.8): a purely downward
            // path whose predicates are all motionless and non-positional can be
            // evaluated by testing each descendant as it streams past, so its
            // provisional roaming posture becomes crawling and its sweep is that
            // single pass. It belongs to the binary RelativePathExpr rule: a lone
            // AxisStep has no left operand and keeps the verdict of the table of
            // section 19.8.8.9.
            bool hasLeftOperand = i > 0 || start != null || path.Absolute;
            if (posture == Posture.Roaming &&
                hasLeftOperand &&
                rootCollapsed &&
                baseType != Posture.Roaming &&
                IsPrefixScanning(path, i, env))
            {
                posture = IsStepSelectingElements(step) ? Posture.Crawling : Posture.Striding;
                sweep = Sweep.Consuming;
            }
            if (posture == Posture.Roaming && start != null && IsStartRootedPath(start))
            {
                // No pattern equivalent to this expression can be motionless (section
                // 19.8.10, first condition), whatever the postures turned out to be -
                // the Note of section 19.8.8.8 says exactly this of
                // $node//section/head. A fact about how the expression is written, so
                // it is reportable.
                env.MarkDefinite();
            }
            if (posture == Posture.Roaming && start != null && IsStartNeverPattern(start))
            {
                // A scanning expression is defined as one "syntactically equivalent to
                // some motionless pattern", and the pattern grammar cannot derive this
                // start at any depth
                env.MarkDefinite();
            }
        }
        return new PostureSweep(posture, sweep);
    }

    /// <summary>Section 19.8.5.5 (shallow-descent) and section 19.8.5.6 (deep-descent).</summary>
    private static PostureSweep DescentCall(StreamFunctionSignature sig, List<IExpr> args, Posture cp, StreamContext env)
    {
        IExpr first = args[0];
        PostureSweep p0 = ApplyGeneralRulesImpl([StreamOperand.Of(ExprImpl(first, cp, env), sig.FirstAdjust)
                                                                                                                                                                            .WithChildless(IsChildlessImpl(first, env))], false, env);
        if (p0.Posture != Posture.Striding && p0.Posture != Posture.Grounded)
            return Rf;
        // The arguments after the first form a construct of their own, which may
        // not itself reach into the stream
        List<StreamOperand> rest = new();
        for (int i = 1; i < args.Count; ++i)
            rest.Add(OpImpl(args[i], cp, env, sig.GetUsage(i)));
        PostureSweep p1 = ApplyGeneralRulesImpl(rest, false, env);
        if (p1.Posture != Posture.Grounded)
            return Rf;
        Sweep s0 = p0.Sweep;
        Sweep s1 = p1.Sweep;
        if (s0 == Sweep.FreeRanging ||
            s1 == Sweep.FreeRanging ||
            (s0 == Sweep.Consuming && s1 == Sweep.Consuming))
            return Rf;
        if (p0.Posture == Posture.Grounded)
            return new PostureSweep(Posture.Grounded, s0.GetWider(s1));
        // A deep selection can return nodes nested inside one another
        Posture posture = sig.Category == StreamFunctionCategory.DeepDescent ? Posture.Crawling
            : p0.Posture;
        // The sweep stays s0 only where nothing that could carry a subtree can
        // reach the function - neither the declared parameter type nor the static
        // type of the argument. Otherwise the descent has to read into it.
        if (sig.FirstParamNodes && !IsChildlessImpl(first, env))
            return new PostureSweep(posture, Sweep.Consuming);
        return new PostureSweep(posture, s0);
    }

    /// <summary>
    /// The operands of a call to a stylesheet function (section 19.8.5): the
    /// first argument with the usage the caller determined from the category,
    /// every further argument with the type-determined usage of its parameter.
    /// </summary>
    private static List<StreamOperand> StylesheetOperands(StreamFunctionSignature sig, List<IExpr> args, Posture cp, StreamContext env, StreamUsage firstUsage)
    {
        List<StreamOperand> ret = new();
        for (int i = 0; i < args.Count; ++i)
            ret.Add(OpImpl(args[i], cp, env, i == 0 ? firstUsage : sig.GetUsage(i)));
        return ret;
    }

    /// <summary>A call to a stylesheet function (section 19.8.5).</summary>
    private static PostureSweep StylesheetCall(StreamFunctionSignature sig, List<IExpr> args, Posture cp, StreamContext env)
    {
        // "All function calls to zero-arity stylesheet functions are grounded and
        // motionless" - a streamed node can only reach a function through an
        // argument
        if ((args.Count == 0))
            return Gm;

        if (HasPlaceholder(args))
        {
            // Section 19.8.8.13: partially applying a declared-streamable function to
            // a supplied, non-grounded first argument would capture a streamed node in
            // the function item it produces
            if (sig.Streamable &&
                !IsPlaceholder(args[0]) &&
                ExprImpl(args[0], cp, env).Posture != Posture.Grounded)
                return Rf;
            List<StreamOperand> ops = new();
            for (int i = 0; i < args.Count; ++i)
                if (!IsPlaceholder(args[i]))
                    ops.Add(OpImpl(args[i], cp, env, sig.GetUsage(i)));
            return ApplyGeneralRulesImpl(ops, false, env);
        }

        // Every category but the two descent ones just re-labels the usage of the
        // first argument and hands the result to the general rules
        switch (sig.Category)
        {
            case StreamFunctionCategory.Unclassified:
                return ApplyGeneralRulesImpl(StylesheetOperands(sig, args, cp, env, sig.GetUsage(0)), false, env);
            case StreamFunctionCategory.Absorbing:
                // Section 19.8.5.2: absorption may not be applied to a crawling
                // sequence, whose members' subtrees can overlap
                if (ExprImpl(args[0], cp, env).Posture == Posture.Crawling)
                    return Rf;
                return ApplyGeneralRulesImpl(StylesheetOperands(sig, args, cp, env, StreamUsage.Absorption), false, env);
            case StreamFunctionCategory.Inspection:
                return ApplyGeneralRulesImpl(StylesheetOperands(sig, args, cp, env, StreamUsage.Inspection), false, env);
            case StreamFunctionCategory.Filter:
                return ApplyGeneralRulesImpl(StylesheetOperands(sig, args, cp, env, StreamUsage.Transmission), false, env);
            case StreamFunctionCategory.Ascent:
            {
                // Section 19.8.5.7: the call reports on ancestors, so it climbs -
                // provided nothing it does moves the stream at all. The general rules give
                // the sweep only: an inspected operand is always grounded there, so P0 of the
                // spec would always be grounded and navigation from the ancestors would pass
                // as motionless; the posture comes from the first argument itself
                PostureSweep ps = ApplyGeneralRulesImpl(StylesheetOperands(sig, args, cp, env, StreamUsage.Inspection), false, env);
                if (ps.Posture == Posture.Roaming || ps.Sweep != Sweep.Motionless)
                    return Rf;
                var first = ExprImpl(args[0], cp, env).Posture;
                if (first == Posture.Roaming)
                    return Rf;
                if (first == Posture.Grounded)
                    return Gm;
                return new PostureSweep(Posture.Climbing, Sweep.Motionless);
            }
            case StreamFunctionCategory.ShallowDescent:
            case StreamFunctionCategory.DeepDescent:
                return DescentCall(sig, args, cp, env);
            default:
                return Rf;
        }
    }

    /// <summary>Static function calls (section 19.8.9).</summary>
    private static PostureSweep FunctionCall(IExpr. FunctionCallExpr call, Posture cp, StreamContext env)
    {
        XdmQName name = call.Name;
        List<IExpr> args = call.Args;

        // Section 19.8.5: a call to a stylesheet function is classified from the
        // category the function declares, not from the built-in catalogue. A
        // stylesheet function may not be in a reserved namespace, so this lookup
        // can never shadow a built-in.
        var resolver = env.FunctionResolver;
        if (resolver != null && !XdmConstants.NsFn.Equals(name.NamespaceUri))
        {
            var sig = resolver(name, args.Count);
            if (sig != null)
                return StylesheetCall(sig, args, cp, env);
        }

        // Section 19.8.8.13: a partial application of a focus-dependent function is
        // roaming whenever the focus is streamed
        if (HasPlaceholder(args) && IsFocusDependentImpl(name, args.Count) && cp != Posture.Grounded)
            return Rf;

        var nameText = GetBuiltinName(name);
        if (nameText == null)
        {
            // Fail closed: an unknown function (a stylesheet function the resolver
            // does not know, an extension function) may do anything with a streamed
            // node
            return Rf;
        }

        // Short forms that default an argument to the context item (or to the
        // root) are analysed as the expanded call
        ContextDefault? @default = ContextDefaults.GetValueOrDefault(nameText);
        if (@default != null && args.Count == @default.Arity)
        {
            List<IExpr> newArgs = new(args);
            newArgs.Add(@default.Root ? new IExpr.PathExpr(null, true, new())
                                                                          : new IExpr.ContextItemExpr());
            args = newArgs;
        }

        switch (nameText)
        {
            case "fn:position":
            case "fn:current-grouping-key":
            case "fn:current-merge-group":
            case "fn:current-merge-key":
                return Gm;
            case "fn:last":
                // Section 19.8.9.14: usable only where the focus is grounded or
                // climbing. The rule reads only the context posture, so it cannot be
                // reached by failing to prove something.
                if (cp == Posture.Striding || cp == Posture.Crawling || cp == Posture.Roaming)
                {
                    env.MarkDefinite();
                    return Rf;
                }
                return Gm;
            case "fn:current":
            {
                // Section 19.8.9.3: motionless, with the posture the context item would
                // have at the top of the containing XPath expression - the focus the
                // instruction established. Striding is the fallback.
                var current = env.CurrentPosture;
                return new PostureSweep(current ?? Posture.Striding, Sweep.Motionless);
            }
            case "fn:current-group":
            {
                // Section 19.8.9.4: the posture and sweep of the select expression of
                // the containing xsl:for-each-group. A grounded population is already
                // materialised, so reading the group cannot move the stream.
                var group = env.GroupPosture;
                if (group != null)
                {
                    if (group == Posture.Grounded)
                        return Gm;
                    return new PostureSweep(group.Value, Sweep.Consuming);
                }
                // With no containing xsl:for-each-group the section ends "Otherwise,
                // roaming and free-ranging" - stated flatly about a lexical fact
                env.MarkDefinite();
                return Rf;
            }
            case "fn:accumulator-before":
            case "fn:accumulator-after":
            {
                // Sections 19.8.9.1/.2: always grounded, and free-ranging if the
                // accumulator name is not itself motionless
                if (args.Count == 1 && ExprImpl(args[0], cp, env).Sweep != Sweep.Motionless)
                    return new PostureSweep(Posture.Grounded, Sweep.FreeRanging);
                // The pre-descent value of an accumulator for a node is known the
                // moment the stream reaches that node
                if (nameText.Equals("fn:accumulator-before"))
                    return Gm;
                // Section 19.8.9.1 (accumulator-after), in the order of the
                // specification
                if (cp == Posture.Grounded || env.IsContextChildless)
                    return Gm;
                // The focus-setting container of the call is not the innermost
                // containing instruction, so the stream would have to be re-read
                if (env.IsFocusReset)
                    return new PostureSweep(Posture.Grounded, Sweep.FreeRanging);
                switch (env.AccumulatorPhase)
                {
                    case AccumulatorRulePhase.Start:
                        // A pre-descent rule may not read a post-descent value
                        return new PostureSweep(Posture.Grounded, Sweep.FreeRanging);
                    case AccumulatorRulePhase.End:
                        return Gm;
                    default:
                        break;
                }
                // A preceding instruction of the same sequence constructor already
                // read the subtree
                if (env.IsAccumulatorAfterConsumed)
                    return Gm;
                // The remaining clauses turn on finer detail of where the call sits in
                // its instruction, so the answer is the widest outcome they allow short
                // of rejecting
                return new PostureSweep(Posture.Grounded, Sweep.Consuming);
            }
            case "fn:root":
            {
                // Section 19.8.9.18: root(X) collapses to X when X is statically a
                // document node in a striding posture; otherwise it is
                // head(X/ancestor-or-self::node())
                PostureSweep argPS = args.Count == 1 ? ExprImpl(args[0], cp, env)
                                                                                                              : new PostureSweep(cp, Sweep.Motionless);
                if (argPS.Posture == Posture.Grounded)
                    return new PostureSweep(Posture.Grounded, argPS.Sweep);
                if (env.IsContextDocument && argPS.Posture == Posture.Striding && (args.Count == 0))
                    return argPS;
                return new PostureSweep(Posture.Climbing, argPS.Sweep);
            }
            case "fn:outermost":
            {
                // Section 19.8.9.15: transmission, with crawling lifted to striding
                if (args.Count != 1)
                    return Rf;
                PostureSweep argPS = ExprImpl(args[0], cp, env);
                PostureSweep ret = ApplyGeneralRulesImpl([StreamOperand.Of(argPS, StreamUsage.Transmission)], false, env);
                if (argPS.Posture == Posture.Crawling && ret.IsStreamable)
                    return new PostureSweep(Posture.Striding, ret.Sweep);
                return ret;
            }
            case "fn:head":
            case "fn:exactly-one":
            case "fn:zero-or-one":
                // The three built-ins with a transmission argument and a return type of
                // maximum cardinality one (the crawling clause of section 19.8.1)
                if (args.Count != 1)
                    return Rf;
                return ApplyGeneralRulesImpl([OpImpl(args[0], cp, env, StreamUsage.Transmission)], true, env);
            case "fn:normalize-space":
                // The table lists the 0-arity form with no operands, which would make
                // it motionless even though it reads the string value of the context
                // item. Treated as absorption of "." - the honest reading, and the
                // conservative one.
                if ((args.Count == 0))
                    args = [new IExpr.ContextItemExpr()];
                break;
            default:
                break;
        }

        var usages = GetFunctionUsages(nameText, args.Count);
        if (usages == null)
        {
            // Fail closed: a function outside the catalogue may do anything with a
            // streamed node
            return Rf;
        }
        List<StreamOperand> ops = new();
        for (int i = 0; i < args.Count; ++i)
        {
            IExpr arg = args[i];
            if (!IsPlaceholder(arg))
            {
                // The usage came from the proforma of section 19.8.9, so it is the
                // one of the Recommendation and not a fall-back
                ops.Add(OpImpl(arg, cp, env, usages[i]).WithRecUsage(true));
            }
        }
        return ApplyGeneralRulesImpl(ops, false, env);
    }

    /// <summary>
    /// The expression walk for one expression, called through
    /// StreamContext), which bounds the depth.
    /// </summary>
    private static PostureSweep ExprUnbounded(IExpr expr, Posture cp, StreamContext env)
    {
        // The switch over the interface is exhaustive, so no expression kind
        // can slip through without a rule
          switch (expr)
        {
            case IExpr.LiteralExpr e : return Gm;
            // Section 19.8.8.12: the posture is the context posture; the sweep is
            // always motionless - the operand usage of the containing construct
            // decides whether reading "." actually consumes
            case IExpr.ContextItemExpr e : return new PostureSweep(cp, Sweep.Motionless);
            case IExpr.VarRefExpr e :
            {
                // Section 19.8.8.12: grounded and motionless unless bound to a
                // streaming parameter, where the per-category rules of section 19.8.5
                // decide
                if (!env.IsStreamingParam(e.Name))
                    return Gm;
                // A non-singular reference: the construct between here and the function
                // body is evaluated repeatedly, so the subtree of the parameter would
                // have to be read more than once
                if (env.IsInHigherOrder && !env.IsStreamingParamRepeatable)
                    return Rf;
                // No category gives a streaming-parameter reference a grounded posture,
                // so none or grounded means the caller did not say: fail closed
                var param = env.StreamingParamPosture;
                if (param == null || param == Posture.Grounded)
                    return Rf;
                return new PostureSweep(param.Value, env.StreamingParamSweep);
            }
            case IExpr.SequenceExpr e : return List(e.Items, cp, env, StreamUsage.Transmission);
            case IExpr.RangeExpr e : return Pair(e.From, e.To, cp, env, StreamUsage.Absorption);
            case IExpr.BinaryExpr e : return Pair(e.Left, e.Right, cp, env, e.Op == BinaryOp.And || e.Op == BinaryOp.Or ? StreamUsage.Inspection
                                                                                                                                                                                                  : StreamUsage.Absorption);
            case IExpr.UnaryExpr e : return One(e.Operand, cp, env, StreamUsage.Absorption);
            // Node comparisons (is, <<, >>) inspect, value and general comparisons
            // absorb
            case IExpr.ComparisonExpr e : return Pair(e.Left, e.Right, cp, env, e.Op .IsNode ? StreamUsage.Inspection : StreamUsage.Absorption);
            case IExpr.StringConcatExpr e : return List(e.Parts, cp, env, StreamUsage.Absorption);
            // intersect and except can only remove nodes, so the result is a subset
            // of the left operand and keeps its posture
            case IExpr.SetExpr e : return UnionLike(e.Left, e.Right, cp, env, e.Op != IExpr.SetExpr.SetOp.Union);
            // Section 19.8.8.5: inspection, except document-node(element(...)) which
            // cannot be decided without consuming the document node
            case IExpr.InstanceOfExpr e : return One(e.Operand, cp, env, IsDocElementTestImpl(e.Type) ? StreamUsage.Absorption
                                                                                                                                                              : StreamUsage.Inspection);
            case IExpr.TreatExpr e :
            {
                if (IsDocElementTestImpl(e.Type))
                {
                    // Section 19.8.8.6: "If the ItemType of ST is a DocumentTest ... that
                    // contains an ElementTest or SchemaElementTest then roaming and
                    // free-ranging" - the premise is the written type, nothing inferred
                    env.MarkDefinite();
                    return Rf;
                }
                return One(e.Operand, cp, env, StreamUsage.Transmission);
            }
            case IExpr.CastExpr e : return One(e.Operand, cp, env, StreamUsage.Absorption);
            case IExpr.IfExpr e :
            {
                // Section 19.8.8.3: the condition is inspected; then/else form a
                // choice operand group with usage transmission
                return ApplyGeneralRulesImpl([OpImpl(e.Condition, cp, env, StreamUsage.Inspection), OpImpl(e.ThenExpr, cp, env, StreamUsage.Transmission).WithChoice(1), OpImpl(e.ElseExpr, cp, env, StreamUsage.Transmission).WithChoice(1)], false, env);
            }
            case IExpr.ForExpr e :
            {
                // Section 19.8.8.1: every "in" sequence must be grounded, else roaming;
                // the return clause is a higher-order transmission operand
                List<StreamOperand> ops = new();
                foreach (var binding in e.Bindings)
                {
                    PostureSweep ps = ExprImpl(binding.Expr, cp, env);
                    if (ps.Posture != Posture.Grounded)
                        return Rf;
                    ops.Add(StreamOperand.Of(ps, StreamUsage.Navigation));
                }
                ops.Add(StreamOperand.Of(ExprImpl(e.Body, cp, env.AsInHigherOrder), StreamUsage.Transmission)
                                                              .WithHigherOrder(true));
                return ApplyGeneralRulesImpl(ops, false, env);
            }
            case IExpr.LetExpr e :
            {
                // let $var := N return T - navigation on the binding keeps a streamed
                // node out of the variable
                List<StreamOperand> ops = new();
                foreach (var binding in e.Bindings)
                    ops.Add(StreamOperand.Of(ExprImpl(binding.Expr, cp, env), StreamUsage.Navigation));
                ops.Add(OpImpl(e.Body, cp, env, StreamUsage.Transmission));
                return ApplyGeneralRulesImpl(ops, false, env);
            }
            case IExpr.QuantifiedExpr e :
            {
                // Section 19.8.8.2: "in" navigation, "satisfies" a higher-order
                // inspection operand
                List<StreamOperand> ops = new();
                foreach (var binding in e.Bindings)
                    ops.Add(StreamOperand.Of(ExprImpl(binding.Expr, cp, env), StreamUsage.Navigation));
                ops.Add(StreamOperand.Of(ExprImpl(e.Satisfies, cp, env.AsInHigherOrder), StreamUsage.Inspection)
                                                              .WithHigherOrder(true));
                return ApplyGeneralRulesImpl(ops, false, env);
            }
            case IExpr.PathExpr e : return Path(e, cp, env);
            case IExpr.FilterExpr e : return ApplyPredicates(ExprImpl(e.Primary, cp, env), e.Predicates, FocusOn(e.Primary, env));
            case IExpr.SimpleMapExpr e :
            {
                // The result takes the posture of the right operand, assessed with the
                // posture of the left operand as context. The specification gives the
                // sweep as that of the right operand alone; this takes the wider of the
                // two, since the left operand really is evaluated (and a wider sweep
                // can only reject, never wrongly accept).
                List<IExpr> steps = e.Steps;
                if ((steps.Count == 0))
                    return Gm;
                PostureSweep cur = ExprImpl(steps[0], cp, env);
                // Every step after the first runs once per item the one before it
                // delivered, which makes it a higher-order operand. That item - not the
                // outer focus - is also the context item, so its childlessness travels
                // with the posture.
                IExpr prev = steps[0];
                StreamContext prevEnv = env;
                for (int i = 1; i < steps.Count; ++i)
                {
                    StreamContext stepEnv = FocusOn(prev, prevEnv);
                    stepEnv.SetInHigherOrder(true);
                    PostureSweep stepPS = ExprImpl(steps[i], cur.Posture, stepEnv);
                    cur = new PostureSweep(stepPS.Posture, cur.Sweep .GetWider(stepPS.Sweep));
                    prev = steps[i];
                    prevEnv = stepEnv;
                }
                return cur;
            }
            case IExpr.FunctionCallExpr e : return FunctionCall(e, cp, env);
            case IExpr.DynamicCallExpr e :
            {
                // Section 19.8.8.11: the base is inspected; each argument takes its
                // usage from the static signature of the base, and where none is
                // available the fall-back makes it navigation. The one signature
                // always readable is the map/array one the Note singles out: the
                // argument type is xs:anyAtomicType, so the usage is absorption.
                bool mapOrArray = IsBaseMapOrArray(e.Base, env);
                StreamUsage argUsage = mapOrArray ? StreamUsage.Absorption : StreamUsage.Navigation;
                List<StreamOperand> ops = new();
                ops.Add(StreamOperand.Of(ExprImpl(e.Base, cp, env), StreamUsage.Inspection));
                foreach (var arg in e.Args)
                    if (!IsPlaceholder(arg))
                        ops.Add(StreamOperand.Of(ExprImpl(arg, cp, env), argUsage)
                                                                      .WithChildless(mapOrArray && IsChildlessImpl(arg, env)));
                return ApplyGeneralRulesImpl(ops, false, env);
            }
            // Section 19.8.8.14
            case IExpr.NamedFunctionRefExpr e : return IsFocusDependentImpl(e.Name, e.Arity) &&
                                                                                                  cp != Posture.Grounded ? Rf : Gm;
            // Section 19.8.8.15: grounded and motionless unless it closes over a
            // streaming parameter
            case IExpr.InlineFunctionExpr e : return MentionsStreamingParam(e.Body, env) ? Rf : Gm;
            case IExpr.MapConstructorExpr e :
            {
                // Section 19.8.8.17 defers a map constructor to the equivalent xsl:map
                // instruction, one xsl:map-entry per pair; section 19.8.4.24 gives the
                // key absorption and the select navigation ("the select expression must
                // not return nodes from a streamed input document"). The map is
                // grounded with the widest entry sweep.
                Sweep sweep = Sweep.Motionless;
                for (int i = 0; i < e.Keys.Count; ++i)
                {
                    List<StreamOperand> ops = new();
                    ops.Add(OpImpl(e.Keys[i], cp, env, StreamUsage.Absorption));
                    if (i < e.Values .Count)
                    {
                        // Navigation here is the word of section 19.8.4.24, not a fall-back
                        ops.Add(StreamOperand.Of(ExprImpl(e.Values[i], cp, env), StreamUsage.Navigation)
                                                                      .WithRecUsage(true));
                    }
                    PostureSweep ps = ApplyGeneralRulesImpl(ops, false, env);
                    if (!ps.IsStreamable)
                        return Rf;
                    sweep = sweep.GetWider(ps.Sweep);
                }
                return new PostureSweep(Posture.Grounded, sweep);
            }
            case IExpr.ArrayConstructorExpr e :
            {
                // The operand table of section 19.8.8 gives the members of both array
                // constructors ([N, N, ...] and array{N, N, ...}) the usage navigation:
                // an array may not carry streamed nodes. Navigation here is the word of
                // the Recommendation, not a fall-back (sx-square-array-201)
                List<StreamOperand> ops = new();
                foreach (var item in e.Items)
                    ops.Add(StreamOperand.Of(ExprImpl(item, cp, env), StreamUsage.Navigation).WithRecUsage(true));
                PostureSweep ps = ApplyGeneralRulesImpl(ops, false, env);
                if (!ps.IsStreamable)
                    return Rf;
                return new PostureSweep(Posture.Grounded, ps.Sweep);
            }
            case IExpr.LookupExpr e :
            {
                // base?key over a map or an array: the base is inspected, the key
                // atomized
                List<StreamOperand> ops = new();
                if (e.Base == null)
                    ops.Add(new StreamOperand(cp, Sweep.Motionless, StreamUsage.Inspection));
                else
                    ops.Add(OpImpl(e.Base, cp, env, StreamUsage.Inspection));
                if (e.Key != null)
                    ops.Add(OpImpl(e.Key, cp, env, StreamUsage.Absorption));
                return ApplyGeneralRulesImpl(ops, false, env);
            }
            case IExpr.PlaceholderExpr : return Gm;
            // An expression kind this walk does not know: fail closed
            default : return Rf;
        }
    }

    /// <summary>
    /// The expression walk. Recursive, at most .MAX_DEPTH levels deep on
    /// this thread.
    /// </summary>
    private static PostureSweep ExprImpl(IExpr expr, Posture cp, StreamContext env)
    {
        if (depth >= MaxDepth)
            throw new DepthExceededException();
        RuntimeHelpers.EnsureSufficientExecutionStack();
        ++depth;
        try
        {
            return ExprUnbounded(expr, cp, env);
        }
        finally
        {
            --depth;
        }
    }

    /// <summary>
    /// Check the top-level predicates of a pattern step: non-positional and
    /// motionless.
    /// </summary>
    private static bool ArePatternPredicatesMotionless(List<IExpr> predicates, Posture posture, StreamContext predCtx)
    {
        foreach (var predicate in predicates)
        {
            if (!IsNonPositional(predicate))
                return false;
            PostureSweep ps = ExprImpl(predicate, posture, predCtx);
            if (ps.Sweep != Sweep.Motionless || ps.Posture == Posture.Roaming)
                return false;
        }
        return true;
    }

    /// <summary>
    /// One path alternative of a pattern. A parenthesised pattern in the first
    /// step is pushed onto the stack to be checked as a pattern of its own.
    /// </summary>
    private static bool IsPatternPathMotionless(IExpr. PathExpr path, StreamContext env, Stack<IExpr> stack)
    {
        // RootedPath: a pattern anchored at a variable reference or a function call
        // ($doc//p, id('abc')). A leading "/" is not a RootedPath.
        if (path.Start != null)
            return false;
        List<IExpr.StepExpr> steps = path.Steps;
        // fn:current() inside any predicate of the pattern denotes the node the
        // whole pattern matches, which is what the last step selects
        bool currentChildless = false;
        if (!(steps.Count == 0))
        {
            IExpr.StepExpr last = steps[steps.Count - 1];
            if (last.Postfix == null)
                currentChildless = IsStepChildless(last.Axis, last.Test);
        }
        for (int i = 0; i < steps.Count; ++i)
        {
            IExpr.StepExpr step = steps[i];
            if (step.Postfix != null)
            {
                // A parenthesised sub-pattern after "/" is judged not motionless, as
                // go-xslt does (fail closed)
                if (i > 0)
                    return false;
                // A parenthesised pattern ((a|b)[p], (p except q)): the combining
                // operators are transparent, each branch is assessed on its own, and a
                // predicate on the parenthesised whole is one more top-level predicate.
                // The context item type of such a predicate is not statically known
                // here, so it is assessed with a striding focus and no childless
                // assumption - the conservative side.
                stack.Push(step.Postfix);
                StreamContext postfixCtx = env.Clone;
                postfixCtx.SetContextPosture(Posture.Striding);
                postfixCtx.SetContextDocument(false);
                postfixCtx.SetContextChildless(false);
                if (!ArePatternPredicatesMotionless(step.Predicates, Posture.Striding, postfixCtx))
                    return false;
                continue;
            }
            // Section 19.8.10 assesses the predicates of a pattern with a striding
            // focus. The one exception is a caller that already knows the nodes
            // being matched are grounded (an xsl:for-each-group over a materialised
            // population), where nothing a predicate does can move the stream.
            Posture predPosture = env.ContextPosture == Posture.Grounded ? Posture.Grounded
                : Posture.Striding;
            StreamContext predCtx = env.Clone;
            predCtx.SetContextPosture(predPosture);
            predCtx.SetContextDocument(false);
            // A top-level predicate is assessed with the context item type set to the
            // static type of the expression it applies to, which is what makes
            // text()[starts-with(., '$')] motionless
            predCtx.SetContextChildless(IsStepChildless(step.Axis, step.Test));
            predCtx.SetCurrentChildless(currentChildless);
            if (!ArePatternPredicatesMotionless(step.Predicates, predPosture, predCtx))
                return false;
        }
        return true;
    }

    /// <summary>Section 19.8.10 over the AST of CompiledXsltPattern.getPatternExpr().</summary>
    private static bool IsPatternMotionless(IExpr pattern, StreamContext env)
    {
        Stack<IExpr> stack = new();
        stack.Push(pattern);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            switch (cur)
            {
                case IExpr.ContextItemExpr e:
                    // The predicate pattern "." matches any item, like self::node()
                    break;
                case IExpr.FilterExpr e:
                {
                    // A predicate pattern ".[p]": a self::node() step with predicates
                    if (!(e.Primary is IExpr.ContextItemExpr))
                        return false;
                    Posture predPosture = env.ContextPosture == Posture.Grounded ? Posture.Grounded
                        : Posture.Striding;
                    StreamContext predCtx = env.Clone;
                    predCtx.SetContextPosture(predPosture);
                    predCtx.SetContextDocument(false);
                    predCtx.SetContextChildless(false);
                    predCtx.SetCurrentChildless(false);
                    if (!ArePatternPredicatesMotionless(e.Predicates, predPosture, predCtx))
                        return false;
                    break;
                }
                case IExpr.SetExpr e:
                    // The section names only three disqualifiers (a RootedPath, a
                    // non-motionless or positional top-level predicate, a streaming
                    // parameter reference), so union, intersect and except are
                    // transparent
                    stack.Push(e.Left);
                    stack.Push(e.Right);
                    break;
                case IExpr.PathExpr e:
                    if (!IsPatternPathMotionless(e, env, stack))
                        return false;
                    break;
                default:
                    // Anything else - a variable reference, a function call - is a
                    // RootedPath, which section 19.8.10 excludes outright
                    return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Run a recursive walk of the analysis and fail closed if it nests deeper
    /// than .MAX_DEPTH or still overflows the stack: the result is then
    /// roaming and free-ranging, and the "definite" flag is reset to its value
    /// before the walk, because the verdict is not one of the Recommendation.
    /// </summary>
    private static PostureSweep Guarded(Func<PostureSweep> walk, StreamContext ctx)
    {
        StrongBox<bool>? definite = ctx.DefiniteFlag;
        bool definiteBefore = definite != null && definite.Value;
        try
        {
            return walk();
        }
        catch (Exception ex) when (ex is DepthExceededException || ex is InsufficientExecutionStackException)
        {
            // Nested deeper than the limit or the stack of this thread allows: fail
            // closed, and not as a verdict of the Recommendation
            if (definite != null)
                definite.Value = definiteBefore;
            return Rf;
        }
    }

    /// <summary>Classify an expression (XSLT 3.0 sections 19.8.8 and 19.8.9).</summary>
    public static PostureSweep GetStreamability(IExpr? expr, StreamContext ctx)
    {
        if (expr == null)
            return Gm;
        return Guarded(() => ExprImpl(expr, ctx.ContextPosture, ctx), ctx);
    }

    /// <summary>
    /// Classify a match pattern (XSLT 3.0 section 19.8.10). A pattern always
    /// yields a boolean, so it is either grounded and motionless or roaming and
    /// free-ranging.
    /// </summary>
    public static PostureSweep GetPatternStreamability(IExpr? patternExpr, StreamContext ctx)
    {
        if (patternExpr == null)
            return Gm;
        return Guarded(() => IsPatternMotionless(patternExpr, ctx) ? Gm : Rf, ctx);
    }

    /// <summary>Classify a match pattern (XSLT 3.0 section 19.8.10).</summary>
    public static PostureSweep GetPatternStreamability(XsltPattern? pattern, StreamContext ctx)
    {
        if (pattern == null)
            return Gm;
        if (!(pattern is CompiledXsltPattern compiled))
            return Rf;
        return GetPatternStreamability(compiled.PatternExpr, ctx);
    }

    /// <summary>
    /// Apply the general streamability rules of XSLT 3.0 section 19.8.1 to the
    /// already classified operands of a construct. Verdicts are not reported as
    /// definite.
    /// </summary>
    public static PostureSweep ApplyGeneralRules(List<StreamOperand> operands)
    {
        return ApplyGeneralRules(operands, null);
    }

    /// <summary>
    /// Apply the general streamability rules of XSLT 3.0 section 19.8.1 to the
    /// already classified operands of a construct, reporting the clauses the
    /// Recommendation states unconditionally through
    /// StreamContext.markDefinite(). An instruction classifier with a
    /// context at hand should prefer this one.
    /// </summary>
    public static PostureSweep ApplyGeneralRules(List<StreamOperand> operands, StreamContext? ctx)
    {
        return ApplyGeneralRulesImpl(operands, false, ctx);
    }

    /// <summary>
    /// The usage implied by a required type (XSLT 3.0 section 19.4): a function
    /// type inspects, an atomic type absorbs, anything else navigates.
    /// </summary>
    public static StreamUsage GetTypeDeterminedUsage(bool isFunction, bool isAtomic)
    {
        if (isFunction)
            return StreamUsage.Inspection;
        if (isAtomic)
            return StreamUsage.Absorption;
        return StreamUsage.Navigation;
    }

    /// <summary>The usage implied by a required type (XSLT 3.0 section 19.4).</summary>
    public static StreamUsage GetTypeDeterminedUsage(SeqType? type)
    {
        if (type == null || type.Empty || type.ItemType == null)
            return StreamUsage.Navigation;
        ItemType.ItemKind kind = type.ItemType.Kind;
        // Maps and arrays are function types in XPath 3.1
        return GetTypeDeterminedUsage(kind == ItemType.ItemKind.Function ||
            kind == ItemType.ItemKind.Map ||
            kind == ItemType.ItemKind.Array, kind == ItemType.ItemKind.Atomic);
    }

    private static bool IsKind(SeqType? type, params ItemType.ItemKind[] kinds)
    {
        if (type == null || type.Empty || type.ItemType == null)
            return false;
        foreach (var kind in kinds)
            if (type.ItemType.Kind == kind)
                return true;
        return false;
    }

    /// <summary>
    /// The usage that applies the function conversion rules to a value of the
    /// declared type (the type-adjusted posture and sweep of section 19.8.5): a
    /// type that converts nothing leaves posture and sweep untouched, which is
    /// transmission rather than the navigation of section 19.4.
    /// </summary>
    public static StreamUsage GetTypeAdjustedUsage(SeqType? type)
    {
        StreamUsage usage = GetTypeDeterminedUsage(type);
        if (usage == StreamUsage.Absorption || usage == StreamUsage.Inspection)
            return usage;
        return StreamUsage.Transmission;
    }

    /// <summary>
    /// Section 19.8.8.11: the declared type has a non-empty intersection with
    /// U{N}, so a value of that type can carry a streamed node. An absent type
    /// (<code>item()*</code>) permits nodes.
    /// </summary>
    public static bool IsPermittingNodes(SeqType? type)
    {
        if (type == null)
            return true;
        if (type.Empty)
            return false;
        return !IsKind(type, ItemType.ItemKind.Atomic, ItemType.ItemKind.Function, ItemType.ItemKind.Map, ItemType.ItemKind.Array);
    }

    /// <summary>
    /// Section 19.8.5.5: the declared type can include a document or an element
    /// node. A type this test cannot read answers <code>true</code>.
    /// </summary>
    public static bool IsAdmittingNodes(SeqType? type)
    {
        if (!IsPermittingNodes(type))
            return false;
        if (type != null && IsKind(type, ItemType.ItemKind.Node) && type.ItemType!.NodeTest != null)
            switch (type.ItemType.NodeTest.Kind)
            {
                case NodeTestKind.Attribute or NodeTestKind.SchemaAttribute or NodeTestKind.Text or NodeTestKind.Comment or NodeTestKind.ProcessingInstruction or NodeTestKind.NamespaceNode:
                    return false;
                default:
                    break;
            }
        return true;
    }

    /// <summary>Check whether an expression yields only items without children.</summary>
    public static bool IsChildless(IExpr? expr)
    {
        return expr == null || IsChildlessImpl(expr, null);
    }

    /// <summary>
    /// .isChildless(IExpr) with the context the expression will be
    /// evaluated in. It matters for the expressions that are the context item -
    /// <code>.</code> and <code>fn:current()</code> - which are childless exactly
    /// when the item they stand for is (the body of
    /// <code>xsl:for-each select="@*"</code> doing
    /// <code>xsl:value-of select="."</code>), and for streaming parameters, which
    /// may hold elements.
    /// </summary>
    public static bool IsChildless(IExpr? expr, StreamContext ctx)
    {
        return expr == null || IsChildlessImpl(expr, ctx);
    }

    /// <summary>Check whether a predicate is non-positional.</summary>
    public static bool IsNonPositionalPredicate(IExpr predicate)
    {
        return IsNonPositional(predicate);
    }

    /// <summary>Check whether every node a pattern can match is childless.</summary>
    public static bool IsPatternChildless(IExpr? patternExpr)
    {
        if (patternExpr == null)
            return false;
        Stack<IExpr> stack = new();
        stack.Push(patternExpr);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            if (cur is IExpr.SetExpr set && set.Op == IExpr.SetExpr.SetOp.Union)
            {
                stack.Push(set.Left);
                stack.Push(set.Right);
                continue;
            }
            if (!(cur is IExpr.PathExpr path) || (path.Steps.Count == 0))
                return false;
            IExpr.StepExpr last = path.Steps[path.Steps.Count - 1];
            if (path.Start == null &&
                !path.Absolute &&
                path.Steps.Count == 1 &&
                last.Postfix != null &&
                (last.Predicates.Count == 0))
            {
                // Outer parentheses of a union alternative
                stack.Push(last.Postfix);
                continue;
            }
            if (last.Postfix != null || !IsStepChildless(last.Axis, last.Test))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Check whether an expression uses a function of the <code>fn</code>
    /// namespace.
    /// </summary>
    public static bool UsesFunction(IExpr? expr, string localName)
    {
        if (expr == null)
            return false;
        return ExprWalker.ContainsFunction(expr, x => XdmConstants.NsFn.Equals(x.NamespaceUri) &&
            localName.Equals(x.LocalName));
    }

    /// <summary>
    /// Check whether an expression calls a declared-streamable stylesheet
    /// function.
    /// </summary>
    public static bool UsesDeclaredStreamableFunction(IExpr? expr, StreamFunctionResolver? resolver)
    {
        if (expr == null || resolver == null)
            return false;
        return ContainsMatch(expr, x => {
            if (x is IExpr.FunctionCallExpr call &&
                !XdmConstants.NsFn.Equals(call.Name .NamespaceUri))
            {
                var sig = resolver(call.Name, call.Args .Count);
                return sig != null && sig.Streamable;
            }
            return false;
        }, false);
    }
}
