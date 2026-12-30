// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Pattern;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Specification tests of XSLT 3.0 match patterns, ported from go-xslt's
/// <c>pattern_match_test.go</c>.
/// </summary>
[TestClass]
public sealed class PatternMatchSpecTest
{
    private static readonly XdmQName VarV = new XdmQName("v");
    private static readonly XdmQName VarAs = new XdmQName("as");
    private static readonly XdmQName VarF = new XdmQName("f");

    private static readonly string PatDoc = "<r xmlns:p=\"urn:p\"><a xml:id=\"a1\"><b n=\"1\"/><c/><b n=\"2\"/><b n=\"3\"/></a>" +
        "<a xml:id=\"a2\"><b n=\"4\"/>t<?pi x?><!--k--></a><p:q/></r>";

    /// <summary>
    /// The static context of the patterns: namespace p, the variables v, as and
    /// f, and stand-ins for the XSLT functions and for the unknown functions f,
    /// g and h that go-xslt leaves unresolved at parse time.
    /// </summary>
    private static StaticContext CreateStaticContext()
    {
        var lib = FunctionLibrary.CreateDefault();
        lib.Register(XdmConstants.NsFn, "key", "(xs:string, xs:anyAtomicType*) as node()*", (ctx, args) => XdmSequence.Empty, true);
        lib.Register(XdmConstants.NsFn, "current-group", "() as item()*", (ctx, args) => XdmSequence.Empty);
        lib.Register(XdmConstants.NsFn, "current-grouping-key", "() as xs:anyAtomicType*", (ctx, args) => XdmSequence.Empty);
        lib.Register(XdmConstants.NsFn, "f", "(item()*) as item()*", (ctx, args) => args[0]);
        lib.Register(XdmConstants.NsFn, "g", "() as item()*", (ctx, args) => XdmSequence.Empty);
        lib.Register(XdmConstants.NsFn, "f", "(item()*, item()*) as item()*", (ctx, args) => args[0]);
        lib.Register(XdmConstants.NsFn, "h", "(item()*, item()*) as item()*", (ctx, args) => args[0]);
        lib.Register("urn:x", "f", "() as item()*", (ctx, args) => XdmSequence.Empty);
        var ret = new StaticContext();
        ret.SetFunctionLibrary(lib);
        ret.DeclareNamespace("p", "urn:p");
        ret.DeclareNamespace("x", "urn:x");
        ret.DeclareVariable(VarV);
        ret.DeclareVariable(VarAs);
        ret.DeclareVariable(VarF);
        return ret;
    }

    private static XsltPattern Pattern(string pattern)
    {
        return XsltPatternParser.Parse(pattern, CreateStaticContext());
    }


    private static IXdmNode Select(IXdmNode doc, string expr)
    {
        var sc = CreateStaticContext();
        var seq = XPathCompiler.Compile(expr, sc)
                                                                                    .Evaluate(new DynamicContext(sc).WithFocus(doc, 1, 1)
                                                                                                                                                          .WithVariable(VarV, XdmSequence.Empty)
                                                                                                                                                          .WithVariable(VarAs, XdmSequence.Empty)
                                                                                                                                                          .WithVariable(VarF, XdmSequence.Empty));
        Assert.AreEqual(1, seq.Count, expr);
        return (IXdmNode)seq[0];
    }

    private static void CheckMatches(IXdmNode doc, DynamicContext ctx, object?[][] cases)
    {
        List<string> errors = new();
        foreach (var @case in cases)
        {
            var patternText = (string)@case[0]!;
            var node = (string)@case[1]!;
            var want = ((bool?)@case[2]!).Value;
            try
            {
                var pattern = Pattern(patternText!);
                if (!patternText!.Equals(pattern.Source))
                    errors.Add("getSource () = '" + pattern.Source + "', want '" + patternText + "'");
                if (pattern.Matches(Select(doc, node!), ctx) != want)
                    errors.Add("'" + patternText + "' on " + node + " = " + !want + ", want " + want);
            }
            catch (XPathException ex)
            {
                errors.Add("'" + patternText + "' on " + node + ": " + ex.Code + " " + ex.Message);
            }
        }
        if (errors.Count != 0)
            Assert.Fail(errors.Count + " of " + cases.Length + " cases failed:\n  " + string.Join("\n  ", errors));
    }

    /// <summary>
    /// Checks XSLT 3.0 §5.5.3 "The Meaning of a Pattern": a node N matches
    /// pattern P if N is in the result of evaluating P (as an expression, with
    /// the pattern-specific axis rules) relative to some ancestor-or-self of N.
    /// </summary>
    [TestMethod]
    public void SpPatternMatch()
    {
        var doc = Parse(PatDoc);
        var @as = XdmSequence.Of(Select(doc, "/r/a[1]"), Select(doc, "/r/a[2]"));
        var ctx = new DynamicContext(CreateStaticContext()).WithFocus(doc, 1, 1)
                                                                                                                                                        .WithVariable(VarV, XdmSequence.Of(Select(doc, "/r/a[1]/b[1]")))
                                                                                                                                                        .WithVariable(VarAs, @as)
                                                                                                                                                        .WithVariable(VarF, XdmSequence.Empty);
        bool? T = true;
        bool? F = false;
        CheckMatches(doc, ctx, new object?[][] { new object?[] { "b", "/r/a[1]/b[1]", T }, new object?[] { "b", "/r/a[1]/c", F }, new object?[] { "a/b", "/r/a[1]/b[1]", T }, new object?[] { "r/b", "/r/a[1]/b[1]", F }, new object?[] { "/r", "/r", T }, new object?[] { "/r", "/r/a[1]", F }, new object?[] { "/r/a/b", "/r/a[2]/b", T }, new object?[] { "/", "/", T }, new object?[] { "/", "/r", F }, new object?[] { "//b", "/r/a[2]/b", T }, new object?[] { "r//b", "/r/a[2]/b", T }, new object?[] { "c//b", "/r/a[2]/b", F }, new object?[] { "b[2]", "/r/a[1]/b[@n='2']", T }, new object?[] { "b[2]", "/r/a[1]/b[@n='3']", F }, new object?[] { "b[@n='3']", "/r/a[1]/b[@n='3']", T },
                                                                            // Second predicate: position() among the survivors of the first.
                                                                            new object?[] { "b[@n!='1'][2]", "/r/a[1]/b[@n='3']", T }, new object?[] { "b[@n!='1'][2]", "/r/a[1]/b[@n='2']", F }, new object?[] { "b[position() = last()]", "/r/a[1]/b[@n='3']", T }, new object?[] { "b[position() = last()]", "/r/a[1]/b[@n='2']", F }, new object?[] { "@n", "/r/a[1]/b[1]/@n", T }, new object?[] { "b", "/r/a[1]/b[1]/@n", F }, new object?[] { "b/@n", "/r/a[1]/b[1]/@n", T }, new object?[] { "attribute::element()", "/r/a[1]/b[1]", F }, new object?[] { "attribute::node()", "/r/a[1]/b[1]/@n", T }, new object?[] { "node()", "/", F }, new object?[] { "node()", "/r/a[1]/b[1]/@n", F }, new object?[] { "node()", "/r/a[2]/text()", T }, new object?[] { "text()", "/r/a[2]/text()", T }, new object?[] { "comment()", "/r/a[2]/comment()", T }, new object?[] { "processing-instruction('pi')", "/r/a[2]/processing-instruction()", T }, new object?[] { "processing-instruction('zz')", "/r/a[2]/processing-instruction()", F }, new object?[] { "p:q", "/r/p:q", T }, new object?[] { "p:*", "/r/p:q", T }, new object?[] { "*:q", "/r/p:q", T }, new object?[] { "q", "/r/p:q", F }, new object?[] { "document-node()", "/", T }, new object?[] { "child::document-node()", "/", F }, new object?[] { "document-node(element(r))", "/", T }, new object?[] { "document-node(element(a))", "/", F }, new object?[] { ".", "/r/a[1]/b[1]/@n", T }, new object?[] { ".[@n='2']", "/r/a[1]/b[@n='2']", T }, new object?[] { ".[@n='2']", "/r/a[1]/b[@n='3']", F }, new object?[] { "id('a2')", "/r/a[2]", T }, new object?[] { "id('a2')", "/r/a[1]", F }, new object?[] { "id('a2')/b", "/r/a[2]/b", T }, new object?[] { "id('a2')/b", "/r/a[1]/b[1]", F }, new object?[] { "id('a1')//b", "/r/a[1]/b[2]", T }, new object?[] { "id('a1')//b", "/r/a[2]/b", F }, new object?[] { "$v", "/r/a[1]/b[1]", T }, new object?[] { "$v", "/r/a[1]/b[2]", F }, new object?[] { "$as/b", "/r/a[2]/b", T }, new object?[] { "$as//b", "/r/a[1]/b[3]", T }, new object?[] { "$v//b", "/r/a[1]/b[3]", F },
                                                                            // Expression patterns, anchored at each ancestor-or-self.
                                                                            new object?[] { "(b|c)[1]", "/r/a[1]/b[1]", T }, new object?[] { "(b|c)[1]", "/r/a[1]/c", F }, new object?[] { "(b|c)[1]", "/r/a[2]/b", T }, new object?[] { "a/(b|c)", "/r/a[1]/c", T }, new object?[] { "r/(b|c)", "/r/a[1]/c", F }, new object?[] { "a/descendant::b", "/r/a[1]/b[1]", T }, new object?[] { "a[1]/descendant::b[1]", "/r/a[1]/b[2]", F }, new object?[] { "b except b[@n='2']", "/r/a[1]/b[@n='2']", F }, new object?[] { "b except b[@n='2']", "/r/a[1]/b[@n='1']", T }, new object?[] { "b intersect b[@n='2']", "/r/a[1]/b[@n='2']", T }, new object?[] { "b intersect b[@n='2']", "/r/a[1]/b[@n='1']", F }, new object?[] { "c | b[@n='4']", "/r/a[2]/b", T }, new object?[] { "c | b[@n='4']", "/r/a[1]/b[1]", F }, new object?[] { "descendant::b", "/r/a[1]/b[1]", T }, new object?[] { "descendant-or-self::a", "/r/a[1]", T }, new object?[] { "self::b", "/r/a[1]/b[1]", T }, new object?[] { "self::b", "/r/a[1]/c", F } });
    }

    /// <summary>
    /// A dynamic error inside a pattern's predicate. go-xslt expects the
    /// FOAR0001 to propagate; XSLT 3.0 §5.5.4 says such an error "has the effect
    /// that the item being tested is treated as not matching the pattern", so
    /// the item does not match here.
    /// </summary>
    [TestMethod]
    public void SpPatternMatchError()
    {
        var doc = Parse(PatDoc);
        var ctx = new DynamicContext(CreateStaticContext()).WithFocus(doc, 1, 1);
        Assert.IsFalse(Pattern("b[1 idiv 0]").Matches(Select(doc, "/r/a[1]/b[1]"), ctx));
    }

    /// <summary>
    /// XPath expressions outside XSLT 3.0's Pattern grammar (§5.5.2) are static
    /// errors XTSE0340.
    /// </summary>
    [TestMethod]
    public void SpPatternSyntaxErrors()
    {
        List<string> errors = new();
        foreach (var pattern in new string[] { // a PredicatePattern is never a union operand
            "b | .[1]",
                                                                                                  // ... nor parenthesized
                                                                                                  "(.[1])", ".[1] | .[2]",
                                                                                                  // a literal as a step
                                                                                                  "a/'x'",
                                                                                                  // an array constructor as a step
                                                                                                  "/[1]", "a/map{}", "a/function(){1}",
                                                                                                  // reverse axes are not PatternAxis
                                                                                                  "parent::a", "ancestor::a", "a/following-sibling::b", "a/preceding::b" })
        {
            try
            {
                Pattern(pattern);
                errors.Add("'" + pattern + "' succeeded, want XTSE0340");
            }
            catch (XPathException ex)
            {
                if (!XsltPatternParser.ErrInvalidPattern.Equals(ex.Code))
                    errors.Add("'" + pattern + "': " + ex.Code + ", want XTSE0340");
            }
        }
        // Plain syntax errors, with any code
        foreach (var pattern in new string[] { "2+2", "'lit'", "a = 1", "for $x in a return $x", "a b", "a[", ")", "a/" })
        {
            try
            {
                Pattern(pattern);
                errors.Add("'" + pattern + "' succeeded");
            }
            catch (XPathException)
            {
                // expected
            }
        }
        if (errors.Count != 0)
            Assert.Fail(string.Join("\n", errors));
    }

    /// <summary>
    /// §5.5.2's FunctionCallP: only doc, id, element-with-id, key and root, only
    /// as the LEADING primary, and with literal or variable-reference arguments.
    /// go-xslt checks this in a separate CheckGrammar step; here the parser does
    /// it.
    /// </summary>
    [TestMethod]
    public void SpPatternCheckGrammar()
    {
        List<string> errors = new();
        foreach (var pattern in new string[] { "key('k', 42)//a", "key('k', $v)/a", "id('x')", "fn:id('x')/a", "element-with-id('x')", "doc('x.xml')//a", "a[f(1 + 2)]", "a | id('x')" })
        {
            try
            {
                Pattern(pattern);
            }
            catch (XPathException ex)
            {
                errors.Add("'" + pattern + "': " + ex.Code + " " + ex.Message);
            }
        }
        foreach (var pattern in new string[] { // not an OuterFunctionName
            "copy-of(.)//a",
                                                                                                  // argument is not a literal or variable
                                                                                                  "key('k', 40+2)//a",
                                                                                                  // a function call that is not the leading primary
                                                                                                  "/key('k', 42)//a",
                                                                                                  // a prefixed, non-fn function
                                                                                                  "x:f()//a", "count(a)",
                                                                                                  // go-xslt accepts root($v)/a; XSLT 3.0 §5.5.2 allows only the
                                                                                                  // zero-arity form of fn:root in a FunctionCallP
                                                                                                  "root($v)/a" })
        {
            try
            {
                Pattern(pattern);
                errors.Add("'" + pattern + "' succeeded, want XTSE0340");
            }
            catch (XPathException ex)
            {
                if (!XsltPatternParser.ErrInvalidPattern.Equals(ex.Code))
                    errors.Add("'" + pattern + "': " + ex.Code + ", want XTSE0340");
            }
        }
        if (errors.Count != 0)
            Assert.Fail(string.Join("\n", errors));
    }

    private static double GetDefaultPriority(string pattern)
    {
        var ret = double.NegativeInfinity;
        foreach (var alt in Pattern(pattern).Alternatives)
            ret = Math.Max(ret, alt.DefaultPriority);
        return ret;
    }

    /// <summary>Checks the table of XSLT 3.0 §6.5.</summary>
    [TestMethod]
    public void SpPatternDefaultPriority()
    {
        object[][] cases = [ [ "a", "0" ],
                                                                    [ "@a", "0" ],
                                                                    [ "child::a", "0" ],
                                                                    [ "attribute::a", "0" ],
                                                                    [ "p:a", "0" ],
                                                                    [ "processing-instruction('x')", "0" ],
                                                                    [ "processing-instruction(x)", "0" ],
                                                                    [ "*", "-0.5" ],
                                                                    [ "@*", "-0.5" ],
                                                                    [ "p:*", "-0.25" ],
                                                                    [ "*:a", "-0.25" ],
                                                                    [ "@p:*", "-0.25" ],
                                                                    [ "node()", "-0.5" ],
                                                                    [ "text()", "-0.5" ],
                                                                    [ "comment()", "-0.5" ],
                                                                    [ "processing-instruction()", "-0.5" ],
                                                                    [ "namespace-node()", "-0.5" ],
                                                                    [ "element()", "-0.5" ],
                                                                    [ "element(*)", "-0.5" ],
                                                                    [ "attribute()", "-0.5" ],
                                                                    [ "attribute(*)", "-0.5" ],
                                                                    [ "element(a)", "0" ],
                                                                    [ "element(*, xs:integer)", "0" ],
                                                                    [ "attribute(a)", "0" ],
                                                                    [ "attribute(*, xs:integer)", "0" ],
                                                                    [ "element(a, xs:integer)", "0.25" ],
                                                                    // go-xslt writes attribute(a, xs:integer?), which the AttributeTest grammar
                                                                    // (XPath 3.1 §A.1, [95]) does not allow: only ElementTest takes "?".
                                                                    [ "attribute(a, xs:integer)", "0.25" ],
                                                                    [ "document-node()", "-0.5" ],
                                                                    [ "document-node(element(a))", "0" ],
                                                                    [ "document-node(element(a, xs:integer))", "0.25" ],
                                                                    [ "document-node(element(*))", "-0.5" ],
                                                                    [ "/", "-0.5" ],
                                                                    [ "a/b", "0.5" ],
                                                                    [ "/a", "0.5" ],
                                                                    [ "//a", "0.5" ],
                                                                    [ "a//b", "0.5" ],
                                                                    [ "a[1]", "0.5" ],
                                                                    [ "@a[. = 1]", "0.5" ],
                                                                    [ "id('x')", "0.5" ],
                                                                    [ "id('x')/a", "0.5" ],
                                                                    [ "$v", "0.5" ],
                                                                    [ "(a|b)[1]", "0.5" ],
                                                                    [ ".[1]", "1" ],
                                                                    [ ".[1][2]", "1" ],
                                                                    // "." is a PredicatePattern with an empty predicate list: -1.
                                                                    [ ".", "-1" ],
                                                                    // An IntersectExceptExprP takes the priority of its first operand.
                                                                    [ "a except b", "0" ],
                                                                    [ "a intersect b", "0" ],
                                                                    [ "* except b", "-0.5" ],
                                                                    [ "p:* except b", "-0.25" ],
                                                                    [ "a/b except c", "0.5" ],
                                                                    [ "@a except @b", "0" ],
                                                                    [ "a except b except c", "0" ],
                                                                    [ "a intersect b except c", "0" ],
                                                                    [ "element(a, xs:integer) except b", "0.25" ],
                                                                    [ "(a|b) except c", "0.5" ],
                                                                    [ "a[1] except b", "0.5" ],
                                                                    [ "$v except a", "0.5" ],
                                                                    // A union is a set of rules; the highest is reported.
                                                                    [ "a | *", "0" ],
                                                                    [ "(a | b)", "0" ],
                                                                    [ "* | a/b", "0.5" ],
                                                                    [ "* | node()", "-0.5" ] ];
        List<string> errors = new();
        foreach (var @case in cases)
        {
            var pattern = (string)@case[0];
            var want = double.Parse((string)@case[1], System.Globalization.CultureInfo.InvariantCulture);
            var got = GetDefaultPriority(pattern);
            if (got != want)
                errors.Add("'" + pattern + "' = " + got + ", want " + want);
        }
        if (errors.Count != 0)
            Assert.Fail(errors.Count + " of " + cases.Length + " cases failed:\n  " + string.Join("\n  ", errors));
    }

    /// <summary>
    /// §6.5 splits a top-level union (also inside outer parentheses) into one
    /// rule per alternative, in order.
    /// </summary>
    [TestMethod]
    public void SpPatternAlternatives()
    {
        string[][] cases = [ [ "a", "a" ],
                                                                    [ "a | b", "a", "b" ],
                                                                    [ "(a | b) | c", "a", "b", "c" ],
                                                                    [ "((a|b))", "a", "b" ],
                                                                    [ "a[b|c] | d", "a[b|c]", "d" ],
                                                                    [ "(a)[1] | (b)", "(a)[1]", "b" ],
                                                                    [ "(a) | (b)[1]", "a", "(b)[1]" ],
                                                                    [ "(:c:) a", "(:c:) a" ] ];
        List<string> errors = new();
        foreach (var @case in cases)
        {
            List<string> got = new();
            foreach (var alt in Pattern(@case[0]).Alternatives)
                got.Add(alt.Source);
            List<string> want = new();
            for (var i = 1; i < @case.Length; ++i)
                want.Add(@case[i]);
            if (!got.SequenceEqual(want))
                errors.Add("'" + @case[0] + "' = [" + string.Join(", ", got) + "], want [" + string.Join(", ", want) + "]");
        }
        if (errors.Count != 0)
            Assert.Fail(string.Join("\n", errors));
        // A leading comment is not a parenthesis: ".[1]" stays a valid
        // PredicatePattern after one.
        Pattern("(: note :) .[1]");
        Pattern("(: a (: nested :) :) .[1]");
    }

    /// <summary>
    /// A namespace node is never a child, attribute or descendant (XDM 3.1 §6.4),
    /// so patterns ending on those axes without a namespace-node() test cannot
    /// match one. go-xslt tests its static MayMatchNamespaceNode answer; here the
    /// patterns it rules out are matched against every namespace node.
    /// </summary>
    [TestMethod]
    public void SpPatternMayMatchNamespace()
    {
        var doc = Parse(PatDoc);
        var sc = CreateStaticContext();
        var namespaces = XPathCompiler.Compile("//namespace-node()", sc)
                                                                                                  .Evaluate(new DynamicContext(sc).WithFocus(doc, 1, 1));
        var ctx = new DynamicContext(sc).WithFocus(doc, 1, 1)
                                                                                                                .WithVariable(VarV, XdmSequence.Empty)
                                                                                                                .WithVariable(VarAs, XdmSequence.Empty)
                                                                                                                .WithVariable(VarF, XdmSequence.Empty);
        foreach (var patternText in new string[] { "a", "@a", "//a", "/", "a/b | @c", "node()", "descendant::x" })
        {
            var pattern = Pattern(patternText);
            foreach (var ns in namespaces)
                Assert.IsFalse(pattern.Matches(ns, ctx), patternText + " on " + ns);
        }
        // A predicate pattern matches any item
        foreach (var ns in namespaces)
            Assert.AreEqual(true, (Pattern(".").Matches(ns, ctx)), ". on " + ns);
    }

    /// <summary>
    /// Covers the call walk behind XTSE1060/XTSE1070 (current-group() /
    /// current-grouping-key() in a pattern) and XPST0017 checking: a call is found
    /// wherever it is nested.
    /// </summary>
    [TestMethod]
    public void SpPatternFunctionUse()
    {
        string[] wraps = { "a[%s]",
            "a[1 + %s]",
            "a[-%s]",
            "a[x | %s]",
            "a[x/y[%s]]",
            "a[(x)[%s]]",
            "a[(1, %s)]",
            "a[1 to %s]",
            "a[for $w in %s return 1]",
            "a[for $w in 1 return %s]",
            "a[let $w := %s return 1]",
            "a[let $w := 1 return %s]",
            "a[some $w in %s satisfies 1]",
            "a[every $w in 1 satisfies %s]",
            "a[if (%s) then 1 else 2]",
            "a[if (1) then 2 else %s]",
            "a[map{(%s): 1}]",
            "a[map{1: %s}]",
            "a[[%s]]",
            "a[array{%s}]",
            "a[function() {%s}]",
            "a[(1)?(%s)]",
            "a[$f(%s)]",
            "a[(%s)(1)]",
            "a[%s = 1]",
            "a['x' || %s]",
            "a[x intersect %s]",
            "a[%s instance of item()]",
            "a[%s treat as item()*]",
            "a[%s cast as xs:string?]",
            "a[%s => count()]",
            "a[1 => f(%s)]",
            "a[x ! %s]",
            "a[x/(%s)]",
            "a[count(%s)]",
            "b | (a|c)[%s]" };
        List<string> errors = new();
        foreach (var wrap in wraps)
        {
            var patternText = wrap.Replace("%s", "current-group()");
            var compiled = (CompiledXsltPattern)Pattern(patternText);
            if (!compiled.ContainsFunction(x => "current-group".Equals(x.LocalName)))
                errors.Add("'" + patternText + "': current-group() not found");
            if (compiled.ContainsFunction(x => "current-grouping-key".Equals(x.LocalName)))
                errors.Add("'" + patternText + "': current-grouping-key() falsely found");
        }
        if (errors.Count != 0)
            Assert.Fail(string.Join("\n", errors));
        // go-xslt lists the calls (FunctionCalls); here each is looked up
        var pattern = (CompiledXsltPattern)Pattern("a[f(1)][g()] | (b|c)[h(1, 2)]");
        foreach (var name in new string[] { "f", "g", "h" })
            Assert.AreEqual(true, (pattern.ContainsFunction(x => name.Equals(x.LocalName))), name);
        Assert.IsFalse(pattern.ContainsFunction(x => "count".Equals(x.LocalName)));
    }
}
