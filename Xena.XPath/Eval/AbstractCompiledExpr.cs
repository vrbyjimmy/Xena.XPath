// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Runtime.CompilerServices;
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Value;

namespace Xena.XPath.Eval;

/// <summary>
/// An IExpr compiled into a tree of evaluation nodes (closure compilation, see
/// <c>XPathEvaluator.Compile</c>): every node holds its compiled children, so an evaluation
/// dispatches by a virtual call per node instead of a type switch over the expression tree. The
/// semantics are those of the expression; the static context still comes from the dynamic context
/// of each evaluation. Compiled expressions keep no state of a run and can be shared by concurrent
/// evaluations. Evaluate them through <c>XPathEvaluator.Evaluate</c>
/// and <c>XPathEvaluator.EvaluateEffectiveBooleanValue</c>, which
/// map a too deep stack to XPDY0130.
/// </summary>
public abstract class AbstractCompiledExpr
{
    private readonly IExpr expr;

    internal AbstractCompiledExpr(IExpr expr)
    {
        this.expr = expr;
    }

    /// <summary>Get the expression this node was compiled from.</summary>
    public IExpr Expression => this.expr;

    /// <summary>Evaluate the node. Errors from a too deep Java stack are not mapped here.</summary>
    internal abstract XdmSequence Evaluate(DynamicContext ctx);

    /// <summary>
    /// The effective boolean value for the shapes that can stop at the first decisive item (XPath
    /// 3.1 section 2.3.4 allows to skip the evaluation of parts that do not change the result).
    /// </summary>
    internal virtual bool? TryEarlyEbv(DynamicContext ctx, bool predicate)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        return null;
    }

    /// <summary>
    /// The effective boolean value, stopping at the first decisive item where the shape allows it
    /// (boolean)) and evaluating completely otherwise.
    /// </summary>
    internal bool GetEbv(DynamicContext ctx)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        // Optimisation (early exit): stop at the first decisive item where the shape allows it
        var early = TryEarlyEbv(ctx, false);
        if (early != null)
            return early.Value;
        return Atomizer.GetEffectiveBooleanValue(Evaluate(ctx));
    }

    /// <summary>
    /// Is the value non-empty? Paths whose last step is an axis step and filter expressions override
    /// this to stop at the first item; this implementation evaluates completely.
    /// </summary>
    internal virtual bool Exists(DynamicContext ctx)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        return !Evaluate(ctx).IsEmpty;
    }

    /// <summary>
    /// The name of the explanation node of this node (see
    /// ExplainNode)):
    /// the simple class name without the suffix <c>Node</c>, in lower case with hyphens, e.g.
    /// <c>function-call</c> for <c>FunctionCallNode</c>.
    /// </summary>
    internal string ExplainName
    {
        get
        {
            var @class = GetType().Name;
            if (@class.EndsWith("Node", StringComparison.Ordinal) && @class.Length > 4)
                @class = @class[0..(@class.Length - 4)];
            var sb = new StringBuilder(@class.Length + 4);
            for (var i = 0; i < @class.Length; ++i)
            {
                var c = @class[i];
                if (JavaCharacter.IsUpperCase(c))
                {
                    if (i > 0)
                        sb.Append('-');
                    sb.Append(char.ToLowerInvariant(c));
                }
                else
                    sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Add what the compilation decided for this node to its explanation node, and the explanation
    /// of its compiled children through String).
    /// Evaluation never calls it, and it must not change any state that an evaluation reads. This
    /// implementation adds nothing.
    /// </summary>
    internal virtual void ExplainContent(ExplainContext ec, ExplainNode node)
    { }

    public override string ToString()
    {
        return GetType().Name + "[" + this.expr + "]";
    }
}
