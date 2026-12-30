// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt <c>internal/xpath/fn_json_xml_spec_test.go</c> (commit 04ccada):
/// fn:json-to-xml and fn:xml-to-json (F&amp;O 3.1 §17.4.2, §17.5.3, §17.5.4).
/// Expected trees are compared with deep-equal against the context document,
/// which holds the REC's expected XML (prefixes are immaterial, §17.4.2);
/// expected JSON strings follow the escaping rules of §17.5.4.
/// </summary>
[TestClass]
public sealed class FnJsonXmlSpecTest
{
    private const string JsnFn = "xmlns=\"http://www.w3.org/2005/xpath-functions\"";

    [TestMethod]
    public void JsonToXMLSpecExamples()
    {
        string[][] cases = [
            // §17.5.3 examples.
            [ "json-to-xml('{\"x\": 1, \"y\": [3,4,5]}')", "<map " + JsnFn + "><number key=\"x\">1</number><array key=\"y\"><number>3</number><number>4</number><number>5</number></array></map>" ],
            [ "json-to-xml('\"abcd\"', map{'liberal': false()})", "<string " + JsnFn + ">abcd</string>" ],
            [ "json-to-xml('{\"x\": \"\\\\\", \"y\": \"%\"}')", "<map " + JsnFn + "><string key=\"x\">\\</string><string key=\"y\">%</string></map>" ],
            [ "json-to-xml('{\"x\": \"\\\\\", \"y\": \"%\"}', map{'escape': true()})", "<map " + JsnFn + "><string escaped=\"true\" key=\"x\">\\\\</string><string key=\"y\">%</string></map>" ],
            // §17.4.2 mapping rules: null, booleans, numbers (lexically the same
            // as in the JSON), strings, nested containers, empty key.
            [ "json-to-xml('[true,false,null,\"s\",-1.5E+2,0]')", "<array " + JsnFn + "><boolean>true</boolean><boolean>false</boolean><null/><string>s</string><number>-1.5E+2</number><number>0</number></array>" ],
            [ "json-to-xml('{\"\":{},\"e\":[]}')", "<map " + JsnFn + "><map key=\"\"/><array key=\"e\"/></map>" ],
            [ "json-to-xml('null')", "<null " + JsnFn + "/>" ],
            [ "json-to-xml('12.50')", "<number " + JsnFn + ">12.50</number>" ],
            [ "json-to-xml(' [ { \"a\" : \"b\" } ] ')", "<array " + JsnFn + "><map><string key=\"a\">b</string></map></array>" ],
            // Default duplicates (validate false): retain.
            [ "json-to-xml('{\"a\":1,\"a\":2}')", "<map " + JsnFn + "><number key=\"a\">1</number><number key=\"a\">2</number></map>" ],
            [ "json-to-xml('{\"a\":1,\"a\":2}', map{'duplicates':'retain'})", "<map " + JsnFn + "><number key=\"a\">1</number><number key=\"a\">2</number></map>" ],
            [ "json-to-xml('{\"a\":1,\"b\":{\"c\":1,\"c\":2},\"a\":2}', map{'duplicates':'use-first'})", "<map " + JsnFn + "><number key=\"a\">1</number><map key=\"b\"><number key=\"c\">1</number></map></map>" ],
            [ "json-to-xml('[{\"a\":1,\"a\":2}]', map{'duplicates':'use-first'})", "<array " + JsnFn + "><map><number key=\"a\">1</number></map></array>" ],
            [ "json-to-xml('{\"a\":1,\"b\":2}', map{'duplicates':'reject'})", "<map " + JsnFn + "><number key=\"a\">1</number><number key=\"b\">2</number></map>" ],
            // escape=false: escapes expanded, non-XML characters become U+FFFD.
            [ "json-to-xml('[\"\\u0041\\/\", \"\\uFFFF\"]')", "<array " + JsnFn + "><string>A/</string><string>" + "\uFFFD" + "</string></array>" ],
            [ "json-to-xml('{\"\\u0000\":1}')", "<map " + JsnFn + "><number key=\"" + "\uFFFD" + "\">1</number></map>" ],
            // escape=true: special characters escaped, escaped="true" /
            // escaped-key="true" present exactly when a backslash occurs.
            [ "json-to-xml('{\"a\\tb\":\"c\\nd\",\"plain\":\"\\u0041\"}', map{'escape': true()})", "<map " + JsnFn + "><string escaped=\"true\" escaped-key=\"true\" key=\"a\\tb\">c\\nd</string><string key=\"plain\">A</string></map>" ],
            [ "json-to-xml('{\"k\\\\\":1}', map{'escape': true()})", "<map " + JsnFn + "><number escaped-key=\"true\" key=\"k\\\\\">1</number></map>" ],
            // fallback replaces each non-XML character.
            [ "json-to-xml('[\"a\\uFFFFb\"]', map{'fallback': function($s){'['||$s||']'}})", "<array " + JsnFn + "><string>a[\\uFFFF]b</string></array>" ],
            // A leading byte order mark is ignored.
            [ "json-to-xml(codepoints-to-string(65279) || '[]')", "<array " + JsnFn + "/>" ] ];
        List<string> errors = new();
        foreach (var @case in cases)
        {
            var error = SpecTestHelper.Check(Env(@case[1]), Ok("deep-equal(" + @case[0] + ", /)", "true"));
            if (error != null)
                errors.Add(error + " (got " + Str(EvalExpr("serialize(" + @case[0] + ")")) + ")");
        }
        Assert.IsTrue(errors.Count == 0, string.Join("\n", errors));
    }

    [TestMethod]
    public void JsonToXMLProperties()
    {
        Run(Ok("empty(json-to-xml(()))", "true"), Ok("json-to-xml('1') instance of document-node()", "true"),
            // "The function returns a document node, whose only child is the
            // element node representing the outermost construct".
            Ok("count(json-to-xml('[1,2]')/node())", "1"), Ok("namespace-uri(json-to-xml('[1,2]')/*)", "http://www.w3.org/2005/xpath-functions"), Ok("local-name(json-to-xml('{\"a\":true}')/*/*)", "boolean"),
            // No whitespace text nodes, comments or PIs.
            Ok("count(json-to-xml('[ 1 , [ ] , { } ]')//text())", "1"),
            // Document order of the result is usable.
            Ok("string-join(json-to-xml('[\"a\",\"b\",\"c\"]')//*:string, ',')", "a,b,c"), Ok("let $d := json-to-xml('[\"a\",\"b\"]') return ($d//*:string)[2] >> ($d//*:string)[1]", "true"),
            // Round trip through xml-to-json.
            Ok("xml-to-json(json-to-xml('{\"a\":[1,true,null,\"x\"]}'))", "{\"a\":[1,true,null,\"x\"]}")
);
        Run(Err("json-to-xml('[1,')", "FOJS0001"), Err("json-to-xml('{\"a\":1}x')", "FOJS0001"), Err("json-to-xml('[1] 2')", "FOJS0001"), Err("json-to-xml('\"\\x\"')", "FOJS0001"), Err("json-to-xml('{\"a\":1,\"a\":2}', map{'duplicates':'reject'})", "FOJS0003"), Err("json-to-xml('[{\"b\":{\"a\":1,\"a\":2}}]', map{'duplicates':'reject'})", "FOJS0003"),
            // use-last is a parse-json value only; json-to-xml allows
            // reject|use-first|retain.
            Err("json-to-xml('{}', map{'duplicates':'use-last'})", "FOJS0005"), Err("json-to-xml('{}', map{'duplicates':'x'})", "FOJS0005"), Err("json-to-xml('\"a\"', map{'escape':true(), 'fallback':function($s){$s}})", "FOJS0005"),
            // Option types (option parameter conventions).
            Err("json-to-xml('1', map{'liberal':'true'})", "XPTY0004"), Err("json-to-xml('1', map{'validate':()})", "XPTY0004"), Err("json-to-xml('1', map{'escape':(true(),true())})", "XPTY0004"), Err("json-to-xml('1', map{'fallback':1})", "XPTY0004"), Err("json-to-xml('1', map{'fallback':concat#2})", "XPTY0004"),
            // validate=true needs a schema-aware processor (FOJS0004); a bare
            // XPath context has none.
            Err("json-to-xml('1', map{'validate':true()})", "FOJS0004"),
            // The fallback may raise an error of its own.
            Err("json-to-xml('\"\\uFFFF\"', map{'fallback':function($s){error(QName('http://www.w3.org/2005/xqt-errors','FOJS9998'))}})", "FOJS9998")
);
    }

    [TestMethod]
    public void XmlToJSONSpecExamples()
    {
        string[][] cases = [
            // §17.5.4 examples.
            [ "<array " + JsnFn + "><number>1</number><string>is</string><boolean>1</boolean></array>", "[1,\"is\",true]" ],
            [ "<map " + JsnFn + "><number key=\"Sunday\">1</number><number key=\"Monday\">2</number></map>", "{\"Sunday\":1,\"Monday\":2}" ],
            // null, booleans (xs:boolean(fn:string($E)), whitespace accepted).
            [ "<null " + JsnFn + "/>", "null" ],
            [ "<boolean " + JsnFn + "> false </boolean>", "false" ],
            [ "<boolean " + JsnFn + ">0</boolean>", "false" ],
            [ "<boolean " + JsnFn + ">true</boolean>", "true" ],
            // number: xs:string(xs:double(fn:string($E))).
            [ "<number " + JsnFn + "> 1e2 </number>", "100" ],
            [ "<number " + JsnFn + ">-0.5</number>", "-0.5" ],
            [ "<number " + JsnFn + ">1.0E6</number>", "1.0E6" ],
            [ "<number " + JsnFn + ">0.0000001</number>", "1.0E-7" ],
            [ "<number " + JsnFn + ">0.000001</number>", "0.000001" ],
            [ "<number " + JsnFn + ">12.50</number>", "12.5" ],
            // Empty containers, nesting, whitespace / comments / PIs ignored.
            [ "<map " + JsnFn + "/>", "{}" ],
            [ "<array " + JsnFn + "/>", "[]" ],
            [ "<map " + JsnFn + "> <array key=\"a\"> <!--c--> <map/> <?pi x?> </array> </map>", "{\"a\":[{}]}" ],
            [ "<array " + JsnFn + "><array><array/></array></array>", "[[[]]]" ],
            // A key attribute on the top-level element is ignored.
            [ "<string key=\"ignored\" " + JsnFn + ">v</string>", "\"v\"" ],
            // Attributes in other namespaces are ignored.
            [ "<string xmlns:o=\"http://example.com/o\" o:a=\"1\" " + JsnFn + ">v</string>", "\"v\"" ],
            // Unescaped strings: backslash, quote and control characters escaped.
            [ "<string " + JsnFn + ">a\\b\"c</string>", "\"a\\\\b\\\"c\"" ],
            [ "<string " + JsnFn + ">&#9;&#10;&#13;</string>", "\"\\t\\n\\r\"" ],
            [ "<map " + JsnFn + "><null key=\"a\\b\"/></map>", "{\"a\\\\b\":null}" ],
            [ "<map " + JsnFn + "><null key=\"q&quot;\"/></map>", "{\"q\\\"\":null}" ],
            // escaped="true": valid escapes copied unchanged, unescaped special
            // characters escaped.
            [ "<string escaped=\"true\" " + JsnFn + ">a\\nb\\u00e9\\\\\\\"\\/\\b\\f\\r\\t</string>", "\"a\\nb\\u00e9\\\\\\\"\\/\\b\\f\\r\\t\"" ],
            [ "<string escaped=\"true\" " + JsnFn + ">\"&#9;</string>", "\"\\\"\\t\"" ],
            [ "<string escaped=\"1\" " + JsnFn + ">\\n</string>", "\"\\n\"" ],
            [ "<string escaped=\"false\" " + JsnFn + ">\\n</string>", "\"\\\\n\"" ],
            // escaped-key="true".
            [ "<map " + JsnFn + "><null key=\"a\\tb\" escaped-key=\"true\"/></map>", "{\"a\\tb\":null}" ],
            [ "<map " + JsnFn + "><null key=\"a\\tb\" escaped-key=\"false\"/></map>", "{\"a\\\\tb\":null}" ],
            [ "<map " + JsnFn + "><null key=\"\\uD83D\\uDE00\" escaped-key=\"true\"/><null key=\"x\"/></map>", "{\"\\uD83D\\uDE00\":null,\"x\":null}" ],
            // Escaped keys and strings: every JSON escape form is accepted, and
            // raw solidus / newline / carriage return / U+007F get escaped.
            [ "<map " + JsnFn + "><null key='\\b\\f\\r\\/\\\"' escaped-key=\"true\"/></map>", "{\"\\b\\f\\r\\/\\\"\":null}" ],
            [ "<string escaped=\"true\" " + JsnFn + ">a/b&#10;&#13;&#8232;</string>", "\"a\\/b\\n\\r\u2028\"" ],
            [ "<string escaped=\"true\" " + JsnFn + ">&#127;&#159;</string>", "\"\\u007F\\u009F\"" ],
            // A document node with one element child is processed by
            // processing that child.
            [ "<!--c--><array " + JsnFn + "/>", "[]" ] ];
        List<string> errors = new();
        foreach (var @case in cases)
        {
            var error = SpecTestHelper.Check(Env(@case[0]), Ok("xml-to-json(/)", @case[1]));
            if (error != null)
                errors.Add(@case[0] + ": " + error);
        }
        Assert.IsTrue(errors.Count == 0, string.Join("\n", errors));
    }

    [TestMethod]
    public void XmlToJSONArguments()
    {
        var xml = "<array " + JsnFn + "><map><string key=\"k\">v</string></map><number>2</number></array>";
        Run(xml, Ok("empty(xml-to-json(()))", "true"),
            // An element node is accepted as well as a document node, including
            // one that has a key attribute.
            Ok("xml-to-json(/*)", "[{\"k\":\"v\"},2]"), Ok("xml-to-json(/*/*[1]/*)", "\"v\""), Ok("xml-to-json(/*/*[2])", "2"), Ok("xml-to-json(/, map{'indent':false()})", "[{\"k\":\"v\"},2]"),
            // indent=true may only add whitespace between tokens.
            Ok("replace(xml-to-json(/, map{'indent':true()}), '\\s', '')", "[{\"k\":\"v\"},2]"), Ok("deep-equal(parse-json(xml-to-json(/, map{'indent':true()})), parse-json(xml-to-json(/)))", "true"),
            // Unknown option keys are ignored.
            Ok("xml-to-json(/*/*[2], map{'other':1})", "2")
);
        Run(xml, Err("xml-to-json(/, map{'indent':'yes'})", "XPTY0004"), Err("xml-to-json(/, map{'indent':()})", "XPTY0004"), Err("xml-to-json(/, map{'indent':1})", "XPTY0004"),
            // $input as node()? — a two-node sequence is a type error.
            Err("xml-to-json(/*/*)", "XPTY0004")
);
    }

    [TestMethod]
    public void XmlToJSONInvalidInput()
    {
        // FOJS0006: input not valid against the schema of §C.2 (or not a
        // document/element node); FOJS0007: invalid escape in escaped content.
        string[][] cases = [
            [ "<array " + JsnFn + "><foo/></array>", "xml-to-json(/)", "FOJS0006" ],
            [ "<array " + JsnFn + "><item xmlns=\"http://example.com\"/></array>", "xml-to-json(/)", "FOJS0006" ],
            [ "<array " + JsnFn + ">text</array>", "xml-to-json(/)", "FOJS0006" ],
            [ "<map " + JsnFn + ">text</map>", "xml-to-json(/)", "FOJS0006" ],
            [ "<map " + JsnFn + "><null/></map>", "xml-to-json(/)", "FOJS0006" ],
            [ "<map " + JsnFn + "><null key=\"a\"/><null key=\"a\"/></map>", "xml-to-json(/)", "FOJS0006" ],
            // Keys equal after expanding escapes are duplicates (§17.5.4 Notes:
            // the n escape and the u000A escape).
            [ "<map " + JsnFn + "><null key=\"\\n\" escaped-key=\"true\"/><null key=\"\\u000A\" escaped-key=\"true\"/></map>", "xml-to-json(/)", "FOJS0006" ],
            [ "<map " + JsnFn + "><null key=\"\\n\" escaped-key=\"maybe\"/></map>", "xml-to-json(/)", "FOJS0006" ],
            [ "<string " + JsnFn + "><a/></string>", "xml-to-json(/)", "FOJS0006" ],
            [ "<string escaped=\"yes\" " + JsnFn + ">x</string>", "xml-to-json(/)", "FOJS0006" ],
            [ "<number " + JsnFn + ">abc</number>", "xml-to-json(/)", "FOJS0006" ],
            [ "<number " + JsnFn + ">INF</number>", "xml-to-json(/)", "FOJS0006" ],
            [ "<number " + JsnFn + ">NaN</number>", "xml-to-json(/)", "FOJS0006" ],
            [ "<number " + JsnFn + "><a/></number>", "xml-to-json(/)", "FOJS0006" ],
            [ "<boolean " + JsnFn + ">yes</boolean>", "xml-to-json(/)", "FOJS0006" ],
            [ "<boolean " + JsnFn + "><a/></boolean>", "xml-to-json(/)", "FOJS0006" ],
            [ "<null " + JsnFn + ">x</null>", "xml-to-json(/)", "FOJS0006" ],
            [ "<null " + JsnFn + "><a/></null>", "xml-to-json(/)", "FOJS0006" ],
            // Disallowed attributes: no-namespace ones not in the schema, and
            // any attribute in the xpath-functions namespace.
            [ "<number " + JsnFn + " escaped=\"true\">1</number>", "xml-to-json(/)", "FOJS0006" ],
            [ "<array " + JsnFn + " foo=\"1\"/>", "xml-to-json(/)", "FOJS0006" ],
            [ "<array " + JsnFn + " xmlns:j=\"http://www.w3.org/2005/xpath-functions\" j:key=\"1\"/>", "xml-to-json(/)", "FOJS0006" ],
            // Invalid JSON escapes in escaped content.
            [ "<string escaped=\"true\" " + JsnFn + ">a\\x</string>", "xml-to-json(/)", "FOJS0007" ],
            [ "<string escaped=\"true\" " + JsnFn + ">a\\</string>", "xml-to-json(/)", "FOJS0007" ],
            [ "<string escaped=\"true\" " + JsnFn + ">\\u12</string>", "xml-to-json(/)", "FOJS0007" ],
            [ "<string escaped=\"true\" " + JsnFn + ">\\u12G4</string>", "xml-to-json(/)", "FOJS0007" ],
            [ "<map " + JsnFn + "><null key=\"\\q\" escaped-key=\"true\"/></map>", "xml-to-json(/)", "FOJS0007" ],
            [ "<map " + JsnFn + "><null key=\"a\\\" escaped-key=\"true\"/></map>", "xml-to-json(/)", "FOJS0007" ],
            [ "<map " + JsnFn + "><null key=\"\\u00\" escaped-key=\"true\"/></map>", "xml-to-json(/)", "FOJS0007" ],
            [ "<map " + JsnFn + "><null key=\"\\uZZZZ\" escaped-key=\"true\"/></map>", "xml-to-json(/)", "FOJS0007" ] ];
        foreach (var @case in cases)
            Run(@case[0], Err(@case[1], @case[2]));
    }

    [TestMethod]
    public void XmlToJSONControlEscape()
    {
        // §17.5.4: "any other codepoint in the range 1-31 or 127-159 is replaced
        // by an escape in the form <code>&#92;uHHHH</code> where HHHH is the upper-case
        // hexadecimal representation". U+007F..U+009F are XML 1.0 characters.
        Run(Ok("xml-to-json(json-to-xml('\"\\u007F\\u0080\\u009F\"'))", "\"\\u007F\\u0080\\u009F\"")
);
    }

    [TestMethod]
    public void XmlToJSONWrongRootCodes()
    {
        // §17.5.4: "A dynamic error is raised [err:FOJS0006] if the value of
        // $input is not a document or element node or is not valid according to
        // the schema"; an atomic argument fails the node()? signature (XPTY0004).
        // Skipped in go-xslt at 04ccada ("BUG: xml-to-json raises XPTY0004 for an
        // element outside the fn namespace and FOJS0006 for an atomic argument
        // (codes swapped)").
        string[][] cases = [
            [ "<r/>", "xml-to-json(/)", "FOJS0006" ],
            [ "<map/>", "xml-to-json(/)", "FOJS0006" ],
            [ "<r><a/></r>", "xml-to-json(/r/a)", "FOJS0006" ],
            [ "<r/>", "xml-to-json(1)", "XPTY0004" ] ];
        foreach (var @case in cases)
            Run(@case[0], Err(@case[1], @case[2]));
    }
}
