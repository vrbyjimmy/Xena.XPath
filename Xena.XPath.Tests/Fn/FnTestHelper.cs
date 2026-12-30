// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Helper for testing functions through complete XPath expressions.</summary>
sealed class FnTestHelper
{
    private static readonly FnTestHelper Instance = new FnTestHelper();

    private FnTestHelper()
    { }

    internal static XdmSequence EvalExpr(string expr, IXdmItem? contextItem)
    {
        var xp = XPathCompiler.Compile(expr, new StaticContext());
        var ctx = xp.CreateDynamicContext();
        if (contextItem != null)
            ctx = ctx.WithFocus(contextItem, 1, 1);
        return xp.Evaluate(ctx);
    }

    internal static XdmSequence EvalExpr(string expr)
    {
        return EvalExpr(expr, null);
    }


    internal static string Typed(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            if (item is XdmAtomic atomic)
                sb.Append(atomic.Type.LocalName).Append(':').Append(atomic.Lexical);
            else
                if (item is IXdmNode node)
                    sb.Append(node.Name == null ? node.Kind.ToString() : node.Name.LocalName);
                else
                    sb.Append(item.ToString());
        }
        return sb.ToString();
    }


    internal static string Lex(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            if (item is XdmAtomic atomic)
                sb.Append(atomic.Lexical);
            else
                if (item is IXdmNode node && node.Name != null)
                    sb.Append(node.Name.LocalName);
                else
                    sb.Append(item.ToString());
        }
        return sb.ToString();
    }

    internal static void AssertTyped(string expected, string expr)
    {
        Assert.AreEqual(expected, Typed(EvalExpr(expr)), expr);
    }

    internal static void AssertLex(string expected, string expr)
    {
        Assert.AreEqual(expected, Lex(EvalExpr(expr)), expr);
    }

    internal static XPathException AssertXPathError(string code, string expr, IXdmItem? contextItem)
    {
        try
        {
            var result = EvalExpr(expr, contextItem);
            Assert.Fail(expr + ": expected error " + code + " but got " + Typed(result));
            throw new InvalidOperationException();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, expr + ": " + ex.Message);
            return ex;
        }
    }

    internal static XPathException AssertXPathError(string code, string expr)
    {
        return AssertXPathError(code, expr, null);
    }
}
