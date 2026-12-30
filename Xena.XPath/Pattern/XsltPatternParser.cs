// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Parser;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Pattern;

/// <summary>
/// Parser for XSLT 3.0 patterns (a port of go-xslt's
/// <c>internal/xpath/pattern.go</c> and <c>pattern_calls.go</c>).
/// The grammar is that of XSLT 3.0 section 5.5.2 (Pattern30): predicate
/// patterns, unions, intersections and differences of path patterns, rooted
/// paths starting with a variable reference or a call of <c>doc</c>,
/// <c>id</c>, <c>element-with-id</c>, <c>key</c> or
/// <c>root</c>, and steps on the child, descendant, attribute, self,
/// descendant-or-self and namespace axes. Default priorities follow section
/// 6.5.
/// </summary>
public sealed class XsltPatternParser
{
    /// <summary>The error code of a pattern that does not match the grammar.</summary>
    public const string ErrInvalidPattern = "XTSE0340";

    private static readonly XsltPatternParser Instance = new XsltPatternParser();

    private XsltPatternParser()
    { }


    private static IExpr? GetParenthesisedContent(IExpr expr)
    {
        if (expr is IExpr.PathExpr path &&
            path.Start == null &&
            !path.Absolute &&
            path.Steps.Count == 1)
        {
            var step = path.Steps[0];
            if (step.Postfix != null && step.Predicates.Count == 0)
                return step.Postfix;
        }
        return null;
    }

    /// <summary>Split the top-level unions, stripping outer parentheses (XSLT 3.0 section 6.5).</summary>
    private static void CollectAlternatives(IExpr expr, List<IExpr> @out)
    {
        List<IExpr> stack = [expr];
        while (stack.Count != 0)
        {
            var cur = stack.RemoveLast();
            if (cur is IExpr.SetExpr set && set.Op == IExpr.SetExpr.SetOp.Union)
            {
                // Right first, so that the left one is processed first
                stack.Add(set.Right);
                stack.Add(set.Left);
                continue;
            }
            var inner = GetParenthesisedContent(cur);
            if (inner != null)
                stack.Add(inner);
            else
                @out.Add(cur);
        }
    }

    /// <summary>The default priority of a single node test (XSLT 3.0 section 6.5).</summary>
    private static double GetNodeTestPriority(NodeTest test)
    {
        switch (test.Kind)
        {
            case NodeTestKind.Name:
                if (test.AnyName)
                    return -0.5;
                if (test.AnyNamespace || test.AnyLocalName)
                    return -0.25;
                return 0;
            case NodeTestKind.ProcessingInstruction:
                return test.Name != null ? 0 : -0.5;
            case NodeTestKind.Element:
            case NodeTestKind.Attribute:
                {
                    var named = !test.AnyName && test.Name != null;
                    var typed = test.TypeName != null;
                    if (named && typed)
                        return 0.25;
                    if (named || typed)
                        return 0;
                    return -0.5;
                }
            case NodeTestKind.SchemaElement:
            case NodeTestKind.SchemaAttribute:
                return 0.25;
            case NodeTestKind.Document:
                {
                    var inner = test.Inner;
                    if (inner != null && (inner.Kind == NodeTestKind.Element || inner.Kind == NodeTestKind.SchemaElement))
                        return GetNodeTestPriority(inner);
                    return -0.5;
                }
            default:
                return -0.5;
        }
    }

    /// <summary>The default priority of one alternative (XSLT 3.0 section 6.5).</summary>
    internal static double GetDefaultPriority(IExpr alternative)
    {
        if (alternative is IExpr.ContextItemExpr)
            return -1;
        if (alternative is IExpr.FilterExpr filter && filter.Primary is IExpr.ContextItemExpr)
            return 1;
        // intersect/except: the priority of the first operand
        var first = alternative;
        while (first is IExpr.SetExpr set && set.Op != IExpr.SetExpr.SetOp.Union)
            first = set.Left;
        if (!(first is IExpr.PathExpr path))
            return 0.5;
        if (path.Start != null)
            return 0.5;
        if (path.Absolute)
            return path.Steps.Count == 0 ? -0.5 : 0.5;
        if (path.Steps.Count != 1)
            return 0.5;
        var step = path.Steps[0];
        if (step.Postfix != null || step.Predicates.Count != 0)
            return 0.5;
        return GetNodeTestPriority(step.Test!);
    }

    /// <summary>
    /// Parse and compile a pattern. A syntax error (XPST0003) of the expression
    /// parser is reported as XTSE0340 with the original error as cause. The top
    /// level unions are split into alternatives (outer parentheses removed);
    /// with more than one alternative each becomes a pattern of its own with
    /// its own source text and default priority, and the default priority of
    /// the whole pattern is the maximum of the alternatives.
    /// </summary>
    public static XsltPattern Parse(string pattern, StaticContext staticCtx)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(staticCtx);
        XPathParser.PatternParseResult result;
        try
        {
            result = XPathParser.ParsePattern(pattern, staticCtx);
        }
        catch (XPathException ex)
        {
            if ("XPST0003".Equals(ex.Code))
                throw new XPathException(ErrInvalidPattern, "Invalid pattern '" + pattern + "': " + ex.Description, ex);
            throw;
        }
        var expr = result.Pattern;
        var sources = result.Sources;

        List<IExpr> altExprs = new();
        CollectAlternatives(expr, altExprs);
        List<CompiledXsltPattern> alternatives = new();
        var max = double.NegativeInfinity;
        foreach (var alt in altExprs)
        {
            var priority = GetDefaultPriority(alt);
            max = Math.Max(max, priority);
            if (altExprs.Count > 1)
            {
                var altSource = sources.GetValueOrDefault(alt);
                alternatives.Add(new CompiledXsltPattern(altSource != null ? altSource : pattern, alt, priority, new(), staticCtx));
            }
        }
        return new CompiledXsltPattern(pattern, expr, max, alternatives, staticCtx);
    }

    /// <summary>
    /// The first step of a path pattern, when it is an element name test, names
    /// an element declaration in a typed mode.
    /// </summary>
    private static IExpr RewriteTypedAlternative(IExpr alt, IXdmSchemaSet schemaSet, bool strict)
    {
        if (!(alt is IExpr.PathExpr path) || path.Start != null || path.Steps.Count == 0)
            return alt;
        var index = 0;
        var first = path.Steps[0];
        if (path.Steps.Count > 1 &&
            first.Axis == Axis.DescendantOrSelf &&
            first.Test != null &&
            first.Test.Kind == NodeTestKind.AnyNode)
            index = 1;
        var step = path.Steps[index];
        var test = step.Test;
        if (step.Axis == Axis.Attribute ||
            step.Axis == Axis.Namespace ||
            test == null ||
            test.Kind != NodeTestKind.Name ||
            test.AnyName ||
            test.AnyNamespace ||
            test.AnyLocalName ||
            test.Name == null)
            return alt;
        var decl = schemaSet.GetElementDeclaration(test.Name);
        if (decl == null)
        {
            if (strict)
                throw new XPathException("XTSE3105", test.Name.EQName +
                    " is not the name of a global element declaration, but the template rule applies to a mode with typed='strict'");
            return alt;
        }
        var @new = new NodeTest(NodeTestKind.SchemaElement, false, false, false, test.Name, null, false, null, decl, null, null);
        List<IExpr.StepExpr> steps = new(path.Steps);
        steps[index] = new IExpr.StepExpr(step.Axis, step.AxisExplicit, @new, step.Predicates, step.Postfix);
        return new IExpr.PathExpr(path.Start, path.Absolute, steps);
    }

    /// <summary>
    /// Apply the rule of a mode with <c>typed="strict"</c> or
    /// <c>typed="lax"</c> (XSLT 3.0 section 6.7.2): an element name test in
    /// the first step of a pattern matches like <c>schema-element(N)</c>;
    /// in a strict mode the name must be declared (XTSE3105).
    /// </summary>
    public static XsltPattern RewriteForTypedMode(XsltPattern pattern, IXdmSchemaSet schemaSet, bool strict)
    {
        if (!(pattern is CompiledXsltPattern compiled))
            return pattern;
        // Never empty: a pattern without a union is its own only alternative
        var alternatives = compiled.Alternatives;
        List<CompiledXsltPattern> newAlternatives = new();
        IExpr? union = null;
        var changed = false;
        foreach (var alt in alternatives)
        {
            var compiledAlt = (CompiledXsltPattern)alt;
            var expr = RewriteTypedAlternative(compiledAlt.PatternExpr, schemaSet, strict);
            changed |= expr != compiledAlt.PatternExpr;
            newAlternatives.Add(new CompiledXsltPattern(compiledAlt.Source, expr, compiledAlt.DefaultPriority, new(), compiledAlt.StaticContext));
            union = union == null ? expr : new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, union, expr);
        }
        if (!changed)
            return pattern;
        return new CompiledXsltPattern(compiled.Source, union!, compiled.DefaultPriority, newAlternatives, compiled.StaticContext);
    }
}
