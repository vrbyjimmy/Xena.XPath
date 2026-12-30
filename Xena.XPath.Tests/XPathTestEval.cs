// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Context;
using Xena.XPath.Value;

namespace Xena.XPath.Tests;

/// <summary>Evaluates an expression without a context item, for the tests.</summary>
internal static class XPathTestEval
{
    internal static XdmSequence Eval(string expr)
    {
        var xpath = XPathCompiler.Compile(expr, new StaticContext());
        return xpath.Evaluate(xpath.CreateDynamicContext());
    }

    /// <summary>The lexical forms of the atomic result items, separated by a space.</summary>
    internal static string EvalString(string expr)
    {
        var sb = new StringBuilder();
        foreach (var item in Eval(expr))
        {
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(((XdmAtomic)item).Lexical);
        }
        return sb.ToString();
    }

    /// <summary>The adaptive serialization of the result, items separated by a space (fn:serialize).</summary>
    internal static string Adaptive(string expr)
    {
        return EvalString("serialize(" + expr + ", map{'method':'adaptive','item-separator':' '})");
    }

    internal static void AssertError(string code, string expr)
    {
        try
        {
            Eval(expr);
            Assert.Fail("Expected error " + code + " for " + expr);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, expr + ": " + ex.Message);
        }
    }
}
