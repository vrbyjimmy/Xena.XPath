// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Ops;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for IXPathFunctionTraits and XPathFunctionTraits: what a host function says of itself.</summary>
[TestClass]
public sealed class XPathFunctionTraitsTest
{
    /// <summary>A host function that counts its calls and says what its traits are.</summary>
    private sealed class Counted(bool deterministic, bool runIndependent) : IXPathFunctionTraits
    {
        public int Calls { get; private set; }

        public bool IsDeterministic => deterministic;

        public string ExplainKind => "counted";

        public bool IsRunIndependent(DynamicContext ctx) => runIndependent;

        public XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
        {
            this.Calls++;
            return XdmSequence.Of(XdmAtomic.String(Atomizer.GetStringValue(args[0].First).ToUpperInvariant()));
        }
    }

    private static CompiledXPath Compile(XPathFunction function)
    {
        var library = FunctionLibrary.CreateDefault().Register("urn:my", "shout", "(xs:string) as xs:string", function);
        var context = new StaticContext().SetFunctionLibrary(library).DeclareNamespace("my", "urn:my");
        return XPathCompiler.Compile("my:shout('hello')", context);
    }

    private static string Run(CompiledXPath xpath) =>
        string.Join(" ", xpath.Evaluate(xpath.CreateDynamicContext()).Select(Atomizer.GetStringValue));

    [TestMethod]
    public void ARunIndependentCallOfConstantArgumentsIsKeptAcrossRuns()
    {
        var function = new Counted(true, true);
        var xpath = Compile(function.Call);

        Assert.AreEqual("HELLO", Run(xpath));
        Assert.AreEqual("HELLO", Run(xpath));
        Assert.AreEqual(1, function.Calls);
    }

    [TestMethod]
    public void AFunctionWithoutTraitsIsCalledInEveryRun()
    {
        var calls = 0;
        var xpath = Compile((ctx, args) =>
        {
            calls++;
            return XdmSequence.Of(XdmAtomic.String("x"));
        });

        Run(xpath);
        Run(xpath);
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public void AFunctionThatDependsOnTheRunIsCalledInEveryRun()
    {
        var function = new Counted(true, false);
        var xpath = Compile(function.Call);

        Run(xpath);
        Run(xpath);
        Assert.AreEqual(2, function.Calls);
    }

    [TestMethod]
    public void TheTraitsAreRead()
    {
        var pure = new Counted(true, false);
        XPathFunction plain = (ctx, args) => XdmSequence.Empty;

        Assert.IsTrue(XPathFunctionTraits.IsDeterministic(pure.Call));
        Assert.IsFalse(XPathFunctionTraits.IsDeterministic(plain));
        Assert.AreEqual("counted", XPathFunctionTraits.GetExplainKind(pure.Call));
        Assert.AreEqual("host", XPathFunctionTraits.GetExplainKind(plain));
    }

    [TestMethod]
    public void TheExplanationNamesTheKindAndTheKeptValue()
    {
        var explained = Compile(new Counted(true, true).Call).Explain().FindFirst("function-call");

        Assert.IsNotNull(explained);
        Assert.AreEqual("counted", explained.GetAttribute("function"));
        Assert.AreEqual("true", explained.GetAttribute("pure"));
        Assert.AreEqual("across runs", explained.GetAttribute("kept"));
    }
}
