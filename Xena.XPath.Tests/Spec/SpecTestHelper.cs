// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Spec;

/// <summary>The helpers of the specification tests (phoxtrot SpecTestHelper): cases of an expression and its expected value or error.</summary>
public static class SpecTestHelper
{
    /// <summary>A case whose first item has the string value.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="want">The expected string value.</param>
    /// <returns>The case.</returns>
    public static SpecCase Ok(string expr, string want) => new(expr, want, null);

    /// <summary>A case that raises the error.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="code">The expected error code.</param>
    /// <returns>The case.</returns>
    public static SpecCase Err(string expr, string code) => new(expr, null, code);

    /// <summary>The default environment: the document <c>&lt;r/&gt;</c>.</summary>
    /// <returns>The environment.</returns>
    public static SpecEnv Env() => new();

    /// <summary>An environment of a context document.</summary>
    /// <param name="source">The XML of the document.</param>
    /// <returns>The environment.</returns>
    public static SpecEnv Env(string source) => new SpecEnv().Src(source);

    /// <summary>Parses XML.</summary>
    /// <param name="xml">The XML.</param>
    /// <returns>The document node.</returns>
    public static IXdmNode Parse(string xml)
    {
        try
        {
            return XdmParser.Parse(xml);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new ArgumentException("Failed to parse " + xml, ex);
        }
    }

    /// <summary>Evaluates an expression in an environment.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="env">The environment.</param>
    /// <returns>The value.</returns>
    public static XdmSequence EvalExpr(string expr, SpecEnv? env)
    {
        var sc = new StaticContext();
        foreach (var entry in env!.Namespaces)
        {
            sc.DeclareNamespace(entry.Key, entry.Value);
        }

        foreach (var entry in env.Variables)
        {
            sc.DeclareVariable(entry.Key);
        }

        env.StaticSetupAction?.Invoke(sc);
        var xp = XPathCompiler.Compile(expr, sc);
        var ctx = xp.CreateDynamicContext();
        if (!env.HasNoContext)
        {
            var item = env.ContextItem ?? Parse(env.Source);
            ctx = ctx.WithFocus(item, 1, 1);
        }

        foreach (var entry in env.Variables)
        {
            ctx = ctx.WithVariable(entry.Key, entry.Value);
        }

        if (env.DynamicSetupFunc != null)
        {
            ctx = env.DynamicSetupFunc(ctx);
        }

        return xp.Evaluate(ctx);
    }

    /// <summary>Evaluates an expression on the document <c>&lt;r/&gt;</c>.</summary>
    /// <param name="expr">The expression.</param>
    /// <returns>The value.</returns>
    public static XdmSequence EvalExpr(string expr) => EvalExpr(expr, Env());

    /// <summary>The string of the first item of a sequence: the lexical form of an atomic value, the string value of a node.</summary>
    /// <param name="seq">The sequence.</param>
    /// <returns>The string, empty for an empty sequence or a function.</returns>
    public static string Str(XdmSequence seq)
    {
        if (seq.Count == 0)
        {
            return string.Empty;
        }

        return seq[0] switch
        {
            XdmAtomic atomic => atomic.Lexical,
            IXdmNode node => node.StringValue,
            _ => string.Empty,
        };
    }

    /// <summary>The string of the first item of the value of an expression.</summary>
    /// <param name="expr">The expression.</param>
    /// <returns>The string.</returns>
    public static string Str(string expr) => Str(EvalExpr(expr));

    /// <summary>The error code an expression raises.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="env">The environment.</param>
    /// <returns>The code, or null if it raises none.</returns>
    public static string? ErrorCode(string expr, SpecEnv env)
    {
        try
        {
            EvalExpr(expr, env);
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    /// <summary>Checks one case.</summary>
    /// <param name="env">The environment.</param>
    /// <param name="specCase">The case.</param>
    /// <returns>The failure, or null if the case passes.</returns>
    public static string? Check(SpecEnv? env, SpecCase specCase)
    {
        XdmSequence result;
        try
        {
            result = EvalExpr(specCase.Expr, env);
        }
        catch (XPathException ex)
        {
            if (specCase.Code == null)
            {
                return specCase.Expr + ": unexpected error " + ex.Code + ": " + ex.Message;
            }

            if (specCase.Code != ex.Code)
            {
                return specCase.Expr + ": error " + ex.Code + " (" + ex.Message + "), want " + specCase.Code;
            }

            return null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return specCase.Expr + ": unexpected exception " + ex.GetType().Name + ": " + ex.Message + " at " +
                string.Join(" < ", (ex.StackTrace ?? string.Empty).Split('\n').Take(3).Select(x => x.Trim()));
        }

        var got = Str(result);
        if (specCase.Code != null)
        {
            return specCase.Expr + ": got '" + got + "', want error " + specCase.Code;
        }

        if (got != specCase.Want)
        {
            return specCase.Expr + " = '" + got + "', want '" + specCase.Want + "'";
        }

        return null;
    }

    /// <summary>Runs cases in an environment; fails with every failing case.</summary>
    /// <param name="env">The environment.</param>
    /// <param name="cases">The cases.</param>
    public static void Run(SpecEnv env, params SpecCase[] cases)
    {
        var errors = new List<string>();
        foreach (var specCase in cases)
        {
            var error = Check(env, specCase);
            if (error != null)
            {
                errors.Add(error);
            }
        }

        if (errors.Count > 0)
        {
            Assert.Fail(errors.Count + " of " + cases.Length + " cases failed:\n  " + string.Join("\n  ", errors));
        }
    }

    /// <summary>Runs cases on a context document.</summary>
    /// <param name="source">The XML of the document.</param>
    /// <param name="cases">The cases.</param>
    public static void Run(string source, params SpecCase[] cases) => Run(Env(source), cases);

    /// <summary>Runs cases on the document <c>&lt;r/&gt;</c>.</summary>
    /// <param name="cases">The cases.</param>
    public static void Run(params SpecCase[] cases) => Run(Env(), cases);
}
