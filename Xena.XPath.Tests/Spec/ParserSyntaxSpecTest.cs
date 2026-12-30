// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Specification tests of the XPath grammar and lexer, ported from go-xslt's
/// <c>parser_syntax_test.go</c>.
/// </summary>
[TestClass]
public sealed class ParserSyntaxSpecTest
{
    /// <summary>A small source document shared by the expression tables.</summary>
    internal const string PeDoc = "<r xmlns:p=\"urn:p\"><a x=\"1\">one</a><a>two</a><p:b/><?t data?><!--c--></r>";

    /// <summary>Assert that compiling an expression fails.</summary>
    private static void AssertStaticError(string expr, string? code, Action<StaticContext>? setup)
    {
        var sc = new StaticContext();
        if (setup != null)
            setup(sc);
        try
        {
            XPathCompiler.Compile(expr, sc);
            Assert.Fail("Compiling '" + expr + "' succeeded, want " + (code != null ? code : "a static error"));
        }
        catch (XPathException ex)
        {
            if (code != null)
                Assert.AreEqual(code, ex.Code, "Compiling '" + expr + "': " + ex.Message);
        }
    }

    /// <summary>
    /// TestPeGrammarErrors: each input violates the XPath 3.1 grammar (Appendix A.1), so Parse must
    /// reject it. Hosts report a parse error without a code as XPST0003, so only the failure itself is
    /// asserted here.
    /// </summary>
    [TestMethod]
    public void PeGrammarErrors()
    {
        string[] bad = {
                                                          // for / let / quantified (§3.12, §3.13)
                                                          "for $x in (1, 2)",
                                                              "for $x (1) return 1",
                                                              "for $ in 1 return 1",
                                                              "for $x in return 1",
                                                              "for $x in 1 return",
                                                              "let $x = 1 return $x",
                                                              "let $x := 1",
                                                              "let $x := return 1",
                                                              "let $x := 1 return",
                                                              "some $x in (1, 2)",
                                                              "some $x in satisfies 1",
                                                              "every $x in 1 satisfies",
                                                          // if (§3.15)
                                                          "if 1 then 2 else 3",
                                                              "if (1 then 2 else 3",
                                                              "if () then 1 else 2",
                                                              "if (1) 2 else 3",
                                                              "if (1) then 2",
                                                              "if (1) then else 3",
                                                              "if (1) then 2 else",
                                                          // binary operators with a missing right operand
                                                          "1 or",
                                                              "1 and",
                                                              "1 =",
                                                              "1 >>",
                                                              "'a' ||",
                                                              "1 to",
                                                              "2 *",
                                                              "2 +",
                                                              "a |",
                                                              "a intersect",
                                                              "a except",
                                                              "1 ! ",
                                                          // type expressions (§3.14)
                                                          "1 instance xs:integer",
                                                              "1 instance of",
                                                              "1 treat xs:integer",
                                                              "1 treat as",
                                                              "1 castable xs:integer",
                                                              "1 castable as",
                                                              "1 cast xs:integer",
                                                              "1 cast as",
                                                          // arrow (§3.16): a specifier and an argument list are required
                                                          "'a' => 2",
                                                              "'a' => upper-case",
                                                              "'a' => $",
                                                              "'a' => (upper-case#1",
                                                              "'a' => ()",
                                                              "'a' => upper-case(",
                                                          // paths and steps
                                                          "/a/",
                                                              "a//",
                                                              "child::",
                                                              "@",
                                                              "a[1",
                                                              "a[",
                                                              "a[]",
                                                              "a/b[1",
                                                              "(1)[",
                                                              "(1)[1",
                                                          // function calls and primaries
                                                          "f(1,",
                                                              "f(1",
                                                              "f(,)",
                                                              "(1",
                                                              "(1, 2",
                                                              "$",
                                                              "$1",
                                                              ")",
                                                              "concat#x",
                                                              "concat#",
                                                          // constructors (§3.11)
                                                          "map{1 2}",
                                                              "map{1:",
                                                              "map{1:2",
                                                              "map{1:2,}",
                                                              "map{",
                                                              "map{:1}",
                                                              "[1,",
                                                              "[1",
                                                              "[,]",
                                                              "array{1",
                                                              "array{",
                                                              "array{,}",
                                                              "function($a $b) {1}",
                                                              "function($a as) {1}",
                                                              "function(a) {1}",
                                                              "function($) {1}",
                                                              "function($a) as {1}",
                                                              "function($a) 1",
                                                              "function($a) {1",
                                                              "function($a {1}",
                                                              "function($a) {,}",
                                                          // kind tests
                                                          "element(",
                                                              "element(a",
                                                              "attribute(a,",
                                                              "1 + #",
                                                              "document-node(",
                                                              "document-node(text())",
                                                              "processing-instruction(",
                                                              "text(1)",
                                                              "schema-element()",
                                                          // lookups (§3.11.3): a key specifier is NCName | IntegerLiteral |
                                                          // ParenthesizedExpr | "*"
                                                          "map{}?'x'",
                                                              "map{}?(1",
                                                              "map{}?",
                                                              "map{}?(,)",
                                                          // lexical errors
                                                          "'abc",
                                                              "\"abc",
                                                              "(: abc",
                                                              "(: (: a :) b",
                                                              "1 (: open", };
        foreach (var src in bad)
            AssertStaticError(src, null, null);
    }

    /// <summary>Covers the parse-time errors whose codes the spec names explicitly.</summary>
    [TestMethod]
    public void PeStaticErrorCodes()
    {
        string[][] cases = [
                                                                    // §3.3.2.1: the axis names are a closed list; anything else is a
                                                                    // grammar error.
                                                                    [ "foo::a", "XPST0003" ],
                                                                    [ "a/bogus::b", "XPST0003" ],
                                                                    // PITest takes an NCName or a string literal (A.1 production
                                                                    // PITest); a QName is not an NCName.
                                                                    [ "processing-instruction(a:b)", "XPST0003" ],
                                                                    // DocumentTest ::= "document-node" "(" (ElementTest |
                                                                    // SchemaElementTest)? ")".
                                                                    [ "document-node(attribute())", "XPST0003" ],
                                                                    // A.2.2 terminal delimitation: a numeric literal must be followed
                                                                    // by a delimiter (xgc: whitespace / delimiting terminal symbols).
                                                                    [ "12abc", "XPST0003" ],
                                                                    [ "1.2.3", "XPST0003" ],
                                                                    [ ".5a", "XPST0003" ],
                                                                    [ "1e5x", "XPST0003" ],
                                                                    // A name must begin with a NameStartChar (A.2.1, XML 1.0 Names).
                                                                    [ "µ", "XPST0003" ],
                                                                    // §3.11.3.1: NCName key / IntegerLiteral key.
                                                                    [ "map{}?a:b", "XPST0003" ],
                                                                    [ "[1]?1.5", "XPST0003" ],
                                                                    [ "[1]?1e0", "XPST0003" ],
                                                                    // §3.1.7: an inline function may not have two parameters with the
                                                                    // same name.
                                                                    [ "function($a, $a) {1}", "XQST0039" ],
                                                                    [ "function($a, $Q{}a) {1}", "XQST0039" ], ];
        foreach (var @case in cases)
            AssertStaticError(@case[0], @case[1], null);
        // A.3 reserved function names may not be used unprefixed in a
        // NamedFunctionRef (xgc: reserved-function-names).
        foreach (var src in new string[] { "node#0", "if#1", "item#0", "switch#1", "map#1" })
            AssertStaticError(src, null, null);
    }

    /// <summary>
    /// TestPeLexer exercises lexical rules of A.2: comments (nested), doubled quote escapes, numeric
    /// literal forms and two-character operators.
    /// </summary>
    [TestMethod]
    public void PeLexer()
    {
        Run(Env(PeDoc).Ns("p", "urn:p"),
                  // A.2.4: comments nest.
                  Ok("1 (: a (: b :) c :) + 1", "2"), Ok("(: lead :) 3", "3"),
                  // §3.1.1: a doubled delimiter inside a literal is one quote.
                  Ok("'it''s'", "it's"), Ok("\"say \"\"hi\"\"\"", "say \"hi\""), Ok("'\"'", "\""),
                  // Numeric literals (§3.1.1): .5 is a decimal, exponent forms are
                  // doubles.
                  Ok(".5 instance of xs:decimal", "true"), Ok(".5 + .25", "0.75"), Ok("1e+2 instance of xs:double", "true"), Ok("1E2 = 100", "true"), Ok("25e-1 = 2.5", "true"), Ok("1.5e1 = 15", "true"),
                  // ':' after a numeric literal is the map entry separator.
                  Ok("map{1:'x'}(1)", "x"),
                  // Two-character operators.
                  Ok("/r/a[2] >> /r/a[1]", "true"), Ok("/r/a[1] >> /r/a[2]", "false"), Ok("/r/a[1] << /r/a[2]", "true"), Ok("2 >= 2", "true"), Ok("1 <= 0", "false"), Ok("1 != 2", "true"), Ok("let $x := 1 return $x", "1"),
                  // A prefix followed by '*' is a wildcard name test, not
                  // multiplication, even after an operand-ending token.
                  Ok("count(/r/*[self::p:* except self::p:c])", "1"), Ok("count(/r/p:*)", "1"), Ok("count(/r/*:b)", "1"),
                  // '*' after an operand is multiplication.
                  Ok("2*3", "6"), Ok("count(/r/*) * 2", "6"));
    }

    /// <summary>Checks expressions that exercise the less common grammar productions and their meaning.</summary>
    [TestMethod]
    public void PeParsedForms()
    {
        Run(Env(PeDoc).Ns("p", "urn:p"),
                  // §3.16 arrow: the specifier may be an EQName, a variable reference
                  // or a parenthesized expression.
                  Ok("'a' => Q{http://www.w3.org/2005/xpath-functions}upper-case()", "A"), Ok("let $f := upper-case#1 return 'a' => $f()", "A"), Ok("'a' => (upper-case#1)()", "A"), Ok("'abc' => substring(2)", "bc"),
                  // A placeholder in the arrow's argument list makes the result a
                  // partial application (§3.1.5.1): E => f(?) is f(E, ?).
                  Ok("('abcd' => substring(?))(3)", "cd"), Ok("(('abcd' => substring(?, ?))(2, 2))", "bc"), Ok("let $f := substring#3 return ('abcd' => $f(?, 1))(2)", "b"), Ok("'a' => concat('b') => concat('c')", "abc"),
                  // §3.3.5: an AttributeTest makes the default axis attribute, a
                  // NamespaceNodeTest makes it namespace.
                  Ok("string(/r/a[1]/attribute())", "1"), Ok("count(/r/a/attribute(x))", "1"), Ok("count(/r/a/attribute(*))", "1"), Ok("count(/r/a/attribute(y))", "0"), Ok("count(/r/namespace-node())", "2"), Ok("string-join(for $n in /r/namespace-node() return name($n), ',') = ('p,xml', 'xml,p')", "true"),
                  // '.' as a step is self::node() and takes predicates.
                  Ok("count(/r/a/.[@x])", "1"), Ok("count(/r/a/.)", "2"),
                  // Kind tests.
                  Ok("count(/r/processing-instruction('t'))", "1"), Ok("count(/r/processing-instruction(t))", "1"), Ok("count(/r/processing-instruction(u))", "0"), Ok("count(/r/processing-instruction())", "1"), Ok("count(/r/comment())", "1"), Ok("count(/r/element(a))", "2"), Ok("count(/r/element(Q{urn:p}b))", "1"), Ok("count(/r/element(p:b))", "1"), Ok("count(/r/element(*))", "3"), Ok("(/) instance of document-node(element(r))", "true"), Ok("(/) instance of document-node(element(a))", "false"), Ok("(/) instance of document-node()", "true"), Ok("/r instance of element(r, xs:untyped?)", "true"),
                  // §3.11.3 lookups.
                  Ok("map{'a': 1} ! ?a", "1"), Ok("string-join(map{'a': 1, 'b': 2}?('a', 'b'), ',')", "1,2"), Ok("count(map{'a': 1}?())", "0"), Ok("sum(map{'a': 1, 'b': 2}?*)", "3"), Ok("[10, 20, 30]?2", "20"), Ok("string-join([10, 20, 30]?(1 to 2), ',')", "10,20"), Ok("string-join([10, 20]?*, ',')", "10,20"), Ok("[[1, 2], [3]]?1?2", "2"), Ok("[1, 2] ! ?2", "2"), Ok("[10, 20]?(xs:untypedAtomic('1'))", "10"),
                  // Braced variable names (§3.1.2: an EQName).
                  Ok("let $Q{urn:v}x := 1 return $Q{urn:v}x + 1", "2"), Ok("let $x := 2 return $Q{}x", "2"), Ok("let $p:x := 3 return $Q{urn:p}x", "3"),
                  // Function literals (§3.1.6).
                  Ok("Q{http://www.w3.org/2005/xpath-functions}upper-case#1('a')", "A"), Ok("fn:upper-case#1('b')", "B"), Ok("Q{http://www.w3.org/2005/xpath-functions}concat('a', 'b')", "ab"),
                  // Inline functions (§3.1.7).
                  Ok("function($a as xs:integer) as xs:integer {$a + 1}(2)", "3"), Ok("count(function() {}())", "0"), Ok("function($a, $b) {$a * $b}(3, 4)", "12"), Ok("function($a as xs:decimal) {$a}(1) instance of xs:integer", "true"), Ok("function($a as xs:double) {$a}(1) instance of xs:double", "true"), Ok("function() as xs:double {1}() instance of xs:double", "true"),
                  // Parenthesized and empty sequences.
                  Ok("count(())", "0"), Ok("((1), (2, 3))[3]", "3"),
                  // Square and curly arrays.
                  Ok("array:size([])", "0"), Ok("array:size([(), (1, 2)])", "2"), Ok("array:size(array{(), (1, 2)})", "2"), Ok("array:size(array{})", "0"), Ok("map:size(map{})", "0"));
    }

    /// <summary>
    /// TestPeParseStaticTypingEntry: ParseStaticTyping accepts an ordinary expression exactly like
    /// Parse.
    /// </summary>
    [TestMethod]
    public void PeParseStaticTypingEntry()
    {
        Run(Env().NoContext().StaticSetup(x => x.SetStaticTyping(true)), Ok("1 + 2", "3"));
        AssertStaticError("1 +", null, x => x.SetStaticTyping(true));
    }
}
