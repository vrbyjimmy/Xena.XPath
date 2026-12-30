// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>fn_uri_spec_test.go</c>: the URI functions of
/// F&amp;O 3.1 §6 and fn:base-uri (§2.5).
/// </summary>
[TestClass]
public sealed class FnUriSpecTest
{
    private static SpecCase Rfc(string rel, string want)
    {
        return Ok("resolve-uri(\"" + rel + "\", \"http://a/b/c/d;p?q\")", want);
    }

    /// <summary>
    /// fn:encode-for-uri, fn:iri-to-uri and fn:escape-html-uri (F&amp;O 3.1
    /// §6.2-§6.4) with the REC's examples.
    /// </summary>
    [TestMethod]
    public void TestURIEncodingFunctions()
    {
        FnCoreTestHelper.CoreRun(Env(), Ok("encode-for-uri(\"http://www.example.com/00/Weather/CA/Los%20Angeles#ocean\")", "http%3A%2F%2Fwww.example.com%2F00%2FWeather%2FCA%2FLos%2520Angeles%23ocean"), Ok("concat(\"http://www.example.com/\", encode-for-uri(\"~bébé\"))", "http://www.example.com/~b%C3%A9b%C3%A9"), Ok("concat(\"http://www.example.com/\", encode-for-uri(\"100% organic\"))", "http://www.example.com/100%25%20organic"), Ok("encode-for-uri(())", ""), Err("encode-for-uri(1)", "XPTY0004"), Ok("iri-to-uri(\"http://www.example.com/00/Weather/CA/Los%20Angeles#ocean\")", "http://www.example.com/00/Weather/CA/Los%20Angeles#ocean"), Ok("iri-to-uri(\"http://www.example.com/~bébé\")", "http://www.example.com/~b%C3%A9b%C3%A9"),
                                                          // Characters that must be escaped: space, < > " { } | \ ^ ` .
                                                          Ok("iri-to-uri('a b<c>\"{}|\\^" + "`" + "')", "a%20b%3Cc%3E%22%7B%7D%7C%5C%5E%60"), Ok("iri-to-uri(\"http://h/p?a=1&b=[2]\")", "http://h/p?a=1&b=[2]"), Ok("iri-to-uri(())", ""), Err("iri-to-uri(1)", "XPTY0004"), Ok("escape-html-uri(\"http://www.example.com/00/Weather/CA/Los Angeles#ocean\")", "http://www.example.com/00/Weather/CA/Los Angeles#ocean"), Ok("escape-html-uri(\"javascript:if (navigator.browserLanguage == 'fr') window.open('http://www.example.com/~bébé');\")", "javascript:if (navigator.browserLanguage == 'fr') window.open('http://www.example.com/~b%C3%A9b%C3%A9');"), Ok("escape-html-uri(codepoints-to-string((97, 9, 127)))", "a%09%7F"), Ok("escape-html-uri(())", ""), Err("escape-html-uri(1)", "XPTY0004"));
    }

    /// <summary>
    /// fn:resolve-uri (F&amp;O 3.1 §6.1), which resolves per RFC 3986 §5.2; the
    /// expectations are RFC 3986 §5.4's own reference resolution examples
    /// against the base "http://a/b/c/d;p?q".
    /// </summary>
    [TestMethod]
    public void TestURIResolve()
    {
        FnCoreTestHelper.CoreRun(Env(),
                                                          // §5.4.1 normal examples
                                                          Rfc("g:h", "g:h"), Rfc("g", "http://a/b/c/g"), Rfc("./g", "http://a/b/c/g"), Rfc("g/", "http://a/b/c/g/"), Rfc("/g", "http://a/g"), Rfc("//g", "http://g"), Rfc("?y", "http://a/b/c/d;p?y"), Rfc("g?y", "http://a/b/c/g?y"), Rfc("#s", "http://a/b/c/d;p?q#s"), Rfc("g#s", "http://a/b/c/g#s"), Rfc("g?y#s", "http://a/b/c/g?y#s"), Rfc(";x", "http://a/b/c/;x"), Rfc("g;x", "http://a/b/c/g;x"), Rfc("g;x?y#s", "http://a/b/c/g;x?y#s"), Rfc("", "http://a/b/c/d;p?q"), Rfc(".", "http://a/b/c/"), Rfc("./", "http://a/b/c/"), Rfc("..", "http://a/b/"), Rfc("../", "http://a/b/"), Rfc("../g", "http://a/b/g"), Rfc("../..", "http://a/"), Rfc("../../", "http://a/"), Rfc("../../g", "http://a/g"),
                                                          // §5.4.2 abnormal examples
                                                          Rfc("../../../g", "http://a/g"), Rfc("../../../../g", "http://a/g"), Rfc("/./g", "http://a/g"), Rfc("/../g", "http://a/g"), Rfc("g.", "http://a/b/c/g."), Rfc(".g", "http://a/b/c/.g"), Rfc("g..", "http://a/b/c/g.."), Rfc("..g", "http://a/b/c/..g"), Rfc("./../g", "http://a/b/g"), Rfc("./g/.", "http://a/b/c/g/"), Rfc("g/./h", "http://a/b/c/g/h"), Rfc("g/../h", "http://a/b/c/h"), Rfc("g;x=1/./y", "http://a/b/c/g;x=1/y"), Rfc("g;x=1/../y", "http://a/b/c/y"), Rfc("g?y/./x", "http://a/b/c/g?y/./x"), Rfc("g?y/../x", "http://a/b/c/g?y/../x"), Rfc("g#s/./x", "http://a/b/c/g#s/./x"), Rfc("g#s/../x", "http://a/b/c/g#s/../x"), Rfc("http:g", "http:g"),
                                                          // §5.2.3 merge with an authority and an empty base path.
                                                          Ok("resolve-uri(\"g\", \"http://a\")", "http://a/g"), Ok("resolve-uri(\"//h/x/../y?q\", \"http://a/b\")", "http://h/y?q"), Ok("resolve-uri(\"g\", \"urn:x\")", "urn:g"), Ok("resolve-uri(\"g\", \"http://a/b\") instance of xs:anyURI", "true"), Ok("resolve-uri((), \"http://a/b\")", "()"),
                                                          // An invalid reference or a base that is not absolute: FORG0002.
                                                          Err("resolve-uri(\"http:%%\", \"http://a/b\")", "FORG0002"), Err("resolve-uri(\":\", \"http://a/b\")", "FORG0002"), Err("resolve-uri(\"##x\", \"http://a/b\")", "FORG0002"), Err("resolve-uri(\"1a:b\", \"http://a/b\")", "FORG0002"), Err("resolve-uri(\"g\", \"b/c\")", "FORG0002"), Err("resolve-uri(\"g\", \"http://a/b#frag\")", "FORG0002"), Err("resolve-uri(\"g\", \"http://a/%zz\")", "FORG0002"));
        // The one-argument form resolves against the static base URI.
        FnCoreTestHelper.CoreRun(Env().StaticSetup(x => x.SetBaseUri("http://a/b/c/d;p?q")), Ok("resolve-uri(\"../g\")", "http://a/b/g"), Ok("resolve-uri(\"http://x/y\")", "http://x/y"));
    }

    /// <summary>
    /// fn:base-uri (F&amp;O 3.1 §2.5) over XML Base: xml:base attributes of the
    /// ancestor-or-self elements, resolved innermost against outermost and
    /// against the document's base URI.
    /// </summary>
    [TestMethod]
    public void TestURIBaseURI()
    {
        // go-xslt's context base URI is also the document's base URI here
        var doc = SpecTestHelper.Parse("<r xml:base=\"x/\"><t/></r>");
        doc.BaseUri = "http://h/doc.xml";
        FnCoreTestHelper.CoreRun(Env("<r xml:base=\"http://ex.com/a/\"><s xml:base=\"sub/\" a=\"1\"><t>x<!--c--><?pi d?></t></s><u xml:base=\"/top/\"/></r>"), Ok("base-uri(/r)", "http://ex.com/a/"), Ok("base-uri(//t)", "http://ex.com/a/sub/"), Ok("base-uri(//s/@a)", "http://ex.com/a/sub/"), Ok("base-uri(//t/text())", "http://ex.com/a/sub/"), Ok("base-uri(//t/comment())", "http://ex.com/a/sub/"), Ok("base-uri(//t/processing-instruction())", "http://ex.com/a/sub/"), Ok("base-uri(//u)", "http://ex.com/top/"), Ok("base-uri(//t) instance of xs:anyURI", "true"), Ok("base-uri(())", "()"));
        FnCoreTestHelper.CoreRun(Env().WithContextItem(doc).StaticSetup(x => x.SetBaseUri("http://h/doc.xml")), Ok("base-uri(//t)", "http://h/x/"), Ok("base-uri(/)", "http://h/doc.xml"));
    }
}
