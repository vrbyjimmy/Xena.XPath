// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Fn.FnNodeTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnUri.</summary>
[TestClass]
public sealed class FnUriTest
{
    private const string Base = "http://a/b/c/d;p?q";

    [TestMethod]
    public void TestRfc3986Examples()
    {
        // RFC 3986 section 5.4.1 and 5.4.2
        string[][] cases = [ [ "g:h", "g:h" ],
                                                                    [ "g", "http://a/b/c/g" ],
                                                                    [ "./g", "http://a/b/c/g" ],
                                                                    [ "g/", "http://a/b/c/g/" ],
                                                                    [ "/g", "http://a/g" ],
                                                                    [ "//g", "http://g" ],
                                                                    [ "?y", "http://a/b/c/d;p?y" ],
                                                                    [ "g?y", "http://a/b/c/g?y" ],
                                                                    [ "#s", "http://a/b/c/d;p?q#s" ],
                                                                    [ "g#s", "http://a/b/c/g#s" ],
                                                                    [ ";x", "http://a/b/c/;x" ],
                                                                    [ "", "http://a/b/c/d;p?q" ],
                                                                    [ ".", "http://a/b/c/" ],
                                                                    ["..", "http://a/b/"],
                                                                    ["../g", "http://a/b/g"],
                                                                    ["../..", "http://a/"],
                                                                    ["../../../g", "http://a/g"],
                                                                    [ "/./g", "http://a/g" ],
                                                                    ["/../g", "http://a/g"],
                                                                    [ "g.", "http://a/b/c/g." ],
                                                                    ["..g", "http://a/b/c/..g"],
                                                                    ["./../g", "http://a/b/g"],
                                                                    [ "g/./h", "http://a/b/c/g/h" ],
                                                                    ["g/../h", "http://a/b/c/h"],
                                                                    [ "g;x=1/../y", "http://a/b/c/y" ] ];
        foreach (var @case in cases)
            Assert.AreEqual(@case[1], FnUri.ResolveUri(@case[0], Base), @case[0]);
    }

    [TestMethod]
    public void TestResolveUriFunction()
    {
        Assert.AreEqual("http://a/b/c/g", Str("resolve-uri('g', '" + Base + "')"));
        Assert.AreEqual("http://www.example.com/this doc.html", Str("resolve-uri('this doc.html', 'http://www.example.com/that doc.html')"));
        Assert.IsTrue(EvalExpr("resolve-uri((), 'http://a/')").IsEmpty);
        Assert.AreEqual("http://x/y", Str("resolve-uri('http://x/y')"));
        Assert.AreEqual("http://base/g", Str(EvalExpr("resolve-uri('g')", "http://base/", null, null)));
        AssertError("FONS0005", "resolve-uri('g')");
        AssertError("FORG0002", "resolve-uri(':', 'http://a/')");
        AssertError("FORG0002", "resolve-uri('g', 'relative/base')");
        AssertError("FORG0002", "resolve-uri('g', 'http://a/#frag')");
        AssertError("FORG0002", "resolve-uri('http:%%', 'http://a/')");
    }

    [TestMethod]
    public void TestValidity()
    {
        Assert.IsTrue(FnUri.IsValidUriReference("a b"));
        Assert.IsFalse(FnUri.IsValidUriReference(":/"));
        Assert.IsFalse(FnUri.IsValidUriReference("%gg"));
        Assert.IsTrue(FnUri.IsAbsoluteUri("file:///x"));
        Assert.IsFalse(FnUri.IsAbsoluteUri("x/y"));
        Assert.IsTrue(FnUri.HasFragment("x#"));
    }

    [TestMethod]
    public void TestEscaping()
    {
        Assert.AreEqual("http%3A%2F%2Fwww.example.com%2F00%2FWeather%2FCA%2FLos%20Angeles%23ocean", FnUri.EncodeForUri("http://www.example.com/00/Weather/CA/Los Angeles#ocean"));
        Assert.AreEqual("~b%C3%A9b%C3%A9", FnUri.EncodeForUri("~bébé"));
        Assert.AreEqual("100%25%20organic", FnUri.EncodeForUri("100% organic"));
        Assert.AreEqual("http://www.example.com/00/Weather/CA/Los%20Angeles#ocean", FnUri.IriToUri("http://www.example.com/00/Weather/CA/Los%20Angeles#ocean"));
        Assert.AreEqual("http://www.example.com/~b%C3%A9b%C3%A9", FnUri.IriToUri("http://www.example.com/~bébé"));
        Assert.AreEqual("%3C%3E%22%7B%7D%7C%5C%5E%60", FnUri.IriToUri("<>\"{}|\\^`"));
        Assert.AreEqual("http://www.example.com/00/Weather/CA/Los Angeles#ocean", FnUri.EscapeHtmlUri("http://www.example.com/00/Weather/CA/Los Angeles#ocean"));
        Assert.AreEqual("javascript:if (navigator.browserLanguage == 'fr') window.open('http://www.example.com/~b%C3%A9b%C3%A9');", FnUri.EscapeHtmlUri("javascript:if (navigator.browserLanguage == 'fr') window.open('http://www.example.com/~bébé');"));
        Assert.AreEqual("%F0%90%80%80", FnUri.EncodeForUri("𐀀"));
        Assert.AreEqual("", Str("encode-for-uri(())"));
        Assert.AreEqual("", Str("iri-to-uri(())"));
        Assert.AreEqual("", Str("escape-html-uri(())"));
        AssertError("XPTY0004", "encode-for-uri(1)");
    }
}
