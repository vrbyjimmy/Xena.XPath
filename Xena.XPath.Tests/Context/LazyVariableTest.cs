// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Context;

/// <summary>
/// A variable bound lazily (a global variable of a stylesheet that a host computes on first use): its
/// value is computed once, a failure is kept and thrown again, and a value that needs itself is an
/// error.
/// </summary>
[TestClass]
public sealed class LazyVariableTest
{
    [TestMethod]
    public void TheValueIsComputedOnceOnFirstUse()
    {
        var layout = new VariableFrameLayout();
        var slot = layout.AllocateSlot(new XdmQName("v"));
        var frame = new VariableFrame(layout);
        var lazy = new CountingValue(_ => XdmSequence.Of(XdmAtomic.Integer(42)));
        frame.SetLazy(slot, lazy);
        Assert.AreEqual(0, lazy.Computed);

        Assert.AreEqual("42", ((XdmAtomic)frame.Get(slot.Index)[0]).Lexical);
        Assert.AreEqual("42", ((XdmAtomic)frame.Get(slot.Index)[0]).Lexical);
        Assert.AreEqual(1, lazy.Computed);
        Assert.AreEqual(1, lazy.Released);
        // A snapshot shares the value bound
        Assert.AreEqual("42", ((XdmAtomic)frame.Snapshot.Get(slot.Index)[0]).Lexical);
        Assert.AreEqual(1, lazy.Computed);
        Assert.AreSame(lazy, frame.GetToken(slot.Index));
    }

    [TestMethod]
    public void AFailureIsKeptAndAValueOfItselfRefused()
    {
        var layout = new VariableFrameLayout();
        var slot = layout.AllocateSlot(new XdmQName("v"));
        var self = layout.AllocateSlot(new XdmQName("self"));
        var frame = new VariableFrame(layout);
        var failing = new CountingValue(_ => throw new XPathException("FOER0000", "no value"));
        frame.SetLazy(slot, failing);
        Assert.AreEqual("FOER0000", Assert.ThrowsExactly<XPathException>(() => frame.Get(slot.Index)).Code);
        Assert.AreEqual("FOER0000", Assert.ThrowsExactly<XPathException>(() => frame.Get(slot.Index)).Code);
        Assert.AreEqual(1, failing.Computed);
        Assert.AreEqual(1, failing.Released);

        frame.SetLazy(self, new CountingValue(holder => holder.Get(self.Index)));
        Assert.ThrowsExactly<InvalidOperationException>(() => frame.Get(self.Index));

        var unbound = new VariableFrame(layout);
        frame.SetLazy(slot, new CountingValue(_ => null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => frame.Get(slot.Index));
        Assert.ThrowsExactly<XPathException>(() => unbound.Get(slot.Index));
    }

    /// <summary>
    /// A failure at the end of a deep chain of variables passes them all: each kept it by catching it and throwing it
    /// again, which ran on top of the stack of the first throw and overflowed it.
    /// </summary>
    [TestMethod]
    public void AFailureLeavesADeepChainOfVariables()
    {
        const int depth = 20_000;
        var layout = new VariableFrameLayout();
        var slot = layout.AllocateSlot(new XdmQName("v"));
        VariableFrame Chain(int n)
        {
            var frame = new VariableFrame(layout);
            frame.SetLazy(slot, new CountingValue(_ => n == 0 ? throw XPathException.Of("FOER0000", "bottom") : Chain(n - 1).Get(slot.Index)));
            return frame;
        }

        string? code = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    Chain(depth).Get(slot.Index);
                }
                catch (Exception ex)
                {
                    code = ex is XPathException xp ? xp.Code : ex.GetType().Name;
                }
            },
            16 * 1024 * 1024);
        thread.Start();
        thread.Join();
        Assert.AreEqual("FOER0000", code);
    }

    /// <summary>A lazy value that counts how often it is computed.</summary>
    private sealed class CountingValue(Func<VariableFrame, XdmSequence> compute) : VariableFrame.AbstractLazyValue
    {
        public int Computed { get; private set; }

        /// <summary>How often the value released what it needed for the computation.</summary>
        public int Released { get; private set; }

        protected override void OnComputed() => ++this.Released;

        protected override XdmSequence Compute(VariableFrame holder)
        {
            ++this.Computed;
            return compute(holder);
        }
    }
}
