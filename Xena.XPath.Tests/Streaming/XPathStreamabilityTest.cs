// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;
using Xena.XPath.Ast;
using Xena.XPath.Streaming;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Parser;
using Xena.XPath.Pattern;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Streaming;

/// <summary>
/// Test class for XPathStreamability: a port of go-xslt's
/// <code>internal/xpath/streamability_test.go</code> and <code>streamability_rules_test.go</code>,
/// same cases and expectations.
/// </summary>
[TestClass]
public sealed class XPathStreamabilityTest
{
    private const string NsMy = "urn:my";
    private const string NsF = "urn:f";
    private const string NsG = "urn:g";

    private const string Gm = "grounded/motionless";
    private const string Gc = "grounded/consuming";
    private const string Gf = "grounded/free-ranging";
    private const string Sm = "striding/motionless";
    private const string Sc = "striding/consuming";
    private const string Cm = "crawling/motionless";
    private const string Cc = "crawling/consuming";
    private const string Lm = "climbing/motionless";
    private const string Lc = "climbing/consuming";
    private const string Rf = "roaming/free-ranging";

    private static readonly XdmQName VarN = new XdmQName("n");
    private static readonly XdmQName VarM = new XdmQName("m");

    private static readonly StaticContext Sctx = CreateStaticContext();

    private static StaticContext CreateStaticContext()
    {
        FunctionLibrary lib = FunctionLibrary.CreateDefault();
        XPathFunction dummy = (ctx, args) => XdmSequence.Empty;
        // The XSLT functions the expressions use; the XSLT layer registers them
        lib.Register(XdmConstants.NsFn, "current", "() as item()", dummy, true);
        lib.Register(XdmConstants.NsFn, "current-group", "() as item()*", dummy, true);
        lib.Register(XdmConstants.NsFn, "current-grouping-key", "() as xs:anyAtomicType*", dummy, true);
        lib.Register(XdmConstants.NsFn, "copy-of", "() as item()*", dummy, true);
        lib.Register(XdmConstants.NsFn, "copy-of", "(item()*) as item()*", dummy);
        lib.Register(XdmConstants.NsFn, "accumulator-before", "(xs:string) as item()*", dummy, true);
        lib.Register(XdmConstants.NsFn, "accumulator-after", "(xs:string) as item()*", dummy, true);
        lib.Register(XdmConstants.NsFn, "key", "(xs:string, xs:anyAtomicType*) as node()*", dummy, true);
        // Functions outside the catalogue of section 19.8.9
        lib.Register(XdmConstants.NsFn, "unknown-function", "(item()*) as item()*", dummy);
        lib.Register(NsMy, "unknownFunction", "(item()*) as item()*", dummy);
        lib.Register(NsMy, "f", "(item()*) as item()*", dummy);
        lib.Register(NsMy, "current-group", "() as item()*", dummy);
        lib.Register(NsG, "other", "(item()*) as item()*", dummy);
        foreach (var name in new string[] { "zero", "min", "nodes", "absorb", "inspect", "filter", "asc", "shallow", "deep", "attrs", "bad" })
        {
            lib.Register(NsF, name, "() as item()*", dummy);
            lib.Register(NsF, name, "(item()*) as item()*", dummy);
            lib.Register(NsF, name, "(item()*, item()*) as item()*", dummy);
        }
        StaticContext ret = new StaticContext();
        ret.SetFunctionLibrary(lib);
        ret.DeclareNamespace("my", NsMy);
        ret.DeclareNamespace("f", NsF);
        ret.DeclareNamespace("g", NsG);
        foreach (var var in new string[] { "v", "f", "g", "i", "x", "s", "n", "m", "other", "status-codes", "status", "doc", "pnum" })
            ret.DeclareVariable(new XdmQName(var));
        return ret;
    }

    private static IExpr ParseImpl(string expr)
    {
        return XPathParser.Parse(expr, Sctx);
    }

    private static XsltPattern ParsePattern(string pattern)
    {
        return XsltPatternParser.Parse(pattern, Sctx);
    }

    private static string Classify(string expr, StreamContext ctx)
    {
        return XPathStreamability.GetStreamability(ParseImpl(expr), ctx).ToString();
    }

    private static void RunImpl(StreamContext ctx, params string[] cases)
    {
        List<string> errors = new();
        for (int i = 0; i < cases.Length; i += 2)
        {
            string expr = cases[i];
            string expected = cases[i + 1];
            string actual = Classify(expr, ctx);
            if (!expected.Equals(actual))
                errors.Add(expr + ": got " + actual + ", want " + expected);
        }
        if ((errors.Count != 0))
            Assert.Fail(string.Join("\n", errors));
    }

    private static StreamContext StridingImpl()
    {
        return new StreamContext(Posture.Striding);
    }

    /// <summary>
    /// The worked examples of sections 19.7, 19.8.8.7 and 19.8.8.8, evaluated with the striding
    /// context posture of a streamable template rule.
    /// </summary>
    [TestMethod]
    public void TestPostureSweepTable()
    {
        RunImpl(StridingImpl(),
                    // The table of posture/sweep combinations of section 19.7
                    "name()", Gm, "string(title)", Gc, "parent::*", Lm, "child::x/ancestor::y", Lc, "@status", Sm, "child::*", Sc, "descendant::*", Cc, "preceding::*", Rf,
                    // The worked path examples of section 19.8.8.7
                    "a/b/c", Sc, "a/descendant::c", Cc, "../@status", Sm, "section//head", Cc, "section//head[1]", Rf, "copy-of(.)//a/following-sibling::*", Gc,
                    // The descendant-with-numeric-predicate clause of section 19.8.8.8
                    "descendant::section[1]", Sc,
                    // Literals and the context item
                    "3", Gm, ".", Sm, "()", Gm,
                    // Note of section 19.8.1: (@a, @b) is motionless and striding
                    "(@a, @b)", Sm,
                    // Note of section 19.8.1: if (X) then @name else name is streamable
                    "if (@x) then @name else name", Sc,
                    // Section 19.8.9.14: last() is roaming over a striding focus
                    "last()", Rf, "position()", Gm,
                    // Section 19.8.8.1: the "in" clause of a for expression must be
                    // grounded
                    "for $i in 1 to 3 return $i*2", Gm, "for $x in child::section return $x/para", Rf,
                    // The rewrite advice of section 19.8.8.2
                    "exists(child::section[has-children(.)])", Gc,
                    // The union examples of section 19.8.8.4
                    ". | doc('abc.com')//x", Sm, "parent::A | */ancestor::B", Lc, "* | */*", Cc, "child::div | parent::div", Rf,
                    // Section 19.8.9.17: reverse navigates, so it needs a grounded
                    // operand
                    "reverse(ancestor::*)/name()", Rf, "reverse(ancestor::*/name())", Gm,
                    // Section 19.8.9.15: outermost lifts crawling to striding
                    "outermost(descendant::para)", Sc,
                    // The atomization note of section 19.8.5
                    "abs(discount)", Gc,
                    // The streamable example of section 16.2
                    "transactions/transaction[@value >= 0]", Sc);
    }

    /// <summary>Section 19.8.9.18: a leading "/" collapses only over a document node.</summary>
    [TestMethod]
    public void TestAbsolutePathNeedsDocumentContext()
    {
        StreamContext doc = StridingImpl().SetContextDocument(true);
        StreamContext elem = StridingImpl();
        Assert.IsTrue(XPathStreamability.GetStreamability(ParseImpl("/a/b"), doc).IsStreamable);
        Assert.IsFalse(XPathStreamability.GetStreamability(ParseImpl("/a/b"), elem).IsStreamable);
        Assert.IsTrue(XPathStreamability.GetStreamability(ParseImpl("//a"), doc).IsStreamable);
    }

    /// <summary>Not a rule of the specification: the document element as an ancestor, only when asked for.</summary>
    [TestMethod]
    public void TestDocumentElementAncestor()
    {
        RunImpl(StridingImpl(), "/a/@b", Rf, "name(/*)", Rf);
        // As ancestor-or-self::a/@b
        RunImpl(StridingImpl().SetDocumentElementAncestor(true), "/a/@b", Sm, "name(/*)", Gm, "/a", Lm, "/a/b", Rf, "/comment()", Rf, "//a", Rf);
    }

    /// <summary>The safety direction: constructs with no rule, or none provable, are not streamable.</summary>
    [TestMethod]
    public void TestFailsClosed()
    {
        foreach (var expr in new string[] { "my:unknownFunction(a)", "let $x := . return $x/a", "[a, b]", "map{'k': a}", "some $x in child::s satisfies has-children($x)", "a/following::b",
                                                                                            // Note of section 19.8.1: two streamed operands
                                                                                            "count((.., *))" })
            Assert.IsFalse(XPathStreamability.GetStreamability(ParseImpl(expr), StridingImpl()).IsStreamable, expr);
    }

    /// <summary>The two example lists of section 19.8.10.</summary>
    [TestMethod]
    public void TestPatterns()
    {
        foreach (var pattern in new string[] { "/", "*", "/*", "p", "p|q", "p/q", "p[@status='red']", "p[base-uri()]", "p[@class or @style]", "p[@status]", "p[@class | @style]", "p[contains(@class, ':')]", "p[substring-after(@class, ':')]", "p[ancestor::*[@xml:lang]]", "text()[starts-with(., '$')]", "@price", "@price[starts-with(., '$')]", "//p/text()[. = 'Introduction']", "document-node(element(html))" })
            Assert.AreEqual(Gm, XPathStreamability.GetPatternStreamability(ParsePattern(pattern), StridingImpl()).ToString(), pattern);
        foreach (var pattern in new string[] { "id('abc')", "p[b]", "p[. = 'Introduction']", "p[starts-with(., '$')]", "p[preceding-sibling::p[1] = '']", "p[1]", "p[position() gt 2]", "p[last()]", "p[data(@status)]" })
            Assert.AreEqual(Rf, XPathStreamability.GetPatternStreamability(ParsePattern(pattern), StridingImpl()).ToString(), pattern);
    }

    /// <summary>The general streamability rules of section 19.8.1, one clause at a time.</summary>
    [TestMethod]
    public void TestGeneralRules()
    {
        Posture g = Posture.Grounded;
        Posture s = Posture.Striding;
        Posture c = Posture.Crawling;
        Posture l = Posture.Climbing;
        Posture r = Posture.Roaming;
        Sweep m = Sweep.Motionless;
        Sweep k = Sweep.Consuming;
        Sweep f = Sweep.FreeRanging;
        StreamUsage a = StreamUsage.Absorption;
        StreamUsage i = StreamUsage.Inspection;
        StreamUsage t = StreamUsage.Transmission;
        StreamUsage n = StreamUsage.Navigation;
        Dictionary<string, List<StreamOperand>> cases = new();
        Dictionary<string, string> expected = new();
        cases["no operands"] = new();
        expected["no operands"] = Gm;
        cases["free-ranging operand"] = [new StreamOperand(g, f, i)];
        expected["free-ranging operand"] = Rf;
        cases["roaming operand"] = [new StreamOperand(r, m, i)];
        expected["roaming operand"] = Rf;
        cases["grounded keeps its sweep"] = [new StreamOperand(g, k, n)];
        expected["grounded keeps its sweep"] = Gc;
        cases["climbing absorption"] = [new StreamOperand(l, m, a)];
        expected["climbing absorption"] = Rf;
        cases["climbing absorption of childless"] = [new StreamOperand(l, m, a).WithChildless(true)];
        expected["climbing absorption of childless"] = Gm;
        cases["striding absorption"] = [new StreamOperand(s, m, a)];
        expected["striding absorption"] = Gc;
        cases["crawling absorption"] = [new StreamOperand(c, k, a)];
        expected["crawling absorption"] = Gc;
        cases["striding inspection consuming"] = [new StreamOperand(s, k, i)];
        expected["striding inspection consuming"] = Gc;
        cases["striding inspection motionless"] = [new StreamOperand(s, m, i)];
        expected["striding inspection motionless"] = Gm;
        cases["navigation of a streamed node"] = [new StreamOperand(s, m, n)];
        expected["navigation of a streamed node"] = Rf;
        cases["transmission keeps posture"] = [new StreamOperand(c, k, t)];
        expected["transmission keeps posture"] = Cc;
        cases["transmission motionless"] = [new StreamOperand(l, m, t)];
        expected["transmission motionless"] = Lm;
        cases["higher-order consuming"] = [new StreamOperand(s, k, t).WithHigherOrder(true)];
        expected["higher-order consuming"] = Rf;
        cases["higher-order motionless"] = [new StreamOperand(s, m, i).WithHigherOrder(true)];
        expected["higher-order motionless"] = Gm;
        cases["two consuming"] = [new StreamOperand(s, k, a), new StreamOperand(s, k, a)];
        expected["two consuming"] = Rf;
        cases["two motionless transmissions, one posture"] = [new StreamOperand(s, m, t), new StreamOperand(s, m, t)];
        expected["two motionless transmissions, one posture"] = Sm;
        cases["two motionless transmissions, two postures"] = [new StreamOperand(s, m, t), new StreamOperand(l, m, t)];
        expected["two motionless transmissions, two postures"] = Rf;
        cases["choice group"] = [new StreamOperand(s, k, t).WithChoice(1), new StreamOperand(s, m, t).WithChoice(1)];
        expected["choice group"] = Sc;
        cases["choice group with a grounded member"] = [new StreamOperand(c, k, t).WithChoice(1), new StreamOperand(g, k, a).WithChoice(1)];
        expected["choice group with a grounded member"] = Cc;
        cases["choice group, different streamed postures"] = [new StreamOperand(s, k, t).WithChoice(1), new StreamOperand(l, m, t).WithChoice(1)];
        expected["choice group, different streamed postures"] = Rf;
        cases["two choice groups"] = [new StreamOperand(s, k, t).WithChoice(1), new StreamOperand(s, k, t).WithChoice(2)];
        expected["two choice groups"] = Rf;
        cases["one consuming among motionless"] = [new StreamOperand(g, m, a), new StreamOperand(s, k, t), new StreamOperand(s, m, i)];
        expected["one consuming among motionless"] = Sc;

        foreach (var entry in cases)
        {
            string got = XPathStreamability.ApplyGeneralRules(entry.Value).ToString();
            Assert.AreEqual(expected.GetValueOrDefault(entry.Key), got, entry.Key);
            var definite = new StrongBox<bool>(false);
            string got2 = XPathStreamability.ApplyGeneralRules(entry.Value, new StreamContext(g).SetDefiniteFlag(definite))
                                                                                          .ToString();
            Assert.AreEqual(got, got2, entry.Key);
        }

        Assert.IsTrue(PostureSweep.IsStreamablePair(c, k));
        Assert.IsFalse(PostureSweep.IsStreamablePair(r, m));
        Assert.IsFalse(PostureSweep.IsStreamablePair(g, f));
    }

    /// <summary>Section 19.4 type-determined usage.</summary>
    [TestMethod]
    public void TestTypeDeterminedUsage()
    {
        Assert.AreEqual(StreamUsage.Inspection, XPathStreamability.GetTypeDeterminedUsage(true, false));
        Assert.AreEqual(StreamUsage.Absorption, XPathStreamability.GetTypeDeterminedUsage(false, true));
        Assert.AreEqual(StreamUsage.Navigation, XPathStreamability.GetTypeDeterminedUsage(false, false));

        // The SeqType overload (not in go-xslt, which does this on type strings in
        // its XSLT layer)
        Assert.AreEqual(StreamUsage.Navigation, XPathStreamability.GetTypeDeterminedUsage((SeqType?)null));
        Assert.AreEqual(StreamUsage.Navigation, XPathStreamability.GetTypeDeterminedUsage(SeqType.Any));
        Assert.AreEqual(StreamUsage.Absorption, XPathStreamability.GetTypeDeterminedUsage(SeqType.Of(ItemType.Atomic(AtomicType.String), Occurrence.ZeroOrOne)));
        Assert.AreEqual(StreamUsage.Inspection, XPathStreamability.GetTypeDeterminedUsage(XPathParser.ParseSequenceType("map(*)", Sctx)));
        Assert.AreEqual(StreamUsage.Inspection, XPathStreamability.GetTypeDeterminedUsage(XPathParser.ParseSequenceType("function(*)+", Sctx)));
        Assert.AreEqual(StreamUsage.Navigation, XPathStreamability.GetTypeDeterminedUsage(XPathParser.ParseSequenceType("element()*", Sctx)));
    }

    /// <summary>
    /// The worked examples of section 19.8.2 and the proforma table of section 19.8.8 (A = absorption,
    /// I = inspection, T = transmission, N = navigation), striding element context.
    /// </summary>
    [TestMethod]
    public void TestOperatorProformas()
    {
        RunImpl(StridingImpl(),
                    // Section 19.8.2
                    "2 + 2", Gm, "price * 2", Gc, "price - discount", Rf, "price * @discount", Gc, "count(a/b/c)", Gc, "a//c", Cc,
                    // A + A, -A, A to A, A || A, A = A, A eq A, cast/castable
                    "-price", Gc, "+@a", Gm, "1 to 3", Gm, "1 to count(*)", Gc, "'a' || b", Gc, "@a || @b", Gm, "a || b", Rf, "@a = 'x'", Gm, "a eq 'x'", Gc, "a idiv @b", Gc, "a cast as xs:integer", Gc, "@a castable as xs:integer", Gm,
                    // I and I, I or I
                    "@a and @b", Gm, "exists(a) or @b", Gc, "a or b", Rf,
                    // I is I (Note 1 of section 19.8.8)
                    ". is ..", Gm, ". << child::x", Gc,
                    // T, T
                    "(@a, @b)", Sm, "(1, a)", Sc, "(a, @b)", Rf, "()", Gm, "'s'", Gm,
                    // Section 19.8.8.4
                    "a | b", Cc, "@a | @b", Cm, ". | following-sibling::*", Rf, ".. | *", Rf, "(1, 2)[1] | a", Sc,
                    // Section 19.8.8.5: inspection, except a document-node(element())
                    // test
                    "a instance of element()*", Gc, ". instance of element(E)*", Gm, ". instance of document-node(element(a))", Gc,
                    // Section 19.8.8.6
                    ". treat as document-node(element(a))", Rf, "a treat as element()*", Sc,
                    // Section 19.8.8.3: a choice operand group of transmissions
                    "if (@a) then b else c", Sc, "if (@x) then @name else 'n'", Sm, "if (a) then b else c", Rf, "if (@x) then b else ..", Rf,
                    // Section 19.8.8.1
                    "for $i in 1 to 3 return salary", Rf, "for $i in 1 to 3 return name(ancestor::x[$i])", Gm, "for $e in copy-of(emp) return $e/salary", Gc, "for $x in child::section return $x/para", Rf,
                    // let $var := N return T
                    "let $x := 1 return @a", Sm, "let $x := @a return 1", Rf, "let $x := count(a) return $x + 1", Gc,
                    // Section 19.8.8.2
                    "some $i in 1 to 3 satisfies author[$i] eq \"Kay\"", Rf, "some $i in 1 to 3 satisfies @grade = $i", Gm, "every $e in emp/salary/number(.) satisfies $e gt 10000", Gc,
                    // Section 19.8.8.7: posture of the right operand, sweep the wider
                    "a ! @b", Sc, "@a ! string(.)", Gm, "a ! (. + 1)", Gc, "(1, 2) ! .", Gm,
                    // Section 19.8.8.16
                    "function($x) { $x + 1 }", Gm,
                    // Section 19.8.8.15
                    "name#0", Rf, "upper-case#1", Gm, "position#0", Rf, "root#0", Rf, "normalize-space#0", Rf, "root#1", Gm, "normalize-space#1", Gm,
                    // SquareArrayConstructor [N, N]
                    "[1, 'x']", Gm, "[@a]", Rf, "array{@a}", Rf, "array{}", Gm,
                    // Sections 19.8.8.17 / 19.8.4.24: key absorption, value navigation
                    "map{'k': 1}", Gm, "map{'k': @a}", Rf, "map{}", Gm,
                    // Section 19.8.8.18
                    "map{'a': 1}?a", Gm, "map{'a': 1}?*", Gm, "?k", Gm, "map{'a': 1}?(@a)", Gm, "map{'a': 1}?(a)", Gc,
                    // Section 19.8.8.11: no signature, navigation; a map, absorption
                    "$f(@a)", Rf, "$f(1)", Gm, "map{'a': 1}(@a)", Gm, "map{'a': 1}(a)", Gc, "[1](1)", Gm,
                    // Section 19.8.8.14 ArrowExpr: X => F(Y) is F(X, Y)
                    "@a => string()", Gm, "a => string()", Gc, "a => count() => string()", Gc, "@a => $f()", Rf, "1 => $f()", Gm);
    }

    /// <summary>The table of section 19.8.8.9 with its special clauses, and the path rules of section 19.8.8.8.</summary>
    [TestMethod]
    public void TestAxisSteps()
    {
        RunImpl(StridingImpl(), "self::x", Sm, "@a", Sm, "namespace::*", Sm, "..", Lm, "ancestor::x", Lm, "ancestor-or-self::x", Lm, "child::x", Sc, "descendant::x", Cc, "descendant-or-self::node()", Cc, "descendant::text()", Sc, "descendant::comment()", Sc, "descendant::processing-instruction()", Sc, "following-sibling::x", Rf, "preceding-sibling::x", Rf, "following::x", Rf,
                    // The numeric, focus-free predicate clause
                    "descendant::section[1]", Sc, "descendant::section[$i + 1]", Sc, "descendant::section[count($x)]", Sc, "descendant::section[-1]", Sc, "descendant::section[1 to 2]", Sc, "descendant::section[position()]", Cc, "descendant::section[b]", Rf, "descendant::section[@a]", Cc,
                    // ... only where the other predicates are motionless
                    "descendant::section[following::x][1]", Rf, "descendant::section[1][preceding::q]", Rf, "descendant::section[string(.) = 'x'][1]", Rf, "descendant::section[@a][1]", Sc,
                    // Predicates must be motionless
                    "*[@a = 1]", Sc, "*[b]", Rf, "*[1]", Sc, "@a[. = 'x']", Sm, "text()[. = 'x']", Sc,
                    // Section 19.8.8.8: climbing, then downwards
                    "ancestor::x/self::y", Lm, "ancestor::x/@y", Sm, "ancestor::x/namespace::*", Sm, "../b", Rf, "ancestor::x/descendant::y", Rf,
                    // Crawling context for the next step
                    "descendant::x/@a", Sc, "descendant::x/self::y", Cc, "descendant::x/self::text()", Sc, "descendant::x/..", Lc, "descendant::x/following::y", Rf,
                    // Worked notes of section 19.8.8.8
                    "a/@code", Sc, "./@code", Sm, "./a", Sc, "a/following::b", Rf, "./.", Sm, "text()/..", Lc,
                    // Scanning expressions
                    "self::node()//section/head", Cc, "descendant::section/head", Cc, "section//head/text()", Sc, "section//head[@a]", Cc, "section//head[b]", Rf, "section//head[position() = 1]", Rf, "section//head/following::p", Rf, "(a|b)//c", Cc,
                    // A RootedPath can never be a scanning expression
                    "$v//section/head", Gm,
                    // Postfix steps
                    "a/string()", Gc, "a/(@b)", Sc, "a/(b | c)", Cc, "a/name()", Gc, "copy-of(.)//a/following-sibling::*", Gc,
                    // Filter expressions of section 19.8.8.10
                    "(descendant::x)[1]", Sc, "(descendant::x)[$i + 1]", Sc, "(descendant::x)[@a]", Cc, "(descendant::x)[b]", Rf, "(a)[position() = 1]", Sc, "$s[child::*]", Gm, "(1, 2, 3)[. > 1]", Gm,
                    // Grounded start
                    "copy-of(.)/a/b", Gc, "(1, 2)/string()", Gm);
        // Context postures other than striding
        RunImpl(new StreamContext(Posture.Grounded), "a/b", Gm, "following::x", Gm, "/a", Gm, "last()", Gm, "root()", Gm, "name#0", Gm);
        RunImpl(new StreamContext(Posture.Roaming), "a", Rf, "last()", Rf);
        RunImpl(new StreamContext(Posture.Climbing), "*", Rf, "self::x", Lm, "@a", Sm, "..", Lm, "last()", Gm, "/a", Rf);
        RunImpl(new StreamContext(Posture.Crawling), "*", Rf, "descendant::x", Rf, "self::x", Cm, "self::text()", Sm, "@a", Sm, "ancestor::x", Lm, "last()", Rf, "(.)[1]", Sm);
        // Section 19.8.9.18: a leading "/" over a document node in striding posture
        RunImpl(StridingImpl().SetContextDocument(true), "/", Sm, "/a", Sc, "//section/head", Cc, "(//x)[3]", Sc, "(//x)[1 to 5]", Sc, "root()", Sm, "(/a|/b)//c", Cc);
    }

    /// <summary>The per-function rules of section 19.8.9.</summary>
    [TestMethod]
    public void TestBuiltinFunctions()
    {
        RunImpl(StridingImpl(),
                    // Inspection and absorption defaults of the zero-arity forms
                    "name()", Gm, "local-name(..)", Gm, "string()", Gc, "data()", Gc, "string(@a)", Gm, "normalize-space()", Gc, "string-length()", Gc, "generate-id()", Gm, "has-children()", Gm, "concat(@a, @b, @c)", Gm, "concat(a, b)", Rf, "xs:integer(a)", Gc, "xs:integer(@a)", Gm, "math:sqrt(a)", Gc, "true()", Gm, "count(a)", Gc, "boolean(@a)", Gm, "id('x')", Rf, "key('k', 'v')", Rf,
                    // Sections 19.8.9.14/.16
                    "last()", Rf, "position()", Gm, "current-grouping-key()", Gm,
                    // The maximum-cardinality-one clause of section 19.8.1
                    "head(descendant::x)", Sc, "exactly-one(descendant::x)", Sc, "zero-or-one(descendant::x)", Sc, "tail(descendant::x)", Cc, "head(@a)", Sm, "head(a)", Sc, "subsequence(a, 1, 2)", Sc, "insert-before(a, 1, 'x')", Sc, "trace(a, 'x')", Sc, "unordered(descendant::x)", Cc,
                    // Sections 19.8.9.15/.13/.17
                    "outermost(descendant::para)", Sc, "outermost(@a)", Sm, "outermost(descendant::x/following::y)", Rf, "innermost(descendant::para)", Rf, "innermost(copy-of(.)//x)", Gc, "reverse(*)", Rf, "reverse((1, 2))", Gm,
                    // Higher-order functions: the first argument is navigation
                    "filter(*, function($x) { true() })", Rf, "for-each((1, 2), function($x) { $x })", Gm, "fold-left((1, 2), 0, function($a, $b) { $a + $b })", Gm,
                    // Maps and arrays
                    "map:get(map{}, @a)", Gm, "map:get(map{}, a)", Gc, "map:size(map{})", Gm, "array:size([1])", Gm,
                    // Section 19.8.9.18
                    "root()", Lm, "root(.)", Lm, "root(a)", Lc, "root(copy-of(.))", Gc,
                    // Sections 19.8.9.1/.2
                    "accumulator-before('a')", Gm, "accumulator-after('a')", Gc,
                    // Section 19.8.9.4: no containing xsl:for-each-group
                    "current-group()", Rf,
                    // fn:current() defaults to the striding focus of the instruction
                    "current()", Sm,
                    // Unknown and extension functions fail closed
                    "my:f(a)", Rf, "unknown-function(1)", Rf,
                    // Partial applications of section 19.8.8.14
                    "function-lookup(?, 0)", Rf, "substring(?, 1)", Gm, "substring(?, string(a))", Gc);
        // xs:integer(1, 2) is rejected by the parser (XPST0017), so the AST is
        // built by hand: a constructor function takes exactly one argument
        IExpr badConstructor = new IExpr.FunctionCallExpr(new XdmQName(XdmConstants.NsXs, "integer"), [new IExpr.LiteralExpr(XdmAtomic.Integer(BigInteger.One)), new IExpr.LiteralExpr(XdmAtomic.Integer(new BigInteger(2)))]);
        Assert.AreEqual(Rf, XPathStreamability.GetStreamability(badConstructor, StridingImpl()).ToString());

        RunImpl(new StreamContext(Posture.Grounded), "function-lookup(?, 0)", Gm, "accumulator-after('a')", Gm);

        // accumulator-after per the later clauses of section 19.8.9.1
        Assert.AreEqual(Gm, Classify("accumulator-after('a')", StridingImpl().SetContextChildless(true)));
        Assert.AreEqual(Gf, Classify("accumulator-after('a')", StridingImpl().SetAccumulatorPhase(AccumulatorRulePhase.Start)));
        Assert.AreEqual(Gm, Classify("accumulator-after('a')", StridingImpl().SetAccumulatorPhase(AccumulatorRulePhase.End)));
        Assert.AreEqual(Gm, Classify("accumulator-after('a')", StridingImpl().SetAccumulatorAfterConsumed(true)));
        Assert.AreEqual(Gf, Classify("accumulator-after('a')", StridingImpl().SetFocusReset(true)));
        // Inside a predicate the focus-setting container is not the instruction's
        Assert.AreNotEqual(Gm, Classify("(a)[accumulator-after('x') = 1]", StridingImpl()));
        // The accumulator name must be motionless (both functions)
        foreach (var expr in new string[] { "accumulator-before(string(a))", "accumulator-after(string(a))" })
            Assert.IsFalse(XPathStreamability.GetStreamability(ParseImpl(expr), StridingImpl()).IsStreamable, expr);

        // current-group(): the posture of the population (section 19.8.9.4)
        RunImpl(StridingImpl().SetGroupPosture(Posture.Grounded), "current-group()", Gm, "count(current-group())", Gm);
        RunImpl(StridingImpl().SetGroupPosture(Posture.Striding), "current-group()", Sc);
        RunImpl(StridingImpl().SetCurrentPosture(Posture.Grounded), "current()", Gm, "(20 to 21)[. gt current()]", Gm);
    }

    /// <summary>A stylesheet-function resolver for the call-site rules of section 19.8.5.</summary>
    private static StreamFunctionResolver CreateResolver()
    {
        Dictionary<string, StreamFunctionSignature> map = new();
        map["zero"] = Sig(StreamFunctionCategory.Unclassified, false);
        map["min"] = Sig(StreamFunctionCategory.Unclassified, false, StreamUsage.Absorption, StreamUsage.Absorption);
        map["nodes"] = Sig(StreamFunctionCategory.Unclassified, true, StreamUsage.Navigation);
        map["absorb"] = Sig(StreamFunctionCategory.Absorbing, true, StreamUsage.Navigation, StreamUsage.Navigation);
        map["inspect"] = Sig(StreamFunctionCategory.Inspection, true, StreamUsage.Navigation);
        map["filter"] = Sig(StreamFunctionCategory.Filter, true, StreamUsage.Navigation);
        map["asc"] = Sig(StreamFunctionCategory.Ascent, true, StreamUsage.Navigation, StreamUsage.Absorption);
        map["shallow"] = Sig(StreamFunctionCategory.ShallowDescent, true, StreamUsage.Navigation, StreamUsage.Absorption);
        map["deep"] = Sig(StreamFunctionCategory.DeepDescent, true, StreamUsage.Navigation, StreamUsage.Absorption);
        map["attrs"] = Sig(StreamFunctionCategory.ShallowDescent, false, StreamUsage.Navigation);
        // Like the go resolver, the arity is not checked
        return (name, arity) => NsF.Equals(name.NamespaceUri) ? map.GetValueOrDefault(name.LocalName) : null;
    }

    private static StreamFunctionSignature Sig(StreamFunctionCategory category, bool nodes, params StreamUsage[] usages)
    {
        return new StreamFunctionSignature(category, usages, StreamUsage.Transmission, nodes, category != StreamFunctionCategory.Unclassified);
    }

    /// <summary>The call-site rules of section 19.8.5 per category.</summary>
    [TestMethod]
    public void TestStylesheetFunctions()
    {
        StreamFunctionResolver funcs = CreateResolver();
        StreamContext ctx = StridingImpl().SetFunctionResolver(funcs);
        RunImpl(ctx, "f:zero()", Gm,
                    // The f:min example of section 19.8.5.1: two consuming arguments are
                    // not streamable, two attributes are
                    "f:min(price, discount)", Rf, "f:min(@a, @b)", Gm, "f:min(price, 1)", Gc, "f:nodes(a)", Rf, "f:nodes(copy-of(a))", Gc,
                    // Section 19.8.5.2: absorption of the first argument; crawling is out
                    "f:absorb(a, 1)", Gc, "f:absorb(descendant::a, 1)", Rf, "f:absorb(copy-of(a), b)", Rf, "f:absorb(., copy-of(b))", Rf, "f:absorb(., 1)", Gc,
                    // Section 19.8.5.3
                    "f:inspect(.)", Gm, "f:inspect(a)", Gc,
                    // Section 19.8.5.4: the call has the posture and sweep of its argument
                    "f:filter(a)", Sc, "f:filter(@a)", Sm,
                    // Section 19.8.5.7: the general rules give a grounded P0 for an inspected
                    // operand, which would make the ancestors grounded; they are climbing
                    "f:asc(.)", Lm, "f:asc(a)", Rf, "f:asc(., 1)", Lm, "f:asc(.)/@id", Sm, "f:asc(.)/*", Rf,
                    // Sections 19.8.5.5/.6
                    "f:shallow(., 1)", Sc, "f:deep(., 1)", Cc, "f:shallow(a, 1)", Sc, "f:shallow(a, string(b))", Rf, "f:shallow(descendant::a, 1)", Rf, "f:shallow(., b)", Sc, "f:shallow(., @b)", Sc, "f:shallow(copy-of(.), 1)", Gc, "f:shallow(., ..)", Rf, "f:attrs(.)", Sm, "f:shallow(@a, 1)", Sm,
                    // Partial applications of section 19.8.8.14
                    "f:absorb(., ?)", Rf, "f:absorb(?, 1)", Gm, "f:min(?, @a)", Gm, "f:min(?, a)", Gc,
                    // Not known to the resolver: an extension function
                    "g:other(.)", Rf,
                    // Arrow form
                    ". => f:filter()", Sm);
        // go-xslt also checks that an unknown category (99) fails closed; the Java
        // enum has no such value, and the switch over it is exhaustive

        // Not in go-xslt: the result type of a stylesheet function is unknown, so
        // it is not childless, and string() of a filter call on the context
        // element has to read the subtree (go-xslt answers grounded/motionless)
        Assert.AreEqual(Gc, Classify("string(f:filter(.))", ctx));
        Assert.IsFalse(XPathStreamability.IsChildless(ParseImpl("f:filter(.)")));

        Assert.IsTrue(XPathStreamability.UsesDeclaredStreamableFunction(ParseImpl("count(f:absorb(.)) + a => f:shallow(1)"), funcs));
        foreach (var expr in new string[] { "a => f:shallow(1)", "f:deep(.)" })
            Assert.IsTrue(XPathStreamability.UsesDeclaredStreamableFunction(ParseImpl(expr), funcs), expr);
        foreach (var expr in new string[] { "f:min(1, 2)", "a => count()", ". => $g()", "count(a)" })
            Assert.IsFalse(XPathStreamability.UsesDeclaredStreamableFunction(ParseImpl(expr), funcs), expr);
        Assert.IsFalse(XPathStreamability.UsesDeclaredStreamableFunction(ParseImpl("count(f:absorb(.)) + a => f:shallow(1)"), null));
        Assert.IsFalse(XPathStreamability.UsesDeclaredStreamableFunction(null, funcs));
        Assert.IsFalse(XPathStreamability.UsesFunction(null, "x"));
        Assert.AreEqual(Gm, XPathStreamability.GetStreamability(null, ctx).ToString());
    }

    private static StreamContext StreamingParamContext()
    {
        return StridingImpl().AddStreamingParam(VarN)
                                              .SetStreamingParamPosture(Posture.Striding)
                                              .SetStreamingParamSweep(Sweep.Motionless);
    }

    /// <summary>
    /// References to a streaming parameter (sections 19.8.8.12 and 19.8.5) and inline functions
    /// closing over one (section 19.8.8.16).
    /// </summary>
    [TestMethod]
    public void TestStreamingParameter()
    {
        StreamContext ctx = StreamingParamContext();
        RunImpl(ctx, "$n", Sm, "$n/a", Sc, "$other", Gm, "function() { $n }", Rf, "function() { $other }", Gm, "for $i in 1 to 2 return $n", Rf,
                    // The counter-example of section 19.8.8.10
                    "$s[$n = 2]", Rf,
                    // Note of section 19.8.8.8: $node//section/head is not a scanning
                    // expression
                    "$n/(descendant::section/head)", Cc);
        // Ascent: references are climbing
        Assert.AreEqual(Lm, Classify("$n", StreamingParamContext().SetStreamingParamPosture(Posture.Climbing)));
        // A repeatable reference in a higher-order operand stays motionless
        Assert.AreEqual(Gm, Classify("for $i in 1 to 2 return name($n)", StreamingParamContext().SetStreamingParamRepeatable(true)));
        // The pattern rule (section 19.8.10, third bullet)
        Assert.IsFalse(XPathStreamability.GetPatternStreamability(ParsePattern("p[@a = $n]"), StreamingParamContext().SetStreamingParamRepeatable(true))
                                                                      .IsStreamable);
        // A parameter registered without a posture fails closed
        Assert.AreEqual(Rf, Classify("$n", StridingImpl().AddStreamingParam(VarN)));
        Assert.AreEqual(Rf, Classify("$n", StridingImpl().AddStreamingParam(VarN).SetStreamingParamPosture(Posture.Grounded)));
        // A variable known to hold a map: the absorption note of section 19.8.8.11
        RunImpl(StridingImpl().AddMapArrayVariable(VarM), "$m(@type)", Gm, "$m(a)", Gc, "$f(@type)", Rf);
        // getAsInHigherOrder marks the context as inside a repeated operand
        StreamContext higherOrder = StreamingParamContext().AsInHigherOrder;
        Assert.IsTrue(higherOrder.IsInHigherOrder);
        Assert.AreSame(higherOrder, higherOrder.AsInHigherOrder);
        Assert.AreEqual(Rf, Classify("$n", higherOrder));
    }

    /// <summary>
    /// The definite flag is raised by rules the Recommendation states unconditionally and left alone
    /// where the analysis merely declines.
    /// </summary>
    [TestMethod]
    public void TestDefinite()
    {
        object[] cases = { "last()",
            true,
                                                              // two consuming operands
                                                              "price - discount",
                                                                  true,
                                                              // Section 19.8.8.6
                                                              ". treat as document-node(element(a))",
                                                                  true,
                                                              // non-motionless predicate
                                                              "*[b]",
                                                                  true,
                                                              // Section 19.8.8.10
                                                              "(a)[b]",
                                                                  true,
                                                              // Section 19.8.9.4
                                                              "current-group()",
                                                                  true,
                                                              // navigation stated by section 19.8.9.17
                                                              "reverse(*)",
                                                                  true,
                                                              // higher-order consuming
                                                              "for $i in 1 to 3 return salary",
                                                                  true,
                                                              // climbing absorption
                                                              "string(..)",
                                                                  true,
                                                              // grounded: nothing to report
                                                              "$v//section/head",
                                                                  false,
                                                                  "(1, 2)[1]//section/head",
                                                                  false,
                                                              // unknown function
                                                              "my:f(a)",
                                                                  false,
                                                              // table default
                                                              "a/following::b",
                                                                  false,
                                                              // navigation fall-back
                                                              "let $x := @a return 1",
                                                                  false,
                                                              // Section 19.8.4.24 navigation
                                                              "map{'k': @a}",
                                                                  true };
        for (int i = 0; i < cases.Length; i += 2)
        {
            string expr = (string)cases[i];
            var definite = new StrongBox<bool>(false);
            XPathStreamability.GetStreamability(ParseImpl(expr), StridingImpl().SetDefiniteFlag(definite));
            Assert.AreEqual(cases[i + 1], definite.Value, expr);
        }

        // A RootedPath start reports its non-scanning verdict when roaming
        var rootedDefinite = new StrongBox<bool>(false);
        StreamContext ctx = StreamingParamContext().SetDefiniteFlag(rootedDefinite);
        Assert.AreEqual(Rf, XPathStreamability.GetStreamability(ParseImpl("$n//section/head[1]"), ctx).ToString());
        Assert.IsTrue(rootedDefinite.Value, "$n//section/head[1]: a RootedPath is never a scanning expression");
        rootedDefinite.Value = false;
        XPathStreamability.GetStreamability(ParseImpl("(1 to 2, a)//section/head"), ctx);
        // Must not fail without a flag
        StridingImpl().MarkDefinite();
    }

    /// <summary>Extends the examples of section 19.8.10.</summary>
    [TestMethod]
    public void TestPatternsMore()
    {
        foreach (var pattern in new string[] { "p[@status = $status-codes[1]]", "p[@code = $status[last()]]", "(p|q)[@a]", "(p except q)[@a]", "(p intersect q)", "p/q[@a]", "text()[. = current()]", "@a[. = current()]", "p//q", "node()", "p[@a][@b]" })
            Assert.AreEqual(Gm, XPathStreamability.GetPatternStreamability(ParsePattern(pattern), StridingImpl()).ToString(), pattern);
        foreach (var pattern in new string[] { "$doc//p", "(p|q)[1]", "(p|q)[b]", "p[function-lookup(xs:QName('fn:true'), 0)()]", "p[position()]", "p[. = current()]", "key('k', 'v')", "doc('x')//p", "(p|$v)[@a]", "p[@a][b]", "p/q[last()]" })
            Assert.AreEqual(Rf, XPathStreamability.GetPatternStreamability(ParsePattern(pattern), StridingImpl()).ToString(), pattern);
        Assert.AreEqual(Gm, XPathStreamability.GetPatternStreamability((XsltPattern?)null, StridingImpl()).ToString());
        Assert.AreEqual(Gm, XPathStreamability.GetPatternStreamability((IExpr?)null, StridingImpl()).ToString());
    }

    /// <summary>The predicate patterns ".[p]", which go-xslt maps to a self::node() step.</summary>
    [TestMethod]
    public void TestPredicatePatterns()
    {
        foreach (var pattern in new string[] { ".", ".[@a]", ".[@a][name() = 'x']" })
            Assert.AreEqual(Gm, XPathStreamability.GetPatternStreamability(ParsePattern(pattern), StridingImpl()).ToString(), pattern);
        foreach (var pattern in new string[] { ".[b]", ".[1]", ".[. = 'x']" })
            Assert.AreEqual(Rf, XPathStreamability.GetPatternStreamability(ParsePattern(pattern), StridingImpl()).ToString(), pattern);
    }

    private static IExpr PatternExprImpl(string pattern)
    {
        return ((CompiledXsltPattern)ParsePattern(pattern)).PatternExpr;
    }

    /// <summary>The static "cannot have children" test of section 19.8.1.</summary>
    [TestMethod]
    public void TestChildless()
    {
        object[] patterns = { "@a",
            true,
            "text() | comment()",
            true,
            "a/@b",
            true,
            "processing-instruction()",
            true,
            "namespace::*",
            true,
            "a",
            false,
            "@a | b",
            false,
            ".",
            false,
            "/",
            false,
            "(a|@b)[1]",
            false,
            "$v",
            false,
            "(@a|@b)",
            true };
        for (int i = 0; i < patterns.Length; i += 2)
        {
            string pattern = (string)patterns[i];
            Assert.IsTrue(((bool?) patterns[i + 1]).Value == XPathStreamability.IsPatternChildless(PatternExprImpl(pattern)), pattern);
        }
        Assert.IsFalse(XPathStreamability.IsPatternChildless(null));

        object[] exprs = { "@a",
            true,
            "1",
            true,
            "name()",
            true,
            "1 + 2",
            true,
            "'a' || 'b'",
            true,
            "1 to 2",
            true,
            "@a = 1",
            true,
            "-1",
            true,
            "@a cast as xs:string",
            true,
            ". instance of node()",
            true,
            "map{}",
            true,
            "[]",
            true,
            "function() {1}",
            true,
            "name#1",
            true,
            "$v",
            true,
            "a!@b",
            true,
            "a!b",
            false,
            "@a except @b",
            true,
            "a except @b",
            false,
            "@a | text()",
            true,
            "@a | b",
            false,
            "if (a) then @b else 'x'",
            true,
            "if (a) then b else 'x'",
            false,
            "(@a, 1)",
            true,
            "(@a, b)",
            false,
            "(@a)[1]",
            true,
            "a",
            false,
            ".",
            false,
            "copy-of(.)",
            false,
            "head(@a)",
            false,
            "current()",
            false,
            "a/string()",
            false,
            "/",
            false,
            "()",
            false,
            "$f(1)",
            false };
        for (int i = 0; i < exprs.Length; i += 2)
        {
            string expr = (string)exprs[i];
            Assert.IsTrue(((bool?) exprs[i + 1]).Value == XPathStreamability.IsChildless(ParseImpl(expr)), expr);
        }
        IExpr dot = ParseImpl(".");
        Assert.IsTrue(XPathStreamability.IsChildless(dot, new StreamContext(Posture.Grounded).SetContextChildless(true)));
        Assert.IsFalse(XPathStreamability.IsChildless(dot, new StreamContext(Posture.Grounded)));
        Assert.IsTrue(XPathStreamability.IsChildless(ParseImpl("current()"), new StreamContext(Posture.Grounded).SetCurrentChildless(true)));
        Assert.IsFalse(XPathStreamability.IsChildless(ParseImpl("$n"), new StreamContext(Posture.Grounded).AddStreamingParam(VarN)), "a streaming parameter may hold elements");
        Assert.IsTrue(XPathStreamability.IsChildless(null));
        Assert.IsTrue(XPathStreamability.IsChildless(null, new StreamContext(Posture.Grounded)));
    }

    /// <summary>The call search used for the grouping-function boundary rule of section 19.8.4.</summary>
    [TestMethod]
    public void TestUsesFunction()
    {
        foreach (var expr in new string[] { "current-group()", "count(current-group())", "current-group#0", "a[current-group()]", "(1)[current-group()]", "1 + current-group()", "-current-group()", "a | current-group()", "a except current-group()", "current-group() = 1", "'a' || current-group()", "(1, current-group())", "1 to current-group()", "for $x in 1 return current-group()", "let $x := 1 return current-group()", "some $x in 1 satisfies current-group()", "if (1) then current-group() else 2", "map{1: current-group()}", "[current-group()]", "function() { current-group() }", "map{}?(current-group())", "$f(current-group())", "current-group() instance of item()", "current-group() treat as item()*", "current-group() cast as xs:string", "current-group() => count()", "1 => $f(current-group())", "a ! current-group()", "a/current-group()" })
            Assert.IsTrue(XPathStreamability.UsesFunction(ParseImpl(expr), "current-group"), expr);
        foreach (var expr in new string[] { "count(a)", "current-grouping-key()", "my:current-group()" })
            Assert.IsFalse(XPathStreamability.UsesFunction(ParseImpl(expr), "current-group"), expr);
    }

    private static IExpr ParseNestedNegations(int depth)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < depth; ++i)
            sb.Append("-(");
        sb.Append("@a");
        for (int i = 0; i < depth; ++i)
            sb.Append(')');
        return ParseImpl(sb.ToString());
    }

    /// <summary>
    /// Run a check on a new thread with the given stack size and rethrow what it
    /// failed with: the results of the deep walks depend on the stack of the
    /// thread, which for the test thread differs between runtimes and machines.
    /// </summary>
    private static void RunWithStack(Action check, long stackSize)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                check();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        }, (int)stackSize);
        thread.Start();
        thread.Join();
        if (error != null)
            ExceptionDispatchInfo.Throw(error);
    }

    /// <summary>Expressions nested deeper than XPathStreamability.MAX_DEPTH fail closed.</summary>
    [TestMethod]
    public void TestDeepNestingFailsClosed()
    {
        // Up to the depth limit the walk needs about as much stack as a default
        // thread has (1 MB), so on the test thread the result depends on the
        // machine; XSLT compilations run it on a thread with a large stack
        RunWithStack(XPathStreamabilityTest.CheckDeepNesting, 64L * 1024 * 1024);
    }

    /// <summary>
    /// On a small stack the walk overflows before the depth limit and fails
    /// closed as well, without a definite verdict.
    /// </summary>
    [TestMethod]
    public void TestDeepNestingOnSmallStack()
    {
        // Parsed and the classes initialised on this thread, only the walk runs
        // on the small stack
        IExpr shallow = ParseNestedNegations(1);
        IExpr deep = ParseNestedNegations(XPathStreamability.MaxDepth - 10);
        string shallowText = XPathStreamability.GetStreamability(shallow, StridingImpl()).ToString();
        Assert.AreNotEqual(Rf, shallowText);
        RunWithStack(() => {
            var definite = new StrongBox<bool>(false);
            Assert.AreEqual(Rf, XPathStreamability.GetStreamability(deep, StridingImpl().SetDefiniteFlag(definite)).ToString());
            Assert.IsFalse(definite.Value);
            // The depth count was reset
            Assert.AreEqual(shallowText, XPathStreamability.GetStreamability(shallow, StridingImpl()).ToString());
        }, 512L * 1024);
    }

    private static void CheckDeepNesting()
    {
        string shallow = XPathStreamability.GetStreamability(ParseNestedNegations(1), StridingImpl()).ToString();
        Assert.AreEqual(shallow, XPathStreamability.GetStreamability(ParseNestedNegations(XPathStreamability.MaxDepth - 10), StridingImpl()).ToString());
        // 4,000 nested negations stay below the parser limit, but not below the
        // depth limit of the walk: roaming and free-ranging, never a definite
        // verdict
        var definite = new StrongBox<bool>(false);
        Assert.AreEqual(Rf, XPathStreamability.GetStreamability(ParseNestedNegations(4000), StridingImpl().SetDefiniteFlag(definite)).ToString());
        Assert.IsFalse(definite.Value);
        // The depth count was reset
        Assert.AreEqual(shallow, XPathStreamability.GetStreamability(ParseNestedNegations(1), StridingImpl()).ToString());
    }
}
