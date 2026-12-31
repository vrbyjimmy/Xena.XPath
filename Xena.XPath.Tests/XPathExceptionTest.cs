// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests;

/// <summary>Test class for class XPathException.</summary>
[TestClass]
public sealed class XPathExceptionTest
{
    [TestMethod]
    public void AnErrorWithACauseKeepsCodeDescriptionAndCause()
    {
        var cause = new InvalidOperationException("inner");
        var errorObject = XdmSequence.Of(XdmAtomic.String("value"));

        var error = new XPathException(new XdmQName("urn:e", "MYERR0001"), "it failed", errorObject, cause);

        Assert.AreEqual("MYERR0001", error.Code);
        Assert.AreEqual("it failed", error.Description);
        Assert.AreSame(errorObject, error.ErrorObject);
        Assert.AreSame(cause, error.InnerException);
        Assert.AreEqual("MYERR0001: it failed", error.Message);
    }

    [TestMethod]
    public void AnErrorWithoutADescriptionHasTheCodeAsItsMessage()
    {
        var error = new XPathException(new XdmQName("urn:e", "MYERR0002"), null, null, null);

        Assert.AreEqual("MYERR0002", error.Message);
        Assert.IsNull(error.InnerException);
    }
}
