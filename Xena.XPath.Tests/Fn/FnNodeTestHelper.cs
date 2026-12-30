// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Evaluation helpers for the tests of the node, QName, URI and resource
/// functions.
/// </summary>
sealed class FnNodeTestHelper
{
    private FnNodeTestHelper()
    { }

    internal static IXdmNode Parse(string xml)
    {
        return XdmParser.Parse(xml);
    }

    internal static XdmSequence EvalExpr(string expr, string? baseUri, IXdmItem? contextItem, Action<DynamicContext>? customizer)
    {
        var @static = new StaticContext();
        @static.SetBaseUri(baseUri);
        var compiled = XPathCompiler.Compile(expr, @static);
        var ctx = compiled.CreateDynamicContext();
        if (customizer != null)
            customizer(ctx);
        if (contextItem != null)
            ctx = ctx.WithFocus(contextItem, 1, 1);
        return compiled.Evaluate(ctx);
    }

    internal static XdmSequence EvalExpr(string expr, IXdmItem? contextItem)
    {
        return EvalExpr(expr, null, contextItem, null);
    }

    internal static XdmSequence EvalExpr(string expr)
    {
        return EvalExpr(expr, null, null, null);
    }


    internal static string Str(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length != 0)
                sb.Append(' ');
            sb.Append(FnAccessor.GetStringValue(item));
        }
        return sb.ToString();
    }

    internal static string Str(string expr, IXdmItem? contextItem)
    {
        return Str(EvalExpr(expr, contextItem));
    }

    internal static string Str(string expr)
    {
        return Str(EvalExpr(expr));
    }

    internal static void AssertError(string code, Action runnable)
    {
        try
        {
            runnable();
            Assert.Fail("Expected error " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, ex.Message);
        }
    }

    internal static void AssertError(string code, string expr, IXdmItem? item)
    {
        AssertError(code, () => EvalExpr(expr, item));
    }

    internal static void AssertError(string code, string expr)
    {
        AssertError(code, () => EvalExpr(expr));
    }
}
