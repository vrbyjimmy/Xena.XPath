// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.FnCoreTestHelper;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/fn_resource_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FnResourceSpecTest
{
    private static FnSpecResolver NewResolver()
    {
        var a = FnSpecResolver.Doc("<a>1</a>", "http://example.com/c/a.xml");
        var b = FnSpecResolver.Doc("<b>2</b>", "http://example.com/c/b.xml");
        // go-xslt also serves "a\xffb" (not UTF-8) as bad.txt; a Java resolver
        // returns decoded text, so that case is not ported
        return new FnSpecResolver().Text("http://example.com/t/plain.txt", "hello world")
                                                                .Text("http://example.com/t/lines.txt", "abc\r\ndef\rghi\njkl\n")
                                                                .Text("http://example.com/t/blank.txt", "a\n\nb")
                                                                .Text("http://example.com/t/empty.txt", "")
                                                                .Text("http://example.com/t/nl.txt", "\n")
                                                                .Text("http://example.com/t/nul.txt", "a\u0000b")
                                                                .Doc("http://example.com/d/doc.xml", FnSpecResolver.Doc("<doc><x/></doc>", "http://example.com/d/doc.xml"))
                                                                .Coll("", a)
                                                                .Coll("http://example.com/c/coll", a, b);
    }

    private static SpecEnv EnvImpl(IResourceResolver res, string? baseUri)
    {
        return Env().StaticSetup(sc => sc.SetBaseUri(baseUri)).DynamicSetup(ctx =>
        {
            ctx.SetResourceResolver(res);
            return ctx;
        });
    }

    /// <summary>
    /// Covers fn:unparsed-text, fn:unparsed-text-lines
    /// and fn:unparsed-text-available (F&amp;O 3.1 §14.8.5-§14.8.7).
    /// </summary>
    [TestMethod]
    public void ResourceUnparsedText()
    {
        CoreRun(EnvImpl(NewResolver(), "http://example.com/t/base.xq"),
            // absolute and relative (against the static base URI) hrefs
            Ok("unparsed-text('http://example.com/t/plain.txt')", "hello world"), Ok("unparsed-text('plain.txt')", "hello world"), Ok("unparsed-text('plain.txt', 'utf-8')", "hello world"),
            // "If $href is the empty sequence, the function returns the empty sequence."
            Ok("unparsed-text(())", "()"),
            // FOUT1170: fragment identifier, or resource cannot be retrieved
            Err("unparsed-text('plain.txt#frag')", "FOUT1170"), Err("unparsed-text('missing.txt')", "FOUT1170"),
            // FOUT1190: invalid encoding name; characters not permitted in XML
            Err("unparsed-text('plain.txt', '123')", "FOUT1190"), Err("unparsed-text('nul.txt')", "FOUT1190"),
            // $href as xs:string?, $encoding as xs:string
            Err("unparsed-text(1)", "XPTY0004"), Err("unparsed-text(('a','b'))", "XPTY0004"), Err("unparsed-text('plain.txt', ())", "XPTY0004"),
            // unparsed-text-lines: lines are separated by CRLF, CR or LF, and a
            // terminating newline does not produce a trailing empty line.
            Ok("unparsed-text-lines('lines.txt')", "abc|def|ghi|jkl"), Ok("count(unparsed-text-lines('blank.txt'))", "3"), Ok("unparsed-text-lines('blank.txt')[2]", ""), Ok("unparsed-text-lines('empty.txt')", "()"),
            // tokenize("\n", '\r\n|\r|\n') is ("", ""); only the LAST empty
            // string is dropped, so a lone newline is one empty line.
            Ok("count(unparsed-text-lines('nl.txt'))", "1"), Ok("unparsed-text-lines('nl.txt')", ""), Ok("unparsed-text-lines('plain.txt', 'UTF-8')", "hello world"), Ok("unparsed-text-lines(())", "()"), Err("unparsed-text-lines('missing.txt')", "FOUT1170"), Err("unparsed-text-lines('plain.txt', '-x')", "FOUT1190"), Err("unparsed-text-lines(1)", "XPTY0004"), Err("unparsed-text-lines('plain.txt', 1)", "XPTY0004"),
            // unparsed-text-available: true exactly when unparsed-text would
            // succeed; false otherwise, never an error for the retrieval outcome.
            Ok("unparsed-text-available('plain.txt')", "true"), Ok("unparsed-text-available('plain.txt', 'utf-8')", "true"), Ok("unparsed-text-available('missing.txt')", "false"), Ok("unparsed-text-available('plain.txt#f')", "false"), Ok("unparsed-text-available('nul.txt')", "false"), Ok("unparsed-text-available('plain.txt', '123')", "false"), Ok("unparsed-text-available(())", "false"), Err("unparsed-text-available(2)", "XPTY0004"), Err("unparsed-text-available('plain.txt', ())", "XPTY0004")
);
        // With no resolver nothing can be retrieved.
        CoreRun(Err("unparsed-text('http://example.com/t/plain.txt')", "FOUT1170"), Ok("unparsed-text-available('http://example.com/t/plain.txt')", "false")
);
    }

    /// <summary>Covers fn:doc and fn:doc-available (F&amp;O 3.1 §14.6.1/§14.6.2).</summary>
    [TestMethod]
    public void ResourceDoc()
    {
        CoreRun(EnvImpl(NewResolver(), "http://example.com/d/base.xq"), Ok("name(doc('http://example.com/d/doc.xml')/*)", "doc"), Ok("name(doc('doc.xml')/*)", "doc"), Ok("doc('doc.xml') instance of document-node()", "true"),
            // stability: two calls with the same URI return the same node
            Ok("doc('doc.xml') is doc('http://example.com/d/doc.xml')", "true"), Ok("doc(())", "()"), Err("doc('nope.xml')", "FODC0002"), Err("doc(1)", "XPTY0004"), Ok("doc-available('doc.xml')", "true"), Ok("doc-available('nope.xml')", "false"),
            // "If $uri is the empty sequence, this function returns false."
            Ok("doc-available(())", "false"), Err("doc-available(xs:integer(2))", "XPTY0004")
);
        CoreRun(Err("doc('http://example.com/d/doc.xml')", "FODC0002"), Ok("doc-available('http://example.com/d/doc.xml')", "false")
);
    }

    /// <summary>
    /// Covers fn:collection and fn:uri-collection
    /// (F&amp;O 3.1 §14.6.6/§14.6.7).
    /// </summary>
    [TestMethod]
    public void ResourceCollection()
    {
        CoreRun(EnvImpl(NewResolver(), "http://example.com/c/base.xq"), Ok("count(collection('http://example.com/c/coll'))", "2"), Ok("collection('coll') ! string(.)", "1|2"),
            // no argument or the empty sequence: the default collection
            Ok("collection() ! string(.)", "1"), Ok("collection(()) ! string(.)", "1"), Err("collection('nope')", "FODC0002"), Err("collection(1)", "XPTY0004"),
            // uri-collection yields the URIs of the collection's documents
            Ok("uri-collection('coll')", "http://example.com/c/a.xml|http://example.com/c/b.xml"), Ok("uri-collection('coll')[1] instance of xs:anyURI", "true"), Ok("uri-collection()", "http://example.com/c/a.xml"), Err("uri-collection('nope')", "FODC0002")
);
        // A resolver without collection support: the default collection is
        // absent (FODC0002) and so is every named one.
        CoreRun(EnvImpl(new FnSpecResolver(false), null), Err("collection()", "FODC0002"), Err("collection('http://example.com/x')", "FODC0002")
);
    }

    /// <summary>
    /// Covers fn:parse-xml and fn:parse-xml-fragment
    /// (F&amp;O 3.1 §14.9.1/§14.9.2), including the REC's examples.
    /// </summary>
    [TestMethod]
    public void ResourceParseXML()
    {
        CoreRun(Ok("parse-xml(\"<alpha>abcd</alpha>\") instance of document-node(element(alpha))", "true"), Ok("string(parse-xml(\"<alpha>abcd</alpha>\"))", "abcd"), Ok("parse-xml(())", "()"), Err("parse-xml(\"<a>\")", "FODC0006"),
            // XML 1.0 §2.1 [1] document ::= prolog element Misc*: a root element
            // is required and no character data may stand beside it.
            Err("parse-xml(\"text only\")", "FODC0006"), Err("parse-xml(\"<!-- c -->\")", "FODC0006"), Err("parse-xml(\"<a/>tail\")", "FODC0006"), Ok("string(parse-xml-fragment(\"text only\"))", "text only"),
            // namespace well-formedness: unbound element or attribute prefix
            Err("parse-xml(\"<p:a/>\")", "FODC0006"), Err("parse-xml(\"<a q:x='1'/>\")", "FODC0006"), Ok("namespace-uri(parse-xml(\"<p:a xmlns:p='urn:p'/>\")/*)", "urn:p"), Ok("string(parse-xml(\"<a xmlns:q='urn:q' q:x='1'/>\")/*/@*:x)", "1"), Ok("namespace-uri(parse-xml(\"<a xmlns='urn:d'/>\")/*)", "urn:d"),
            // a parsed document was not retrieved from anywhere
            Ok("document-uri(parse-xml(\"<a/>\"))", "()"),
            // parse-xml-fragment REC examples
            Ok("count(parse-xml-fragment(\"<alpha>abcd</alpha><beta>abcd</beta>\")/*)", "2"), Ok("parse-xml-fragment(\"<alpha>abcd</alpha><beta>abcd</beta>\") instance of document-node()", "true"), Ok("count(parse-xml-fragment(\"He was <i>so</i> kind\")/node())", "3"), Ok("string(parse-xml-fragment(\"He was <i>so</i> kind\"))", "He was so kind"), Ok("count(parse-xml-fragment(\"\")/node())", "0"), Ok("count(parse-xml-fragment(\" \")/text())", "1"), Err("parse-xml-fragment('<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><a/>')", "FODC0006"), Ok("parse-xml-fragment(())", "()"),
            // a text declaration must have an encoding declaration
            Ok("count(parse-xml-fragment('<?xml encoding=\"utf-8\"?><a/><b/>')/*)", "2"), Err("parse-xml-fragment('<?xml version=\"1.0\"?><a/>')", "FODC0006"), Err("parse-xml-fragment('<!DOCTYPE a><a/>')", "FODC0006"), Err("parse-xml-fragment('<a>')", "FODC0006"), Err("parse-xml-fragment('<p:a/>')", "FODC0006"),
            // the fragment's top-level nodes have the document node as parent
            Ok("let $d := parse-xml-fragment('<a/><b/>') return ($d/b/.. is $d)", "true")
);
    }

    /// <summary>
    /// Covers fn:environment-variable and
    /// fn:available-environment-variables (F&amp;O 3.1 §14.10.4/§14.10.5).
    /// </summary>
    [TestMethod]
    public void ResourceEnvironment()
    {
        CoreRun(
            // every advertised name has a value
            Ok("every $n in available-environment-variables() satisfies exists(environment-variable($n))", "true"), Ok("environment-variable('GO_XSLT_NO_SUCH_VARIABLE_8d2f')", "()"), Err("environment-variable(1)", "XPTY0004"), Err("environment-variable(())", "XPTY0004")
);
    }

    /// <summary>
    /// Pins the exported resolution helper on
    /// RFC 3986 §5.4.1 examples.
    /// </summary>
    [TestMethod]
    public void ResourceResolveAgainstBase()
    {
        // go-xslt tests its exported ResolveAgainstBase helper; the RFC examples
        // are checked through fn:resolve-uri here, the helper's own fallbacks
        // (no or unparsable base) are not ported
        Run(Ok("resolve-uri('g', 'http://a/b/c/d;p?q')", "http://a/b/c/g"), Ok("resolve-uri('../g', 'http://a/b/c/d;p?q')", "http://a/b/g"), Ok("resolve-uri('/g', 'http://a/b/c/d;p?q')", "http://a/g"), Ok("resolve-uri('?y', 'http://a/b/c/d;p?q')", "http://a/b/c/d;p?y"), Ok("resolve-uri('g:h', 'http://a/b/c/d;p?q')", "g:h"));
    }
}
