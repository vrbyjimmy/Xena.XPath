// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Collation;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Context;

/// <summary>
/// Test the run-time equivalence of static contexts
/// (StaticContext.internRunTimeIdentity(Map)) and its use in
/// DynamicContext.withStaticContext(StaticContext).
/// </summary>
[TestClass]
public sealed class StaticContextRunTimeIdentityTest
{
    [TestMethod]
    public void TestDeclaredVariablesDoNotCount()
    {
        Dictionary<object, object> identities = new();
        var a = new StaticContext().DeclareVariable(new XdmQName("a")).InternRunTimeIdentity(identities);
        var b = new StaticContext().DeclareVariable(new XdmQName("b")).InternRunTimeIdentity(identities);
        Assert.IsTrue(a.IsRunTimeEquivalent(b));
        Assert.IsTrue(b.IsRunTimeEquivalent(a));
        // A dynamic context is kept for an equivalent static context
        var dyn = new DynamicContext(a);
        Assert.AreSame(dyn, dyn.WithStaticContext(b));
        Assert.AreSame(a, dyn.WithStaticContext(b).StaticContext);
    }

    [TestMethod]
    public void TestNotInterned()
    {
        var a = new StaticContext();
        var b = new StaticContext();
        Assert.IsTrue(a.IsRunTimeEquivalent(a));
        Assert.IsFalse(a.IsRunTimeEquivalent(b));
        Assert.IsFalse(a.IsRunTimeEquivalent(null));
        var dyn = new DynamicContext(a);
        Assert.AreNotSame(dyn, dyn.WithStaticContext(b));
        Assert.AreSame(dyn, dyn.WithStaticContext(a));
        // Interned into different maps
        var c = new StaticContext().InternRunTimeIdentity(new());
        var d = new StaticContext().InternRunTimeIdentity(new());
        Assert.IsFalse(c.IsRunTimeEquivalent(d));
    }

    private static void AssertDiffers(Action<StaticContext> change)
    {
        Dictionary<object, object> identities = new();
        var a = new StaticContext().InternRunTimeIdentity(identities);
        var b = new StaticContext();
        change(b);
        b.InternRunTimeIdentity(identities);
        Assert.IsFalse(a.IsRunTimeEquivalent(b));
        var dyn = new DynamicContext(a);
        Assert.AreSame(b, dyn.WithStaticContext(b).StaticContext);
    }

    [TestMethod]
    public void TestRunTimeFieldsCount()
    {
        AssertDiffers(x => x.DeclareNamespace("p", "urn:p"));
        AssertDiffers(x => x.DeclareNamespace("xs", "urn:other"));
        AssertDiffers(sc => sc.RemoveAllNamespacesExceptXml());
        AssertDiffers(x => x.SetDefaultElementNamespace("urn:e"));
        AssertDiffers(x => x.SetInScopeDefaultNamespace("urn:e"));
        AssertDiffers(x => x.SetDefaultFunctionNamespace("urn:f"));
        AssertDiffers(x => x.SetBaseUri("http://example.org/"));
        AssertDiffers(x => x.SetFunctionLibrary(FunctionLibrary.Default.CreateChild()));
        AssertDiffers(x => x.SetXPath10Compatibility(true));
        AssertDiffers(x => x.SetUnknownFunctionErrorCode("XTDE1425"));
        AssertDiffers(x => x.SetStaticTyping(true));
        AssertDiffers(x => x.SetDefaultCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri));
        AssertDiffers(x => x.SetXmlVersion(XmlVersion.V11));
        AssertDiffers(x => x.SetXsdVersion(StaticContext.DefaultXsdVersion));
    }

    [TestMethod]
    public void TestChangeAfterInterningDropsEquivalence()
    {
        Dictionary<object, object> identities = new();
        var a = new StaticContext().InternRunTimeIdentity(identities);
        var b = new StaticContext().InternRunTimeIdentity(identities);
        Assert.IsTrue(a.IsRunTimeEquivalent(b));
        b.DeclareNamespace("p", "urn:p");
        Assert.IsFalse(a.IsRunTimeEquivalent(b));
        Assert.IsFalse(b.IsRunTimeEquivalent(a));
        // The shared key is a copy: the change of b does not change what a was interned with
        var c = new StaticContext().InternRunTimeIdentity(identities);
        Assert.IsTrue(a.IsRunTimeEquivalent(c));
        // Interned again with the change, b matches a context with the same change
        b.InternRunTimeIdentity(identities);
        var d = new StaticContext().DeclareNamespace("p", "urn:p").InternRunTimeIdentity(identities);
        Assert.IsTrue(b.IsRunTimeEquivalent(d));
        Assert.IsFalse(b.IsRunTimeEquivalent(a));
    }
}
