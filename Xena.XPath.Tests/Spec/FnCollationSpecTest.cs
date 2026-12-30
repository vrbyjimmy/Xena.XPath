// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>fn_collation_test.go</c>: collations (F&amp;O 3.1
/// §5.3) and collation-sensitive substring matching (§5.5).
/// <c>TestCollationHostAPI</c> is not ported: it tests go-xslt's host
/// entry points (<c>ResolveCollator</c>, <c>CollatorForLang</c>),
/// which have no Java counterpart of the same shape.
/// </summary>
[TestClass]
public sealed class FnCollationSpecTest
{
    private const string Uca = "http://www.w3.org/2013/collation/UCA";
    private const string Html = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
    private const string Cp = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    // The UCA tailoring of the F&O 3.1 section 5.5 substring examples
    private static readonly string Blank = Uca + "?lang=en;alternate=blanked;strength=primary";


    private static string Cmp(string a, string b, string uri)
    {
        return "compare('" + a + "', '" + b + "', '" + uri + "')";
    }

    /// <summary>
    /// F&amp;O 3.1 §5.3.3: the UCA collation family and its parameters. Only
    /// orderings that UCA (UTS #10) / CLDR fix unambiguously are asserted.
    /// </summary>
    [TestMethod]
    public void TestCollationUCAParameters()
    {
        Run(// strength (§5.3.3 table: primary A=a=Ä=ä; secondary A=a, Ä=ä, ä≠a;
            // tertiary A≠a≠Ä≠ä).
                Ok(Cmp("a", "A", Uca + "?strength=primary"), "0"), Ok(Cmp("a", "ä", Uca + "?strength=primary"), "0"), Ok(Cmp("A", "ä", Uca + "?strength=1"), "0"), Ok(Cmp("a", "A", Uca + "?strength=secondary"), "0"), Ok(Cmp("Ä", "ä", Uca + "?strength=2"), "0"), Ok(Cmp("a", "ä", Uca + "?strength=secondary"), "-1"), Ok(Cmp("a", "A", Uca + "?strength=tertiary"), "-1"), Ok(Cmp("a", "A", Uca + "?strength=3"), "-1"), Ok(Cmp("a", "A", Uca), "-1"), Ok(Cmp("a", "b", Uca), "-1"), Ok(Cmp("b", "a", Uca), "1"), Ok(Cmp("abc", "abc", Uca), "0"),
                // The REC's fn:compare example (§5.3.6).
                Ok("compare('Strasse', 'Straße', 'http://www.w3.org/2013/collation/UCA?lang=de;strength=primary')", "0"),
                // If two parameters use the same keyword the last one wins.
                Ok(Cmp("a", "A", Uca + "?strength=primary;strength=tertiary"), "-1"), Ok(Cmp("a", "A", Uca + "?strength=tertiary;strength=primary"), "0"),
                // caseFirst=upper|lower.
                Ok(Cmp("A", "a", Uca + "?caseFirst=upper"), "-1"), Ok(Cmp("a", "A", Uca + "?caseFirst=upper"), "1"), Ok(Cmp("a", "A", Uca + "?caseFirst=lower"), "-1"), Ok(Cmp("Ab", "ab", Uca + "?caseFirst=upper"), "-1"),
                // case is a tertiary difference: a primary difference still wins.
                Ok(Cmp("a", "B", Uca + "?caseFirst=upper"), "-1"), Ok(Cmp("A", "a", Uca + "?caseFirst=upper;strength=secondary"), "0"), Ok(Cmp("Ä", "a", Uca + "?caseFirst=upper;strength=secondary"), "1"),
                // caseLevel=yes with primary strength: accents ignored, case kept.
                Ok(Cmp("a", "A", Uca + "?strength=primary;caseLevel=yes"), "-1"), Ok(Cmp("a", "á", Uca + "?strength=primary;caseLevel=yes"), "0"), Ok(Cmp("a", "a", Uca + "?strength=primary;caseLevel=yes"), "0"),
                // numeric=yes: chap2 sorts before chap12.
                Ok(Cmp("chap2", "chap12", Uca + "?numeric=yes"), "-1"), Ok(Cmp("chap2", "chap12", Uca + "?numeric=no"), "1"), Ok(Cmp("chap2", "chap12", Uca), "1"), Ok(Cmp("Chap2", "chap12", Uca + "?numeric=yes;caseFirst=upper"), "-1"),
                // backwards=yes: the last accent is the most significant (the classic
                // French ordering cote < côte < coté < côté).
                Ok(Cmp("côte", "coté", Uca + "?backwards=yes"), "-1"), Ok(Cmp("côte", "coté", Uca + "?backwards=no"), "1"), Ok(Cmp("côte", "coté", Uca), "1"), Ok(Cmp("cote", "côte", Uca + "?backwards=yes"), "-1"), Ok(Cmp("coté", "côté", Uca + "?backwards=yes"), "-1"),
                // CLDR's fr-CA tailoring orders accents backwards by default.
                Ok(Cmp("côte", "coté", Uca + "?lang=fr-CA"), "-1"), Ok(Cmp("côte", "coté", Uca + "?lang=fr-CA;backwards=no"), "1"), Ok(Cmp("côte", "coté", Uca + "?lang=fr"), "1"),
                // lang: Swedish sorts ä after z; German (and the root) before.
                Ok(Cmp("ä", "z", Uca + "?lang=sv"), "1"), Ok(Cmp("ä", "z", Uca + "?lang=de"), "-1"), Ok(Cmp("ä", "z", Uca), "-1"),
                // alternate: non-ignorable (data base sorts before datatype), shifted
                // (the variable characters only count at the quaternary level), blanked
                // (only at the identical level).
                Ok(Cmp("data base", "datatype", Uca + "?alternate=non-ignorable"), "-1"), Ok(Cmp("data-base", "database", Uca + "?alternate=non-ignorable"), "-1"), Ok(Cmp("data-base", "database", Uca + "?alternate=shifted"), "0"), Ok(Cmp("data base", "database", Uca + "?alternate=shifted"), "0"), Ok(Cmp("data-base", "Database", Uca + "?alternate=shifted"), "-1"), Ok(Cmp("data-base", "database", Uca + "?alternate=shifted;strength=quaternary"), "-1"), Ok(Cmp("database", "data-base", Uca + "?alternate=shifted;strength=4"), "1"), Ok(Cmp("data base", "data-base", Uca + "?alternate=shifted;strength=quaternary"), "-1"), Ok(Cmp("data-base", "data-base", Uca + "?alternate=shifted;strength=quaternary"), "0"), Ok(Cmp("data-base", "database", Uca + "?alternate=blanked;strength=quaternary"), "0"), Ok(Cmp("data-base", "database", Uca + "?alternate=blanked;strength=identical"), "-1"), Ok(Cmp("data-base", "data-base", Uca + "?alternate=blanked;strength=5"), "0"), Ok(Cmp("data-base", "database", Uca + "?alternate=blanked"), "0"),
                // maxVariable selects the variable groups: space < punct < symbol <
                // currency, each including the earlier ones.
                Ok(Cmp("data base", "database", Uca + "?alternate=shifted;maxVariable=space"), "0"), Ok(Cmp("data-base", "database", Uca + "?alternate=shifted;maxVariable=space"), "-1"), Ok(Cmp("data-base", "database", Uca + "?alternate=shifted;maxVariable=punct"), "0"), Ok(Cmp("a+b", "ab", Uca + "?alternate=shifted;maxVariable=symbol"), "0"), Ok(Cmp("a b", "ab", Uca + "?alternate=shifted;maxVariable=symbol"), "0"), Ok(Cmp("a$b", "ab", Uca + "?alternate=shifted;maxVariable=currency"), "0"), Ok(Cmp("a+b", "ab", Uca + "?alternate=shifted;maxVariable=currency"), "0"), Ok(Cmp("a+b", "ab", Uca + "?alternate=shifted;maxVariable=punct"), "-1"),
                // fallback: unknown keywords/values are ignored unless fallback=no.
                Ok(Cmp("a", "A", Uca + "?fallback=yes;strength=primary"), "0"), Ok(Cmp("a", "A", Uca + "?foo=bar;strength=primary"), "0"), Ok(Cmp("a", "A", Uca + "?strength=bogus"), "-1"), Ok(Cmp("a", "b", Uca + "?version=6.2.0"), "-1"), Ok(Cmp("a", "b", Uca + "?version=96.5"), "-1"), Ok(Cmp("a", "b", Uca + "?fallback=no;version=6.2.0"), "-1"), Ok(Cmp("a", "b", Uca + "?reorder=Grek,Latn"), "-1"), Ok(Cmp("a", "b", Uca + "?"), "-1"),
                // §5.3.5: an unsupported collation is FOCH0002.
                Err(Cmp("a", "b", "http://example.com/no-such-collation"), "FOCH0002"), Err(Cmp("a", "b", Uca + "x?strength=primary"), "FOCH0002"),
                // §5.3.3: with fallback=no an unrecognized keyword or value rejects the
                // collation as unsupported (same error as an unrecognized URI).
                Err(Cmp("a", "b", Uca + "?fallback=no;foo=bar"), "FOCH0002"), Err(Cmp("a", "b", Uca + "?fallback=no;strength=bogus"), "FOCH0002"), Err(Cmp("a", "b", Uca + "?fallback=no;lang=not!a!language"), "FOCH0002"),
                // fallback=no must use a conformant collation or fail; UCA 96.5 does
                // not exist.
                Err(Cmp("a", "b", Uca + "?fallback=no;version=96.5"), "FOCH0002"));
    }

    /// <summary>F&amp;O 3.1 §5.3.4 html-ascii-case-insensitive and the codepoint collation.</summary>
    [TestMethod]
    public void TestCollationHTMLAndCodepoint()
    {
        Run(Ok(Cmp("ABC", "abc", Html), "0"), Ok(Cmp("aBc", "AbC", Html), "0"),
                // only A-Z / a-z match each other.
                Ok(Cmp("Á", "á", Html) + " = 0", "false"), Ok(Cmp("a", "b", Html) + " = 0", "false"), Ok(Cmp("ABC", "abc", Cp), "-1"),
                // The REC's fn:contains-token example (§5.4.?).
                Ok("contains-token(\"red green blue\", \"RED\", \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\")", "true"), Ok("contains(\"ABCDEF\", \"cde\", '" + Html + "')", "true"), Ok("contains(\"ABCDEF\", \"xyz\", '" + Html + "')", "false"), Ok("starts-with(\"ABCDEF\", \"abc\", '" + Html + "')", "true"), Ok("starts-with(\"ABCDEF\", \"bcd\", '" + Html + "')", "false"), Ok("ends-with(\"ABCDEF\", \"def\", '" + Html + "')", "true"), Ok("ends-with(\"ABCDEF\", \"cde\", '" + Html + "')", "false"), Ok("substring-before(\"ABCDEF\", \"cd\", '" + Html + "')", "AB"), Ok("substring-after(\"ABCDEF\", \"cd\", '" + Html + "')", "EF"), Ok("substring-after(\"ABCDEF\", \"x\", '" + Html + "')", ""), Ok("contains(\"ABC\", \"B\", '" + Cp + "')", "true"), Ok("contains(\"ABC\", \"b\", '" + Cp + "')", "false"), Ok("starts-with(\"ABC\", \"A\", '" + Cp + "')", "true"), Ok("ends-with(\"ABC\", \"C\", '" + Cp + "')", "true"), Err("contains(\"a\", \"a\", \"http://example.com/no-such-collation\")", "FOCH0002"), Err("starts-with(\"a\", \"a\", \"http://example.com/no-such-collation\")", "FOCH0002"), Err("contains(\"a\", \"a\", (\"a\", \"b\"))", "XPTY0004"), Err("contains(\"a\", \"a\", ())", "XPTY0004"));
    }

    /// <summary>
    /// F&amp;O 3.1 §5.5 examples: substring matching on collation units, where
    /// characters the collation ignores neither match nor obstruct.
    /// </summary>
    [TestMethod]
    public void TestCollationSubstringExamples()
    {
        Run(// §5.5.1 fn:contains.
            Ok("contains(\"abcdefghi\", \"-d-e-f-\", '" + Blank + "')", "true"), Ok("contains(\"a*b*c*d*e*f*g*h*i*\", \"d-ef-\", '" + Blank + "')", "true"), Ok("contains(\"abcd***e---f*--*ghi\", \"def\", '" + Blank + "')", "true"), Ok("contains((), \"--***-*---\", '" + Blank + "')", "true"), Ok("contains(\"abcdefghi\", \"xyz\", '" + Blank + "')", "false"),
                // §5.5.2 fn:starts-with.
                Ok("starts-with(\"abcdefghi\", \"-a-b-c-\", '" + Blank + "')", "true"), Ok("starts-with(\"a*b*c*d*e*f*g*h*i*\", \"a-bc-\", '" + Blank + "')", "true"), Ok("starts-with(\"abcd***e---f*--*ghi\", \"abcdef\", '" + Blank + "')", "true"), Ok("starts-with((), \"--***-*---\", '" + Blank + "')", "true"), Ok("starts-with(\"-abcdefghi\", \"-abc\", '" + Blank + "')", "true"), Ok("starts-with(\"abcdefghi\", \"bcd\", '" + Blank + "')", "false"), Ok("starts-with(\"abc\", \"abc\", '" + Blank + "')", "true"),
                // §5.5.3 fn:ends-with.
                Ok("ends-with(\"abcdefghi\", \"-g-h-i-\", '" + Blank + "')", "true"), Ok("ends-with(\"abcd***e---f*--*ghi\", \"defghi\", '" + Blank + "')", "true"), Ok("ends-with((), \"--***-*---\", '" + Blank + "')", "true"), Ok("ends-with(\"abcdefghi\", \"ghi-\", '" + Blank + "')", "true"), Ok("ends-with(\"abcdefghi\", \"fgh\", '" + Blank + "')", "false"),
                // §5.5.4 fn:substring-before.
                Ok("substring-before(\"abcdefghi\", \"--d-e-\", '" + Blank + "')", "abc"), Ok("substring-before(\"abc--d-e-fghi\", \"--d-e-\", '" + Blank + "')", "abc--"), Ok("substring-before(\"a*b*c*d*e*f*g*h*i*\", \"***cde\", '" + Blank + "')", "a*b*"), Ok("substring-before(\"Eureka!\", \"--***-*---\", '" + Blank + "')", ""), Ok("substring-before(\"abc\", \"x\", '" + Blank + "')", ""),
                // §5.5.5 fn:substring-after.
                Ok("substring-after(\"abcdefghi\", \"--d-e-\", '" + Blank + "')", "fghi"), Ok("substring-after(\"abc--d-e-fghi\", \"--d-e-\", '" + Blank + "')", "-fghi"), Ok("substring-after(\"a*b*c*d*e*f*g*h*i*\", \"***cde***\", '" + Blank + "')", "*f*g*h*i*"), Ok("substring-after(\"Eureka!\", \"--***-*---\", '" + Blank + "')", "Eureka!"),
                // Case-insensitive matching under a primary-strength UCA collation.
                Ok("contains(\"Hello World\", \"WORLD\", '" + Uca + "?strength=primary')", "true"), Ok("starts-with(\"Hello\", \"hE\", '" + Uca + "?strength=primary')", "true"), Ok("ends-with(\"Hello\", \"LO\", '" + Uca + "?strength=primary')", "true"), Ok("ends-with(\"Hello\", \"LL\", '" + Uca + "?strength=primary')", "false"),
                // A whole digit run matches under numeric=yes.
                Ok("contains(\"see Chapter-10 now\", \"Chapter-10\", '" + Uca + "?numeric=yes')", "true"), Ok("starts-with(\"10 apples\", \"10\", '" + Uca + "?numeric=yes')", "true"), Ok("ends-with(\"page 12\", \"12\", '" + Uca + "?numeric=yes')", "true"));
    }

    /// <summary>
    /// F&amp;O 3.1 §5.5 leaves a match that splits a number under numeric=yes
    /// undefined; an implementation may report no match or raise FOCH0004 - it
    /// must not report a match, since "10" and "100" are different numbers.
    /// </summary>
    [TestMethod]
    public void TestCollationNumericPartialMatch()
    {
        foreach (var expr in new string[] { "contains(\"Chapter-100\", \"Chapter-10\", '" + Uca + "?numeric=yes')", "starts-with(\"100 apples\", \"10\", '" + Uca + "?numeric=yes')", "ends-with(\"page 112\", \"12\", '" + Uca + "?numeric=yes')" })
        {
            var code = SpecTestHelper.ErrorCode(expr, Env());
            if (code != null)
                Assert.AreEqual("FOCH0004", code, expr);
            else
                Assert.AreEqual("false", SpecTestHelper.Str(SpecTestHelper.EvalExpr(expr)), expr);
        }
    }

    /// <summary>
    /// A relative collation URI is resolved against the static base URI (F&amp;O
    /// 3.1 §5.3.5).
    /// </summary>
    [TestMethod]
    public void TestCollationRelativeURI()
    {
        Run(Env().StaticSetup(x => x.SetBaseUri("http://www.w3.org/2005/xpath-functions/")), Ok("substring-before(\"abcABC\", \"B\", \"collation/html-ascii-case-insensitive\")", "a"));
    }

    /// <summary>
    /// With no $collation argument the default collation from the context applies
    /// (F&amp;O 3.1 §5.3.5 rule 2).
    /// </summary>
    [TestMethod]
    public void TestCollationDefaultFromContext()
    {
        Run(Env().StaticSetup(x => x.SetDefaultCollation(Uca + "?strength=primary")), Ok("contains(\"ABC\", \"b\")", "true"), Ok("starts-with(\"ABC\", \"ab\")", "true"), Ok("ends-with(\"ABC\", \"bc\")", "true"), Ok("substring-before(\"ABC\", \"b\")", "A"), Ok("substring-after(\"ABC\", \"b\")", "C"), Ok("count(distinct-values((\"a\", \"A\")))", "1"), Ok("count(index-of((\"a\", \"A\"), \"a\"))", "2"), Ok("deep-equal(\"a\", \"A\")", "true"), Ok("max((\"b\", \"A\")) = \"b\"", "true"), Ok("compare(\"a\", \"A\")", "0"));
    }

    /// <summary>
    /// fn:collation-key: collation-key($A, $C) eq collation-key($B, $C) iff
    /// compare($A, $B, $C) eq 0, and lt iff compare is -1. Checked pairwise over a
    /// set of strings under several collations.
    /// </summary>
    [TestMethod]
    public void TestCollationKeyMirrorsCompare()
    {
        string[] words = { "a", "A", "b", "B", "\u00E4", "\u00C4", "ab", "Ab", "chap2", "chap12", "data-base", "database", "" };
        string[] colls = { "",
            Cp,
            Html,
            Uca,
            Uca + "?strength=primary",
            Uca + "?strength=secondary",
            Uca + "?lang=sv",
            Uca + "?numeric=yes",
            Uca + "?caseFirst=upper",
            Uca + "?lang=de;strength=1" };
        List<string> errors = new();
        foreach (var coll in colls)
        {
            var collArg = coll.Length == 0 ? "" : ", '" + coll + "'";
            foreach (var a in words)
                foreach (var b in words)
                {
                    var expr = "let $ka := collation-key('" +
                        a +
                        "'" +
                        collArg +
                        "), $kb := collation-key('" +
                        b +
                        "'" +
                        collArg +
                        "), $c := compare('" +
                        a +
                        "', '" +
                        b +
                        "'" +
                        collArg +
                        ") return ($ka eq $kb) = ($c eq 0) and ($ka lt $kb) = ($c eq -1)";
                    try
                    {
                        if (!"true".Equals(SpecTestHelper.Str(SpecTestHelper.EvalExpr(expr))))
                            errors.Add("collation '" + coll + "': collation-key order of '" + a + "' vs '" + b + "' disagrees with compare");
                    }
                    catch (XPathException ex)
                    {
                        errors.Add("collation '" + coll + "', '" + a + "' vs '" + b + "': " + ex.Message);
                    }
                }
        }
        if (errors.Count != 0)
            Assert.Fail(errors.Count + " pairs failed:\n  " + string.Join("\n  ", errors));
        Run(// The REC examples, $C := UCA?strength=primary.
            Ok("let $C := 'http://www.w3.org/2013/collation/UCA?strength=primary' return map:merge((map{collation-key(\"A\", $C):1}, map{collation-key(\"a\", $C):2}), map{\"duplicates\":\"use-last\"})(collation-key(\"A\", $C))", "2"), Ok("let $C := 'http://www.w3.org/2013/collation/UCA?strength=primary' return let $M := map{collation-key(\"A\", $C):1, collation-key(\"B\", $C):2} return $M(collation-key(\"a\", $C))", "1"), Ok("collation-key(\"abc\") instance of xs:base64Binary", "true"), Err("collation-key(\"a\", \"http://example.com/no-such-collation\")", "FOCH0002"), Err("collation-key(\"a\", \"" + Uca + "?fallback=no;foo=bar\")", "FOCH0002"));
    }
}
