// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;

namespace Xena.XPath.Fn;

/// <summary>
/// Optional traits of an <see cref="XPathFunction"/> (the default methods of phoxtrot's IXPathFunction): implemented by the object
/// whose method the delegate calls (<see cref="Delegate.Target"/>). A function whose target does not implement it is a host function
/// that is not deterministic and not run-independent.
/// </summary>
public interface IXPathFunctionTraits
{
    /// <summary>
    /// Whether the function is pure: its value depends only on its arguments and the static context, it has no side effects, and it
    /// creates no new nodes. It must not read the focus (context item, position, size), the current item, variables or host state of
    /// the dynamic context: the evaluator treats a call as free of the focus, so it may evaluate a predicate holding the call once for
    /// all candidates and keep the value of a call per evaluation like those of built-in functions. A kept call is not counted again
    /// by the limits of the evaluation.
    /// </summary>
    bool IsDeterministic { get; }

    /// <summary>
    /// Whether the value of a call in this evaluation is the same as in every other evaluation, in any run, with the same implicit
    /// timezone and default language. A call site whose arguments are all literals then keeps the value of its first successful
    /// evaluation for all later evaluations with the same settings (only a value of atomic values, maps and arrays, see
    /// <see cref="Eval.RunIndependentValue"/>). Asked on every evaluation of such a call site. A function that returns
    /// <c>true</c> must also be pure (<see cref="IsDeterministic"/>).
    /// </summary>
    /// <param name="ctx">The dynamic context of the call.</param>
    /// <returns>Whether the value of the call may be kept for all evaluations with the same settings.</returns>
    bool IsRunIndependent(DynamicContext ctx);

    /// <summary>The kind of function an explanation names for a call of this function, for example <c>host</c> or <c>stylesheet</c>.</summary>
    string ExplainKind { get; }
}
