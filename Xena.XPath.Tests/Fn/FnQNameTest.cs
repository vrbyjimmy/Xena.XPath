// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnNodeTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnQName.</summary>
[TestClass]
public sealed class FnQNameTest
{
    [TestMethod]
    public void TestQName()
    {
        var seq = EvalExpr("QName('urn:x', 'p:local')");
        Assert.AreEqual(new XdmQName("urn:x", "local", "p"), ((XdmAtomic)seq[0]).Value);
        Assert.AreEqual("p", ((XdmQName)((XdmAtomic)seq[0]).Value).Prefix);
        Assert.AreEqual("local", Str("QName((), 'local')"));
        AssertError("FOCA0002", "QName((), 'p:local')");
        AssertError("FOCA0002", "QName('', 'p:local')");
        AssertError("FOCA0002", "QName('urn:x', '1abc')");
        AssertError("FOCA0002", "QName('urn:x', 'a:b:c')");
        AssertError("XPTY0004", "QName('urn:x', ())");
    }

    [TestMethod]
    public void TestAccessors()
    {
        Assert.AreEqual("p", Str("prefix-from-QName(QName('urn:x', 'p:local'))"));
        Assert.IsTrue(EvalExpr("prefix-from-QName(QName('urn:x', 'local'))").IsEmpty);
        Assert.IsTrue(EvalExpr("prefix-from-QName(())").IsEmpty);
        var local = EvalExpr("local-name-from-QName(QName('urn:x', 'p:local'))");
        Assert.AreEqual(AtomicType.NCName, ((XdmAtomic)local[0]).Type);
        Assert.AreEqual("local", Str(local));
        var ns = EvalExpr("namespace-uri-from-QName(QName('urn:x', 'p:local'))");
        Assert.AreEqual(AtomicType.AnyUri, ((XdmAtomic)ns[0]).Type);
        Assert.AreEqual("urn:x", Str(ns));
        Assert.AreEqual("", Str("namespace-uri-from-QName(QName('', 'local'))"));
        Assert.IsTrue(EvalExpr("namespace-uri-from-QName(())").IsEmpty);
        AssertError("XPTY0004", "local-name-from-QName('a')");
    }

    [TestMethod]
    public void TestResolveQName()
    {
        var doc = Parse("<r xmlns='urn:d' xmlns:a='urn:a'/>");
        var seq = EvalExpr("resolve-QName('a:x', /*)", doc);
        Assert.AreEqual(new XdmQName("urn:a", "x"), ((XdmAtomic)seq[0]).Value);
        Assert.AreEqual("urn:d", Str("namespace-uri-from-QName(resolve-QName('x', /*))", doc));
        Assert.IsTrue(EvalExpr("resolve-QName((), /*)", doc).IsEmpty);
        AssertError("FONS0004", "resolve-QName('z:x', /*)", doc);
        AssertError("FOCA0002", "resolve-QName('a:x:y', /*)", doc);
        AssertError("FOCA0002", "resolve-QName('', /*)", doc);
    }
}
