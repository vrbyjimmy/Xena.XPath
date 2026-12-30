// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Context;

/// <summary>
/// Test class for VariableFrame):
/// it gives the same context as the chain of derivations it replaces.
/// </summary>
[TestClass]
public sealed class DynamicContextHostCallTest
{
    private static readonly XdmQName NameV = new XdmQName("v");

    private static void AssertSameContent(DynamicContext expected, DynamicContext actual)
    {
        Assert.AreSame(expected.StaticContext, actual.StaticContext);
        Assert.AreSame(expected.ContextItem, actual.ContextItem);
        Assert.AreSame(expected.CurrentItem, actual.CurrentItem);
        Assert.AreEqual(expected.Position, actual.Position);
        Assert.AreEqual(expected.Size, actual.Size);
        Assert.AreSame(expected.HostState, actual.HostState);
        Assert.AreSame(expected.Frame, actual.Frame);
        Assert.AreSame(expected.LocalFrame, actual.LocalFrame);
        Assert.AreSame(expected.GetVariable(NameV), actual.GetVariable(NameV));
        Assert.AreSame(expected.Host, actual.Host);
    }

    [TestMethod]
    public void TestSameAsChain()
    {
        var root = new DynamicContext(new StaticContext());
        root.SetHost("host");
        var callerLayout = new VariableFrameLayout();
        callerLayout.AllocateSlot(NameV);
        // A caller with focus, current item, a variable by name, a host frame and a local frame
        var caller = root.WithFocus(XdmAtomic.Integer(1000), 2, 3)
                                                                                .WithCurrentItem(XdmAtomic.Integer(2000))
                                                                                .WithHostState("caller")
                                                                                .WithVariable(NameV, XdmSequence.Of(XdmAtomic.Integer(3000)))
                                                                                .WithFrame(new VariableFrame(callerLayout))
                                                                                .WithNewLocalFrame(new VariableFrameLayout());
        var frame = new VariableFrame(new VariableFrameLayout());
        foreach (var item in new XdmAtomic[] { XdmAtomic.Integer(4000), null! })
            foreach (var bodyFrame in new VariableFrame[] { frame, null! })
            {
                var pos = item == null ? 0 : 5;
                var size = item == null ? 0 : 7;
                var expected = caller.WithoutFocusAndVariables()
                                                                                                .WithFocus(item, pos, size)
                                                                                                .WithCurrentItem(item)
                                                                                                .WithHostState("body")
                                                                                                .WithFrame(bodyFrame);
                var actual = caller.ForHostCall(item, pos, size, "body", bodyFrame);
                AssertSameContent(expected, actual);
                Assert.IsNull(actual.GetVariable(NameV));
                Assert.IsNull(actual.LocalFrame);
            }
    }

    [TestMethod]
    public void TestLocalFrameRejected()
    {
        var ctx = new DynamicContext(new StaticContext()).WithNewLocalFrame(new VariableFrameLayout());
        Assert.Throws<ArgumentException>(() => ctx.ForHostCall(null, 0, 0, null, ctx.LocalFrame));
    }
}
