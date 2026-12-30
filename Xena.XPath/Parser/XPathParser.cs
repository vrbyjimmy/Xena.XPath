// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;

namespace Xena.XPath.Parser;

/// <summary>
/// Recursive-descent parser for XPath 3.1 (a port of go-xslt's
/// <c>internal/xpath/parser.go</c> and <c>lexer.go</c>). All QNames
/// are resolved against the static context at parse time; unbound prefixes are
/// XPST0081, syntax errors XPST0003. Nesting depth is limited so that hostile
/// input cannot overflow the Java stack (XPDY0130 as go-xslt does); a parse that
/// still overflows a small caller stack is repeated once on a helper thread
/// with a large stack, so the result does not depend on the caller's stack. Further
/// static checks done here: XPST0017 (unknown function name/arity), XPST0008
/// (undeclared variable, unknown type in a kind test, schema-element and
/// schema-attribute tests without a schema), XPST0051 (unknown atomic type in
/// a SequenceType), XPST0080 and XQST0052 (invalid cast targets), XQST0039
/// (duplicate inline function parameter) and XQST0070 (the xmlns namespace in
/// a name test).
/// </summary>
public sealed class XPathParser
{
    /// <summary>Result of StaticContext).</summary>
    public sealed record FunctionSignature(List<SeqType> ParamTypes, SeqType ReturnType)
    { }

    /// <summary>Result of StaticContext).</summary>
    public sealed record PatternParseResult(IExpr Pattern, Dictionary<IExpr, string> Sources)
    { }

    /// <summary>A parse result with the constructs the XPath 2.0 language check found.</summary>
    private sealed record Checked<T>(T Value, List<XPathLanguageWarning> Warnings)
    { }

    private static readonly XPathParser Instance = new XPathParser();

    private XPathParser()
    { }

    /// <summary>
    /// Run a parse in the stack guard and hand the constructs the XPath 2.0 language check found to
    /// the listener of the static context, after the parse succeeded and on the calling thread (the
    /// stack guard may run the parse on a helper thread, and a parse it repeats must not report
    /// twice).
    /// </summary>
    private static T ParseChecked<T>(string src, StaticContext staticCtx, Func<XPathParserImpl, T> parse)
    {
        var @checked = XPathParserImpl.RunWithStackGuard(() =>
        {
            var parser = new XPathParserImpl(src, staticCtx);
            var ret = parse(parser);
            return new Checked<T>(ret, parser.LanguageWarnings);
        }, src);
        var listener = staticCtx.XPath20WarningListener;
        if (listener != null)
            foreach (var warning in @checked.Warnings)
                listener(warning);
        return @checked.Value;
    }

    /// <summary>Parse an XPath expression into its AST.</summary>
    public static IExpr Parse(string expr, StaticContext staticCtx)
    {
        ArgumentNullException.ThrowIfNull(expr);
        ArgumentNullException.ThrowIfNull(staticCtx);
        return ParseChecked(expr, staticCtx, parser =>
        {
            var ret = parser.ParseExpression();
            if (staticCtx.IsStaticTyping)
            {
                XPathStaticAxes.CheckStaticEmptyPaths(ret);
                XPathStaticTyping.CheckTypes(ret, staticCtx);
            }
            return ret;
        });
    }

    /// <summary>
    /// Parse an XSLT 3.0 pattern (production Pattern30 of XSLT 3.0 section
    /// 5.5.2). Syntax errors are reported as XPST0003 like in expressions; the
    /// caller maps them to XTSE0340. See <c>XsltPatternParser</c> for the
    /// shape of the AST.
    /// </summary>
    public static PatternParseResult ParsePattern(string pattern, StaticContext staticCtx)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(staticCtx);
        Dictionary<IExpr, string> sources = new(ReferenceEqualityComparer.Instance);
        var ret = ParseChecked(pattern, staticCtx, parser =>
        {
            sources.Clear();
            return parser.ParsePattern(sources);
        });
        return new PatternParseResult(ret, sources);
    }

    /// <summary>Parse a SequenceType on its own, e.g. <c>xs:string?</c> or <c>element(a)*</c>.</summary>
    public static SeqType ParseSequenceType(string type, StaticContext staticCtx)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(staticCtx);
        return ParseChecked(type, staticCtx, p => p.ParseSequenceTypeOnly());
    }

    /// <summary>
    /// Parse a function signature in F&amp;O notation without parameter names: <c>(xs:string?, item()*) as
    /// xs:boolean</c>.
    /// </summary>
    public static FunctionSignature ParseFunctionSignature(string signature, StaticContext staticCtx)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(staticCtx);
        return XPathParserImpl.RunWithStackGuard(() => new XPathParserImpl(signature, staticCtx).ParseFunctionSignature(), signature);
    }
}
