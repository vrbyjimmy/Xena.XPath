// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Context;

/// <summary>Test class for the lazy variable bindings of class DynamicContext.</summary>
[TestClass]
public sealed class DynamicContextLazyVariableTest
{
    private static readonly XdmQName V = new XdmQName("v");

    [TestMethod]
    public void TestUnusedIsNeverEvaluated()
    {
        var @static = new StaticContext().DeclareVariable(V);
        var calls = new AtomicInteger();
        var ctx = new DynamicContext(@static).WithLazyVariable(V, () =>
        {
            calls.IncrementAndGet();
            throw XPathException.Of("FOAR0001", "Division by zero");
        });
        var result = XPathCompiler.Compile("1 + 1", @static).Evaluate(ctx);
        Assert.AreEqual("2", ((XdmAtomic)result.First).Lexical);
        Assert.AreEqual(0, calls.Get());
    }

    [TestMethod]
    public void TestEvaluatedOnce()
    {
        var @static = new StaticContext().DeclareVariable(V);
        var calls = new AtomicInteger();
        var ctx = new DynamicContext(@static).WithLazyVariable(V, () =>
        {
            calls.IncrementAndGet();
            return XdmSequence.Of(XdmAtomic.Integer(21));
        });
        var xPath = XPathCompiler.Compile("$v + $v", @static);
        Assert.AreEqual("42", ((XdmAtomic)xPath.Evaluate(ctx).First).Lexical);
        // Also through a derived context
        Assert.AreEqual("42", ((XdmAtomic)xPath.Evaluate(ctx.WithFocus(null, 0, 0)).First).Lexical);
        Assert.AreEqual(1, calls.Get());
    }

    [TestMethod]
    public void TestFailureIsKept()
    {
        var @static = new StaticContext().DeclareVariable(V);
        var calls = new AtomicInteger();
        var ctx = new DynamicContext(@static).WithLazyVariable(V, () =>
        {
            calls.IncrementAndGet();
            throw XPathException.Of("FOAR0001", "Division by zero");
        });
        var xPath = XPathCompiler.Compile("$v", @static);
        XPathException? first = null;
        for (var i = 0; i < 2; ++i)
            try
            {
                xPath.Evaluate(ctx);
                Assert.Fail();
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("FOAR0001", ex.Code);
                if (first == null)
                    first = ex;
                else
                    Assert.AreSame(first, ex);
            }
        Assert.AreEqual(1, calls.Get());
    }

    [TestMethod]
    public void TestShadowing()
    {
        var @static = new StaticContext().DeclareVariable(V);
        var ctx = new DynamicContext(@static).WithLazyVariable(V, () => XdmSequence.Of(XdmAtomic.Integer(1)))
                                                                                                                        .WithVariable(V, XdmSequence.Of(XdmAtomic.Integer(2)));
        Assert.AreEqual("2", ((XdmAtomic)XPathCompiler.Compile("$v", @static).Evaluate(ctx).First).Lexical);
    }
}
