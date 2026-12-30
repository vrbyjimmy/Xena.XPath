// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath;

/// <summary>
/// A compiled XPath expression. Immutable and usable from several threads at
/// once, each with its own DynamicContext.
/// <para/>
/// The compiled expression keeps the StaticContext it was compiled with
/// (no copy): that static context must not be changed after compilation, or
/// concurrent evaluations race with the change and the meaning of the
/// expression changes. A DynamicContext and everything derived from it
/// (including function items returned by an evaluation, which keep the context
/// of their run) belong to one thread at a time.
/// </summary>
public sealed class CompiledXPath
{
    private readonly string source;
    private readonly StaticContext staticCtx;
    private readonly IExpr expr;
    // Compiled on the first evaluation, on the thread of the evaluation (whose
    // stack takes the nesting the parser accepted); never changed afterwards
    private volatile AbstractCompiledExpr? compiled;
    // The free variables, computed on first use
    private volatile HashSet<XdmQName>? freeVariables;

    internal CompiledXPath(string source, StaticContext staticCtx, IExpr expr)
    {
        this.source = source;
        this.staticCtx = staticCtx;
        this.expr = expr;
    }

    /// <summary>Get the source text of the expression.</summary>
    public string Source => this.source;

    /// <summary>Get the static context the expression was compiled with.</summary>
    public StaticContext StaticContext => this.staticCtx;

    /// <summary>Get the parsed expression.</summary>
    public IExpr Expression => this.expr;

    /// <summary>
    /// The variables of the static context the expression uses: the names it
    /// references that it does not bind itself (with <c>for</c>,
    /// <c>let</c>, <c>some</c>/<c>every</c> or as parameter of
    /// an inline function). A host that declares many variables on the static
    /// context (e.g. every <c>sch:let</c> of a Schematron schema) can bind
    /// only these on the dynamic context, or report the declared ones no
    /// expression uses. Computed on the first call.
    /// </summary>
    public HashSet<XdmQName> FreeVariables
    {
        get
        {
            var ret = this.freeVariables;
            if (ret == null)
            {
                // Concurrent first calls may each compute the same set
                ret = ExprWalker.GetFreeVariables(this.expr);
                this.freeVariables = ret;
            }
            return [.. ret];
        }
    }

    /// <summary>Create a new root dynamic context for this expression.</summary>
    public DynamicContext CreateDynamicContext()
    {
        return new DynamicContext(this.staticCtx);
    }

    private AbstractCompiledExpr GetCompiled()
    {
        var ret = this.compiled;
        if (ret == null)
            this.compiled = ret = XPathEvaluator.Compile(this.expr, this.staticCtx);
        return ret;
    }

    /// <summary>
    /// Evaluate the expression. It always sees the static context it was compiled
    /// with (decimal formats, default collation, base URI, namespaces for
    /// lexical QNames in function arguments), also if the dynamic context was
    /// created from another static context, e.g. by a host that evaluates
    /// expressions of several origins against one document.
    /// </summary>
    public XdmSequence Evaluate(DynamicContext ctx)
    {
        var realCtx = ctx.StaticContext == this.staticCtx ? ctx : ctx.WithStaticContext(this.staticCtx);
        return XPathEvaluator.Evaluate(GetCompiled(), realCtx);
    }

    /// <summary>
    /// Explain how the expression was compiled: one node per compiled node with the expression as
    /// text and the fast paths it takes (early exit, the name index, candidate and position
    /// predicates, the memo of calls and filters, kept values, how variables are looked up). The
    /// explanation describes the compiled form that <see cref="Evaluate"/> uses; it costs
    /// nothing at run time and changes nothing an evaluation reads.
    /// </summary>
    public ExplainNode Explain()
    {
        var ret = new ExplainNode("xpath");
        ret.SetAttribute("source", this.source);
        XPathEvaluator.Explain(GetCompiled(), this.staticCtx, ret);
        return ret;
    }

    /// <summary>
    /// The effective boolean value of the expression, with the static context as
    /// in <see cref="Evaluate"/>. Paths and filter expressions stop at
    /// the first decisive item.
    /// </summary>
    public bool EvaluateEffectiveBooleanValue(DynamicContext ctx)
    {
        var realCtx = ctx.StaticContext == this.staticCtx ? ctx : ctx.WithStaticContext(this.staticCtx);
        return XPathEvaluator.EvaluateEffectiveBooleanValue(GetCompiled(), realCtx);
    }
}
