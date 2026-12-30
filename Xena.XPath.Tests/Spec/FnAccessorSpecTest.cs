// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.FnCoreTestHelper;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/fn_accessor_spec_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FnAccessorSpecTest
{
    /// <summary>
    /// Covers the accessor functions of F&amp;O 3.1 §2 (node-name,
    /// nilled, data, base-uri, document-uri) and fn:static-base-uri (the
    /// context functions).
    /// </summary>
    [TestMethod]
    public void AccessorSpec()
    {
        var doc = "<r xmlns:p=\"urn:p\" xmlns=\"urn:d\"><a p:x=\"1\">t<!--c--><?pi d?></a></r>";
        CoreRun(doc,
            // §2.1 fn:node-name
            Ok("local-name-from-QName(node-name(/*))", "r"), Ok("namespace-uri-from-QName(node-name(/*))", "urn:d"), Ok("namespace-uri-from-QName(node-name(//@*:x))", "urn:p"), Ok("local-name-from-QName(node-name(//processing-instruction()))", "pi"), Ok("local-name-from-QName(node-name(/*/namespace::p))", "p"), Ok("namespace-uri-from-QName(node-name(/*/namespace::p))", ""),
            // document, text, comment and default-namespace nodes have no name
            Ok("node-name(/)", "()"), Ok("node-name(//text())", "()"), Ok("node-name(//comment())", "()"), Ok("node-name(/*/namespace::*[local-name() = ''])", "()"), Ok("node-name(())", "()"), Ok("/*/*/node-name() ! local-name-from-QName(.)", "a"), Err("node-name(\"string\")", "XPTY0004"), Err("(1)!node-name()", "XPTY0004"),
            // §2.2 fn:nilled: an unvalidated element is never nilled; other kinds ()
            Ok("nilled(/*)", "false"), Ok("nilled(//text())", "()"), Ok("nilled(//@*:x)", "()"), Ok("nilled(/)", "()"), Ok("nilled(())", "()"), Ok("/*/nilled()", "false"), Err("nilled(1)", "XPTY0004"), Err("nilled(/*/*/node())", "XPTY0004"), Err("(1)!nilled()", "XPTY0004"),
            // §2.4 fn:data
            Ok("data(/*)", "t"), Ok("data((1, 'a', //@*:x))", "1|a|1"), Ok("data(//@*:x) instance of xs:untypedAtomic", "true"), Ok("data([1, [2, 3]])", "1|2|3"), Ok("/*/*/@*/data()", "1"),
            // §2.5 fn:base-uri / §2.6 fn:document-uri with no base anywhere
            Ok("base-uri(())", "()"), Ok("base-uri(/*/namespace::p)", "()"), Err("(1)!base-uri()", "XPTY0004"), Ok("document-uri(())", "()"), Ok("document-uri(/*)", "()"), Ok("document-uri(/)", "()"),
            // static-base-uri: absent here
            Ok("static-base-uri()", "()")
);

        // With a static base URI and a retrieved document.
        var res = new FnSpecResolver().Doc("http://example.com/docs/r.xml", FnSpecResolver.Doc("<r><e/></r>", "http://example.com/docs/r.xml"));
        CoreRun(Env().StaticSetup(sc => sc.SetBaseUri("http://example.com/q/main.xq")).DynamicSetup(ctx =>
        {
            ctx.SetResourceResolver(res);
            return ctx;
        }), Ok("static-base-uri()", "http://example.com/q/main.xq"), Ok("static-base-uri() instance of xs:anyURI", "true"), Ok("document-uri(doc('http://example.com/docs/r.xml'))", "http://example.com/docs/r.xml"), Ok("document-uri(doc('http://example.com/docs/r.xml')) instance of xs:anyURI", "true"), Ok("doc('http://example.com/docs/r.xml')/document-uri()", "http://example.com/docs/r.xml"), Ok("document-uri(doc('http://example.com/docs/r.xml')/r)", "()"), Ok("base-uri(doc('http://example.com/docs/r.xml')//e)", "http://example.com/docs/r.xml"), Ok("doc('http://example.com/docs/r.xml')//e/base-uri()", "http://example.com/docs/r.xml")
);
    }

    /// <summary>
    /// Covers fn:error and fn:trace (F&amp;O 3.1 §3.1.1, §3.2.1)
    /// and math:exp10 (§4.8.3).
    /// </summary>
    [TestMethod]
    public void ErrorTraceSpec()
    {
        var nsErr = "http://www.w3.org/2005/xqt-errors";
        // expression, code namespace, code local name, description, rendering of
        // the error object ("-" for none)
        string[][] cases = [ // fn:error() raises err:FOER0000
                                                                    [ "error()", nsErr, "FOER0000", "", "-" ],
                                                                    [ "error(())", nsErr, "FOER0000", "", "-" ],
                                                                    [ "error((), 'only a description')", nsErr, "FOER0000", "only a description", "-" ],
                                                                    // the REC example
                                                                    [ "error(QName('http://www.example.com/HR', 'myerr:toohighsal'), 'Does not apply because salary is too high')",
                                                                        "http://www.example.com/HR",
                                                                        "toohighsal",
                                                                        "Does not apply because salary is too high",
                                                                        "-" ],
                                                                    [ "error(QName('urn:e', 'E1'), 'd', (1, 2))", "urn:e", "E1", "d", "1|2" ],
                                                                    [ "error(QName('urn:e', 'E1'), '', 'v')", "urn:e", "E1", "", "v" ] ];
        List<string> errors = new();
        foreach (var @case in cases)
        {
            try
            {
                EvalExpr(@case[0]);
                errors.Add(@case[0] + ": no error");
            }
            catch (XPathException ex)
            {
                var code = ex.CodeName;
                if (!code.NamespaceUri.Equals(@case[1]) || !code.LocalName.Equals(@case[2]))
                    errors.Add(@case[0] + ": code " + code + ", want Q{" + @case[1] + "}" + @case[2]);
                var desc = ex.Description == null ? "" : ex.Description;
                if (!desc.Equals(@case[3]))
                    errors.Add(@case[0] + ": description '" + desc + "', want '" + @case[3] + "'");
                var value = ex.ErrorObject;
                if (@case[4].Equals("-"))
                {
                    if (value != null && !value.IsEmpty)
                        errors.Add(@case[0] + ": unexpected error object " + FnCoreTestHelper.Render(value));
                }
                else
                    if (value == null || !FnCoreTestHelper.Render(value).Equals(@case[4]))
                        errors.Add(@case[0] + ": error object " + value + ", want " + @case[4]);
                if (!ex.Message.Contains(@case[2]))
                    errors.Add(@case[0] + ": message '" + ex.Message + "' lacks the code " + @case[2]);
            }
        }
        Assert.IsTrue(errors.Count == 0, errors.ToString());
        // go-xslt expects error(QName('urn:e', 'E1'), (), 'v') to raise Q{urn:e}E1,
        // but $description is xs:string (F&O 3.1 §3.1.1), so the empty sequence
        // fails the function conversion rules first.
        Run(Err("error(QName('urn:e', 'E1'), (), 'v')", "XPTY0004"));

        // fn:trace returns its first argument unchanged (its output goes to a
        // processor log).
        CoreRun(Ok("trace((1, 2, 3), 'label')", "1|2|3"), Ok("trace('x')", "x"), Ok("trace(())", "()"),
            // §4.8.3 math:exp10
            Ok("math:exp10(())", "()"), Ok("math:exp10(0)", "1"), Ok("math:exp10(1)", "10"), Ok("math:exp10(0.5)", "3.1622776601683795"), Ok("math:exp10(-1)", "0.1"), Ok("math:exp10(0) instance of xs:double", "true")
);
    }
}
