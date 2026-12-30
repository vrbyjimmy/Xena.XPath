// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Collation;
using Xena.XPath.Value;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Specification tests of the comparison operators, ported from go-xslt's <c>compare_spec_test.go</c>.</summary>
[TestClass]
public sealed class CompareSpecTest
{
    /// <summary>
    /// Checks XPath 3.1 §3.7.2 (value comparisons) and the
    /// type pairs F&amp;O 3.1's operator mapping (Appendix B.2) defines eq/ne/lt/… for.
    /// </summary>
    [TestMethod]
    public void CaValueComparison()
    {
        Run(Env("<r><a>1</a><a>2</a></r>"), Ok("empty(() eq 1) and empty(1 lt ())", "true"), Err("(1, 2) eq 1", "XPTY0004"), Err("1 eq r/a", "XPTY0004"),
        // untypedAtomic is cast to xs:string, so it does not compare with numbers.
                  Err("r/a[1] eq 1", "XPTY0004"), Ok("r/a[1] eq '1'", "true"), Err("'1' eq 1", "XPTY0004"), Err("true() eq 1", "XPTY0004"), Err("true() eq 'true'", "XPTY0004"), Ok("true() eq true() and false() lt true() and not(true() lt false())", "true"), Ok("true() gt false() and true() ge true() and false() le false() and true() ne false()", "true"), Ok("xs:anyURI('http://a') eq 'http://a'", "true"), Ok("'abc' lt 'abd' and 'b' gt 'abc'", "true"),
        // Numeric promotion: decimal → float, then compare (B.1).
                  Ok("xs:float(1.01) eq 1.01", "true"), Ok("1.01 eq xs:float(1.01)", "true"), Ok("1 lt 1.5 and 2.5 gt 2 and 1e0 eq 1 and xs:float(2) gt 1", "true"), Ok("100000000000000000001 gt 100000000000000000000", "true"), Ok("xs:double('NaN') eq xs:double('NaN')", "false"), Ok("xs:double('NaN') ne xs:double('NaN')", "true"), Ok("xs:float('NaN') lt 1", "false"),
        // Date/time: same primitive only; gregorians are eq/ne only.
                  Ok("xs:dateTime('2000-01-01T12:00:00Z') eq xs:dateTime('2000-01-01T13:00:00+01:00')", "true"), Ok("xs:date('2000-01-01') lt xs:date('2000-01-02') and xs:date('2000-01-02') gt xs:date('2000-01-01')", "true"), Ok("xs:time('24:00:00') eq xs:time('00:00:00')", "true"), Err("xs:date('2000-01-01') eq xs:dateTime('2000-01-01T00:00:00')", "XPTY0004"), Err("xs:date('2000-01-01') eq 1", "XPTY0004"), Err("xs:date('2000-01-01') eq 'x'", "XPTY0004"), Ok("xs:gYear('2000') eq xs:gYear('2000') and xs:gYear('2000') ne xs:gYear('2001')", "true"), Ok("xs:gMonthDay('--12-25') eq xs:gMonthDay('--12-25')", "true"), Err("xs:gYear('2000') lt xs:gYear('2001')", "XPTY0004"), Err("xs:gDay('---01') gt xs:gDay('---02')", "XPTY0004"), Err("xs:dayTimeDuration('P1D') eq xs:date('2000-01-01')", "XPTY0004"),
        // Durations: eq across subtypes, order only within ym or dt.
                  Ok("xs:yearMonthDuration('P1Y') lt xs:yearMonthDuration('P13M')", "true"), Ok("xs:dayTimeDuration('PT1H') gt xs:dayTimeDuration('PT59M') and xs:dayTimeDuration('PT60M') eq xs:dayTimeDuration('PT1H')", "true"), Ok("xs:yearMonthDuration('P0M') eq xs:dayTimeDuration('PT0S')", "true"), Ok("xs:duration('P1Y') eq xs:yearMonthDuration('P12M')", "true"), Ok("xs:yearMonthDuration('P12M') eq xs:dayTimeDuration('P365D')", "false"),
        // op:duration-equal (F&O 3.1 §8.2.5): months and seconds compared
        // separately, never folded into one another.
                  Ok("xs:duration('P1M') eq xs:duration('PT2629746S')", "false"), Ok("xs:duration('P1M') ne xs:duration('PT2629746S')", "true"), Ok("xs:yearMonthDuration('P1M') = xs:dayTimeDuration('PT2629746S')", "false"), Ok("count(distinct-values((xs:duration('P1M'), xs:duration('PT2629746S'))))", "2"), Ok("xs:duration('P1M1D') eq xs:duration('P1MT24H')", "true"), Err("xs:duration('P1Y') lt xs:duration('P2Y')", "XPTY0004"), Err("xs:yearMonthDuration('P1Y') lt xs:dayTimeDuration('P1D')", "XPTY0004"), Err("xs:dayTimeDuration('P1D') eq 'P1D'", "XPTY0004"), Err("xs:dayTimeDuration('P1D') eq true()", "XPTY0004"), Err("xs:dayTimeDuration('P1D') eq QName('', 'a')", "XPTY0004"),
        // QNames: eq/ne on expanded names only, no ordering.
                  Ok("QName('u', 'p:a') eq QName('u', 'q:a')", "true"), Ok("QName('u', 'a') eq QName('v', 'a') or QName('u', 'a') eq QName('u', 'b')", "false"), Ok("QName('u', 'a') ne QName('v', 'a')", "true"), Err("QName('u', 'a') lt QName('u', 'b')", "XPTY0004"), Err("QName('u', 'a') eq xs:hexBinary('01')", "XPTY0004"),
        // Binaries are ordered in 3.1 (F&O §12.1), same type only.
                  Ok("xs:hexBinary('01') lt xs:hexBinary('02') and xs:hexBinary('0102') gt xs:hexBinary('01')", "true"), Ok("xs:base64Binary('AQ==') eq xs:base64Binary('AQ==')", "true"), Err("xs:hexBinary('01') eq xs:base64Binary('AQ==')", "XPTY0004")
);
    }

    /// <summary>
    /// Checks that eq/ne and general comparisons
    /// on strings use the in-scope default collation (XPath 3.1 §3.7.2/§3.7.3),
    /// while non-string pairs are untouched by it.
    /// </summary>
    [TestMethod]
    public void CaValueComparisonCollation()
    {
        // go-xslt installs a lower-casing comparator; the HTML ASCII case-insensitive collation has the same effect here.
        Run(Env().StaticSetup(x => x.SetDefaultCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri)), Ok("'A' eq 'a'", "true"), Ok("'A' = ('x', 'a')", "true"), Ok("'B' gt 'a'", "true"), Ok("1 eq 1.0", "true")
);
    }

    /// <summary>
    /// Checks that fn:sort and array:sort without a collation argument, or with
    /// an empty one, use the default collation (F&amp;O 3.1 §16.2.6 and
    /// §17.3.17).
    /// </summary>
    [TestMethod]
    public void CaSortDefaultCollation()
    {
        Run(Env().StaticSetup(x => x.SetDefaultCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri)), Ok("string-join(sort(('b', 'A', 'a', 'B')), ',')", "A,a,b,B"), Ok("string-join(sort(('b', 'A', 'a', 'B'), ()), ',')", "A,a,b,B"), Ok("string-join(sort(('b', 'A', 'a', 'B'), 'http://www.w3.org/2005/xpath-functions/collation/codepoint'), ',')", "A,B,a,b"), Ok("string-join(array:sort(['b', 'A', 'a', 'B'])?*, ',')", "A,a,b,B"), Ok("string-join(array:sort(['b', 'A', 'a', 'B'], ())?*, ',')", "A,a,b,B")
);
    }

    /// <summary>
    /// Checks XPath 3.1 §3.7.3: existential semantics and
    /// the untypedAtomic conversion rules.
    /// </summary>
    [TestMethod]
    public void CaGeneralComparison()
    {
        var src = "<r><a>3</a><b>three</b><d>2000-01-01</d><c>3</c><e>p:x</e></r>";
        Run(Env(src), Ok("(1, 2) = (2, 3)", "true"), Ok("(1, 2) = (3, 4)", "false"), Ok("(1, 2) != (1, 2)", "true"), Ok("(1, 1) != 1", "false"), Ok("() = ()", "false"), Ok("(1, 2) < (0, 3) and (5, 1) > 4 and 1 <= (1, 0) and 2 >= (3, 2)", "true"),
        // untyped vs numeric → double; vs string → string; vs other → that type.
                  Ok("r/a = 3 and r/a = 3.0 and r/a = 3e0", "true"), Ok("3 = r/a", "true"), Ok("r/a = '3' and not(r/a = '3.0')", "true"), Err("r/b = 3", "FORG0001"), Err("3 = r/b", "FORG0001"), Ok("r/d = xs:date('2000-01-01')", "true"), Ok("xs:date('2000-01-01') = r/d", "true"), Err("r/b = xs:date('2000-01-01')", "FORG0001"), Ok("r/a = r/c and not(r/a = r/b)", "true"), Ok("r/a < r/b", "true"), // both untyped: compared as strings
        // Typed incomparable pairs raise XPTY0004.
                  Err("'a' = 1", "XPTY0004"), Err("1 = true()", "XPTY0004"),
        // NaN.
                  Ok("xs:double('NaN') = (1, xs:double('NaN'))", "false"), Ok("xs:double('NaN') != 1", "true"), Ok("xs:double('NaN') < 1", "false")
);
        // An untyped operand facing an xs:QName is cast in the expression's
        // static namespace context (§3.7.3, cast to xs:QName needs it).
        Run(Env(src).Ns("p", "urn:x"), Ok("r/e = QName('urn:x', 'q:x')", "true"), Ok("QName('urn:x', 'x') = r/e", "true"), Ok("r/e = QName('urn:y', 'x')", "false")
);
    }

    /// <summary>
    /// Checks general comparisons against a range
    /// expression, whose meaning is that of comparing against every integer in
    /// the range (XPath 3.1 §3.3.1 + §3.7.3).
    /// </summary>
    [TestMethod]
    public void CaRangeComparison()
    {
        Run(Env("<r><a>3</a><b>x</b></r>"), Ok("5 = (1 to 10)", "true"), Ok("11 = (1 to 10)", "false"), Ok("5.5 = (1 to 10)", "false"), Ok("5.0 = (1 to 10)", "true"), Ok("(1 to 10) = 5", "true"), Ok("5 != (5 to 5)", "false"), Ok("5 != (1 to 2)", "true"), Ok("5 != (5 to 6)", "true"), Ok("0 < (1 to 3)", "true"), Ok("3 < (1 to 3)", "false"), Ok("3 <= (1 to 3)", "true"), Ok("4 <= (1 to 3)", "false"), Ok("1 > (1 to 3)", "false"), Ok("2 > (1 to 3)", "true"), Ok("1 >= (1 to 3)", "true"), Ok("0 >= (1 to 3)", "false"), Ok("(1 to 3) < 0", "false"), Ok("(1 to 3) < 2", "true"), Ok("(1 to 3) <= 1", "true"), Ok("(1 to 3) > 2", "true"), Ok("(1 to 3) > 3", "false"), Ok("(1 to 3) >= 3", "true"), Ok("(1 to 3) >= 4", "false"), Ok("1 = (3 to 1)", "false"), Ok("1 != (3 to 1)", "false"), Ok("() = (1 to 3)", "false"), Ok("1 = (1 to ())", "false"), Ok("(7, 2) = (1 to 3)", "true"), Ok("1000000000000000000000 = (999999999999999999999 to 1000000000000000000001)", "true"), Ok("1000000000000000000000.5 = (999999999999999999999 to 1000000000000000000001)", "false"),
        // Double/float operands: range members are promoted to their type.
                  Ok("xs:double(2) = (1 to 3)", "true"), Ok("2.5e0 = (1 to 3)", "false"), Ok("4e0 = (1 to 3)", "false"), Ok("xs:double('NaN') = (1 to 3)", "false"), Ok("xs:double('NaN') != (1 to 3)", "true"), Ok("xs:double('NaN') < (1 to 3)", "false"), Ok("1e0 != (1 to 1)", "false"), Ok("1e0 != (1 to 2)", "true"), Ok("xs:float(2) <= (1 to 3) and xs:float(2) = (1 to 3)", "true"), Ok("xs:double(5) > (1 to 3) and xs:double(1) >= (1 to 3)", "true"), Ok("xs:double(0) > (1 to 3) or xs:double(0) >= (1 to 3)", "false"), Ok("xs:double(3) < (1 to 3)", "false"), Ok("xs:double(3) <= (1 to 3)", "true"),
        // untyped → double; a non-numeric typed operand compares as usual.
                  Ok("r/a = (1 to 5)", "true"), Err("r/b = (1 to 5)", "FORG0001"), Err("'a' = (1 to 3)", "XPTY0004")
);
    }

    /// <summary>Checks XPath 3.1 §3.7.4 (is, &lt;&lt;, &gt;&gt;).</summary>
    [TestMethod]
    public void CaNodeComparison()
    {
        Run(Env("<r><a/><b/></r>"), Ok("r/a is r/a", "true"), Ok("r/a is r/b", "false"), Ok("r/a << r/b and r/b >> r/a", "true"), Ok("r/b << r/a or r/a >> r/b", "false"), Ok("r << r/a and r/a/.. is r", "true"), Ok("empty(() is r/a) and empty(r/a << ())", "true"), Err("1 is r/a", "XPTY0004"), Err("r/a is 'a'", "XPTY0004"), Err("r/* is r/a", "XPTY0004"), Err("r/a << r/*", "XPTY0004")
);
        // Nodes of different trees: the order is implementation-dependent but
        // must be stable and consistent (XDM 3.1 §2.4): exactly one of x << y
        // and y << x holds, and it is the same for every pair across the trees.
        Run(Env().Var("d1", XdmSequence.Of(Parse("<x><p/><q/></x>")))
                              .Var("d2", XdmSequence.Of(Parse("<y><p/><q/></y>"))), Ok("($d1 << $d2) ne ($d2 << $d1)", "true"), Ok("($d1 << $d2) eq ($d1//p << $d2//q) and ($d1 << $d2) eq ($d1//q << $d2//p)", "true"), Ok("($d1 >> $d2) eq ($d2 << $d1)", "true")
);
    }

    /// <summary>
    /// Checks XPath 1.0 §3.4's comparison
    /// rules, which apply under XPath 1.0 compatibility mode.
    /// </summary>
    [TestMethod]
    public void CaBackwardsCompatibleComparison()
    {
        Run(Env("<r><a>3</a><b>10</b><c>3</c><s>abc</s></r>").StaticSetup(x => x.SetXPath10Compatibility(true)),
        // Scalars: boolean beats number beats string for = and !=.
                  Ok("'false' = true()", "true"), Ok("true() != 'x'", "false"), Ok("1 = '1.0'", "true"), Ok("'1.0' != 1", "false"), Ok("'a' = 'a' and 'a' != 'b'", "true"), Ok("'a' = 'b'", "false"),
        // Relational operators always compare numbers.
                  Ok("'10' > '2'", "true"), Ok("'x' < 1 or 'x' >= 1", "false"), Ok("true() > false() and 1 <= 1 and 2 >= 1 and 0 < 1", "true"),
        // Node-set vs boolean: boolean(node-set), also for an empty one.
                  Ok("r/missing = false()", "true"), Ok("r/a = true()", "true"), Ok("false() = r/missing", "true"), Ok("true() != r/a", "false"),
        // Node-set vs number / string: per-node conversion.
                  Ok("r/a = 3 and 3 = r/a", "true"), Ok("2 < r/a and r/a > 2 and r/b >= 10 and 10 <= r/b", "true"), Ok("r/a = '3' and '3' = r/a and r/s != 'x'", "true"), Ok("r/s < 'x'", "false"),
        // Node-set vs node-set: string-values; relational numerically.
                  Ok("r/a = r/c and not(r/a != r/c)", "true"), Ok("r/a < r/b", "true"), // 3 < 10 numerically, not as strings
                      Ok("r/* = r/c", "true"),
        // The range fast path is not taken in this mode; results agree.
                  Ok("2 = (1 to 3)", "true"), Ok("(1 to 3) > 3", "false")
);
    }

    /// <summary>
    /// Checks general "=" against long sequences of integers or
    /// strings (the hash-index path) against the §3.7.3 meaning, and that the
    /// index gives the same answer as the item-by-item comparison.
    /// </summary>
    [TestMethod]
    public void CaEqIndex()
    {
        // go-xslt runs the table with and without its hash index; there is one path here.
        Run(Env(), Ok("7 = (1 to 100, 200)", "true"), Ok("300 = (1 to 100, 200)", "false"), Ok("100000000000000000000 = (1 to 100, 200)", "false"), Ok("5.0 = (1 to 100, 200)", "true"), Ok("5.5 = (1 to 100, 200)", "false"), Ok("100000000000000000000.0 = (1 to 100, 200)", "false"), Ok("xs:untypedAtomic('7') = (1 to 100, 200)", "true"), Ok("xs:untypedAtomic('7.5') = (1 to 100, 200)", "false"), Err("xs:untypedAtomic('x') = (1 to 100, 200)", "FORG0001"), Ok("7e0 = (1 to 100, 200)", "true"), Ok("7.5e0 = (1 to 100, 200)", "false"), Ok("xs:double('INF') = (1 to 100, 200)", "false"), Ok("xs:double('NaN') = (1 to 100, 200)", "false"), Ok("1e300 = (1 to 100, 200)", "false"), Err("'7' = (1 to 100, 200)", "XPTY0004"), Ok("(-9223372036854775808, 2 to 100) = -9223372036854775808", "true"), Err("(1 to 100, 'x') = 'x'", "XPTY0004"), Ok("'z' = ((for $i in 1 to 100 return string($i)), 'z')", "true"), Ok("'q' = ((for $i in 1 to 100 return string($i)), 'z')", "false"), Ok("xs:anyURI('z') = ((for $i in 1 to 100 return string($i)), 'z')", "true"), Ok("xs:untypedAtomic('50') = ((for $i in 1 to 100 return string($i)), 'z')", "true"), Err("1 = ((for $i in 1 to 100 return string($i)), 'z')", "XPTY0004"), Err("1 = ((for $i in 1 to 100 return string($i)), 1)", "XPTY0004"), Ok("'a' = ((for $i in 1 to 100 return xs:string($i)), 'a')", "true"), Ok("true() = (for $i in 1 to 100 return $i mod 2 = 0)", "true"), Ok("'r' = ((for $i in 1 to 100 return string($i)), /r)", "false"), Ok("count((1 to 5)[. = (for $i in 1 to 100 return $i * 2)])", "2"), Ok("let $s := (for $i in 1 to 100 return $i * 2) return count((1 to 9)[. = $s])", "4")
);
    }

    /// <summary>
    /// Checks that a dynamic error in an operand
    /// propagates out of every comparison form (XPath 3.1 §2.3.1).
    /// </summary>
    [TestMethod]
    public void CaComparisonErrors()
    {
        Run(Env("<r><a>3</a></r>"), Err("(1 div 0) eq 1", "FOAR0001"), Err("1 eq (1 div 0)", "FOAR0001"), Err("(1 div 0) = (1 to 3)", "FOAR0001"), Err("1 = ((1 div 0) to 3)", "FOAR0001"), Err("1 = (1 to (1 div 0))", "FOAR0001"), Err("1 = ('a' to 3)", "XPTY0004"), Err("1 = (1 to 'a')", "XPTY0004"), Err("(1 div 0) is r/a", "FOAR0001"), Err("(1 div 0) = 1", "FOAR0001")
);
        // An untyped value whose prefix is not bound does not cast to xs:QName.
        Run(Env("<r><e>zz:x</e></r>").Ns("p", "urn:x"), Err("r/e = QName('urn:x', 'x')", "FONS0004")
);
        Run(Env("<r><a>3</a></r>").StaticSetup(x => x.SetXPath10Compatibility(true)), Ok("r/a = ()", "false"),
                  // go-xslt expects true. XPath 3.1 §3.7.2 converts by effective boolean value only when an operand is a
                  // SINGLE xs:boolean; here the pair (untyped '3', true()) casts '3' to xs:boolean, and no other pair is
                  // true.
                  Err("r/a = (1, true())", "FORG0001"), Ok("r/a = true()", "true"), Ok("4 > r/a and 3 >= r/a and not(3 > r/a)", "true"), Ok("xs:boolean('true') = 'false'", "true"), Ok("xs:boolean('false') = 0", "true")
);
    }
}
