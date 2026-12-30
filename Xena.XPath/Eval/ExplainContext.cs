// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;

namespace Xena.XPath.Eval;

/// <summary>
/// The state of one explanation of a compiled expression (see
/// ExplainNode)): a dynamic
/// context without focus for the decisions that read the static context, and the depth of the
/// explanation, which is limited because the compiled tree is walked on the caller's stack.
/// </summary>
sealed class ExplainContext
{
    /// <summary>Below this depth the compiled nodes are not explained further.</summary>
    internal const int MaxDepth = 200;

    private readonly DynamicContext ctx;
    private int depth;

    internal ExplainContext(StaticContext staticCtx)
    {
        this.ctx = new DynamicContext(staticCtx);
    }


    internal DynamicContext DynamicContext => this.ctx;

    /// <summary>
    /// Add the explanation of a compiled node as a child: its name, its role in the parent, the
    /// expression as text and what ExplainNode)
    /// adds. Below.MAX_DEPTH only the name, role and expression are given, with
    /// <c>truncated="true"</c>.
    /// </summary>
    internal ExplainNode Add(AbstractCompiledExpr expr, ExplainNode parent, string? role)
    {
        var node = parent.AddChild(expr.ExplainName);
        node.SetAttribute("role", role);
        node.SetAttribute("expr", ExprPrinter.GetAsString(expr.Expression));
        if (this.depth >= MaxDepth)
        {
            node.SetAttribute("truncated", "true");
            return node;
        }
        this.depth++;
        try
        {
            expr.ExplainContent(this, node);
        }
        finally
        {
            this.depth--;
        }
        return node;
    }
}
