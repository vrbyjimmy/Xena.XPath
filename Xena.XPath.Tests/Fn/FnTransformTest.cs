// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Fn.FnTestHelper;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnTransform.</summary>
[TestClass]
public sealed class FnTransformTest
{
    /// <summary>fn:transform is in the function library also without an XSLT processor (QT3 fn-function-lookup-765).</summary>
    [TestMethod]
    public void TransformIsFoundWithoutAnXsltProcessor()
    {
        AssertLex("true", "exists(function-lookup(fn:QName('http://www.w3.org/2005/xpath-functions', 'transform'), 1))");
    }

    /// <summary>A call without an XSLT processor raises FOXT0004 (QT3 fn-function-lookup-766b).</summary>
    [TestMethod]
    public void TransformWithoutAnXsltProcessorRaisesFoxt0004()
    {
        AssertXPathError("FOXT0004", "transform(map{})");
        AssertXPathError("FOXT0004", "function-lookup(fn:QName('http://www.w3.org/2005/xpath-functions', 'transform'), 1)(map{})");
    }
}
