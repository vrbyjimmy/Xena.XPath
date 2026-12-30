// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>fn_string_spec_test.go</c>: string functions of
/// F&amp;O 3.1 §5.
/// </summary>
[TestClass]
public sealed class FnStringSpecTest
{
    private const string HtmlCi = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    /// <summary>fn:contains-token (F&amp;O 3.1 §5.3.9 examples).</summary>
    [TestMethod]
    public void TestStrContainsToken()
    {
        FnCoreTestHelper.CoreRun(Env(), Ok("contains-token(\"red green blue \", \"red\")", "true"), Ok("contains-token((\"red\", \"green\", \"blue\"), \" red \")", "true"), Ok("contains-token(\"red, green, blue\", \"red\")", "false"), Ok("contains-token(\"red green blue\", \"RED\", \"" + HtmlCi + "\")", "true"), Ok("contains-token(\"red green blue\", \"RED\")", "false"),
                                                            // go-xslt expects "false"; $collation is declared
                                                            // xs:string (not xs:string?), so () is a type
                                                            // error under the function conversion rules.
                                                            Err("contains-token(\"red green blue\", \"RED\", ())", "XPTY0004"),
                                                            // Only XML whitespace separates tokens; an
                                                            // all-blank token never matches.
                                                            Ok("contains-token(\"a b\", \"a\")", "false"), Ok("contains-token(\"a b\", \"  \")", "false"), Ok("contains-token((), \"a\")", "false"), Err("contains-token(\"a\", \"a\", \"http://example.com/unknown\")", "FOCH0002"));
    }

    /// <summary>
    /// fn:codepoints-to-string (§5.2.1), the XML Char production check
    /// (FOCH0001) and fn:codepoint-equal (§5.3.7).
    /// </summary>
    [TestMethod]
    public void TestStrCodepoints()
    {
        FnCoreTestHelper.CoreRun(Env(), Ok("codepoints-to-string((66, 65, 67, 72))", "BACH"), Ok("codepoints-to-string((2309, 2358, 2378, 2325))", "अशॊक"), Ok("codepoints-to-string(())", ""), Ok("codepoints-to-string(97)", "a"), Ok("codepoints-to-string(xs:untypedAtomic('98'))", "b"), Err("codepoints-to-string(0)", "FOCH0001"), Err("codepoints-to-string(55296)", "FOCH0001"), Err("codepoints-to-string(1114112)", "FOCH0001"), Err("codepoints-to-string(65534)", "FOCH0001"), Ok("codepoint-equal(\"abcd\", \"abcd\")", "true"), Ok("codepoint-equal(\"abcd\", \"abcd \")", "false"), Ok("codepoint-equal(\"\", \"\")", "true"), Ok("codepoint-equal(\"\", ())", "()"), Ok("codepoint-equal((), ())", "()"), Err("codepoint-equal(1, \"1\")", "XPTY0004"), Err("codepoint-equal(\"1\", 1)", "XPTY0004"));
        // #x8 is a Char in XML 1.1 but not in XML 1.0.
        FnCoreTestHelper.CoreRun(Env().StaticSetup(x => x.SetXmlVersion(XmlVersion.V10)), Err("codepoints-to-string(8)", "FOCH0001"), Ok("string-to-codepoints(codepoints-to-string((9, 10, 13, 32)))", "9|10|13|32"));
        FnCoreTestHelper.CoreRun(Env().StaticSetup(x => x.SetXmlVersion(XmlVersion.V11)), Ok("string-to-codepoints(codepoints-to-string(8))", "8"));
    }

    /// <summary>
    /// fn:compare (§5.3.6) under the codepoint collation, an explicit collation
    /// and the in-scope default collation.
    /// </summary>
    [TestMethod]
    public void TestStrCompare()
    {
        FnCoreTestHelper.CoreRun(Env(), Ok("compare('abc', 'abc')", "0"), Ok("compare('abc', 'abd')", "-1"), Ok("compare('b', 'a')", "1"),
                                                            // Codepoint order: 's' (U+0073) precedes 'ß'
                                                            // (U+00DF).
                                                            Ok("compare('Strasse', 'Straße')", "-1"), Ok("compare('a', 'b', 'http://www.w3.org/2005/xpath-functions/collation/codepoint')", "-1"), Ok("compare('ABC', 'abc', '" + HtmlCi + "')", "0"), Ok("compare('Strasse', 'Straße', 'http://www.w3.org/2013/collation/UCA?lang=de;strength=primary')", "0"), Ok("compare((), 'a')", "()"), Ok("compare('a', ())", "()"), Err("compare(1, 'a')", "XPTY0004"), Err("compare('a', 1)", "XPTY0004"), Err("compare('a', 'b', 'http://example.com/unknown')", "FOCH0002"));
        FnCoreTestHelper.CoreRun(Env().StaticSetup(x => x.SetDefaultCollation(HtmlCi)), Ok("compare('ABC', 'abc')", "0"));
    }

    /// <summary>
    /// fn:normalize-unicode (§5.4.6): the effective form is
    /// upper-case(normalize-space($form)), "" means no normalisation.
    /// </summary>
    [TestMethod]
    public void TestStrNormalizeUnicode()
    {
        FnCoreTestHelper.CoreRun(Env(), Ok("string-to-codepoints(normalize-unicode(codepoints-to-string((101, 769))))", "233"), Ok("string-to-codepoints(normalize-unicode(codepoints-to-string((101, 769)), 'NFC'))", "233"), Ok("string-to-codepoints(normalize-unicode(codepoints-to-string(233), 'NFD'))", "101|769"), Ok("normalize-unicode(codepoints-to-string(64257), 'NFKC')", "fi"), Ok("normalize-unicode(codepoints-to-string(64257), ' nfkd ')", "fi"), Ok("string-to-codepoints(normalize-unicode(codepoints-to-string((101, 769)), ''))", "101|769"),
                                                            // FULLY-NORMALIZED: a leading composing character
                                                            // gets a space prefix.
                                                            Ok("string-to-codepoints(normalize-unicode(codepoints-to-string(769), 'FULLY-NORMALIZED'))", "32|769"), Ok("normalize-unicode('abc', 'fully-normalized')", "abc"), Ok("normalize-unicode((), 'NFC')", ""), Err("normalize-unicode('a', 'NFX')", "FOCH0003"), Err("normalize-unicode(12)", "XPTY0004"), Err("normalize-unicode('a', ())", "XPTY0004"));
    }

    /// <summary>
    /// fn:collation-key (§5.3.4): two keys are equal exactly when the strings
    /// are equal under the collation.
    /// </summary>
    [TestMethod]
    public void TestStrCollationKey()
    {
        FnCoreTestHelper.CoreRun(Env(), Ok("collation-key(\"abc\") eq collation-key(\"abc\")", "true"), Ok("collation-key(\"abc\") eq collation-key(\"abd\")", "false"), Ok("collation-key(\"abc\") instance of xs:base64Binary", "true"), Ok("collation-key(\"ABC\", \"" +
            HtmlCi +
            "\") eq collation-key(\"abc\", \"" +
            HtmlCi +
            "\")", "true"), Ok("collation-key(\"ABC\", \"" +
            HtmlCi +
            "\") eq collation-key(\"abd\", \"" +
            HtmlCi +
            "\")", "false"), Ok("collation-key(xs:untypedAtomic(\"a\")) eq collation-key(\"a\")", "true"), Err("collation-key(())", "XPTY0004"), Err("collation-key((\"a\", \"b\"))", "XPTY0004"), Err("collation-key(1)", "XPTY0004"), Err("collation-key(\"a\", \"http://example.com/unknown\")", "FOCH0002"));
    }

    /// <summary>
    /// fn:generate-id (§14.5.4): a stable identifier per node, distinct across
    /// nodes, consisting of ASCII alphanumerics and starting with a letter; ()
    /// gives "".
    /// </summary>
    [TestMethod]
    public void TestStrGenerateID()
    {
        FnCoreTestHelper.CoreRun(Env("<r xmlns:p=\"urn:p\"><a/><a/></r>"), Ok("generate-id(/r) eq generate-id(/r)", "true"), Ok("generate-id(/r/a[1]) ne generate-id(/r/a[2])", "true"), Ok("generate-id(/r) ne generate-id(/)", "true"), Ok("/r/a[1]/generate-id() eq generate-id(/r/a[1])", "true"), Ok("matches(generate-id(/r/a[2]), '^[A-Za-z][A-Za-z0-9]*$')", "true"),
                                                            // Own form: tree number and node number in the order of the first request
                                                            Ok("generate-id(/r/a[2]) || ' ' || generate-id(/r) || ' ' || generate-id(/r/a[2])", "d1n1 d1n2 d1n1"), Ok("generate-id(/r) || ' ' || generate-id(parse-xml('<x/>')/x) || ' ' || generate-id(/r/a[1])", "d1n1 d2n1 d1n2"), Ok("count(distinct-values(/r/a/namespace::*!generate-id(.)))", "4"), Ok("generate-id(())", ""), Err("generate-id(1)", "XPTY0004"), Err("generate-id(/r/a)", "XPTY0004"));
        FnCoreTestHelper.CoreRun(Env().NoContext(), Err("generate-id()", "XPDY0002"));
    }
}
