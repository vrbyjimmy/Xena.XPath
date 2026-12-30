// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnNodeTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnNode.</summary>
[TestClass]
public sealed class FnNodeTest
{
    [TestMethod]
    public void TestInScopePrefixes()
    {
        var doc = Parse("<r xmlns='urn:d' xmlns:a='urn:a'><e xmlns='' xmlns:b='urn:b'/></r>");
        Assert.AreEqual("xml  a", Str("in-scope-prefixes(/*:r)", doc));
        Assert.AreEqual("xml a b", Str("in-scope-prefixes(//*:e)", doc));
        AssertError("XPTY0004", "in-scope-prefixes(/)", doc);
    }

    [TestMethod]
    public void TestNamespaceUriForPrefix()
    {
        var doc = Parse("<r xmlns='urn:d' xmlns:a='urn:a'><e xmlns=''/></r>");
        Assert.AreEqual("urn:a", Str("namespace-uri-for-prefix('a', /*:r)", doc));
        Assert.AreEqual("urn:d", Str("namespace-uri-for-prefix('', /*:r)", doc));
        Assert.AreEqual("urn:d", Str("namespace-uri-for-prefix((), /*:r)", doc));
        Assert.IsTrue(EvalExpr("namespace-uri-for-prefix('', //*:e)", doc).IsEmpty);
        Assert.IsTrue(EvalExpr("namespace-uri-for-prefix('z', /*:r)", doc).IsEmpty);
        Assert.AreEqual("http://www.w3.org/XML/1998/namespace", Str("namespace-uri-for-prefix('xml', /*:r)", doc));
        AssertError("XPTY0004", "namespace-uri-for-prefix('a', 1)", XdmAtomic.Integer(1));
    }
}
