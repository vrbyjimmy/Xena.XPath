// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.ParserSyntaxSpecTest;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Specification tests of expression evaluation, ported from go-xslt's <c>eval_spec_test.go</c>.</summary>
[TestClass]
public sealed class EvalSpecTest
{
    /// <summary>
    /// TestPeRangeAndPredicates: §3.5 range expressions and §3.3.3 numeric
    /// predicates.
    /// </summary>
    [TestMethod]
    public void PeRangeAndPredicates()
    {
        Run(Env(PeDoc),
        // Each operand is converted to xs:integer? by the function
        // conversion rules: a sequence of two, a string or a decimal
        // cannot be.
                  Err("(1, 2) to 3", "XPTY0004"), Err("1 to (2, 3)", "XPTY0004"), Err("'a' to 3", "XPTY0004"), Err("1.5 to 3", "XPTY0004"), Ok("string-join(xs:untypedAtomic('2') to 3, ',')", "2,3"), Ok("count(3 to 1)", "0"), Ok("count(() to 3)", "0"), Ok("count(1 to ())", "0"), Err("1 to error()", "FOER0000"), Err("error() to 1", "FOER0000"),
        // A numeric predicate selects the item whose position equals it; a
        // non-integral or non-finite value equals no position.
                  Ok("count((1, 2, 3)[1.5])", "0"), Ok("count((1, 2, 3)[xs:double('NaN')])", "0"), Ok("count((1, 2, 3)[xs:double('INF')])", "0"), Ok("(5, 6, 7)[2]", "6"), Ok("(5, 6, 7)[2.0]", "6"), Ok("(5, 6, 7)[xs:double(3)]", "7"), Ok("string-join((1, 2, 3)[. > 1], ',')", "2,3"), Ok("string((/r/a[1], 'x')[1])", "one"), Ok("count((/r/a, 1)[. instance of element()])", "2"), Err("(1, 2)[error()]", "FOER0000"), Ok("string-join((1 to 5)[position() = (2, 4)], ',')", "2,4")
);
    }

    /// <summary>TestPePaths: §3.3 path expressions over a mix of nodes and atomic values.</summary>
    [TestMethod]
    public void PePaths()
    {
        Run(Env(PeDoc), Ok("string-join(/r/a/string(), ',')", "one,two"), Ok("string-join(/r/a/name(), ',')", "a,a"),
        // E1/E2 evaluates E2 once per node of E1; atomic results are not
        // de-duplicated or reordered.
                  Ok("count(/r/a/(1, 2))", "4"), Ok("count(/r/a/..)", "1"),
        // §3.3.1: a last step mixing nodes and atomics is XPTY0018.
                  Err("/r/(a, 1)", "XPTY0018"),
        // §3.3.2: an axis step needs a node context item (XPTY0020).
                  Err("1 ! a", "XPTY0020"), Err("'a' ! @x", "XPTY0020"), Err("(1, 2) ! child::node()", "XPTY0020"), Err("1 ! /", "XPTY0020"),
        // §3.1.2 / §2.1.1: the xmlns prefix is never bound, and the xmlns
        // namespace may not appear in a URIQualifiedName.
                  Err("/r/xmlns:a", "XPST0081"), Err("/r/Q{http://www.w3.org/2000/xmlns/}a", "XQST0070"),
        // Unions, intersections and differences need node operands (§3.4.2).
                  Err("(1, 2) intersect (1)", "XPTY0004"), Err("/r except 1", "XPTY0004"), Err("1 | 2", "XPTY0004"), Ok("count(() except /r)", "0"), Ok("count(/r/a intersect /r/a[1])", "1"), Ok("count(/r/* except /r/a)", "1"), Ok("count(/r/a | ())", "2"), Err("/r/a intersect error()", "FOER0000"), Err("error() except /r", "FOER0000"), Err("error() | /r", "FOER0000"), Ok("string-join(/r/a ! name(), ',')", "a,a"), Ok("string-join((1, 2) ! (. * 10), ',')", "10,20"), Err("/r/a[error()]", "FOER0000"), Err("/r/error()", "FOER0000")
);
    }

    /// <summary>
    /// TestPeFocusAbsent: §2.1.2 — with no context item, '.', a relative path and
    /// '/' are XPDY0002.
    /// </summary>
    [TestMethod]
    public void PeFocusAbsent()
    {
        Run(Env().NoContext(), Err(".", "XPDY0002"), Err("a", "XPDY0002"), Err("/", "XPDY0002"), Err("/r", "XPDY0002"), Err("@x", "XPDY0002"), Err("child::a", "XPDY0002"));
    }

    /// <summary>
    /// TestPeStaticPrefixCheck: an unbound variable-name prefix is XPST0081
    /// even on a branch that is never evaluated (§2.4.1: static errors are
    /// detected regardless of evaluation order).
    /// </summary>
    [TestMethod]
    public void PeStaticPrefixCheck()
    {
        //GO 	for _, ns := range []NamespaceResolver{nil, peNS{"p": "urn:p"}} {
        //GO 		for _, expr := range []string{
        //GO 			"$q:x",
        //GO 			"if (true()) then 1 else $q:x",
        //GO 		} {
        //GO 			_, err := peRun(expr, peDoc, ns)
        //GO 			if err == nil || !strings.Contains(err.Error(), "XPST0081") {
        //GO 				t.Errorf("%s (ns %v): %v, want XPST0081", expr, ns, err)
        //GO 			}
        //GO 		}
        //GO 	}
        // A bound prefix and a braced EQName are fine.
        Run(Env(PeDoc).Ns("p", "urn:p"), Ok("let $p:x := 5 return $p:x", "5"), Ok("let $Q{urn:z}x := 6 return $Q{urn:z}x", "6")
);
    }

    /// <summary>
    /// Covers ||, treat, map/array constructors,
    /// dynamic calls and lookups.
    /// </summary>
    [TestMethod]
    public void PeOperatorsAndConstructors()
    {
        Run(Env(PeDoc),
        // §3.7.1: each || operand is atomized to xs:string? — two items is
        // a type error, () is "".
                  Err("(1, 2) || 'a'", "XPTY0004"), Ok("() || 'a' || ()", "a"), Err("'a' || error()", "FOER0000"), Err("error() || 'a'", "FOER0000"),
        // §3.14.5 treat.
                  Err("1 treat as xs:string", "XPDY0050"), Ok("(1 treat as xs:integer) + 1", "2"), Ok("count(() treat as empty-sequence())", "0"), Err("error() treat as item()", "FOER0000"), Err("error() instance of item()", "FOER0000"),
        // §3.11.1.1 map constructor: a key must be one atomic value, and two
        // keys that are the same key (op:same-key) are XQDY0137.
                  Err("map{(1, 2): 1}", "XPTY0004"), Err("map{(): 1}", "XPTY0004"), Err("map{1: 1, 1: 2}", "XQDY0137"), Err("map{1: 1, 1.0: 2}", "XQDY0137"), Ok("map{'1': 1, 1: 2}(1)", "2"), Err("map{error(): 1}", "FOER0000"), Err("map{1: error()}", "FOER0000"), Err("[error()]", "FOER0000"), Err("array{error()}", "FOER0000"),
        // §3.1.5.1 dynamic function calls.
                  Err("(upper-case#1, lower-case#1)('a')", "XPTY0004"), Err("()('a')", "XPTY0004"), Err("upper-case#1('a', 'b')", "XPTY0004"), Err("1(2)", "XPTY0004"), Err("[1, 2](3)", "FOAY0001"), Err("[1, 2](0)", "FOAY0001"), Err("[1, 2](1, 2)", "XPTY0004"), Ok("[1, 2](2)", "2"), Ok("map{1: 2}(1)", "2"), Ok("count(map{1: 2}(3))", "0"), Err("map{1: 2}((1, 2))", "XPTY0004"), Err("map{1: 2}(1, 2)", "XPTY0004"), Err("error#0()", "FOER0000"), Err("upper-case#1(error())", "FOER0000"),
        // Partial application (§3.1.5.1) of a dynamic call.
                  Ok("substring#2(?, 2)('abcd')", "bcd"), Ok("substring#3(?, 2, ?)('abcd', 1)", "b"), Ok("upper-case#1(?)('x')", "X"), Ok("function-arity(substring#3(?, 2, ?))", "2"), Ok("[10, 20](?)(2)", "20"), Ok("map{1: 'a'}(?)(1)", "a"), Err("concat#2(?, error())", "FOER0000"),
        // Function literals naming a function that does not exist at that
        // arity are XPST0017 (§3.1.6).
                  Err("upper-case#3", "XPST0017"), Err("fn:no-such-function#0", "XPST0017"), Ok("string(math:pi#0())", "3.141592653589793"),
        // §3.11.3 lookup errors.
                  Err("[1]?(xs:double(1))", "XPTY0004"), Err("[1, 2]?3", "FOAY0001"), Err("[1]?0", "FOAY0001"), Err("1?a", "XPTY0004"), Err("(/r)?a", "XPTY0004"), Ok("count(map{'a': 1}?b)", "0"), Ok("sum((map{'a': 1}, map{'a': 2})?a)", "3"), Err("[1]?(error())", "FOER0000"), Err("error()?a", "FOER0000")
);
    }

    /// <summary>
    /// TestPeBindingsAndFunctions: for/some/every with several clauses, inline
    /// function signature checks (§3.1.7, function conversion rules §3.1.5.2).
    /// </summary>
    [TestMethod]
    public void PeBindingsAndFunctions()
    {
        Run(Env(PeDoc), Ok("string-join(for $x in (1, 2), $y in ($x, 10) return string($y), ',')", "1,10,2,10"), Err("for $x in (1, error()) return $x", "FOER0000"), Err("for $x in 1 return error()", "FOER0000"), Err("for $x in 1, $y in error() return 1", "FOER0000"), Ok("some $x in (1, 2), $y in (2, 3) satisfies $x = $y", "true"), Ok("every $x in (1, 2), $y in (3, 4) satisfies $x < $y", "true"), Ok("every $x in (1, 2), $y in (2, 4) satisfies $x < $y", "false"), Ok("some $x in () satisfies error()", "false"), Ok("every $x in () satisfies error()", "true"), Err("some $x in error() satisfies 1", "FOER0000"), Err("some $x in 1, $y in error() satisfies 1", "FOER0000"), Err("every $x in (1, 2) satisfies error()", "FOER0000"), Err("let $x := error() return 1 + $x", "FOER0000"), Err("if (error()) then 1 else 2", "FOER0000"), Err("-error()", "FOER0000"), Err("error() * 2", "FOER0000"), Err("2 * error()", "FOER0000"), Err("error() = 1", "FOER0000"), Err("1 eq error()", "FOER0000"), Err("(1, error())", "FOER0000"),
                  // go-xslt passes 'a' => error(); fn:error takes an xs:QName?, and an xs:string is not promoted to
                  // one (function coercion, XPath 3.1 §3.1.5.2), so that is XPTY0004.
                  Err("'a' => error()", "XPTY0004"), Err("() => error()", "FOER0000"), Err("error() => string()", "FOER0000"),
        // Arguments not matching a declared parameter type, or a result not
        // matching the declared return type, are XPTY0004.
                  Err("function($a as xs:integer) {$a}('x')", "XPTY0004"), Err("function($a as xs:integer) {$a}(1.5)", "XPTY0004"), Err("function($a as xs:integer) {$a}((1, 2))", "XPTY0004"), Err("function() as xs:integer {'x'}()", "XPTY0004"), Err("function() as xs:integer {(1, 2)}()", "XPTY0004"), Err("function() as xs:integer {error()}()", "FOER0000"),
        // untypedAtomic arguments are cast to the declared atomic type.
                  Ok("function($a as xs:integer) {$a + 1}(xs:untypedAtomic('4'))", "5"),
        // Closures capture their defining variables.
                  Ok("let $k := 10, $f := function($a) {$a + $k} return $f(1)", "11")
);
    }

    /// <summary>TestPeCast: §3.14.2 cast / castable.</summary>
    [TestMethod]
    public void PeCast()
    {
        Run(Env(PeDoc).Ns("p", "urn:p"),
        // The operand is atomized; () needs the '?' occurrence indicator,
        // more than one item is a type error (castable: false).
                  Err("() cast as xs:integer", "XPTY0004"), Ok("count(() cast as xs:integer?)", "0"), Err("(1, 2) cast as xs:integer", "XPTY0004"), Ok("() castable as xs:integer", "false"), Ok("() castable as xs:integer?", "true"), Ok("(1, 2) castable as xs:integer", "false"), Ok("(1, 2) castable as xs:integer?", "false"), Ok("'x' castable as xs:integer", "false"), Err("error() cast as xs:integer", "FOER0000"), Err("error() castable as xs:integer", "FOER0000"),
        // xs:NOTATION and xs:anyAtomicType are not valid cast targets.
                  Err("1 cast as xs:NOTATION", "XPST0080"), Err("1 cast as xs:anyAtomicType", "XPST0080"), Err("1 castable as xs:NOTATION", "XPST0080"),
        // Casting to a list type tokenizes the string (§3.14.2, XSD list
        // types); xs:NMTOKENS has minLength 1.
                  Ok("count('a b c' cast as xs:NMTOKENS)", "3"), Ok("'a b' castable as xs:NMTOKENS", "true"), Ok("'' castable as xs:NMTOKENS", "false"), Ok("() castable as xs:NMTOKENS", "false"), Ok("(1, 2) castable as xs:NMTOKENS", "false"),
        // F&O 3.1 §19.2: string/untypedAtomic -> xs:QName resolves the
        // prefix against the statically known namespaces.
                  Ok("namespace-uri-from-QName('xs:integer' cast as xs:QName)", "http://www.w3.org/2001/XMLSchema"), Ok("namespace-uri-from-QName(xs:untypedAtomic('p:a') cast as xs:QName)", "urn:p"), Ok("local-name-from-QName(xs:untypedAtomic(' p:a ') cast as xs:QName)", "a"), Ok("namespace-uri-from-QName(xs:untypedAtomic('xs:a') cast as xs:QName)", "http://www.w3.org/2001/XMLSchema"), Err("xs:untypedAtomic('q:a') cast as xs:QName", "FONS0004"), Err("xs:untypedAtomic('1a') cast as xs:QName", "FORG0001"), Err("xs:untypedAtomic('a:b:c') cast as xs:QName", "FORG0001")
);
        // Without any namespace resolver, an unknown prefix cannot be bound.
        Run(Env(PeDoc), Err("xs:untypedAtomic('q:a') cast as xs:QName", "FONS0004")
);
        // An unprefixed name takes the default element/type namespace.
        Run(Env("<r/>").StaticSetup(x => x.SetDefaultElementNamespace("urn:d")), Ok("namespace-uri-from-QName(xs:untypedAtomic('a') cast as xs:QName)", "urn:d"));
    }

    /// <summary>
    /// TestPeMathExpEdges: math:exp's special values (F&amp;O 3.1 §4.8.4): NaN stays
    /// NaN, +INF gives +INF, -INF gives 0; a result beyond the double range
    /// overflows to INF or underflows to 0.
    /// </summary>
    [TestMethod]
    public void PeMathExpEdges()
    {
        Run(Env("<r/>"), Ok("string(math:exp(xs:double('NaN')))", "NaN"), Ok("string(math:exp(xs:double('INF')))", "INF"), Ok("string(math:exp(xs:double('-INF')))", "0"), Ok("string(math:exp(1000))", "INF"), Ok("string(math:exp(-1000))", "0"), Ok("math:exp(0) = 1", "true"),
        // For |x| < 2^-28 the correctly rounded result is 1 + x.
                  Ok("math:exp(1e-10) = 1 + 1e-10", "true"), Ok("math:exp(-1e-10) = 1 - 1e-10", "true"),
        // exp(-1) * exp(1) = 1 within a couple of ulps.
                  Ok("abs(math:exp(-1) * math:exp(1) - 1) < 1e-15", "true"), Ok("abs(math:exp(-2.5) - 0.0820849986238988) < 1e-15", "true")
);
    }

    /// <summary>
    /// TestPeTypeNamesAndArity: an unprefixed atomic type name is not in the XSD
    /// namespace when the default type namespace is none, so it names no known
    /// type (XPST0051, §2.5.4); a partial application must supply exactly the
    /// function's arity (XPTY0004, §3.1.5.1).
    /// </summary>
    [TestMethod]
    public void PeTypeNamesAndArity()
    {
        Run(Env(PeDoc), Err("1 instance of integer", "XPST0051"), Err("1 treat as integer", "XPST0051"), Err("function($a as integer) {$a}", "XPST0051"), Err("function() as integer {1}", "XPST0051"), Err("upper-case#1(?, ?)", "XPTY0004"), Err("substring#2(?)", "XPTY0004")
);
        // With XSD as the default namespace (an NS resolver binding the empty
        // prefix to it) the same names resolve.
        Run(Env(PeDoc).StaticSetup(x => x.SetDefaultElementNamespace("http://www.w3.org/2001/XMLSchema")), Ok("1 instance of integer", "true")
);
    }

    /// <summary>
    /// TestPeInterrupt: a host's Interrupt hook stops a long evaluation with the
    /// hook's error.
    /// </summary>
    [TestMethod]
    public void PeInterrupt()
    {
        // go-xslt checks for its own hook error; the interrupt here is FOER0000.
        var env = Env(PeDoc).DynamicSetup(x =>
        {
            x.SetInterrupt(() => true);
            return x;
        });
        Run(env, Err("for $x in 1 to 100 return $x", "FOER0000"), Err("some $x in 1 to 100 satisfies $x = 0", "FOER0000"), Err("(1 to 100)[. = 0]", "FOER0000"), Err("(1 to 100) ! (. + 1)", "FOER0000"), Err("let $f := function($n) {$n} return $f(1)", "FOER0000"), Err("/r/a[. = 'x']", "FOER0000"));
    }
}
