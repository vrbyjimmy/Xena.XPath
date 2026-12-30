// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using static Xena.XPath.Tests.Spec.FnCoreTestHelper;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/functions_core_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FunctionsCoreSpecTest
{
    /// <summary>
    /// Covers the F&amp;O 3.1 §5.4/§5.5 string functions with
    /// the REC's own examples.
    /// </summary>
    [TestMethod]
    public void CoreStringFunctions()
    {
        CoreRun(
            // §5.4.1 fn:concat
            Ok("concat('un', 'grateful')", "ungrateful"), Ok("concat('Thy ', (), 'old ', \"groans\", \"\", ' ring', ' yet', ' in', ' my', ' ancient',' ears.')", "Thy old groans ring yet in my ancient ears."), Ok("concat('Ciao!',())", "Ciao!"), Ok("concat(01, 02, 03, 04, true())", "1234true"), Ok("concat(10, '/', 3)", "10/3"),
            // Each argument is xs:anyAtomicType?: an array atomizes to its members.
            Ok("concat(['a'], 'b')", "ab"), Ok("concat([], 'b')", "b"), Err("concat(('a', 'b'), 'c')", "XPTY0004"), Err("concat(['a', 'b'], 'c')", "XPTY0004"), Err("concat(map{}, 'c')", "FOTY0013"), Err("concat(abs#1, 'c')", "FOTY0013"),
            // §5.4.3 fn:substring
            Ok("substring(\"motor car\", 6)", " car"), Ok("substring(\"metadata\", 4, 3)", "ada"), Ok("substring(\"12345\", 1.5, 2.6)", "234"), Ok("substring(\"12345\", 0, 3)", "12"), Ok("substring(\"12345\", 5, -3)", ""), Ok("substring(\"12345\", -3, 5)", "1"), Ok("substring(\"12345\", 0 div 0E0, 3)", ""), Ok("substring(\"12345\", 1, 0 div 0E0)", ""), Ok("substring((), 1, 3)", ""), Ok("substring(\"12345\", -42, 1 div 0E0)", "12345"), Ok("substring(\"12345\", -1 div 0E0, 1 div 0E0)", ""),
            // §5.4.4 fn:string-length
            Ok("string-length(\"Harp not on that string, madam; that is past.\")", "45"), Ok("string-length(())", "0"), Err("string-length((\"a\", \"b\"))", "XPTY0004"), Err("string-length(xs:date('2020-01-01'))", "XPTY0004"), Ok("string-length(xs:untypedAtomic('abc'))", "3"),
            // §5.4.5 fn:normalize-space
            Ok("normalize-space(\" The    wealthy curled darlings   of   our   nation. \")", "The wealthy curled darlings of our nation."), Ok("normalize-space(())", ""), Err("normalize-space(12)", "XPTY0004"),
            // §5.4.8 fn:translate
            Ok("translate(\"bar\",\"abc\",\"ABC\")", "BAr"), Ok("translate(\"--aaa--\",\"abc-\",\"ABC\")", "AAA"), Ok("translate(\"abcdabc\", \"abc\", \"AB\")", "ABdAB"), Ok("translate((), \"a\", \"b\")", ""),
            // The first occurrence of a repeated map character is the one used.
            Ok("translate(\"aa\", \"aa\", \"xy\")", "xx"),
            // A long map string (the indexed path) obeys the same rules.
            Ok("translate(\"zebra!\", \"abcdefghijklmnopqrstuvwxyzabcdefghijklmnop\", \"ABCDEFGHIJKLMNOPQRSTUVWXYZ\")", "ZEBRA!"), Ok("translate(\"zebra\", \"abcdefghijklmnopqrstuvwxyzABCDEFGH\", \"\")", ""), Err("translate(\"a\", (), \"b\")", "XPTY0004"), Err("translate(\"a\", \"a\", ())", "XPTY0004"), Err("translate(1, \"a\", \"b\")", "XPTY0004"),
            // §5.4.7 fn:upper-case / §5.4.6 fn:lower-case (incl. one-to-many
            // unconditional SpecialCasing mappings).
            Ok("upper-case(\"abCd0\")", "ABCD0"), Ok("lower-case(\"ABc!D\")", "abc!d"), Ok("upper-case(\"ß\")", "SS"), Ok("string-to-codepoints(lower-case(\"İ\"))", "105|775"), Ok("upper-case(())", ""), Err("upper-case(12)", "XPTY0004"), Err("lower-case(12)", "XPTY0004"),
            // §5.5.1-§5.5.5 contains / starts-with / ends-with / substring-*.
            Ok("contains(\"tattoo\", \"t\")", "true"), Ok("contains(\"tattoo\", \"ttt\")", "false"), Ok("contains(\"\", ())", "true"), Ok("starts-with(\"tattoo\", \"tat\")", "true"), Ok("starts-with(\"tattoo\", \"att\")", "false"), Ok("starts-with((), ())", "true"), Ok("ends-with(\"tattoo\", \"tattoo\")", "true"), Ok("ends-with(\"tattoo\", \"atto\")", "false"), Ok("ends-with((), ())", "true"), Ok("substring-before(\"tattoo\", \"attoo\")", "t"), Ok("substring-before(\"tattoo\", \"tatto\")", ""), Ok("substring-before((), ())", ""), Ok("substring-before(\"abc\", \"x\")", ""), Ok("substring-after(\"tattoo\", \"tat\")", "too"), Ok("substring-after(\"tattoo\", \"tattoo\")", ""), Ok("substring-after((), ())", ""), Ok("substring-after(\"abc\", \"x\")", ""),
            // The codepoint collation named explicitly.
            Ok("contains(\"abc\", \"b\", \"http://www.w3.org/2005/xpath-functions/collation/codepoint\")", "true"),
            // §5.3.5 HTML ASCII case-insensitive collation.
            Ok("contains(\"abc\", \"B\", \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\")", "true"), Ok("starts-with(\"Abc\", \"aB\", \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\")", "true"), Ok("ends-with(\"abC\", \"Bc\", \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\")", "true"), Ok("substring-before(\"xxABcyy\", \"abc\", \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\")", "xx"), Ok("substring-after(\"xxABcyy\", \"abc\", \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\")", "yy"),
            // Unsupported collation: FOCH0002.
            Err("contains(\"abc\", \"b\", \"http://example.com/no-such-collation\")", "FOCH0002"), Err("starts-with(\"abc\", \"b\", \"http://example.com/no-such-collation\")", "FOCH0002"), Err("ends-with(\"abc\", \"b\", \"http://example.com/no-such-collation\")", "FOCH0002"), Err("substring-before(\"abc\", \"b\", \"http://example.com/no-such-collation\")", "FOCH0002"), Err("substring-after(\"abc\", \"b\", \"http://example.com/no-such-collation\")", "FOCH0002"),
            // xs:string? operands: a number is a type error.
            Err("contains(\"ee\", 12)", "XPTY0004"), Err("starts-with(12, \"1\")", "XPTY0004"), Err("ends-with(\"12\", 2)", "XPTY0004"), Err("substring-before('Michael Kay', 2)", "XPTY0004"), Err("substring-after(1, 'a')", "XPTY0004"), Err("contains((\"a\", \"b\"), \"a\")", "XPTY0004"),
            // §5.4.2 fn:string-join
            Ok("string-join(('Now', 'is', 'the', 'time', '...'), ' ')", "Now is the time ..."), Ok("string-join(1 to 9)", "123456789"), Ok("string-join((), 'separator')", ""), Err("string-join(('a', 'b'), ())", "XPTY0004"), Err("string-join(('a', 'b'), 1)", "XPTY0004"),
            // §2.3 fn:string
            Ok("string(23)", "23"), Ok("string(false())", "false"), Ok("string(\"Paris\")", "Paris"), Ok("string(())", ""), Err("string((1, 2))", "XPTY0004"), Err("string(map{})", "FOTY0014"), Err("string([1])", "FOTY0014"), Err("string(abs#1)", "FOTY0014")
);
    }

    /// <summary>
    /// Covers the zero-argument forms that default to
    /// the context item (F&amp;O 3.1 §5.4.4, §5.4.5, §2.3, §4.5.1).
    /// </summary>
    [TestMethod]
    public void CoreStringContextForms()
    {
        var doc = "<r>  hello   world  </r>";
        CoreRun(doc, Ok("/r/string-length()", "17"), Ok("/r/normalize-space()", "hello world"), Ok("/r/string()", "  hello   world  "), Ok("(1, 22)!string-length()", "1|2"), Ok("(xs:date('2020-01-01'))!normalize-space()", "2020-01-01"), Ok("(1, 2)!string()", "1|2"),
            // fn:number
            Ok("number('12')", "12"), Ok("number('abc')", "NaN"), Ok("number(())", "NaN"), Ok("number(true())", "1"), Ok("number(xs:date('2020-01-01'))", "NaN"), Ok("number(' 1e2 ') instance of xs:double", "true"), Err("number((1, 2))", "XPTY0004"), Ok("('7', '8')!number()", "7|8")
);
        // With no focus at all the context-defaulting forms are XPDY0002.
        CoreRun(Env().NoContext(), Err("string-length()", "XPDY0002"), Err("normalize-space()", "XPDY0002"), Err("number()", "XPDY0002"), Err("string()", "XPDY0002"), Err("local-name()", "XPDY0002"), Err("name()", "XPDY0002"), Err("namespace-uri()", "XPDY0002"), Err("root()", "XPDY0002"), Err("lang('en')", "XPDY0002"), Err("id('a')", "XPDY0002"), Err("idref('a')", "XPDY0002"), Err("position()", "XPDY0002"), Err("last()", "XPDY0002")
);
    }

    /// <summary>
    /// Covers fn:name, fn:local-name, fn:namespace-uri
    /// and fn:root (F&amp;O 3.1 §2.1, §14.1-§14.3, §14.9).
    /// </summary>
    [TestMethod]
    public void CoreNodeNameFunctions()
    {
        var doc = "<p:a xmlns:p=\"urn:x\"><b c=\"1\"/></p:a>";
        CoreRun(doc, Ok("name(/*)", "p:a"), Ok("local-name(/*)", "a"), Ok("namespace-uri(/*)", "urn:x"), Ok("namespace-uri(/*) instance of xs:anyURI", "true"), Ok("/*/*/name()", "b"), Ok("/*/*/local-name()", "b"), Ok("/*/*/namespace-uri()", ""), Ok("name(//@c)", "c"), Ok("name(/)", ""), Ok("name(())", ""), Ok("local-name(())", ""), Ok("namespace-uri(())", ""), Err("name(1)", "XPTY0004"), Err("local-name('a')", "XPTY0004"), Err("namespace-uri(1)", "XPTY0004"), Err("(1)!name()", "XPTY0004"), Err("(1)!local-name()", "XPTY0004"), Ok("root(//b) is /", "true"), Ok("//@c/root() is /", "true"), Ok("count(root(()))", "0"), Err("root(1)", "XPTY0004"), Err("(1)!root()", "XPTY0004")
);
    }

    /// <summary>Covers fn:lang with the F&amp;O 3.1 §14.5.? examples.</summary>
    [TestMethod]
    public void CoreLang()
    {
        string[][] cases = [
            [ "<para xml:lang=\"en\"/>", "/para/lang(\"en\")", "true" ],
            [ "<div xml:lang=\"en\"><para>And now, and forever!</para></div>", "/div/para/lang(\"en\")", "true" ],
            [ "<para xml:lang=\"EN\"/>", "/para/lang(\"en\")", "true" ],
            [ "<para xml:lang=\"en-us\"/>", "/para/lang(\"en\")", "true" ],
            [ "<para xml:lang=\"EN\"/>", "/para/lang(\"fr\")", "false" ],
            [ "<para xml:lang=\"english\"/>", "/para/lang(\"en\")", "false" ],
            [ "<para/>", "/para/lang(\"en\")", "false" ],
            [ "<div xml:lang=\"de\"><p xml:lang=\"en\"/></div>", "lang(\"de\", //p)", "false" ],
            [ "<div xml:lang=\"de\"><p xml:lang=\"en\"/></div>", "lang(\"EN\", //p)", "true" ],
            [ "<div xml:lang=\"de\"><p a=\"1\"/></div>", "lang(\"de\", //@a)", "true" ],
            [ "<div xml:lang=\"de\"/>", "(/div)!lang(\"de\")", "true" ],
        ];
        foreach (var @case in cases)
            Run(@case[0], Ok(@case[1], @case[2]));
        CoreRun(Err("lang(\"en\", 1)", "XPTY0004"), Err("(1)!lang(\"en\")", "XPTY0004")
);
    }

    /// <summary>
    /// Covers fn:id, fn:element-with-id and fn:idref (F&amp;O
    /// 3.1 §14.5.1-§14.5.3) on a document whose ID/IDREF(S) attributes are typed by
    /// its DTD (the attribute is deliberately not called "id").
    /// </summary>
    [TestMethod]
    public void CoreIDFunctions()
    {
        var doc = "<!DOCTYPE r [\n" +
            "<!ATTLIST e k ID #IMPLIED ref IDREF #IMPLIED refs IDREFS #IMPLIED>\n" +
            "]>\n" +
            "<r><e k=\"a\" n=\"1\"/><e k=\"b\" n=\"2\" ref=\"a\"/><e k=\"c\" n=\"3\" refs=\"a  b\"/><f xml:id=\"x\" n=\"4\"/></r>";
        CoreRun(doc, Ok("id('a')/@n/string()", "1"), Ok("id('c a')/@n/string()", "1|3"), Ok("id(('b', 'c', 'b'))/@n/string()", "2|3"), Ok("id('zz')", "()"), Ok("id(())", "()"),
            // xml:id is an ID attribute (xml:id Recommendation).
            Ok("id('x')/@n/string()", "4"), Ok("id('a', /r/e[3])/@n/string()", "1"), Ok("/r/e[2]/id('c')/@n/string()", "3"), Ok("element-with-id('b')/@n/string()", "2"), Ok("element-with-id('x a')/@n/string()", "1|4"),
            // fn:idref returns the IDREF(S) attribute nodes referring to the value.
            Ok("idref('a')/name()", "ref|refs"), Ok("idref('b')/../@n/string()", "3"), Ok("idref('c')", "()"),
            // An idref candidate is not tokenized: 'a b' is not a valid IDREF.
            Ok("idref('a b')", "()"), Ok("idref(('b', 'zz'), /r)/name()", "refs"), Err("id('a', 1)", "XPTY0004"), Err("idref('a', 'x')", "XPTY0004"), Err("(1)!id('a')", "XPTY0004"), Err("(1)!idref('a')", "XPTY0004")
);
    }

    /// <summary>Covers fn:tokenize (F&amp;O 3.1 §5.6.5) with the REC examples.</summary>
    [TestMethod]
    public void CoreTokenize()
    {
        CoreRun(Ok("tokenize(\" red green blue \")", "red|green|blue"), Ok("tokenize(\"The cat sat on the mat\", \"\\s+\")", "The|cat|sat|on|the|mat"), Ok("tokenize(\" red green blue \", \"\\s+\")", "|red|green|blue|"), Ok("tokenize(\"1, 15, 24, 50\", \",\\s*\")", "1|15|24|50"), Ok("tokenize(\"1,15,,24,50,\", \",\")", "1|15||24|50|"), Ok("tokenize(\"Some unparsed <br> HTML <BR> text\", \"\\s*<br>\\s*\", \"i\")", "Some unparsed|HTML|text"), Ok("tokenize(\"abracadabra\", \"(ab)|(a)\")", "|r|c|d|r|"), Ok("tokenize(\"12.3.5.6\", \".\", \"q\")", "12|3|5|6"), Ok("tokenize(\"\", \"a\")", "()"), Err("tokenize(\"abba\", \".?\")", "FORX0003"), Err("tokenize(\"abc\", \"b\", \"k\")", "FORX0001"), Err("tokenize(\"abc\", \"(\")", "FORX0002"), Err("tokenize(\"abc\", \"b\", ())", "XPTY0004")
);
    }

    /// <summary>
    /// Covers fn:matches and the regular-expression syntax and
    /// flags (F&amp;O 3.1 §5.6.1, §5.6.2, §5.6.3).
    /// </summary>
    [TestMethod]
    public void CoreMatches()
    {
        var poem = "let $poem := 'Kaum hat dies der Hahn gesehen,\nFängt er auch schon an zu krähen:\nKikeriki! Kikikerikih!!\nTak, tak, tak! - da kommt er schon.' return ";
        CoreRun(Ok("matches(\"abracadabra\", \"bra\")", "true"), Ok("matches(\"abracadabra\", \"^a.*a$\")", "true"), Ok("matches(\"abracadabra\", \"^bra\")", "false"), Ok(poem + "matches($poem, \"Kaum.*krähen\")", "false"), Ok(poem + "matches($poem, \"Kaum.*krähen\", \"s\")", "true"), Ok(poem + "matches($poem, \"^Kaum.*gesehen,$\", \"m\")", "true"), Ok(poem + "matches($poem, \"^Kaum.*gesehen,$\")", "false"), Ok(poem + "matches($poem, \"kiki\", \"i\")", "true"),
            // 'x' flag examples (§5.6.2).
            Ok("matches(\"helloworld\", \"hello world\", \"x\")", "true"), Ok("matches(\"helloworld\", \"hello[ ]world\", \"x\")", "false"), Ok("matches(\"hello world\", \"hello\\ sworld\", \"x\")", "true"), Ok("matches(\"hello world\", \"hello world\", \"x\")", "false"),
            // 'q' flag examples (§5.6.2).
            Ok("matches(\"abcd\", \".*\", \"q\")", "false"), Ok("matches(\"Mr. B. Obama\", \"B. OBAMA\", \"iq\")", "true"),
            // 'm': neither anchor matches at the position after a final newline.
            Ok("matches(codepoints-to-string((97, 10, 98, 10)), \"^$\", \"m\")", "false"), Ok("matches(codepoints-to-string((97, 10, 10, 98)), \"^$\", \"m\")", "true"),
            // '.' matches neither #xA nor #xD outside dot-all mode.
            Ok("matches(codepoints-to-string(13), \"^.$\")", "false"), Ok("matches(codepoints-to-string(10), \"^.$\")", "false"), Ok("matches(codepoints-to-string(13), \"^.$\", \"s\")", "true"),
            // Back-references (§5.6.1).
            Ok("matches(\"abab\", \"^(ab)\\1$\")", "true"), Ok("matches(\"abac\", \"^(ab)\\1$\")", "false"), Ok("matches(\"ABab\", \"^(ab)\\1$\", \"i\")", "true"),
            // Multi-character escapes \i \I \c \C (XSD Part 2 App. F).
            Ok("matches(\"a1\", \"^\\i\\c*$\")", "true"), Ok("matches(\"1a\", \"^\\i\")", "false"), Ok("matches(\"1\", \"^\\I$\")", "true"), Ok("matches(\" \", \"^\\C$\")", "true"), Ok("matches(\"-\", \"^\\C$\")", "false"), Ok("matches(\"1\", \"^[\\i]$\")", "false"), Ok("matches(\"_\", \"^[\\i]$\")", "true"), Ok("matches(\"1\", \"^[\\I]$\")", "true"), Ok("matches(\" \", \"^[\\C]$\")", "true"), Ok("matches(\".\", \"^[\\c]$\")", "true"),
            // \d is \p{Nd}; \w excludes punctuation, separators and other.
            Ok("matches(\"" + "٣" + "\", \"^\\d$\")", "true"), Ok("matches(\"a\", \"^\\D$\")", "true"), Ok("matches(\"" + "٣" + "\", \"^[\\d]$\")", "true"), Ok("matches(\"a\", \"^[\\D]$\")", "true"), Ok("matches(\"5\", \"^[\\D]$\")", "false"), Ok("matches(\"a\", \"^\\w$\")", "true"), Ok("matches(\"_\", \"^\\w$\")", "false"), Ok("matches(\"_\", \"^\\W$\")", "true"), Ok("matches(\"+\", \"^[\\w]$\")", "true"), Ok("matches(\"_\", \"^[\\w]$\")", "false"), Ok("matches(\"_\", \"^[\\W]$\")", "true"), Ok("matches(\" \", \"^\\s$\")", "true"), Ok("matches(\"" + "\u00A0" + "\", \"^\\s$\")", "false"), Ok("matches(\"x\", \"^\\S$\")", "true"), Ok("matches(\" \", \"^[\\s]$\")", "true"), Ok("matches(\"x\", \"^[\\S]$\")", "true"), Ok("matches(\" \", \"^[\\S]$\")", "false"),
            // Block escapes (XSD Part 2 App. F.1.1).
            Ok("matches(\"a\", \"^\\p{IsBasicLatin}$\")", "true"), Ok("matches(\"é\", \"^\\p{IsBasicLatin}$\")", "false"), Ok("matches(\"é\", \"^\\P{IsBasicLatin}$\")", "true"), Ok("matches(\"é\", \"^[\\P{IsBasicLatin}]$\")", "true"), Ok("matches(\"a\", \"^[\\P{IsBasicLatin}]$\")", "false"), Ok("matches(\"é\", \"^[\\p{IsLatin-1Supplement}]$\")", "true"), Err("matches(\"a\", \"\\p{IsNoSuchBlock}\")", "FORX0002"), Err("matches(\"a\", \"[\\P{IsNoSuchBlock}]\")", "FORX0002"), Err("matches(\"a\", \"\\p{L\")", "FORX0002"),
            // Category escapes; C includes the unassigned code points.
            Ok("matches(\"A\", \"^\\p{Lu}$\")", "true"), Ok("matches(\"a\", \"^\\P{Lu}$\")", "true"), Ok("matches(\"a\", \"^\\P{C}$\")", "true"), Ok("matches(\"a\", \"^\\p{Cn}$\")", "false"),
            // The 'i' flag does not change what a category escape matches.
            Ok("matches(\"a\", \"\\p{Lu}\", \"i\")", "false"), Ok("matches(\"A\", \"\\p{Lu}\", \"i\")", "true"),
            // Quantifiers above RE2's own limit.
            Ok("matches(string-join((1 to 1500)!'a'), \"^a{1500}$\")", "true"), Ok("matches(string-join((1 to 1499)!'a'), \"^a{1500}$\")", "false"), Ok("matches(\"aaa\", \"a{2147483647}\")", "false"), Ok("matches(\"aaa\", \"a{2147483647,}\")", "false"), Ok("matches(\"aaa\", \"a{2147483647,2147483648}\")", "false"), Ok("matches(\"aaa\", \"^a{2,3}$\")", "true"), Ok("matches(\"a{\", \"a\\{\")", "true"), Ok("matches(\"{\", \"[{]\")", "true"),
            // Grammar errors (FORX0002).
            Err("matches(\"a\", \"(\")", "FORX0002"), Err("matches(\"a\", \"a{\")", "FORX0002"), Err("matches(\"a\", \"a{,2}\")", "FORX0002"), Err("matches(\"a\", \"a}\")", "FORX0002"), Err("matches(\"a\", \"(?i)a\")", "FORX0002"), Err("matches(\"a\", \"(?=a)\")", "FORX0002"), Ok("matches(\"a\", \"(?:a)\")", "true"), Err("matches(\"a\", \"\\b\")", "FORX0002"), Err("matches(\"a\", \"\\0\")", "FORX0002"), Err("matches(\"a\", \"(a)[\\1]\")", "FORX0002"),
            // Flags (§5.6.2): an unknown flag is FORX0001.
            Err("matches(\"a\", \"a\", \"z\")", "FORX0001"), Err("matches(\"a\", \"a\", ())", "XPTY0004"), Err("matches(\"a\", \"a\", 1)", "XPTY0004"), Err("matches(\"a\", ())", "XPTY0004"), Ok("matches((), \"a\")", "false"), Ok("matches((), \"^$\")", "true")
);
    }

    /// <summary>
    /// Covers fn:replace (F&amp;O 3.1 §5.6.4) with the REC examples
    /// and the $N rules.
    /// </summary>
    [TestMethod]
    public void CoreReplace()
    {
        CoreRun(Ok("replace(\"abracadabra\", \"bra\", \"*\")", "a*cada*"), Ok("replace(\"abracadabra\", \"a.*a\", \"*\")", "*"), Ok("replace(\"abracadabra\", \"a.*?a\", \"*\")", "*c*bra"), Ok("replace(\"abracadabra\", \"a\", \"\")", "brcdbr"), Ok("replace(\"abracadabra\", \"a(.)\", \"a$1$1\")", "abbraccaddabbra"), Err("replace(\"abracadabra\", \".*?\", \"$1\")", "FORX0003"), Ok("replace(\"AAAA\", \"A+\", \"b\")", "b"), Ok("replace(\"AAAA\", \"A+?\", \"b\")", "bbbb"), Ok("replace(\"darted\", \"^(.*?)d(.*)$\", \"$1c$2\")", "carted"), Ok("replace(\"abcd\", \"(ab)|(a)\", \"[1=$1][2=$2]\")", "[1=ab][2=]cd"),
            // $0 is the whole match; S < N <= 9 gives ""; N > 9 and > S drops the
            // last digit as a literal.
            Ok("replace(\"abc\", \"b\", \"[$0]\")", "a[b]c"), Ok("replace(\"abc\", \"(b)\", \"[$2]\")", "a[]c"), Ok("replace(\"abc\", \"(b)\", \"[$12]\")", "a[b2]c"),
            // \$ and \\ are literal.
            Ok("replace(\"abc\", \"b\", \"\\$\")", "a$c"), Ok("replace(\"abc\", \"b\", \"\\\\\")", "a\\c"), Err("replace(\"abc\", \"b\", \"$\")", "FORX0004"), Err("replace(\"abc\", \"b\", \"\\x\")", "FORX0004"), Err("replace(\"abc\", \"b\", \"x\\\")", "FORX0004"),
            // 'q' flag examples (§5.6.2).
            Ok("replace(\"a\\b\\c\", \"\\\", \"\\\\\", \"q\")", "a\\\\b\\\\c"), Ok("replace(\"a/b/c\", \"/\", \"$\", \"q\")", "a$b$c"), Ok("replace(\"A.b.a.\", \"a.\", \"$x\", \"iq\")", "$xb.$x"), Err("replace(\"abc\", \"\", \"x\", \"q\")", "FORX0003"), Ok("replace(\"abc\", \"B\", \"x\", \"i\")", "axc"), Err("replace(\"abc\", \"b\", \"x\", \"z\")", "FORX0001"), Err("replace(\"abc\", \"(\", \"x\")", "FORX0002"), Err("replace(\"abc\", (), \"x\")", "XPTY0004"), Err("replace(\"abc\", \"b\", ())", "XPTY0004"), Ok("replace((), \"b\", \"x\")", "")
);
    }

    /// <summary>
    /// Covers the xs: constructor functions dispatched from
    /// functions.go (XPath 3.1 §3.1.5.2 / F&amp;O 3.1 §18, §19), including the three
    /// built-in list types.
    /// </summary>
    [TestMethod]
    public void CoreConstructors()
    {
        CoreRun(Ok("xs:integer('5') + 1", "6"), Ok("xs:integer(())", "()"), Err("xs:integer((1, 2))", "XPTY0004"), Ok("xs:double('INF') eq 1 div 0e0", "true"), Ok("xs:float('-INF') lt 0", "true"), Ok("xs:double(())", "()"), Err("xs:double('abc')", "FORG0001"), Ok("xs:gYear('2020') instance of xs:gYear", "true"), Ok("string(xs:gYearMonth('2020-02'))", "2020-02"), Ok("xs:anyURI('http://example.com/a') instance of xs:anyURI", "true"), Ok("xs:anyURI(())", "()"),
            // xs:QName: a prefix is resolved in the static context.
            Ok("namespace-uri-from-QName(xs:QName('xs:integer'))", "http://www.w3.org/2001/XMLSchema"), Ok("local-name-from-QName(xs:QName(' local '))", "local"), Ok("xs:QName(xs:QName('xs:integer')) eq xs:QName('xs:integer')", "true"), Ok("xs:QName(())", "()"), Err("xs:QName('undeclared:a')", "FONS0004"), Err("xs:QName(('a', 'b'))", "XPTY0004"),
            // List types: whitespace-separated tokens, each of the item type.
            Ok("count(xs:NMTOKENS(' a b  c '))", "3"), Ok("xs:NMTOKENS(' a b ')", "a|b"), Ok("xs:NMTOKENS(' a b ')[1] instance of xs:NMTOKEN", "true"), Ok("xs:IDREFS('x y')[2] instance of xs:IDREF", "true"), Ok("xs:ENTITIES('e1')[1] instance of xs:ENTITY", "true"), Ok("xs:NMTOKENS(())", "()"), Err("xs:NMTOKENS('')", "FORG0001"), Err("xs:NMTOKENS('  ')", "FORG0001"), Err("xs:IDREFS('1a')", "FORG0001"), Err("xs:NMTOKENS(('a', 'b'))", "XPTY0004")
);
    }

    /// <summary>
    /// Covers how a call is resolved: any prefix bound to a
    /// standard function namespace (XPath 3.1 §3.1.5: a function is identified by
    /// its expanded QName), partial application (§3.1.5.1), and the unknown-
    /// function and fn-prefix errors (XPST0017, XPST0081).
    /// </summary>
    [TestMethod]
    public void CoreDispatch()
    {
        CoreRun(Env().Ns("xfn", "http://www.w3.org/2005/xpath-functions")
                                      .Ns("m", "http://www.w3.org/2005/xpath-functions/math")
                                      .Ns("mp", "http://www.w3.org/2005/xpath-functions/map")
                                      .Ns("ar", "http://www.w3.org/2005/xpath-functions/array")
                                      .Ns("xsd", "http://www.w3.org/2001/XMLSchema"), Ok("xfn:concat('a', 'b')", "ab"), Ok("xsd:integer('5') + 1", "6"), Ok("m:sqrt(16)", "4"), Ok("mp:size(map{1: 2})", "1"), Ok("ar:size([1, 2])", "2"), Ok("let $f := substring(?, 2) return $f('abc')", "bc"), Ok("concat('a', ?, ?)('b', 'c')", "abc"), Err("let $f := substring((1 div 0) idiv 1, ?) return 1", "FOAR0001")
);
        // A host that predeclares no fn prefix leaves a lexical fn: unbound.
        CoreRun(Env().StaticSetup(x => x.RemoveAllNamespacesExceptXml()), Err("fn:concat('a', 'b')", "XPST0081"), Ok("concat('a', 'b')", "ab")
);
    }

    /// <summary>
    /// The two category cases of .coreMatches() on codepoint 1: under XML
    /// 1.0 (the default here) <c>codepoints-to-string(1)</c> is FOCH0001
    /// (F&amp;O 3.1 §5.2.1), so they run with XML 1.1 characters, where #x1 is
    /// permitted.
    /// </summary>
    [TestMethod]
    public void CoreMatchesCategoryC()
    {
        CoreRun(Env().StaticSetup(sc => sc.SetXmlVersion(XmlVersion.V11)), Ok("matches(codepoints-to-string(1), \"^\\p{C}$\")", "true"), Ok("matches(codepoints-to-string(1), \"^[\\p{C}]$\")", "true")
);
    }
}
