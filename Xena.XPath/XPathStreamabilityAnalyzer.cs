// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Pattern;
using Xena.XPath.Streaming;
using Xena.XPath.Xdm;

namespace Xena.XPath;

/// <summary>
/// Tells whether an XPath expression or an XSLT match pattern can be evaluated while streaming, with the posture and
/// sweep analysis of XSLT 3.0 section 19 (the analysis the XSLT engine uses for its streamability rules). Meant for
/// hosts that decide upfront how to process a document, e.g. a Schematron validator: a rule context (pattern) that is
/// motionless can be matched on the current node, a test that is motionless needs only the context node, its
/// attributes and ancestors, a consuming one only the subtree of the context node read once, a burst one (see
/// .setContextMode(EStreamContextMode)) the buffered subtree, and anything free-ranging needs more than one
/// pass or the whole tree.
/// <ul>
/// <li>The context item is a streamed node by default (striding, EStreamContextMode.STREAMED). In
/// EStreamContextMode.GROUNDED it is a buffered node with its whole tree (every axis available). In
/// EStreamContextMode.BURST it is the root of a buffered copy of its subtree that keeps its place in the
/// document: an expression that is motionless when streamed stays motionless (unless it navigates from an external
/// node variable), one that needs only the subtree (and the ancestors as in streaming) is
/// EStreamabilityVerdict.BURST, anything else free-ranging, with the construct that leaves the subtree as reason
/// (<code>parent::x</code>, <code>//</code>, <code>/</code>, <code>preceding-sibling::x</code>, <code>key#2</code>). A
/// pattern is burst if the predicates of its last steps need only the subtree of the matched node.</li>
/// <li>Unlike section 19, a streamed context node is assumed to be no document node (in
/// EStreamContextMode.STREAMED and EStreamContextMode.BURST): the document element is then one of its
/// ancestors or itself, so <code>/x</code> is analysed like <code>ancestor-or-self::x</code> and
/// <code>/x/@a</code> or <code>name (/*)</code> are motionless, while <code>/x/y</code> stays free-ranging. A host
/// whose context node can be the document node (a rule context <code>/</code>) evaluates such a test once the start
/// tag of the document element has been read.</li>
/// <li>Variables are grounded (atomic values, or values computed in an earlier pass) unless declared as streamed nodes
/// with .addStreamedVariable(XdmQName). A reference to a streamed variable is striding and motionless, and is
/// not streamable inside a construct that is evaluated repeatedly (a predicate, a loop body). In burst mode variables
/// declared with .addExternalNodeVariable(XdmQName) hold nodes outside the subtree. A variable declared with
/// XPathStreamabilityBinding) has a binding expression: every analysed expression
/// is analysed as if it were wrapped in <code>let $a := (...), $b := (...) return</code> with all such bindings in the
/// order of declaration, whether it references them or not (patterns are not wrapped).</li>
/// <li>Built-in functions are classified as the specification says. Any other function (an extension function, a
/// stylesheet function) is not streamable unless declared with
/// List).</li>
/// <li>The analysis fails closed: what it does not know is not streamable.</li>
/// </ul>
/// For a verdict other than motionless the result carries a reason: the innermost sub-expression that has the same
/// verdict when analysed on its own (for a path, the first step from which the path has that verdict; for a pattern,
/// the predicate that is not motionless or positional, or the start of a rooted path). Sub-expressions are analysed
/// with the context of the whole, so the reason is a hint and not part of the specified analysis; it has no position
/// in the expression text.
/// <para/>
/// An instance is a reusable configuration; it is not thread-safe while it is changed.
/// </summary>
public sealed class XPathStreamabilityAnalyzer
{
    private StreamContextMode contextMode = StreamContextMode.Streamed;
    private readonly HashSet<XdmQName> streamedVariables = new();
    private readonly HashSet<XdmQName> externalNodeVariables = new();
    private Dictionary<string, StreamFunctionSignature> functions = new();
    private readonly List<IExpr.Binding> boundVariables = new();

    /// <summary>Create a new analyser with the default configuration.</summary>
    public XPathStreamabilityAnalyzer()
    {}

    private static string GetFunctionKey(XdmQName name, int arity)
    {
        return name.EQName + "#" + arity;
    }


    private static string GetNodeTestText(NodeTest? test)
    {
        if (test == null)
            return "node()";
        if (test.Kind == NodeTestKind.Name)
        {
            if (test.AnyName || test.Name == null)
                return "*";
            if (test.AnyNamespace)
                return "*:" + test.Name .LocalName;
            if (test.AnyLocalName)
                return test.Name .HasPrefix ? test.Name .Prefix + ":*" : "Q{" + test.Name .NamespaceUri + "}*";
            return test.Name .LexicalName;
        }
        return (test.Kind) switch
        {
            NodeTestKind.AnyNode => "node()",
                NodeTestKind.Document => "document-node()",
                _ => GetEnumText(test.Kind) + "()",
        };
    }

    private static XPathStreamabilityReason ExpressionImpl(StreamabilityConstruct construct, string name)
    {
        return new XPathStreamabilityReason(construct, name);
    }


    private static string GetEnumText(Enum value)
    {
        // The name of the constant in lower case, words joined by "-" (FunctionCall -> function-call)
        var name = value.ToString();
        var sb = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; ++i)
        {
            if (i > 0 && char.IsUpper(name[i]))
                sb.Append('-');
            sb.Append(char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }


    private static XPathStreamabilityReason Describe(IExpr expr)
    {
          switch (expr)
        {
            case IExpr.FunctionCallExpr e : return ExpressionImpl(StreamabilityConstruct.Function, e.Name .LexicalName + "#" + e.Args .Count);
            case IExpr.NamedFunctionRefExpr e : return ExpressionImpl(StreamabilityConstruct.Function, e.Name .LexicalName + "#" + e.Arity);
            case IExpr.VarRefExpr e : return ExpressionImpl(StreamabilityConstruct.Variable, "$" + e.Name .LexicalName);
            case IExpr.ContextItemExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, ".");
            case IExpr.ForExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, "for");
            case IExpr.LetExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, "let");
            case IExpr.QuantifiedExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, e.Every ? "every" : "some");
            case IExpr.IfExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, "if");
            case IExpr.BinaryExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, "operator " + GetEnumText(e.Op));
            case IExpr.ComparisonExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, "comparison");
            case IExpr.SetExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, GetEnumText(e.Op));
            case IExpr.SimpleMapExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, "simple map");
            case IExpr.FilterExpr e : return ExpressionImpl(StreamabilityConstruct.Expression, "filter");
            default :
            {
                // The record name without the "Expr" suffix, e.g. "SequenceExpr" -> "sequence"
                string name = expr.GetType().Name .Replace("Expr", "");
                return ExpressionImpl(StreamabilityConstruct.Expression, (name.Length == 0) ? "expression" : name.ToLowerInvariant());
            }
        }
    }

    private static IExpr.StepExpr WithoutFused(IExpr.StepExpr step)
    {
        if (step.Fused == null)
            return step;
        return new IExpr.StepExpr(step.Axis, step.AxisExplicit, step.Test, step.Predicates, step.Postfix);
    }


    private StreamFunctionResolver? CreateFunctionResolver()
    {
        if ((this.functions.Count == 0))
            return null;
        var functions = new Dictionary<string, StreamFunctionSignature>(this.functions);
        return (name, arity) => functions.GetValueOrDefault(GetFunctionKey(name, arity));
    }


    private Posture GetContextPosture()
    {
        return this.contextMode == StreamContextMode.Grounded ? Posture.Grounded : Posture.Striding;
    }


    private StreamContext CreateContext(Posture contextPosture)
    {
        StreamContext ret = new StreamContext(contextPosture);
        // A streamed context node is assumed to be no document node
        ret.SetDocumentElementAncestor(this.contextMode != StreamContextMode.Grounded);
        if ((this.streamedVariables.Count != 0))
            ret.SetStreamingParams(this.streamedVariables).SetStreamingParamPosture(Posture.Striding);
        var resolver = CreateFunctionResolver();
        if (resolver != null)
            ret.SetFunctionResolver(resolver);
        return ret;
    }

    private StreamabilityVerdict GetVerdict(IExpr expr, Posture contextPosture)
    {
        return StreamabilityVerdict.GetFromPostureSweep(XPathStreamability.GetStreamability(expr, CreateContext(contextPosture)));
    }


    private XPathStreamabilityReason FindStepReason(IExpr. PathExpr path, StreamabilityVerdict target, Posture contextPosture)
    {
        List<IExpr.StepExpr> steps = path.Steps;
        if (path.Absolute &&
            GetVerdict(new IExpr.PathExpr(null, true, new()), contextPosture) == target)
            return new XPathStreamabilityReason(StreamabilityConstruct.Root, "/");
        for (int k = 1; k <= steps.Count; ++k)
        {
            List<IExpr.StepExpr> prefix = new(steps.GetRange(0, k - 1));
            IExpr.StepExpr step = steps[k - 1];
            prefix.Add(WithoutFused(step));
            if (GetVerdict(new IExpr.PathExpr(path.Start, path.Absolute, prefix), contextPosture) == target)
            {
                if (step.Postfix != null)
                    return Describe(step.Postfix);
                // The step of a "//" (or the same step written out)
                if (step.Axis == Axis.DescendantOrSelf &&
                    step.Test != null &&
                    step.Test.Kind == NodeTestKind.AnyNode &&
                    (step.Predicates.Count == 0))
                    return new XPathStreamabilityReason(StreamabilityConstruct.AxisStep, "//");
                return new XPathStreamabilityReason(StreamabilityConstruct.AxisStep, step.Axis!.Value.Name + "::" + GetNodeTestText(step.Test));
            }
        }
        return new XPathStreamabilityReason(StreamabilityConstruct.Expression, "path");
    }

    /// <summary>Descend from the expression to the innermost operand that has the target verdict on its own, iteratively.</summary>
    private XPathStreamabilityReason FindReason(IExpr expr, StreamabilityVerdict target, Posture contextPosture)
    {
        IExpr cur = expr;
        bool descended = true;
        while (descended)
        {
            descended = false;
            foreach (var child in ExprWalker.GetAllChildren(cur))
                if (GetVerdict(child, contextPosture) == target)
                {
                    cur = child;
                    descended = true;
                    break;
                }
        }
        if (cur is IExpr.PathExpr path)
            return FindStepReason(path, target, contextPosture);
        return Describe(cur);
    }


    private XPathStreamabilityReason? FindPatternReason(IExpr pattern, Posture contextPosture)
    {
        List<IExpr> predicates = new();
        IExpr? rootedStart = null;
        Stack<IExpr> stack = new();
        stack.Push(pattern);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            switch (cur)
            {
                case IExpr.SetExpr e :
                {
                    stack.Push(e.Right);
                    stack.Push(e.Left);
                }
break;
                case IExpr.PathExpr e :
                {
                    if (e.Start != null && rootedStart == null)
                        rootedStart = e.Start;
                    foreach (var step in e.Steps)
                        predicates.AddRange(step.Predicates);
                }
break;
                case IExpr.FilterExpr e : predicates.AddRange(e.Predicates);
break;
                default :
                {
                    // Nothing to look at
                }
break;
            }
        }
        foreach (var predicate in predicates)
        {
            if (!XPathStreamability.IsNonPositionalPredicate(predicate))
                return new XPathStreamabilityReason(StreamabilityConstruct.PositionalPredicate, "predicate");
            StreamabilityVerdict verdict = GetVerdict(predicate, contextPosture);
            if (verdict != StreamabilityVerdict.Motionless)
                return FindReason(predicate, verdict, contextPosture);
        }
        return rootedStart == null ? null : Describe(rootedStart);
    }


    private static XPathStreamabilityReason? DescribeBurstFailure(XPathBurstAnalysis. BurstFailure failure)
    {
        var step = failure.Step;
        if (step != null)
            return new XPathStreamabilityReason(StreamabilityConstruct.AxisStep, step.Axis!.Value.Name + "::" + GetNodeTestText(step.Test));
        var expr = failure.Expression;
        if (expr == null)
            return null;
        if (expr is IExpr.PathExpr path && path.Absolute && path.Start == null)
        {
            // "//x" is "/descendant-or-self::node()/x"
            if (!(path.Steps.Count == 0))
            {
                IExpr.StepExpr first = path.Steps[0];
                if (first.Axis == Axis.DescendantOrSelf &&
                    first.Test != null &&
                    first.Test.Kind == NodeTestKind.AnyNode &&
                    (first.Predicates.Count == 0) &&
                    path.Steps.Count > 1)
                    return new XPathStreamabilityReason(StreamabilityConstruct.AxisStep, "//");
            }
            return new XPathStreamabilityReason(StreamabilityConstruct.Root, "/");
        }
        return Describe(expr);
    }

    private bool ReferencesExternalNodeVariable(IExpr expr)
    {
        if ((this.externalNodeVariables.Count == 0))
            return false;
        foreach (var name in ExprWalker.GetAllVariableReferences(expr))
            if (this.externalNodeVariables.Contains(name))
                return true;
        return false;
    }


    private XPathStreamabilityResult AnalyzeBurst(IExpr expr, PostureSweep streamedPS)
    {
        // No shortcut for an expression that is consuming when streamed: that analysis treats external node variables as
        // grounded values, which may be navigated from
        var failure = XPathBurstAnalysis.GetBurstFailure(expr, this.streamedVariables, this.externalNodeVariables, CreateFunctionResolver());
        if (failure == null)
        {
            StreamabilityVerdict streamed = StreamabilityVerdict.GetFromPostureSweep(streamedPS);
            if (streamed == StreamabilityVerdict.Motionless)
                return new XPathStreamabilityResult(streamedPS, null);
            return new XPathStreamabilityResult(streamedPS, StreamabilityVerdict.Burst, FindReason(expr, streamed, Posture.Striding));
        }
        return new XPathStreamabilityResult(streamedPS, StreamabilityVerdict.FreeRanging, DescribeBurstFailure(failure));
    }


    private static IExpr GetWithoutLastPredicates(IExpr. PathExpr path, List<IExpr> lastPredicates, List<IExpr> otherPredicates)
    {
        List<IExpr.StepExpr> steps = path.Steps;
        int lastCount = steps.Count - 1;
        if (lastCount < 0 || steps[lastCount].Postfix != null)
        {
            foreach (var step in steps)
                otherPredicates.AddRange(step.Predicates);
            return path;
        }
        List<IExpr.StepExpr> newSteps = new();
        for (int i = 0; i < lastCount; ++i)
        {
            IExpr.StepExpr step = steps[i];
            otherPredicates.AddRange(step.Predicates);
            // The step of a "//" carries a fused copy of the last step with its predicates
            newSteps.Add(i == lastCount - 1 ? WithoutFused(step) : step);
        }
        IExpr.StepExpr last = steps[lastCount];
        lastPredicates.AddRange(last.Predicates);
        newSteps.Add(new IExpr.StepExpr(last.Axis, last.AxisExplicit, last.Test, new(), null));
        return new IExpr.PathExpr(path.Start, path.Absolute, newSteps);
    }


    private XPathStreamabilityResult AnalyzeBurstPattern(IExpr pattern, PostureSweep ps)
    {
        List<IExpr> alternatives = new();
        List<IExpr> lastPredicates = new();
        List<IExpr> otherPredicates = new();
        Stack<IExpr> stack = new();
        stack.Push(pattern);
        while (!(stack.Count == 0))
        {
            IExpr cur = stack.Pop();
            switch (cur)
            {
                case IExpr.SetExpr e :
                {
                    stack.Push(e.Right);
                    stack.Push(e.Left);
                }
break;
                case IExpr.PathExpr e when e.Start == null &&
                                                                                  !e.Absolute &&
                                                                                      e.Steps.Count == 1 &&
                                                                                      e.Steps[0].Postfix != null &&
                                                                                      e.Steps[0].Predicates.Count == 0 :
                    // Outer parentheses of a union alternative
                    stack.Push(e.Steps[0].Postfix!);
break;
                case IExpr.PathExpr e : alternatives.Add(GetWithoutLastPredicates(e, lastPredicates, otherPredicates));
break;
                case IExpr.FilterExpr e when e.Primary is IExpr.ContextItemExpr :
                {
                    // The predicate pattern ".[p]"
                    lastPredicates.AddRange(e.Predicates);
                    alternatives.Add(e.Primary);
                }
break;
                default : alternatives.Add(cur);
break;
            }
        }

        bool motionless = StreamabilityVerdict.GetFromPostureSweep(ps) == StreamabilityVerdict.Motionless;
        List<IExpr> burstChecked = new();
        if (!motionless)
        {
            // Union, intersect and except are transparent to the pattern rules, so each alternative is checked on its own
            foreach (var alternative in alternatives)
            {
                PostureSweep altPS = XPathStreamability.GetPatternStreamability(alternative, CreateContext(Posture.Striding));
                if (StreamabilityVerdict.GetFromPostureSweep(altPS) != StreamabilityVerdict.Motionless)
                    return new XPathStreamabilityResult(ps, FindPatternReason(alternative, Posture.Striding));
            }
            foreach (var predicate in lastPredicates)
                if (!XPathStreamability.IsNonPositionalPredicate(predicate))
                {
                    XPathStreamabilityReason reason = new XPathStreamabilityReason(StreamabilityConstruct.PositionalPredicate, "predicate");
                    return new XPathStreamabilityResult(ps, reason);
                }
            burstChecked.AddRange(lastPredicates);
        }
        // The streamed analysis takes external node variables as grounded values, which may be navigated from
        if (ReferencesExternalNodeVariable(pattern))
        {
            burstChecked.Clear();
            burstChecked.AddRange(lastPredicates);
            burstChecked.AddRange(otherPredicates);
        }
        foreach (var predicate in burstChecked)
        {
            var failure = XPathBurstAnalysis.GetPredicateBurstFailure(predicate, this.streamedVariables, this.externalNodeVariables, CreateFunctionResolver());
            if (failure != null)
                return new XPathStreamabilityResult(ps, StreamabilityVerdict.FreeRanging, DescribeBurstFailure(failure));
        }
        if (motionless)
            return new XPathStreamabilityResult(ps, null);
        return new XPathStreamabilityResult(ps, StreamabilityVerdict.Burst, FindPatternReason(pattern, Posture.Striding));
    }


    private IExpr GetWithBindings(IExpr expr)
    {
        if ((this.boundVariables.Count == 0))
            return expr;
        return new IExpr.LetExpr(new List<IExpr.Binding>(this.boundVariables), expr);
    }

    /// <summary>Get the context mode of the analysis.</summary>
    public StreamContextMode ContextMode => this.contextMode;

    /// <summary>Set the context mode of the analysis.</summary>
    public XPathStreamabilityAnalyzer SetContextMode(StreamContextMode contextMode)
    {
        this.contextMode = contextMode;
        return this;
    }

    /// <summary>Check whether the context item is assumed to be a streamed node.</summary>
    public bool IsContextStreamed => this.contextMode == StreamContextMode.Streamed;

    /// <summary>Shortcut for .setContextMode(EStreamContextMode).</summary>
    public XPathStreamabilityAnalyzer SetContextStreamed(bool contextStreamed)
    {
        return SetContextMode(contextStreamed ? StreamContextMode.Streamed : StreamContextMode.Grounded);
    }

    /// <summary>
    /// Declare a variable as bound to streamed nodes; in EStreamContextMode.BURST to nodes of the buffered
    /// subtree. Every other variable is grounded.
    /// </summary>
    public XPathStreamabilityAnalyzer AddStreamedVariable(XdmQName name)
    {
        this.streamedVariables.Add(name);
        return this;
    }

    /// <summary>
    /// Declare a variable as bound to nodes outside the subtree of the context node, e.g. a value computed from the whole
    /// document in an earlier pass. Only EStreamContextMode.BURST looks at it: comparing or atomising its value is
    /// burst, navigating from its nodes is free-ranging (also where the expression is motionless otherwise). In the other
    /// modes it is grounded like any undeclared variable.
    /// </summary>
    public XPathStreamabilityAnalyzer AddExternalNodeVariable(XdmQName name)
    {
        this.externalNodeVariables.Add(name);
        return this;
    }

    /// <summary>
    /// Declare a variable with a binding expression, as a <code>let</code> clause around every expression analysed
    /// afterwards (see .analyze(CompiledXPath)). Bindings are applied in the order of declaration, so a binding
    /// may reference variables bound before it; declaring a name again shadows the earlier binding, as in a
    /// <code>let</code> clause. The variable must still be declared in the static context the expressions are compiled
    /// with.
    /// </summary>
    public XPathStreamabilityAnalyzer AddBoundVariable(XdmQName name, XPathStreamabilityBinding binding)
    {
        this.boundVariables.Add(new IExpr.Binding(name, null, binding.Expression));
        return this;
    }

    /// <summary>
    /// Declare how a function outside the <code>fn</code> namespace (an extension function or a function compiled from a
    /// stylesheet) treats its arguments, as the <code>streamability</code> attribute of <code>xsl:function</code> does
    /// (XSLT 3.0 section 19.8.5). A function that is not declared is not streamable. The declaration does not make the
    /// function known to the static context.
    /// </summary>
    public XPathStreamabilityAnalyzer AddFunction(XdmQName name, StreamFunctionCategory category, List<SeqType> paramTypes)
    {
        this.functions[GetFunctionKey(name, paramTypes.Count)] = StreamFunctionSignature.CreateForParameterTypes(category, paramTypes);
        return this;
    }

    /// <summary>
    /// Analyse a compiled expression. With bound variables declared
    /// (XPathStreamabilityBinding)) the expression is analysed inside a
    /// <code>let</code> clause with their bindings, so the result is that of
    /// <code>let $a := (...), ... return expr</code>.
    /// </summary>
    public XPathStreamabilityResult Analyze(CompiledXPath xPath)
    {
        IExpr expr = GetWithBindings(xPath.Expression);
        Posture contextPosture = GetContextPosture();
        PostureSweep ps = XPathStreamability.GetStreamability(expr, CreateContext(contextPosture));
        StreamabilityVerdict verdict = StreamabilityVerdict.GetFromPostureSweep(ps);
        if (this.contextMode == StreamContextMode.Burst &&
            (verdict != StreamabilityVerdict.Motionless || ReferencesExternalNodeVariable(expr)))
        {
            // The streamed analysis takes external node variables as grounded values, which may be navigated from
            return AnalyzeBurst(expr, ps);
        }
        if (verdict == StreamabilityVerdict.Motionless)
            return new XPathStreamabilityResult(ps, null);
        return new XPathStreamabilityResult(ps, FindReason(expr, verdict, contextPosture));
    }

    /// <summary>Compile and analyse an expression.</summary>
    public XPathStreamabilityResult Analyze(string exprText, StaticContext staticCtx)
    {
        return Analyze(XPathCompiler.Compile(exprText, staticCtx));
    }

    /// <summary>
    /// Analyse the binding expression of a variable once, for
    /// XPathStreamabilityBinding).
    /// </summary>
    public XPathStreamabilityBinding AnalyzeBinding(CompiledXPath xPath)
    {
        return new XPathStreamabilityBinding(xPath.Expression, Analyze(xPath));
    }

    /// <summary>
    /// Compile and analyse the binding expression of a variable once, for
    /// XPathStreamabilityBinding).
    /// </summary>
    public XPathStreamabilityBinding AnalyzeBinding(string exprText, StaticContext staticCtx)
    {
        return AnalyzeBinding(XPathCompiler.Compile(exprText, staticCtx));
    }

    /// <summary>
    /// Parse and analyse an XSLT match pattern (XSLT 3.0 section 19.8.10), e.g. the context of a Schematron rule. A
    /// pattern is either motionless or free-ranging. Its predicates are analysed with the matched node as streamed
    /// context, in EStreamContextMode.GROUNDED as grounded. In EStreamContextMode.BURST a pattern that is
    /// not motionless is EStreamabilityVerdict.BURST if it is motionless without the predicates of the last step
    /// of each alternative and these are non-positional and need only the subtree of the matched node (the host matches
    /// the name on the streamed node, buffers the subtree of each candidate and evaluates the predicates on it);
    /// navigation from an external node variable is free-ranging in any predicate.
    /// </summary>
    public XPathStreamabilityResult AnalyzePattern(string patternText, StaticContext staticCtx)
    {
        XsltPattern pattern = XsltPatternParser.Parse(patternText, staticCtx);
        Posture contextPosture = GetContextPosture();
        PostureSweep ps = XPathStreamability.GetPatternStreamability(pattern, CreateContext(contextPosture));
        var compiled = pattern as CompiledXsltPattern;
        if (this.contextMode == StreamContextMode.Burst && compiled != null)
            return AnalyzeBurstPattern(compiled.PatternExpr, ps);
        XPathStreamabilityReason? reason = null;
        if (StreamabilityVerdict.GetFromPostureSweep(ps) != StreamabilityVerdict.Motionless && compiled != null)
            reason = FindPatternReason(compiled.PatternExpr, contextPosture);
        return new XPathStreamabilityResult(ps, reason);
    }
}
