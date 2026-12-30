// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>coreRun</c> (functions_core_test.go): like
/// SpecCase...), but the result is rendered as
/// the string values of all its items joined by "|", and the empty sequence as
/// "()".
/// </summary>
sealed class FnCoreTestHelper
{
    private static readonly FnCoreTestHelper Instance = new FnCoreTestHelper();

    private FnCoreTestHelper()
    { }


    internal static string Render(XdmSequence seq)
    {
        if (seq.IsEmpty)
            return "()";
        var sb = new StringBuilder();
        var first = true;
        foreach (var item in seq)
        {
            if (!first)
                sb.Append('|');
            first = false;
            if (item is XdmAtomic atomic)
                sb.Append(atomic.Lexical);
            else
                if (item is IXdmNode node)
                    sb.Append(node.StringValue);
        }
        return sb.ToString();
    }

    private static string? Check(SpecEnv? env, SpecCase @case)
    {
        XdmSequence result;
        try
        {
            result = SpecTestHelper.EvalExpr(@case.Expr, env);
        }
        catch (XPathException ex)
        {
            if (@case.Code == null)
                return @case.Expr + ": unexpected error " + ex.Code + ": " + ex.Message;
            if (!@case.Code.Equals(ex.Code))
                return @case.Expr + ": error " + ex.Code + " (" + ex.Message + "), want " + @case.Code;
            return null;
        }
        catch (Exception ex)
        {
            return @case.Expr + ": unexpected exception " + ex;
        }
        var got = Render(result);
        if (@case.Code != null)
            return @case.Expr + ": got '" + got + "', want error " + @case.Code;
        if (!got.Equals(@case.Want))
            return @case.Expr + " = '" + got + "', want '" + @case.Want + "'";
        return null;
    }

    /// <summary>
    /// Run a table of cases with the "|"-joined rendering and fail with all
    /// mismatches.
    /// </summary>
    internal static void CoreRun(SpecEnv env, params SpecCase[] cases)
    {
        List<string> errors = new();
        foreach (var @case in cases)
        {
            var error = Check(env, @case);
            if (error != null)
                errors.Add(error);
        }
        if (errors.Count != 0)
            Assert.Fail(errors.Count + " of " + cases.Length + " cases failed:\n  " + string.Join("\n  ", errors));
    }

    internal static void CoreRun(string source, params SpecCase[] cases)
    {
        CoreRun(SpecTestHelper.Env(source), cases);
    }

    internal static void CoreRun(params SpecCase[] cases)
    {
        CoreRun(SpecTestHelper.Env(), cases);
    }
}
