// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnError.</summary>
[TestClass]
public sealed class FnErrorTest
{
    [TestMethod]
    public void TestError()
    {
        var ex = AssertXPathError("FOER0000", "error()");
        Assert.AreSame(FnError.Foer0000, ex.CodeName);
        Assert.IsNull(ex.ErrorObject);

        ex = AssertXPathError("FOER0000", "error(())");
        Assert.AreEqual(XPathException.ErrorNamespace, ex.CodeName.NamespaceUri);

        ex = AssertXPathError("FOER0000", "error((), 'desc')");
        Assert.AreEqual("desc", ex.Description);

        ex = AssertXPathError("FORG0001", "error(xs:QName('err:FORG0001'))");
        Assert.AreEqual(XPathException.ErrorNamespace, ex.CodeName.NamespaceUri);

        ex = AssertXPathError("abc", "error(xs:QName('fn:abc'), 'my desc', (1, 'two'))");
        Assert.AreEqual(new XdmQName(XdmConstants.NsFn, "abc"), ex.CodeName);
        Assert.AreEqual("my desc", ex.Description);
        Assert.AreEqual(2, ex.ErrorObject!.Count);
    }

    [TestMethod]
    public void TestErrorInExpressions()
    {
        AssertLex("1", "if (true()) then 1 else error()");
        AssertXPathError("FOER0000", "(1, 2)[error()]");
    }

    [TestMethod]
    public void TestTrace()
    {
        List<string> log = new();
        var old = FnError.CurrentTraceListener;
        FnError.SetTraceListener((value, label) => log.Add((label ?? "null") + "=" + FnError.GetTraceString(value)));
        try
        {
            AssertLex("1 2 3", "trace((1, 2, 3), 'lbl')");
            AssertLex("4", "trace(4)");
            AssertLex("0", "count(trace((), 'empty'))");
        }
        finally
        {
            FnError.SetTraceListener(old);
        }
        Assert.AreEqual("[lbl=1 2 3, null=4, empty=]", JavaText.List(log));
        AssertLex("x", "trace('x', 'default listener')");
    }
}
