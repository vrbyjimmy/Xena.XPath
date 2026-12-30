// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Parser;

namespace Xena.XPath;

/// <summary>Entry point: compile an XPath 3.1 expression.</summary>
public sealed class XPathCompiler
{
    private static readonly XPathCompiler Instance = new XPathCompiler();

    private XPathCompiler()
    { }

    /// <summary>
    /// Parse the expression text against the static context into an AST and
    /// wrap it, together with the source text and the static context, in an
    /// immutable CompiledXPath. Nothing is evaluated.
    /// </summary>
    public static CompiledXPath Compile(string expr, StaticContext staticCtx)
    {
        ArgumentNullException.ThrowIfNull(expr);
        ArgumentNullException.ThrowIfNull(staticCtx);
        return new CompiledXPath(expr, staticCtx, XPathParser.Parse(expr, staticCtx));
    }
}
