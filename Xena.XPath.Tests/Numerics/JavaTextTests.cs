// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of the tests of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Tests.Numerics;

/// <summary>The string operations of Java that the port needs.</summary>
[TestClass]
public sealed class JavaTextTests
{
    [TestMethod]
    public void NormalizeKeepsALoneSurrogate()
    {
        // string.Normalize refuses a lone surrogate; Java's Normalizer leaves it and normalizes the rest
        Assert.AreEqual("e\u0301\ud800e\u0301", global::Xena.XPath.Numerics.JavaText.Normalize("\u00e9\ud800\u00e9", NormalizationForm.FormD));
        Assert.AreEqual("\udc00\u00e9", global::Xena.XPath.Numerics.JavaText.Normalize("\udc00e\u0301", NormalizationForm.FormC));
        Assert.AreEqual("\ud83d\ude00\u00e9", global::Xena.XPath.Numerics.JavaText.Normalize("\ud83d\ude00e\u0301", NormalizationForm.FormC), "A pair is no lone surrogate.");
        Assert.AreEqual("\ud800", global::Xena.XPath.Numerics.JavaText.Normalize("\ud800", NormalizationForm.FormKC));
    }
}
