// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;

namespace Xena.XPath;

/// <summary>
/// The binding expression of a variable, compiled once by <code>XPathStreamabilityAnalyzer.analyzeBinding</code> and
/// declared with <code>XPathStreamabilityAnalyzer.addBoundVariable</code>, e.g. a <code>sch:let</code> shared by the
/// assertions of a Schematron rule. It also carries the result of the binding expression analysed on its own.
/// </summary>
public sealed class XPathStreamabilityBinding
{
    private readonly IExpr expr;
    private readonly XPathStreamabilityResult result;

    internal XPathStreamabilityBinding(IExpr expr, XPathStreamabilityResult result)
    {
        this.expr = expr;
        this.result = result;
    }


    internal IExpr Expression => this.expr;

    /// <summary>Get the result of the analysis of the binding expression.</summary>
    public XPathStreamabilityResult Result => this.result;

    public override string ToString()
    {
        return "binding: " + this.result;
    }
}
