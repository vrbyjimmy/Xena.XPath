// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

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

    [TestMethod]
    public void AKeptValueIsComputedAgainForAnotherTimezoneOrLanguage()
    {
        var function = new Counted(true, true);
        var xpath = Compile(function.Call);

        Run(xpath);
        var ctx = xpath.CreateDynamicContext();
        ctx.SetImplicitTimezoneMinutes(ctx.ImplicitTimezoneMinutes + 60);
        xpath.Evaluate(ctx);
        Assert.AreEqual(2, function.Calls);
        var lang = xpath.CreateDynamicContext();
        lang.SetDefaultLanguage("de");
        xpath.Evaluate(lang);
        Assert.AreEqual(3, function.Calls);
    }

    [TestMethod]
    public void AValueOfNodesIsNotKept()
    {
        var calls = 0;
        var doc = XdmParser.Parse("<a/>", true, null, null);
        var function = new Counted(true, true);
        XPathFunction nodes = (ctx, args) =>
        {
            calls++;
            return XdmSequence.Of(doc);
        };
        var library = FunctionLibrary.CreateDefault().Register("urn:my", "node", "(xs:string) as node()", WithTraits(function, nodes));
        var context = new StaticContext().SetFunctionLibrary(library).DeclareNamespace("my", "urn:my");
        var xpath = XPathCompiler.Compile("my:node('x')", context);

        xpath.Evaluate(xpath.CreateDynamicContext());
        xpath.Evaluate(xpath.CreateDynamicContext());
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public void AnErrorIsNotKept()
    {
        var calls = 0;
        XPathFunction failing = (ctx, args) =>
        {
            calls++;
            throw new XPathException(new XdmQName("urn:e", "MYERR0001"), "failed", null, null);
        };
        var library = FunctionLibrary.CreateDefault().Register("urn:my", "fail", "(xs:string) as xs:string", WithTraits(new Counted(true, true), failing));
        var context = new StaticContext().SetFunctionLibrary(library).DeclareNamespace("my", "urn:my");
        var xpath = XPathCompiler.Compile("my:fail('x')", context);

        Assert.ThrowsExactly<XPathException>(() => xpath.Evaluate(xpath.CreateDynamicContext()));
        Assert.ThrowsExactly<XPathException>(() => xpath.Evaluate(xpath.CreateDynamicContext()));
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public void APureCallInAPredicateGivesTheSameResult()
    {
        var function = new Counted(true, false);
        var library = FunctionLibrary.CreateDefault().Register("urn:my", "shout", "(xs:string) as xs:string", function.Call);
        var context = new StaticContext().SetFunctionLibrary(library).DeclareNamespace("my", "urn:my");
        var xpath = XPathCompiler.Compile("count(//b[@v = my:shout('x')])", context);
        var doc = XdmParser.Parse("<a><b v='X'/><b v='x'/><b v='X'/></a>", true, null, null);

        Assert.AreEqual("2", string.Join(" ", xpath.Evaluate(xpath.CreateDynamicContext().WithFocus(doc, 1, 1)).Select(Atomizer.GetStringValue)));
    }

    /// <summary>A delegate of the function whose target carries the traits of another one.</summary>
    private static XPathFunction WithTraits(Counted traits, XPathFunction impl) => new Forward(traits, impl).Call;

    private sealed class Forward(Counted traits, XPathFunction impl) : IXPathFunctionTraits
    {
        public bool IsDeterministic => traits.IsDeterministic;

        public string ExplainKind => traits.ExplainKind;

        public bool IsRunIndependent(DynamicContext ctx) => traits.IsRunIndependent(ctx);

        public XdmSequence Call(DynamicContext ctx, List<XdmSequence> args) => impl(ctx, args);
    }
}
