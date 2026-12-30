// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// No built-in function may fail with anything but an XPathException on an argument of any shape, whether the
/// function conversion rules accept it or not, and under XPath 1.0 compatibility, where the strict check is skipped
/// and the implementation sees the more lenient conversion result.
/// </summary>
[TestClass]
public sealed class BuiltinOddArgumentsTest
{
    private static readonly string[] Candidates = { "()",
        "'a'",
        "1",
        "1.5e0",
        "xs:double('NaN')",
        "true()",
        "xs:untypedAtomic('2')",
        "QName('urn:x', 'q')",
        ".",
        "/r/c",
        "(1, 2)",
        "('a', 'b')",
        "map{1: 2}",
        "[1]",
        "abs#1" };

    [TestMethod]
    public void TestNoFailureButXPathException()
    {
        // Would read files, wait or print
        HashSet<string> skip = ["doc", "doc-available", "collection", "uri-collection", "unparsed-text", "unparsed-text-lines", "unparsed-text-available", "json-doc", "transform", "trace"];
        var doc = FnNodeTestHelper.Parse("<r a='1'><c>x</c><!--k--></r>");
        List<string> problems = new();
        var calls = 0;
        foreach (var compat in new bool[] { false, true })
        {
            var @static = new StaticContext();
            @static.SetXPath10Compatibility(compat);
            var xp = XPathCompiler.Compile("1", @static);
            var ctx = xp.CreateDynamicContext().WithFocus(doc, 1, 1);
            List<XdmSequence> values = new();
            foreach (var candidate in Candidates)
                values.Add(XPathCompiler.Compile(candidate, @static).Evaluate(ctx));
            foreach (var def in FunctionLibrary.Default.AllFunctions)
            {
                if (skip.Contains(def.Name.LocalName))
                    continue;
                for (var i = 0; i < Candidates.Length; ++i)
                {
                    List<XdmSequence> args = new();
                    for (var j = 0; j < def.Arity; ++j)
                        args.Add(values[i]);
                    ++calls;
                    try
                    {
                        XPathEvaluator.CallFunction(ctx, new BuiltInFunctionItem(def, ctx), args);
                    }
                    catch (XPathException)
                    {
                        // Fine
                    }
                    catch (Exception ex) when (ex is Exception || ex is InsufficientExecutionStackException)
                    {
                        problems.Add(def.Name.LocalName +
                            "#" +
                            def.Arity +
                            " (compat=" +
                            compat +
                            ") on " +
                            Candidates[i] +
                            ": " +
                            ex);
                    }
                }
            }
        }
        Assert.IsTrue(calls > 4000);
        if (problems.Count != 0)
            Assert.Fail(problems.Count + " failures:\n" + string.Join("\n", problems));
    }
}
