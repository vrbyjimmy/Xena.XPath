// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>fn_qname_spec_test.go</c>: the QName functions of
/// F&amp;O 3.1 §10.1-§10.2.
/// </summary>
[TestClass]
public sealed class FnQNameSpecTest
{
    /// <summary>
    /// The error conditions and edge cases of the F&amp;O 3.1 §10.1-§10.2 QName
    /// functions.
    /// </summary>
    [TestMethod]
    public void TestQNameFunctionsSpec()
    {
        FnCoreTestHelper.CoreRun(Env("<r xmlns:p=\"urn:p\" xmlns=\"urn:d\"><c xmlns=\"\"><e xmlns:q=\"urn:q\" a=\"1\"/></c></r>"),
                                                          // §10.1.2 fn:QName
                                                          Ok("namespace-uri-from-QName(QName(\"http://www.example.com/example\", \"person\"))", "http://www.example.com/example"), Ok("prefix-from-QName(QName(\"http://www.example.com/example\", \"ht:person\"))", "ht"), Ok("local-name-from-QName(QName(\"\", \"person\"))", "person"), Ok("local-name-from-QName(QName((), \"person\"))", "person"), Ok("QName(\"urn:x\", \"a:b\") eq QName(\"urn:x\", \"c:b\")", "true"), Ok("QName(\"urn:x\", \"b\") eq QName(\"urn:y\", \"b\")", "false"), Err("QName(\"urn:x\", \"a b\")", "FOCA0002"), Err("QName(\"urn:x\", \"1a\")", "FOCA0002"), Err("QName(\"\", \"p:a\")", "FOCA0002"), Err("QName((), \"p:a\")", "FOCA0002"), Err("QName(1, \"a\")", "XPTY0004"), Err("QName(\"urn:x\", 1)", "XPTY0004"),
                                                          // §10.2.2-§10.2.4 accessors; the result types are xs:NCName/xs:anyURI.
                                                          Ok("prefix-from-QName(QName(\"urn:x\", \"a\"))", "()"), Ok("prefix-from-QName(QName(\"urn:x\", \"p:a\")) instance of xs:NCName", "true"), Ok("local-name-from-QName(QName(\"urn:x\", \"p:a\")) instance of xs:NCName", "true"), Ok("namespace-uri-from-QName(QName(\"urn:x\", \"p:a\")) instance of xs:anyURI", "true"), Err("local-name-from-QName(1)", "XPTY0004"), Err("prefix-from-QName(xs:date(\"2020-01-01\"))", "XPTY0004"), Err("namespace-uri-from-QName((QName(\"a\", \"b\"), QName(\"a\", \"c\")))", "XPTY0004"), Err("local-name-from-QName((QName(\"a\", \"b\"), QName(\"a\", \"c\")))", "XPTY0004"),
                                                          // §10.2.5 fn:namespace-uri-for-prefix
                                                          Ok("namespace-uri-for-prefix(\"p\", //e)", "urn:p"), Ok("namespace-uri-for-prefix(\"q\", //e)", "urn:q"), Ok("namespace-uri-for-prefix(\"xml\", //e)", "http://www.w3.org/XML/1998/namespace"), Ok("namespace-uri-for-prefix(\"\", /*)", "urn:d"), Ok("namespace-uri-for-prefix((), /*)", "urn:d"),
                                                          // q is declared only on a descendant.
                                                          Ok("namespace-uri-for-prefix(\"q\", /*)", "()"), Err("namespace-uri-for-prefix(\"p\", //@a)", "XPTY0004"), Err("namespace-uri-for-prefix(\"p\", 1)", "XPTY0004"), Err("namespace-uri-for-prefix(\"p\", ())", "XPTY0004"),
                                                          // §10.2.6 fn:in-scope-prefixes ("xml" is always in scope).
                                                          Ok("string-join(sort(in-scope-prefixes(//e)), ',')", "p,q,xml"), Ok("string-join(sort(in-scope-prefixes(/*)), ',')", ",p,xml"), Err("in-scope-prefixes(//@a)", "XPTY0004"), Err("in-scope-prefixes(/)", "XPTY0004"),
                                                          // §10.2.1 fn:resolve-QName
                                                          Ok("namespace-uri-from-QName(resolve-QName(\"hello\", //e))", ""), Ok("namespace-uri-from-QName(resolve-QName(\"hello\", /*))", "urn:d"),
                                                          // Left out: go-xslt accepts resolve-QName(" q:hello ", //e) (leading and
                                                          // trailing whitespace stripped). The REC only asks for "the correct lexical
                                                          // form for an instance of xs:QName" (FOCA0002 otherwise); whether whitespace
                                                          // collapsing applies first is not settled there, and this port raises
                                                          // FOCA0002.
                                                          Err("resolve-QName(\"zz:hello\", //e)", "FONS0004"), Err("resolve-QName(\"p:+thing\", //e)", "FOCA0002"), Err("resolve-QName(\"p:thi:ng\", //e)", "FOCA0002"), Err("resolve-QName(\"+thing\", //e)", "FOCA0002"), Err("resolve-QName(\"\", //e)", "FOCA0002"), Err("resolve-QName(\"a\", 1)", "XPTY0004"), Err("resolve-QName(\"a\", //@a)", "XPTY0004"));
    }
}
