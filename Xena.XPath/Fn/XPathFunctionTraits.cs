// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;

namespace Xena.XPath.Fn;

/// <summary>The traits of an <see cref="XPathFunction"/>: those of its <see cref="IXPathFunctionTraits"/> target, else those of a host function.</summary>
public static class XPathFunctionTraits
{
    /// <summary>Whether the function is pure (<see cref="IXPathFunctionTraits.IsDeterministic"/>).</summary>
    /// <param name="function">The function.</param>
    /// <returns>Whether the function is pure.</returns>
    public static bool IsDeterministic(XPathFunction function) => function.Target is IXPathFunctionTraits traits && traits.IsDeterministic;

    /// <summary>Whether a call of the function is run-independent (<see cref="IXPathFunctionTraits.IsRunIndependent"/>).</summary>
    /// <param name="function">The function.</param>
    /// <param name="ctx">The dynamic context of the call.</param>
    /// <returns>Whether the value of the call may be kept for all evaluations with the same settings.</returns>
    public static bool IsRunIndependent(XPathFunction function, DynamicContext ctx) =>
        function.Target is IXPathFunctionTraits traits && traits.IsRunIndependent(ctx);

    /// <summary>The kind an explanation names for the function (<see cref="IXPathFunctionTraits.ExplainKind"/>), by default <c>host</c>.</summary>
    /// <param name="function">The function.</param>
    /// <returns>The kind.</returns>
    public static string GetExplainKind(XPathFunction function) => function.Target is IXPathFunctionTraits traits ? traits.ExplainKind : "host";
}
