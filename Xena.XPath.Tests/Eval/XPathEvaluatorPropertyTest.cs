// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Property based tests for the optimised evaluation paths of
/// XPathEvaluator (early exit, the name index, step unions,
/// focus-independent predicates, name predicates and loop-invariant calls).
/// Each optimised expression is compared on random documents with an
/// equivalent expression that is written so that the optimisation does not
/// apply: both must raise the same error or return the same items.
/// </summary>
[TestClass]
public sealed class XPathEvaluatorPropertyTest
{
    /// <summary>Relative and absolute paths, with and without predicates</summary>
    private static readonly string[] Paths = { "@x",
        "@*",
        "@p:x",
        "@zz",
        "attribute::node()",
        "b",
        "p:a",
        "text()",
        "comment()",
        "node()",
        "self::a",
        "//a",
        "//b",
        "//p:a",
        "//d:a",
        "//zz",
        "//*",
        "//a/b",
        "//a//c",
        "/*/a",
        "a",
        "*",
        ".//b",
        "//@x",
        "//@p:x",
        "//a/@y",
        "//text()",
        "//comment()",
        "//processing-instruction()",
        "//a[2]",
        "//b[@x]",
        "//*[@y = '1']",
        "(//a)[1]",
        "//a[last()]",
        "//c/..",
        "//a/ancestor::b",
        "descendant::b[1]",
        "//b/following-sibling::a",
        "//a/preceding::c",
        "//node()",
        "child::node()",
        "//b[a]/c",
        "//a[b][2]",
        "//zz/a",
        "(//zz | //a)/b",
                                                                                      // Depth-first existence: child, attribute and self steps after the first
                                                                                      "/*/a/b",
                                                                                          "/*/a/b/@x",
                                                                                          "a/b/c",
                                                                                          "a/b[2]/c",
                                                                                          "a/b[last()]/c",
                                                                                          "*/*[@x]/c",
                                                                                          "//a/b/c",
                                                                                          "//a/b[1]/@y",
                                                                                          "//b/self::*/a[last()]/*",
                                                                                          "a/@x",
                                                                                          "ancestor::*/b/a",
                                                                                      // Depth-first with boolean predicates tested on the visited nodes
                                                                                      "/*/a[@x]/b[c]/@y",
                                                                                          "//a[@y = '1']/*[not(@x)]",
                                                                                          "a[b and @x]/b[2]" };

    /// <summary>Element names as name test and as the QName constructor of the reference</summary>
    private static readonly string[][] ElementNames = [ [ "a", "QName('', 'a')" ],
                                                                                                            [ "b", "QName('', 'b')" ],
                                                                                                            [ "c", "QName('', 'c')" ],
                                                                                                            [ "p:a", "QName('urn:p', 'a')" ],
                                                                                                            [ "p:b", "QName('urn:p', 'b')" ],
                                                                                                            [ "d:a", "QName('urn:d', 'a')" ],
                                                                                                            [ "zz", "QName('', 'zz')" ],
                                                                                                            [ "p:zz", "QName('urn:p', 'zz')" ] ];

    private static readonly string[][] AttributeNames = [ [ "x", "QName('', 'x')" ],
                                                                                                                [ "y", "QName('', 'y')" ],
                                                                                                                [ "p:x", "QName('urn:p', 'x')" ],
                                                                                                                [ "zz", "QName('', 'zz')" ] ];

    /// <summary>The keys of the maps of .testConstantMaps(): strings and integers</summary>
    private static readonly string[] MapKeys = { "'a'", "'b'", "'c'", "1", "2" };

    /// <summary>
    /// The values of the maps of .testConstantMaps(): function references (focus-dependent
    /// ones too) and literals
    /// </summary>
    private static readonly string[] MapValues = { "abs#1", "round#1", "string#1", "name#0", "position#0", "last#0", "1", "'v'" };

    /// <summary>
    /// Pairs of an expression using the name index and a reference without name
    /// tests; <c>{N}</c>/<c>{M}</c> are element name tests,
    /// <c>{QN}</c>/<c>{QM}</c> their QNames, <c>{A}</c> an
    /// attribute name test and <c>{QA}</c> its QName.
    /// </summary>
    private static readonly string[][] NameIndexPairs = [ [ "//{N}", "root(.)/descendant::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ ".//{N}", "descendant::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "descendant::{N}", "descendant::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "{N}", "*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "{N}[2]", "*[node-name(.) eq {QN}][2]" ],
                                                                                                                  [ "//{N}[1]",
                                                                                                                      "root(.)/descendant-or-self::node()/*[node-name(.) eq {QN}][1]" ],
                                                                                                                  [ "//{N}/{M}",
                                                                                                                      "root(.)/descendant::*[node-name(.) eq {QN}]/*[node-name(.) eq {QM}]" ],
                                                                                                                  [ "//{N}//{M}",
                                                                                                                      "root(.)/descendant::*[node-name(.) eq {QN}]/descendant::*[node-name(.) eq {QM}]" ],
                                                                                                                  [ "count(//{N})", "count(root(.)/descendant::*[node-name(.) eq {QN}])" ],
                                                                                                                  [ "//@{A}", "root(.)/descendant::*/@*[node-name(.) eq {QA}]" ],
                                                                                                                  [ ".//@{A}", "descendant-or-self::*/@*[node-name(.) eq {QA}]" ],
                                                                                                                  [ "@{A}", "@*[node-name(.) eq {QA}]" ],
                                                                                                                  [ "//{N}/@{A}",
                                                                                                                      "root(.)/descendant::*[node-name(.) eq {QN}]/@*[node-name(.) eq {QA}]" ],
                                                                                                                  [ "//{N} | //{M}",
                                                                                                                      "root(.)/descendant::*[node-name(.) eq {QN} or node-name(.) eq {QM}]" ],
                                                                                                                  [ "(//{N})[last()]", "(root(.)/descendant::*[node-name(.) eq {QN}])[last()]" ],
                                                                                                                  [ "exists(//{N}/{M})",
                                                                                                                      "count(root(.)/descendant::*[node-name(.) eq {QN}]/*[node-name(.) eq {QM}]) gt 0" ],
                                                                                                                  // The preceding and following axes from the index, and their early exit
                                                                                                                  [ "preceding::{N}", "preceding::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "following::{N}", "following::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "preceding::{N}[1]", "preceding::*[node-name(.) eq {QN}][1]" ],
                                                                                                                  [ "following::{N}[last()]", "following::*[node-name(.) eq {QN}][last()]" ],
                                                                                                                  [ "string-join(reverse(preceding::{N}) ! name(), ',')",
                                                                                                                      "string-join(reverse(preceding::*[node-name(.) eq {QN}]) ! name(), ',')" ],
                                                                                                                  [ "//@*/preceding::{N}", "root(.)/descendant::*/@*/preceding::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "//@*/following::{N}", "root(.)/descendant::*/@*/following::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "//text()/following::{N}/{M}",
                                                                                                                      "root(.)/descendant::text()/following::*[node-name(.) eq {QN}]/*[node-name(.) eq {QM}]" ],
                                                                                                                  [ "//namespace::*/preceding::{N}",
                                                                                                                      "root(.)/descendant::*/namespace::*/preceding::*[node-name(.) eq {QN}]" ],
                                                                                                                  [ "exists(preceding::{N})", "count(preceding::*[node-name(.) eq {QN}]) gt 0" ],
                                                                                                                  [ "exists(preceding::*)", "count(preceding::node()[self::*]) gt 0" ],
                                                                                                                  [ "exists(following::node())", "count(following::node()) gt 0" ],
                                                                                                                  [ "exists(//@*/following::comment())", "count(root(.)/descendant::*/@*/following::comment()) gt 0" ],
                                                                                                                  [ "empty(preceding::text())", "count(preceding::text()) eq 0" ],
                                                                                                                  [ "//*[exists(preceding::*)]", "root(.)/descendant::*[count(preceding::node()[self::*]) gt 0]" ],
                                                                                                                  [ "//@*[empty(following::{N})]",
                                                                                                                      "root(.)/descendant::*/@*[count(following::*[node-name(.) eq {QN}]) eq 0]" ] ];

    /// <summary>Pairs of a step union and the equivalent expression without union</summary>
    private static readonly string[][] StepUnionPairs = [ [ "@*|node()", "(@*, node())" ],
                                                                                                                  [ "node()|@*", "(@*, node())" ],
                                                                                                                  [ "*|comment()", "node()[self::* or self::comment()]" ],
                                                                                                                  [ "text()|*", "node()[self::text() or self::*]" ],
                                                                                                                  [ "@*|*|comment()|processing-instruction()",
                                                                                                                      "(@*, node()[self::* or self::comment() or self::processing-instruction()])" ],
                                                                                                                  [ "processing-instruction()|text()", "node()[self::processing-instruction() or self::text()]" ],
                                                                                                                  [ "@node()|node()", "(@*, node())" ],
                                                                                                                  [ "processing-instruction('t')|*", "node()[self::processing-instruction('t') or self::*]" ],
                                                                                                                  [ "@x|@y", "@*[node-name(.) = (QName('', 'x'), QName('', 'y'))]" ],
                                                                                                                  [ "a|@*", "(@*, *[node-name(.) eq QName('', 'a')])" ],
                                                                                                                  [ "p:a|b|processing-instruction()",
                                                                                                                      "node()[node-name(.) = (QName('urn:p', 'a'), QName('', 'b')) or self::processing-instruction()]" ],
                                                                                                                  [ "root(.)/descendant-or-self::node()/(@*|node())",
                                                                                                                      "(root(.)/descendant-or-self::node()/@*, root(.)/descendant-or-self::node()/node())/." ],
                                                                                                                  [ "count(//(@*|node()))", "count(//@*) + count(//node())" ] ];

    /// <summary>Sequences a predicate is applied to</summary>
    private static readonly string[] Filtered = { "//*",
        "//a",
        "child::node()",
        "//@*",
        "(1 to 7)",
        "('a', 'b', 'c')",
        "//text()",
        "descendant::*",
        "(//b, //a)" };

    /// <summary>Predicates that are focus-independent; only <c>$v</c> and <c>$w</c> vary</summary>
    private static readonly string[] FocusIndependentPredicates = { "$v",
        "$v + 0",
        "abs($v)",
        "$v[1]",
        "floor($v)",
        "($v, 1)[1]",
        "string-length($w)",
        "count($w)",
        "exists($w)",
        "$v = 2",
        "$w",
        "not($v)",
        "round($v) - 1" };

    /// <summary>Values for <c>$v</c> and <c>$w</c></summary>
    private static readonly Generator<XdmSequence> Values = Generators.OneOf(Generators.Ints(-1, 8)
                                                                                                                                                                          .Map(x => XdmSequence.Of(XdmAtomic.Integer(x))), Generators.Of(XdmSequence.Empty, XdmSequence.Of(XdmAtomic.Decimal(BigDecimal.Parse("2.0"))), XdmSequence.Of(XdmAtomic.Decimal(BigDecimal.Parse("1.5"))), XdmSequence.Of(XdmAtomic.Double(2.0)), XdmSequence.Of(XdmAtomic.Double(double.NaN)), XdmSequence.Of(XdmAtomic.Double(double.PositiveInfinity)), XdmSequence.Of(XdmAtomic.Float(3.0f)), XdmSequence.Of(XdmAtomic.String("")), XdmSequence.Of(XdmAtomic.String("ab")), XdmSequence.Of(XdmAtomic.Untyped("2")), XdmSequence.Of(XdmAtomic.Bool(true)), XdmSequence.Of(XdmAtomic.Bool(false)), XdmSequence.Of(XdmAtomic.Integer(1), XdmAtomic.Integer(2)), XdmSequence.Of(XdmAtomic.String("a"), XdmAtomic.Integer(3))));

    /// <summary>
    /// Name predicates as written (with <c>{V}</c> for the compared value)
    /// and the same predicate with the name accessors replaced by expressions
    /// over <c>node-name(.)</c> of the same type.
    /// </summary>
    private static readonly string[] NamePredicates = { "name() = {V}",
        "name() eq {V}",
        "{V} = name()",
        "local-name() = {V}",
        "local-name() eq {V}",
        "namespace-uri() = {V}",
        "namespace-uri() eq {V}",
        "local-name() = {V} and namespace-uri() = 'urn:p'",
        "name() = {V} and local-name() = 'a'",
        "name() != {V}" };

    private static readonly string[] NameValues = { "'a'",
        "'p:a'",
        "'x'",
        "'pi'",
        "'urn:p'",
        "'urn:d'",
        "''",
        "xs:untypedAtomic('a')",
        "xs:untypedAtomic('urn:p')",
        "xs:anyURI('urn:p')",
        "('a', 'b')",
        "('urn:p', '')",
        "()",
        "1",
        "$v",
        "$w" };

    /// <summary>Values for <c>$v</c> and <c>$w</c> in name predicates</summary>
    private static readonly Generator<XdmSequence> NameVariableValues = Generators.Of(XdmSequence.Empty, XdmSequence.Of(XdmAtomic.String("a")), XdmSequence.Of(XdmAtomic.String("p:b")), XdmSequence.Of(XdmAtomic.Untyped("b")), XdmSequence.Of(XdmAtomic.AnyUri("urn:p")), XdmSequence.Of(XdmAtomic.String("a"), XdmAtomic.String("c")), XdmSequence.Of(XdmAtomic.Integer(1)));

    private static readonly string[] NameCandidates = { "//node()", "//*", "child::node()", "//@*", "(//*, //@*)" };

    /// <summary>
    /// Predicates that compare a string of the candidate (attribute, child elements, the candidate
    /// itself, <c>fn:string</c> of these) with a value that is the same for every candidate,
    /// with <c>{V}</c> for the value, and two existence predicates.
    /// </summary>
    private static readonly string[] StringPredicates = { "@x = {V}",
        "@x eq {V}",
        "{V} = @x",
        "@p:x = {V}",
        "a = {V}",
        "p:b = {V}",
        ". = {V}",
        ". eq {V}",
        "string(@x) = {V}",
        "string(@y) eq {V}",
        "string() = {V}",
        "string(.) eq {V}",
        "@x = {V} and . = 'a'",
        "@x != {V}",
        "@x",
        "a" };

    private static readonly string[] StringValues = { "'1'",
        "'a'",
        "''",
        "' '",
        "xs:untypedAtomic('a')",
        "xs:anyURI('a')",
        "xs:token('a')",
        "1",
        "('1', 'a')",
        "()",
        "$v",
        "substring($v, 2)",
        "concat($v, '')",
        "error()",
        "//@y" };

    private static readonly string[] StringCandidates = { "//node()", "//*", "//@*", "(//*, //@*)", "(//*, 1)" };

    /// <summary>
    /// Comparisons of <c>position()</c> with a value that is the same for every candidate
    /// (position predicates, see <c>XPathEvaluator._getPositionRange</c>); <c>{B}</c> is
    /// one of .POSITION_BOUNDS.
    /// </summary>
    private static readonly string[] PositionPredicates = { "position() > {B}",
        "position() <= {B}",
        "position() ge {B}",
        "position() lt {B}",
        "{B} < position()",
        "{B} ge position()",
        "position() = {B} to 3",
        "position() = 2 to {B}" };

    /// <summary>The other operands of .POSITION_PREDICATES, with $v of .VALUES.</summary>
    private static readonly string[] PositionBounds = { "1", "0", "2.5", "$v", "count(//*) idiv 2", "(1, $v)", "()", "'1'" };

    /// <summary>The sequences the position predicates select from: filters and steps, in forward and reverse axis order.</summary>
    private static readonly string[] PositionCandidates = { "(//node())[#]",
        "(//*, //@*)[#]",
        "//*/node()[#]",
        "//*/preceding-sibling::node()[#]",
        "//*/ancestor::*[#]",
        "(1 to 9)[#]",
        "//*[#][1]",
        "exists(//*[#])" };

    /// <summary>
    /// Expressions with built-in calls in loops that the run memo keeps
    /// (<c>CallMemo</c>), each with a reference whose arguments are passed
    /// through an inline function, which makes the calls ineligible.
    /// </summary>
    /// <summary>
    /// Operands of the <c>fn:generate-id</c> comparisons, with empty arguments, the context
    /// node, single nodes and errors (more than one node, a variable that holds no node)
    /// </summary>
    private static readonly string[] GenerateIdOperands = { "generate-id()",
        "generate-id(.)",
        "generate-id(..)",
        "generate-id(())",
        "generate-id(//zz)",
        "generate-id((//a)[1])",
        "generate-id((//*)[last()])",
        "generate-id(@x)",
        "generate-id(//a)",
        "generate-id($v)",
        "generate-id(root())" };

    private static readonly string[] GenerateIdOperators = { " = ", " != ", " eq ", " ne ", " lt " };

    /// <summary>
    /// Operands compared with string literals (see .LITERAL_STRINGS): strings, untyped values,
    /// nodes and values the string comparison must leave to the generic one.
    /// </summary>
    private static string GetLongLiteralList()
    {
        var sb = new StringBuilder("('a', '1', '', 'a'");
        for (var i = 0; i < 70; ++i)
            sb.Append(", 'x").Append(i).Append('\'');
        return sb.Append(')').ToString();
    }

    private static readonly string[] LiteralOperands = { "@x",
        "normalize-space(@x)",
        "upper-case(string(.))",
        "a",
        "*",
        "text()",
        ".",
        "$v",
        "$w",
        "(@x, 1)",
        "data(@x)",
        "xs:anyURI('a')",
        "xs:token(' a ')",
        "1",
        "()",
        "comment()",
        "error()" };

    /// <summary>Literals of only xs:string items, compared with .LITERAL_OPERANDS.</summary>
    private static readonly string[] LiteralStrings = { "'a'",
        "'1'",
        "''",
        "' a '",
        "('a', 'b')",
        "('1', 'x', '')",
        GetLongLiteralList() };

    private static readonly string[][] LoopInvariantPairs = [ [ "let $a := //* return for $x in //* return count($a[@x = $x/@y])",
        "let $a := //* return for $x in //* return count((function ($q) { $q })($a)[@x = $x/@y])" ],
                                                                                                                          [ "let $a := //@* return for $x in (1, 2) return string-join($a[. = $v] ! string(), ',')",
                                                                                                                              "let $a := //@* return for $x in (1, 2) return string-join((function ($q) { $q })($a)[. = $v] ! string(), ',')" ],
                                                                                                                          [ "for $x in //* return count($x//a)",
                                                                                                                              "for $x in //* return count((function ($q) { $q })($x//a))" ],
                                                                                                                          [ "for $x in //* return string-join($x/@* ! string(.), ',')",
                                                                                                                              "for $x in //* return string-join((function ($q) { $q })($x/@* ! string(.)), ',')" ],
                                                                                                                          [ "for $x in (0, 1, 2, 3) return count(//*[count(*) ge $x])",
                                                                                                                              "for $x in (0, 1, 2, 3) return count((function ($q) { $q })(//*[count(*) ge $x]))" ],
                                                                                                                          [ "for $x in //* return for $y in $x/* return count($y/*) + count($x/*)",
                                                                                                                              "for $x in //* return for $y in $x/* return count((function ($q) { $q })($y/*)) + count((function ($q) { $q })($x/*))" ],
                                                                                                                          [ "some $x in //* satisfies count($x/*) eq 2",
                                                                                                                              "some $x in //* satisfies count((function ($q) { $q })($x/*)) eq 2" ],
                                                                                                                          [ "for $x in //* return (count($x/*), count($x/*))",
                                                                                                                              "for $x in //* return (count((function ($q) { $q })($x/*)), count((function ($q) { $q })($x/*)))" ],
                                                                                                                          [ "for $x in //* return for $x in ($x, $x/*) return count($x/*)",
                                                                                                                              "for $x in //* return for $x in ($x, $x/*) return count((function ($q) { $q })($x/*))" ],
                                                                                                                          [ "for $x in //* return let $x := $x/.. return count($x/*)",
                                                                                                                              "for $x in //* return let $x := $x/.. return count((function ($q) { $q })($x/*))" ],
                                                                                                                          [ "for $x in //*, $y in $x/* return count($y/..//*)",
                                                                                                                              "for $x in //*, $y in $x/* return count((function ($q) { $q })($y/..//*))" ],
                                                                                                                          [ "for $x in //* return count(.//a)",
                                                                                                                              "for $x in //* return count((function ($q) { $q })(.//a))" ],
                                                                                                                          [ "//*/count(.//b)", "//*/count((function ($q) { $q })(.//b))" ],
                                                                                                                          [ "for $x in //* return $x/string-length(string(.))",
                                                                                                                              "for $x in //* return $x/string-length((function ($q) { $q })(string(.)))" ],
                                                                                                                          [ "for $x in //*, $i in (1, 2) return count($x/node()[$i])",
                                                                                                                              "for $x in //*, $i in (1, 2) return count((function ($q) { $q })($x/node()[$i]))" ],
                                                                                                                          [ "every $x in //* satisfies every $y in $x/* satisfies count($y//*) lt count($x//*)",
                                                                                                                              "every $x in //* satisfies every $y in $x/* satisfies count((function ($q) { $q })($y//*)) lt count((function ($q) { $q })($x//*))" ],
                                                                                                                          [ "for $x in //* return count($x/*) + count($v)",
                                                                                                                              "for $x in //* return count((function ($q) { $q })($x/*)) + count((function ($q) { $q })($v))" ] ];

    /// <summary>
    /// Steps on the self and parent axes as written and as a filter expression that defeats the
    /// direct test of the one candidate (<c>(parent::a)[@x]</c>): <c>{S}</c> is the step,
    /// <c>{N}</c> an element name test.
    /// </summary>
    private static readonly string[] SelfParentTemplates = { "exists({S})",
        "//node()[{S}]",
        "//@*[{S}]",
        "(/, //node(), //@*) ! boolean({S})",
        "(/, //node(), //@*) ! not({S})",
        "//*[not({S})]" };

    /// <summary>The steps of .SELF_PARENT_TEMPLATES: axis and node test, then the predicates</summary>
    private static readonly string[][] SelfParentSteps = [ [ "self::{N}", "" ],
                                                                                                                    [ "parent::{N}", "" ],
                                                                                                                    [ "parent::*", "" ],
                                                                                                                    [ "parent::node()", "" ],
                                                                                                                    [ "self::text()", "" ],
                                                                                                                    [ "parent::document-node()", "" ],
                                                                                                                    [ "self::{N}", "[@x]" ],
                                                                                                                    [ "parent::{N}", "[@y = '1']" ],
                                                                                                                    [ "parent::*", "[not(parent::*)]" ],
                                                                                                                    [ "parent::{N}", "[parent::*[not(parent::*)]]" ],
                                                                                                                    [ "self::*", "[1]" ],
                                                                                                                    [ "parent::*", "[2]" ],
                                                                                                                    [ "parent::node()", "[last()]" ],
                                                                                                                    [ "self::{N}", "[position() = 1][@x]" ],
                                                                                                                    [ "parent::*", "[xs:integer(@x) = 1]" ] ];

    /// <summary>
    /// The operands of the disjunctions of .testNameDispatchedDisjunction():
    /// <c>{S:axis:name:predicates}</c> is a step on the self or parent axis (written as a filter
    /// expression in the reference), <c>{N}</c>, <c>{M}</c> and <c>{K}</c> element
    /// name tests. Some raise an error for an attribute value that is no integer.
    /// </summary>
    private static readonly string[] DisjunctionOperands = { "{S:self:{N}:}",
        "{S:self:{N}:} and @x",
        "({S:self:{N}:} and {S:parent:{M}:[not(parent::*)]})",
        "{S:parent:{N}:}",
        "{S:parent:{N}:[@y = '1']}",
        "({S:self:{N}:} and ({S:parent:{M}:[parent::{K}]} or not(parent::*)))",
        "@x = '1'",
        "xs:integer(@x) = 1",
        "{S:self:{N}:} and xs:integer(@x) = 1",
        "{S:parent:{N}:[xs:integer(@y) = 2]}",
        "self::*",
        "self::text()",
        "{S:self:{N}:[2]}",
        "{S:parent:{N}:[1]}",
        "({S:self:{N}:} or {S:parent:{M}:})" };

    private static readonly string[] RandomLeaves = { "1",
        "2.5",
        "'a'",
        "''",
        "true()",
        "()",
        "xs:double('NaN')",
        "xs:untypedAtomic('1')",
        ".",
        "$v",
        "map { 'a' : 1 }",
        "[1, 2]" };
    private static readonly string[] RandomFunctions = { "count",
        "exists",
        "empty",
        "not",
        "boolean",
        "string",
        "data",
        "distinct-values",
        "reverse",
        "head",
        "tail",
        "sum",
        "name",
        "number",
        "normalize-space",
        "zero-or-one",
        "exactly-one",
        "root" };
    private static readonly string[] RandomOperators = { " = ",
        " != ",
        " < ",
        " eq ",
        " + ",
        " - ",
        " and ",
        " or ",
        " | ",
        " except ",
        ", ",
        " ! ",
        "/",
        " is ",
        " << " };
    private static readonly string[] RandomPredicates = { "[1]", "[last()]", "[2]", "[. = 'a']", "[@x]", "[b]", "[position() lt 3]" };

    private static void AppendRandomExprRecursive(ChoiceSequence choices, StringBuilder sb, int depth)
    {
        // The depth limit keeps the expressions small
        var kind = depth >= 3 ? (int)choices.Draw(1) : (int)choices.Draw(7);
        switch (kind)
        {
            case 0:
                sb.Append(Paths[(int)choices.Draw(Paths.Length - 1)]);
                break;
            case 1:
                sb.Append(RandomLeaves[(int)choices.Draw(RandomLeaves.Length - 1)]);
                break;
            case 2:
                sb.Append(RandomFunctions[(int)choices.Draw(RandomFunctions.Length - 1)]).Append('(');
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(')');
                break;
            case 3:
                // Both operands in parentheses, so that "/" is always followed by a step
                sb.Append("((");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(')').Append(RandomOperators[(int)choices.Draw(RandomOperators.Length - 1)]).Append('(');
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append("))");
                break;
            case 4:
                sb.Append('(');
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(')').Append(RandomPredicates[(int)choices.Draw(RandomPredicates.Length - 1)]);
                break;
            case 5:
                sb.Append("(if (");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(") then ");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(" else ");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(')');
                break;
            case 6:
                sb.Append("(for $x in ");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(" return ($x, ");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append("))");
                break;
            default:
                sb.Append("(some $x in ");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(" satisfies ");
                AppendRandomExprRecursive(choices, sb, depth + 1);
                sb.Append(')');
                break;
        }
    }

    /// <summary>Random expressions over paths, literals, functions, operators, predicates and clauses</summary>
    private static readonly Generator<string> RandomExpressions = choices => {
        var sb = new StringBuilder();
        AppendRandomExprRecursive(choices, sb, 0);
        return sb.ToString();
    };

    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();


    private IXdmItem GetContextItem(IXdmNode doc, int selector)
    {
        var elements = this.helper.Eval("//*", doc);
        if (selector == 0)
            return doc;
        return elements[(selector - 1) % elements.Count];
    }

    private static string Fill(string template, string[] n, string[] m, string[] a)
    {
        return template.Replace("{QN}", n[1])
                                        .Replace("{QM}", m[1])
                                        .Replace("{QA}", a[1])
                                        .Replace("{N}", n[0])
                                        .Replace("{M}", m[0])
                                        .Replace("{A}", a[0]);
    }

    /// <summary>
    /// Existence and the effective boolean value of a path (early exit, also from
    /// the name index) agree with a test of its full count: <c>exists</c>,
    /// <c>empty</c>, <c>boolean</c>, <c>not</c>, conditions,
    /// quantifiers, predicates and
    /// CompiledXPath.evaluateEffectiveBooleanValue.
    /// </summary>
    [TestMethod]
    public void TestExistenceMatchesCount()
    {
        new PropertyChecker().SetTries(150)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Of(Paths), Generators.Ints(0, 20), (xml, path, selector) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var ctx = GetContextItem(doc, selector);
                                                                          var count = "count(" + path + ")";
                                                                          this.helper.AssertEquivalent("exists(" + path + ")", count + " gt 0", ctx);
                                                                          this.helper.AssertEquivalent("empty(" + path + ")", count + " eq 0", ctx);
                                                                          this.helper.AssertEquivalent("boolean(" + path + ")", count + " gt 0", ctx);
                                                                          this.helper.AssertEquivalent("not(" + path + ")", count + " eq 0", ctx);
                                                                          this.helper.AssertEquivalent("if (" + path + ") then 1 else 0", "if (" + count + " gt 0) then 1 else 0", ctx);
                                                                          this.helper.AssertEquivalent("some $n in " + path + " satisfies true()", count + " gt 0", ctx);
                                                                          this.helper.AssertEquivalent("(" + path + ") and true()", count + " gt 0", ctx);
                                                                          this.helper.AssertEquivalent("//*[" + path + "]", "//*[" + count + " gt 0]", ctx);

                                                                          var xPath = this.helper.Compile(path);
                                                                          var expected = ((XdmAtomic)this.helper.Eval(count + " gt 0", ctx)[0]).BooleanValue;
                                                                          Assert.AreEqual((expected), (xPath.EvaluateEffectiveBooleanValue(xPath.CreateDynamicContext()
                                                                                                                                                                                                                                .WithFocus(ctx, 1, 1))), path);
                                                                      });
    }

    /// <summary>
    /// Named child, descendant and attribute steps (answered from the name
    /// indexes of the document) select the same nodes in the same order as a
    /// wildcard step filtered by <c>node-name</c>, also for names the
    /// document does not contain.
    /// </summary>
    [TestMethod]
    public void TestNameIndexMatchesWildcard()
    {
        new PropertyChecker().SetTries(150)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Of(NameIndexPairs), Generators.Lists(Generators.Ints(0, 7), 3, 3), Generators.Ints(0, 20), (xml, pair, names, selector) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var ctx = GetContextItem(doc, selector);
                                                                          var n = ElementNames[names[0]];
                                                                          var m = ElementNames[names[1]];
                                                                          var a = AttributeNames[names[2] % AttributeNames.Length];
                                                                          this.helper.AssertEquivalent(Fill(pair[0], n, m, a), Fill(pair[1], n, m, a), ctx);
                                                                      });
    }

    /// <summary>
    /// A union of predicate-free attribute and child steps (evaluated in one pass
    /// per axis) returns the nodes of both steps in document order without
    /// duplicates.
    /// </summary>
    [TestMethod]
    public void TestStepUnionMatchesSequence()
    {
        new PropertyChecker().SetTries(150)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Of(StepUnionPairs), Generators.Ints(0, 20), (xml, pair, selector) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var ctx = GetContextItem(doc, selector);
                                                                          this.helper.AssertEquivalent(pair[0], pair[1], ctx);
                                                                      });
    }

    /// <summary>
    /// A focus-independent predicate (evaluated once per step) selects the same
    /// items as the predicate evaluated per item with the rule of XPath 3.1
    /// section 3.3.2: a single numeric value is compared with the position,
    /// anything else gives its effective boolean value. Errors must be the same.
    /// </summary>
    [TestMethod]
    public void TestFocusIndependentPredicates()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 100), 2, 2), Values, Values, (xml, choice, v, w) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var seq = Filtered[choice[0] % Filtered.Length];
                                                                          var pred = FocusIndependentPredicates[choice[1] %
                                                                              FocusIndependentPredicates.Length];
                                                                          var reference = "(let $q := " +
                                                                              pred +
                                                                              " return if ($q instance of xs:numeric) then position() eq $q else boolean($q))";
                                                                          this.helper.AssertEquivalent(seq + "[" + pred + "]", seq + "[" + reference + "]", doc, v, w);
                                                                          this.helper.AssertEquivalent("count(" + seq + "[" + pred + "][1])", "count(" + seq + "[" + reference + "][position() eq 1])", doc, v, w);
                                                                          this.helper.AssertEquivalent("exists(" + seq + "[" + pred + "])", "count(" + seq + "[" + reference + "]) gt 0", doc, v, w);
                                                                      });
    }

    /// <summary>
    /// A predicate comparing <c>name()</c>, <c>local-name()</c> or
    /// <c>namespace-uri()</c> with a value (tested as strings) selects the
    /// same nodes as the comparison with expressions of the same type over
    /// <c>node-name(.)</c>, and raises the same errors.
    /// </summary>
    [TestMethod]
    public void TestNamePredicates()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 100), 3, 3), NameVariableValues, NameVariableValues, (xml, choice, v, w) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var candidates = NameCandidates[choice[0] % NameCandidates.Length];
                                                                          var pred = NamePredicates[choice[1] % NamePredicates.Length].Replace("{V}", NameValues[choice[2]
                                                                                                                                                                                                                                                                                                                         %
                                                                                                                                                                                                                                                                                                                            NameValues.Length]);
                                                                          var reference = pred.Replace("namespace-uri()", "(namespace-uri-from-QName(node-name(.)), xs:anyURI(''))[1]")
                                                                                                                                        .Replace("local-name()", "string(local-name-from-QName(node-name(.)))")
                                                                                                                                        .Replace("name()", "string(node-name(.))");
                                                                          this.helper.AssertEquivalent(candidates + "[" + pred + "]", candidates + "[" + reference + "]", doc, v, w);
                                                                      });
    }

    /// <summary>
    /// A predicate that compares a string of the candidate with a value that is the same for every
    /// candidate (evaluated once per filter and compared as strings, see
    /// <c>XPathEvaluator._isCandidatePredicateTrue</c>) and an existence predicate
    /// <c>[@x]</c> give the same results and errors as the same predicate in a form that takes
    /// the generic evaluation, also when the value raises an error.
    /// </summary>
    [TestMethod]
    public void TestStringPredicates()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 100), 3, 3), NameVariableValues, NameVariableValues, (xml, choice, v, w) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var candidates = StringCandidates[choice[0] %
                                                                              StringCandidates.Length];
                                                                          var pred = StringPredicates[choice[1] %
                                                                              StringPredicates.Length].Replace("{V}", StringValues[choice[2]
                                                                                                                                                                                                                                                                         %
                                                                                                                                                                                                                                                                            StringValues.Length]);
                                                                          // The reference has another shape, so it takes the generic evaluation; boolean()
                                                                          // keeps it a boolean predicate, so "//" visits the candidates in the same order
                                                                          // (descendant::, see FuseSlashSlash) and the first error is the same one
                                                                          this.helper.AssertEquivalent(candidates + "[" + pred + "]", candidates + "[boolean(if (exists(.)) then (" + pred + ") else ())]", doc, v, w);
                                                                      });
    }

    /// <summary>
    /// The reference of TestStringPredicates visits the candidates of "//" in the order of the string
    /// predicate: with two different errors in the document (an empty untyped value cast to a number
    /// and a comment compared with a number), both raise the first one in document order.
    /// </summary>
    [TestMethod]
    public void TestStringPredicateReferenceOrder()
    {
        var doc = XPathPropertyTestHelper.Parse("<a xmlns:p=\"urn:p\"><a xmlns=\"urn:d\">2<a xmlns=\"urn:d\"><!--c--></a></a><!--c--></a>");
        this.helper.AssertEquivalent("//node()[. = 1]", "//node()[boolean(if (exists(.)) then (. = 1) else ())]", doc, XdmSequence.Empty, XdmSequence.Empty);
    }

    /// <summary>
    /// A position predicate, which keeps a range of positions without a focus per candidate, gives the
    /// same results and errors as the same predicate in a form that takes the generic evaluation.
    /// </summary>
    [TestMethod]
    public void TestPositionPredicates()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 100), 3, 3), Values, (xml, choice, v) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var candidates = PositionCandidates[choice[0] %
                                                                              PositionCandidates.Length];
                                                                          var pred = PositionPredicates[choice[1] %
                                                                              PositionPredicates.Length].Replace("{B}", PositionBounds[choice[2]
                                                                                                                                                                                                                                                                                     %
                                                                                                                                                                                                                                                                                        PositionBounds.Length]);
                                                                          // The reference has another shape, so it takes the generic evaluation
                                                                          this.helper.AssertEquivalent(candidates.Replace("#", pred), candidates.Replace("#", "if (true()) then (" + pred + ") else ()"), doc, v, XdmSequence.Empty);
                                                                      });
    }

    /// <summary>
    /// An (in)equality of two <c>fn:generate-id</c> calls, which compares the nodes, gives the
    /// same result or error as the same comparison of the identifiers as strings, at the top level and
    /// as a predicate over every node.
    /// </summary>
    [TestMethod]
    public void TestGenerateIdComparison()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 100), 3, 3), Values, (xml, choice, v) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var left = GenerateIdOperands[choice[0] % GenerateIdOperands.Length];
                                                                          var op = GenerateIdOperators[choice[1] % GenerateIdOperators.Length];
                                                                          var right = GenerateIdOperands[choice[2] % GenerateIdOperands.Length];
                                                                          var expr = left + op + right;
                                                                          var reference = "string(" + left + ")" + op + "string(" + right + ")";
                                                                          this.helper.AssertEquivalent(expr, reference, doc, v, XdmSequence.Empty);
                                                                          this.helper.AssertEquivalent("(//node(), //@*)[" + expr + "]", "(//node(), //@*)[" + reference + "]", doc, v, XdmSequence.Empty);
                                                                      });
    }

    /// <summary>
    /// A general <c>=</c> or <c>!=</c> with string literals, which compares strings (see
    /// <c>XPathEvaluator.ComparisonNode</c>), gives the same result or error as the same
    /// comparison with the literals as a filter expression, which takes the generic comparison, at the
    /// top level and as a predicate over every node.
    /// </summary>
    [TestMethod]
    public void TestLiteralStringComparison()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 100), 4, 4), NameVariableValues, NameVariableValues, (xml, choice, v, w) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var operand = LiteralOperands[choice[0] % LiteralOperands.Length];
                                                                          var literal = LiteralStrings[choice[1] % LiteralStrings.Length];
                                                                          var op = choice[2] % 2 == 0 ? " = " : " != ";
                                                                          var literalLeft = choice[3] % 2 == 0;
                                                                          var referenceLiteral = "(" + literal + ")[true()]";
                                                                          var expr = literalLeft ? literal + op + operand : operand + op + literal;
                                                                          var reference = literalLeft ? referenceLiteral + op + operand
                                                                              : operand + op + referenceLiteral;
                                                                          this.helper.AssertEquivalent(expr, reference, doc, v, w);
                                                                          this.helper.AssertEquivalent("(//node(), //@*)[" + expr + "]", "(//node(), //@*)[" + reference + "]", doc, v, w);
                                                                      });
    }

    /// <summary>
    /// Built-in calls and filters in loops that the run memo keeps return the
    /// same values as the same calls and filters made ineligible for the memo,
    /// also with shadowed variables, nested loops and calls that read the focus.
    /// </summary>
    [TestMethod]
    public void TestLoopInvariantCalls()
    {
        new PropertyChecker().SetTries(150)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Of(LoopInvariantPairs), Values, (xml, pair, v) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          this.helper.AssertEquivalent(pair[0], pair[1], doc, v, XdmSequence.Empty);
                                                                      });
    }

    /// <summary>
    /// A map of literal keys and literal or function reference values, which is
    /// kept for the resolved functions, gives the same entries in every
    /// evaluation as the same map with keys that are no literals (built each
    /// time), also with focus-dependent functions, which capture the focus of
    /// each evaluation, and with duplicate keys.
    /// </summary>
    [TestMethod]
    public void TestConstantMaps()
    {
        // Each entry is a pair of indices into MAP_KEYS and MAP_VALUES
        var entries = Generators.Lists(Generators.Lists(Generators.Ints(0, 39), 2, 2), 0, 5);
        var template = "//* ! (let $m := {MAP} return string-join(" +
            "for $k in sort(map:keys($m), (), function ($x) { string($x) || ($x instance of xs:integer) }) " +
            "return let $v := $m($k) return string(if ($v instance of function(*)) " +
            "then (if (function-arity($v) eq 0) then $v() else $v(-2.5)) else $v), ','))";
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, entries, (xml, entryList) => {
                                                        var doc = XPathPropertyTestHelper.Parse(xml);
                                                        var map = new StringBuilder("map { ");
                                                        var @ref = new StringBuilder("map { ");
                                                        for (var i = 0; i < entryList.Count; ++i)
                                                        {
                                                            var key = MapKeys[entryList[i][0] % MapKeys.Length];
                                                            var value = MapValues[entryList[i][1] % MapValues.Length];
                                                            if (i > 0)
                                                            {
                                                                map.Append(", ");
                                                                @ref.Append(", ");
                                                            }
                                                            map.Append(key).Append(" : ").Append(value);
                                                            // data() makes the key no literal, so the map is built each time
                                                            @ref.Append("data(").Append(key).Append(") : ").Append(value);
                                                        }
                                                        map.Append(" }");
                                                        @ref.Append(" }");
                                                        this.helper.AssertEquivalent(template.Replace("{MAP}", map.ToString()), template.Replace("{MAP}", @ref.ToString()), doc, XdmSequence.Empty, XdmSequence.Empty);
                                                    });
    }

    /// <summary>
    /// A general comparison with a range expression operand (answered from the
    /// bounds without building the range) agrees with the existential comparison
    /// against the members of the range, for integer, decimal, double and float
    /// values of any magnitude and all operators, in both operand orders.
    /// </summary>
    private static string ResolveSteps(string template, bool reference)
    {
        var sb = new StringBuilder();
        var pos = 0;
        while (true)
        {
            var start = template.IndexOf("{S:", pos, StringComparison.Ordinal);
            if (start < 0)
                break;
            sb.Append(template, pos, start - pos);
            // The name is one placeholder such as "{N}", the predicates contain no braces
            var axisEnd = template.IndexOf(':', start + 3);
            var nameEnd = template.IndexOf("}:", axisEnd + 1, StringComparison.Ordinal) + 1;
            var end = template.IndexOf('}', nameEnd + 1);
            var step = template[(start + 3)..axisEnd] + "::" + template[(axisEnd + 1)..nameEnd];
            var predicates = template[(nameEnd + 1)..end];
            if (reference)
                sb.Append('(').Append(step).Append(')').Append(predicates.Length == 0 ? "[true()]" : predicates);
            else
                sb.Append(step).Append(predicates);
            pos = end + 1;
        }
        return sb.Append(template, pos, template.Length - pos).ToString();
    }

    /// <summary>
    /// A step on the self or parent axis in a boolean context (tested directly on the one node it can
    /// select, its predicates in one focus) gives the same result or error as the same step as a
    /// filter expression, for every kind of context node.
    /// </summary>
    [TestMethod]
    public void TestSelfAndParentSteps()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Of(SelfParentTemplates), Generators.Of(SelfParentSteps), Generators.Ints(0, ElementNames.Length - 1), (xml, template, step, name) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var nameText = ElementNames[name][0];
                                                                          var stepText = step[0].Replace("{N}", nameText);
                                                                          var predicates = step[1];
                                                                          var reference = "(" + stepText + ")" + (predicates.Length == 0 ? "[true()]" : predicates);
                                                                          this.helper.AssertEquivalent(template.Replace("{S}", stepText + predicates), template.Replace("{S}", reference), doc);
                                                                      });
    }

    /// <summary>
    /// A disjunction whose operands start with name tests on the context node or its parent (the
    /// scope checks of Schematron, evaluated only for the operands of the names of the node and its
    /// parent) gives the same result or error as the disjunction with these tests as filter
    /// expressions, which evaluates every operand: for every kind of context node, as a predicate,
    /// with operands that raise errors, and with a context item that is no node.
    /// </summary>
    [TestMethod]
    public void TestNameDispatchedDisjunction()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 1000), 9, 9), Generators.Lists(Generators.Ints(0, ElementNames.Length - 1), 24, 24), (xml, choices, names) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          // 3 to 8 operands, so that some disjunctions have fewer name
                                                                          // tests than the dispatch needs
                                                                          var operands = 3 + choices[0] % 6;
                                                                          var expr = new StringBuilder();
                                                                          var reference = new StringBuilder();
                                                                          for (var i = 0; i < operands; ++i)
                                                                          {
                                                                              var operand = DisjunctionOperands[choices[i + 1] %
                                                                                  DisjunctionOperands.Length];
                                                                              var n = ElementNames[names[3 * i]][0];
                                                                              var m = ElementNames[names[3 * i + 1]][0];
                                                                              var k = ElementNames[names[3 * i + 2]][0];
                                                                              if (i > 0)
                                                                              {
                                                                                  expr.Append(" or ");
                                                                                  reference.Append(" or ");
                                                                              }
                                                                              // The steps first: the names may contain a colon
                                                                              expr.Append(ResolveSteps(operand, false).Replace("{N}", n)
                                                                                                                                                                        .Replace("{M}", m)
                                                                                                                                                                        .Replace("{K}", k));
                                                                              reference.Append(ResolveSteps(operand, true).Replace("{N}", n)
                                                                                                                                                                                .Replace("{M}", m)
                                                                                                                                                                                .Replace("{K}", k));
                                                                          }
                                                                          var exprText = expr.ToString();
                                                                          var referenceText = reference.ToString();
                                                                          this.helper.AssertEquivalent("(/, //node(), //@*) ! (" + exprText + ")", "(/, //node(), //@*) ! (" + referenceText + ")", doc);
                                                                          this.helper.AssertEquivalent("//*[not(" + exprText + ")]", "//*[not(" + referenceText + ")]", doc);
                                                                          this.helper.AssertEquivalent("('a', 1) ! (" + exprText + ")", "('a', 1) ! (" + referenceText + ")", doc);
                                                                      });
    }

    [TestMethod]

    public void TestRangeComparison()
    {
        // Both bounds share a base, so that the reference only builds small ranges
        var bases = Generators.Of("0", "9007199254740992", "170141183460469231731687303715884105728");
        var ranges = Generators.OneOf(bases.FlatMap(@base => Generators.Lists(Generators.Ints(-5, 5), 2, 2)
                                                                                                                                                                                    .Map(x => "((" +
                                                                                                                                                                                        @base +
                                                                                                                                                                                                          " + " +
                                                                                                                                                                                                              x[0] +
                                                                                                                                                                                                              ") to (" +
                                                                                                                                                                                                              @base +
                                                                                                                                                                                                          " + " +
                                                                                                                                                                                                              x[1] +
                                                                                                                                                                                                              "))")), Generators.Of("(() to 3)", "(1 to ())", "(xs:untypedAtomic('1') to 3)"));
        var values = Generators.OneOf(Generators.Ints(-6, 6).Map(x => x.ToString(CultureInfo.InvariantCulture)), Generators.Ints(-6, 6).Map(x => x + ".5"), Generators.Ints(-6, 6).Map(x => x + ".0"), Generators.Ints(-6, 6).Map(x => "xs:double(" + x + ")"), Generators.Ints(-6, 6).Map(x => "xs:float(" + x + ".5)"), Generators.Ints(-6, 6).Map(x => "(9007199254740992 + " + x + ")"), Generators.Ints(-6, 6).Map(x => "xs:double(9007199254740992 + " + x + ")"), Generators.Ints(-6, 6).Map(x => "xs:float(16777216 + " + x + ")"), Generators.Ints(-6, 6)
                                                                                                                                        .Map(x => "(170141183460469231731687303715884105728 + " +
                                                                                                                                            x +
                                                                                                                                            ")"), Generators.Ints(-6, 6)
                                                                                                                                        .Map(x => "xs:double(170141183460469231731687303715884105728 + " +
                                                                                                                                            x +
                                                                                                                                            ")"), Generators.Of("xs:double('NaN')", "xs:double('INF')", "xs:double('-INF')", "xs:double('-0')", "xs:untypedAtomic('2')", "xs:untypedAtomic('2.5')", "()", "(1, 100)", "(-100, 2.5)"));
        var operators = Generators.Of("=", "!=", "<", "<=", ">", ">=");
        new PropertyChecker().SetTries(2000)
                                                    .ForAll(ranges, values, operators, (range, value, op) => {
                                                                          this.helper.AssertEquivalent("(" + value + ") " + op + " " + range, "some $a in (" +
                                                                              value +
                                                                              "), $b in " +
                                                                              range +
                                                                              " satisfies $a " +
                                                                              op +
                                                                              " $b", null, XdmSequence.Empty, XdmSequence.Empty);
                                                                          this.helper.AssertEquivalent(range + " " + op + " (" + value + ")", "some $b in " + range + ", $a in (" + value + ") satisfies $b " + op + " $a", null, XdmSequence.Empty, XdmSequence.Empty);
                                                                      });
    }

    private static bool? GetEbv(XdmSequence seq)
    {
        if (seq.IsEmpty)
            return false;
        var first = seq[0];
        if (first is IXdmNode)
            return true;
        if (seq.Count > 1 || !(first is XdmAtomic atomic))
            return null;
        var type = atomic.Type;
        if (type == AtomicType.Boolean)
            return (atomic.BooleanValue);
        if (type.IsNumeric)
        {
            var d = atomic.GetAsDouble();
            return (d != 0 && !double.IsNaN(d));
        }
        if (type.IsDerivedFrom(AtomicType.String) || type == AtomicType.UntypedAtomic || type == AtomicType.AnyUri)
            return (atomic.StringValue.Length != 0);
        return null;
    }

    private static string? GetErrorCode(Action runnable)
    {
        try
        {
            runnable();
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    /// <summary>
    /// For random expressions, an evaluation stopped early never contradicts the
    /// complete one: if the complete evaluation succeeds, the effective boolean
    /// value from CompiledXPath.evaluateEffectiveBooleanValue is the one
    /// of the complete result (or FORG0006 exactly where that has none), and
    /// <c>exists</c>, <c>empty</c> and <c>boolean</c> agree
    /// with <c>count</c>. Only XPathExceptions may be raised.
    /// </summary>
    [TestMethod]
    public void TestRandomExpressionsEarlyExitConsistent()
    {
        new PropertyChecker().SetTries(1500)
                                                    .ForAll(XPathPropertyTestHelper.Documents, RandomExpressions, Generators.Ints(0, 20), Values, (xml, expr, selector, v) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var ctx = GetContextItem(doc, selector);
                                                                          var full = new Wrapper<XdmSequence>();
                                                                          var fullError = GetErrorCode(() => full.Set(this.helper.Eval(expr, ctx, v, XdmSequence.Empty)));
                                                                          var ebv = new Wrapper<bool>();
                                                                          var ebvError = GetErrorCode(() => {
                                                                              var xPath = this.helper.Compile(expr);
                                                                              var dynCtx = xPath.CreateDynamicContext()
                                                                                                                                                        .WithVariable(XPathPropertyTestHelper.VarV, v)
                                                                                                                                                        .WithVariable(XPathPropertyTestHelper.VarW, XdmSequence.Empty)
                                                                                                                                                        .WithFocus(ctx, 1, 1);
                                                                              ebv.Set((xPath.EvaluateEffectiveBooleanValue(dynCtx)));
                                                                          });
                                                                          if (fullError != null)
                                                                              return;
                                                                          var expected = GetEbv(full.Get()!);
                                                                          if (expected == null)
                                                                              Assert.AreEqual("FORG0006", ebvError, expr);
                                                                          else
                                                                          {
                                                                              Assert.AreEqual(null, ebvError, expr);
                                                                              Assert.AreEqual(expected, ebv.Get(), expr);
                                                                          }
                                                                          var count = "count(" + expr + ")";
                                                                          this.helper.AssertEquivalent("exists(" + expr + ")", count + " gt 0", ctx, v, XdmSequence.Empty);
                                                                          this.helper.AssertEquivalent("empty(" + expr + ")", count + " eq 0", ctx, v, XdmSequence.Empty);
                                                                          if (expected != null)
                                                                              Assert.AreEqual(expected, (((XdmAtomic)this.helper.Eval("boolean(" + expr + ")", ctx, v, XdmSequence.Empty)
                                                                                                                                                                                  [0]).BooleanValue), expr);
                                                                      });
    }

    /// <summary>
    /// Assert that two results are the same: nodes by identity and atomic values by type and lexical
    /// form (XdmSequence)); a
    /// result with maps or arrays, which are new objects on every evaluation, by
    /// <c>fn:deep-equal</c>, and one with other function items by its size only.
    /// </summary>
    private void AssertSameResult(string msg, XdmSequence expected, XdmSequence actual)
    {
        var allPlain = true;
        foreach (var item in expected)
            if (!(item is IXdmNode) && !(item is XdmAtomic))
            {
                allPlain = false;
                break;
            }
        if (allPlain)
        {
            XPathPropertyTestHelper.AssertSameItems(msg, expected, actual);
            return;
        }
        Assert.AreEqual(expected.Count, actual.Count, msg + ": size");
        var equal = new Wrapper<XdmSequence>();
        var error = GetErrorCode(() => equal.Set(this.helper.Eval("deep-equal($v, $w)", null, expected, actual)));
        // deep-equal raises an error for function items that are no maps or arrays
        if (error == null)
            Assert.AreEqual("true", ((XdmAtomic)equal.Get()![0]).Lexical, msg);
    }

    /// <summary>
    /// The text ExprPrinter gives means the same as the expression it was printed from: for
    /// random expressions and the paths above, the printed text evaluates to the same items or raises
    /// the same error.
    /// </summary>
    [TestMethod]
    public void TestPrintedExpressionMeansTheSame()
    {
        new PropertyChecker().SetTries(1000)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.OneOf(RandomExpressions, Generators.Of(Paths)), Generators.Ints(0, 20), Values, (xml, expr, selector, v) => {
                                                                          CompiledXPath xPath;
                                                                          try
                                                                          {
                                                                              xPath = this.helper.Compile(expr);
                                                                          }
                                                                          catch (XPathException)
                                                                          {
                                                                              // A static error: nothing to print
                                                                              return;
                                                                          }
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var ctx = GetContextItem(doc, selector);
                                                                          var printed = ExprPrinter.GetAsString(xPath.Expression, int.MaxValue);
                                                                          var expected = new Wrapper<XdmSequence>();
                                                                          var expectedError = GetErrorCode(() => expected.Set(this.helper.Eval(expr, ctx, v, XdmSequence.Empty)));
                                                                          var actual = new Wrapper<XdmSequence>();
                                                                          var actualError = GetErrorCode(() => actual.Set(this.helper.Eval(printed, ctx, v, XdmSequence.Empty)));
                                                                          var msg = "'" + expr + "' printed as '" + printed + "'";
                                                                          Assert.AreEqual(expectedError, actualError, msg);
                                                                          if (expectedError == null)
                                                                              AssertSameResult(msg, expected.Get()!, actual.Get()!);
                                                                      });
    }

    /// <summary>
    /// CompiledXPath.explain() changes nothing that an evaluation reads: an expression
    /// explained before its first evaluation and again between two evaluations gives the same items
    /// or the same error as one that is never explained, and explaining raises no error.
    /// </summary>
    [TestMethod]
    public void TestExplainChangesNothing()
    {
        new PropertyChecker().SetTries(1000)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.OneOf(RandomExpressions, Generators.Of(Paths)), Generators.Ints(0, 20), Values, (xml, expr, selector, v) => {
                                                                          var plain = new XPathPropertyTestHelper();
                                                                          var explained = new XPathPropertyTestHelper();
                                                                          CompiledXPath xPath;
                                                                          try
                                                                          {
                                                                              xPath = explained.Compile(expr);
                                                                          }
                                                                          catch (XPathException)
                                                                          {
                                                                              return;
                                                                          }
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var ctx = GetContextItem(doc, selector);
                                                                          var expected = new Wrapper<XdmSequence>();
                                                                          var expectedError = GetErrorCode(() => expected.Set(plain.Eval(expr, ctx, v, XdmSequence.Empty)));
                                                                          var text = xPath.Explain().AsText;
                                                                          for (var round = 0; round < 2; ++round)
                                                                          {
                                                                              var actual = new Wrapper<XdmSequence>();
                                                                              var actualError = GetErrorCode(() => actual.Set(explained.Eval(expr, ctx, v, XdmSequence.Empty)));
                                                                              Assert.AreEqual(expectedError, actualError, expr + " round " + round);
                                                                              if (expectedError == null)
                                                                                  AssertSameResult(expr + " round " + round, expected.Get()!, actual.Get()!);
                                                                              // Explaining again gives the same explanation
                                                                              Assert.AreEqual(text, xPath.Explain().AsText, expr);
                                                                          }
                                                                      });
    }
}
