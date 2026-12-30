// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Context;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// A nesting too deep for the stack of the calling thread ends in XPDY0130 (or a result), never in a stack overflow: .NET can not
/// catch one, the process would end (Java turns its StackOverflowError into XPDY0130).
/// </summary>
[TestClass]
public sealed class EvaluationDepthTest
{
    private static string Nested(string open, string inner, string close, int depth) =>
        new StringBuilder().Insert(0, open, depth).Append(inner).Insert((open.Length * depth) + inner.Length, close, depth).ToString();

    private static string Bindings(string keyword, int count, string end)
    {
        var sb = new StringBuilder(keyword).Append(' ');
        for (var i = 0; i < count; i++)
            sb.Append(i == 0 ? string.Empty : ", ").Append("$a").Append(i).Append(" in 1");
        return sb.Append(' ').Append(end).ToString();
    }

    /// <summary>Compiles and evaluates on a thread of a 1 MB stack (the thread pool's is 1.5 MB): its value, or the code of its error.</summary>
    private static string Run(string expr)
    {
        var result = string.Empty;
        Exception? unexpected = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    var xpath = XPathCompiler.Compile(expr, new StaticContext());
                    result = string.Join(" ", xpath.Evaluate(xpath.CreateDynamicContext()).Select(x => x is XdmAtomic a ? a.Lexical : x.GetType().Name));
                }
                catch (XPathException ex)
                {
                    result = ex.Code;
                }
                catch (Exception ex)
                {
                    unexpected = ex;
                }
            },
            1024 * 1024);
        thread.Start();
        thread.Join();
        Assert.IsNull(unexpected, unexpected?.ToString());
        return result;
    }

    [TestMethod]
    [DataRow("1+(", "1", ")", 3000, "3001")]
    [DataRow("if (1) then (", "1", ") else 0", 2400, "1")]
    [DataRow("1[", "1", "]", 2400, "1")]
    [DataRow("-(", "1", ")", 4999, "-1")]
    [DataRow("[", "1", "]", 4999, "XdmArray")]
    public void ADeepNestingIsAnErrorNotACrash(string open, string inner, string close, int depth, string value)
    {
        var result = Run(Nested(open, inner, close, depth));

        Assert.IsTrue(result == "XPDY0130" || result == value, result);
    }

    [TestMethod]
    public void ALongChainIsAnErrorNotACrash()
    {
        var result = Run(string.Join("+", Enumerable.Repeat("1", 4999)));

        Assert.IsTrue(result is "XPDY0130" or "4999", result);
    }

    [TestMethod]
    public void ManyBindingsAreAnErrorNotACrash()
    {
        Assert.IsTrue(Run(Bindings("for", 50000, "return 7")) is "XPDY0130" or "7");
        Assert.IsTrue(Run(Bindings("some", 50000, "satisfies true()")) is "XPDY0130" or "true");
        Assert.AreEqual("7", Run(Bindings("for", 50, "return 7")), "A usual number of bindings works.");
    }
}
