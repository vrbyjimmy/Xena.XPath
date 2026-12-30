// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/seqfuncs_spec_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class SeqfuncsSpecTest
{
    /// <summary>A small document for the node-related cases.</summary>
    private const string SqDoc = "<r><n v=\"3\">3</n><n v=\"1\">1</n><n v=\"2\">x</n></r>";

    /// <summary>
    /// F&amp;O 3.1 §14.1.6 fn:reverse, §14.1.7 fn:subsequence, §14.2.1
    /// fn:distinct-values, §14.2.2 fn:index-of — including the REC examples.
    /// </summary>
    [TestMethod]
    public void SeqSpecBasics()
    {
        Run(
            // §14.1.6 examples.
            Ok("string-join(reverse((\"a\",\"b\",\"c\")), \",\")", "c,b,a"), Ok("reverse((\"hello\"))", "hello"), Ok("count(reverse(()))", "0"), Ok("count(reverse([1,2,3]))", "1"), Ok("reverse(([1,2,3],[4,5,6]))[1](1)", "4"),
            // §14.1.7 examples with $seq := ("item1" .. "item5").
            Ok("string-join(subsequence((\"item1\",\"item2\",\"item3\",\"item4\",\"item5\"), 4), \",\")", "item4,item5"), Ok("string-join(subsequence((\"item1\",\"item2\",\"item3\",\"item4\",\"item5\"), 3, 2), \",\")", "item3,item4"),
            // The rules are stated on round($start) and round($length): positions
            // p with round(start) <= p < round(start)+round(length).
            Ok("string-join(subsequence((1,2,3,4,5), 1.5, 2), \",\")", "2,3"), Ok("string-join(subsequence((1,2,3,4,5), 0, 3), \",\")", "1,2"), Ok("string-join(subsequence((1,2,3,4,5), -1), \",\")", "1,2,3,4,5"), Ok("count(subsequence((1,2,3), 5))", "0"), Ok("count(subsequence((1,2,3), 2, 0))", "0"), Ok("count(subsequence((1,2,3), 2, -1))", "0"), Ok("count(subsequence((1,2,3), xs:double('NaN')))", "0"), Ok("count(subsequence((1,2,3), 1, xs:double('NaN')))", "0"), Ok("string-join(subsequence((1,2,3), 2, xs:double('INF')), \",\")", "2,3"),
            // -INF + INF is NaN: nothing selected (§14.1.7 notes).
            Ok("count(subsequence((1,2,3), xs:double('-INF'), xs:double('INF')))", "0"),
            // untypedAtomic arguments are cast to xs:double (function conversion).
            Ok("string-join(subsequence((1,2,3), xs:untypedAtomic('2')), \",\")", "2,3"),
            // §14.2.1: numeric equality across types, NaN equal to itself.
            Ok("count(distinct-values((1, 2.0, 3, 2)))", "3"), Ok("count(distinct-values((xs:double('NaN'), xs:float('NaN'), 0 div 0e0)))", "1"), Ok("count(distinct-values((0e0, -0e0)))", "1"),
            // a string and a number are never equal.
            Ok("count(distinct-values((1, '1')))", "2"),
            // untypedAtomic compares as a string; the REC example.
            Ok("count(distinct-values((xs:untypedAtomic(\"cherry\"), xs:untypedAtomic(\"plum\"), xs:untypedAtomic(\"plum\"))))", "2"),
            // xs:float 1.2 and xs:decimal 1.2 are eq (comparison in xs:float).
            Ok("count(distinct-values((xs:float('1.2'), 1.2)))", "1"),
            // distinct dates with the same instant collapse.
            Ok("count(distinct-values((xs:dateTime('2000-01-01T12:00:00Z'), xs:dateTime('2000-01-01T13:00:00+01:00'))))", "1"),
            // a yearMonthDuration and a dayTimeDuration of zero length are eq.
            Ok("count(distinct-values((xs:yearMonthDuration('P0M'), xs:dayTimeDuration('PT0S'))))", "1"), Ok("count(distinct-values((xs:yearMonthDuration('P1Y'), xs:yearMonthDuration('P12M'))))", "1"),
            // incomparable types are simply distinct.
            Ok("count(distinct-values((xs:date('2000-01-01'), 1, true())))", "3"), Ok("count(distinct-values((true(), false(), true())))", "2"), Ok("string-join(distinct-values(('a','b','a','c','b')), ',')", "a,b,c"),
            // atomization of nodes.
            Ok("count(distinct-values((xs:untypedAtomic('a'), 'a')))", "1"),
            // an explicit codepoint collation.
            Ok("count(distinct-values(('a','A'), 'http://www.w3.org/2005/xpath-functions/collation/codepoint'))", "2"),
            // html-ascii-case-insensitive makes 'a' and 'A' equal.
            Ok("count(distinct-values(('a','A','b'), 'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive'))", "2"), Ok("count(distinct-values(('a','A','b'), 'http://www.w3.org/2013/collation/UCA?strength=primary'))", "2"),
            // §14.2.2 examples.
            Ok("count(index-of((10, 20, 30, 40), 35))", "0"), Ok("string-join(index-of((10, 20, 30, 30, 20, 10), 20), \",\")", "2,5"), Ok("string-join(index-of((\"a\", \"sport\", \"and\", \"a\", \"pastime\"), \"a\"), \",\")", "1,4"), Ok("count(index-of(current-date(), 23))", "0"), Ok("string-join(index-of([1, [5, 6], [6, 7]], 6), \",\")", "3,4"),
            // incomparable pairs are unequal, not errors; NaN equals nothing.
            Ok("count(index-of((4, '4'), '4'))", "1"), Ok("count(index-of((xs:double('NaN')), xs:double('NaN')))", "0"), Ok("string-join(index-of((1, 1.0, 1e0, xs:float(1)), 1), ',')", "1,2,3,4"), Ok("string-join(index-of(('a', 'A'), 'a', 'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive'), ',')", "1,2"), Ok("string-join(index-of(('a', 'A'), 'a', 'http://www.w3.org/2005/xpath-functions/collation/codepoint'), ',')", "1"), Ok("string-join(index-of((xs:untypedAtomic('x'), 'x'), 'x'), ',')", "1,2")
);
        Run(
            // $start is xs:double: a string or the empty sequence is a type error.
            Err("subsequence((1,2), 'a')", "XPTY0004"), Err("subsequence((1,2), ())", "XPTY0004"), Err("subsequence((1,2), 1, 'x')", "XPTY0004"), Err("subsequence((1,2), xs:untypedAtomic('z'))", "FORG0001"),
            // $search is a single atomic value.
            Err("index-of((1,2), (1,2))", "XPTY0004"), Err("index-of((1,2), ())", "XPTY0004"),
            // $collation is xs:string, unknown URIs FOCH0002.
            Err("index-of((1,2), 1, ())", "XPTY0004"), Err("index-of(('a'), 'a', 'http://example.com/no-such-collation')", "FOCH0002"), Err("distinct-values(('a'), 'http://example.com/no-such-collation')", "FOCH0002")
);
    }

    /// <summary>F&amp;O 3.1 §14.4: fn:count/avg/max/min/sum, with the REC examples.</summary>
    [TestMethod]
    public void SeqSpecAggregates()
    {
        Run(
            // §14.4.2 fn:avg. $seq3 := (3, 4, 5).
            Ok("avg((3, 4, 5))", "4"), Ok("avg((3, 4, 5)) instance of xs:decimal", "true"), Ok("avg((xs:yearMonthDuration(\"P20Y\"), xs:yearMonthDuration(\"P10M\")))", "P10Y5M"), Ok("avg((xs:dayTimeDuration(\"PT2H\"), xs:dayTimeDuration(\"PT4H\")))", "PT3H"), Ok("count(avg(()))", "0"), Ok("string(avg((xs:float('INF'), xs:float('-INF'))))", "NaN"), Ok("avg((xs:float('INF'), xs:float('-INF'))) instance of xs:float", "true"), Ok("string(avg((3, 4, 5, xs:float('NaN'))))", "NaN"), Ok("avg((1.5, 2.5))", "2"), Ok("avg((1.5, 2.5)) instance of xs:decimal", "true"), Ok("avg((1, 2e0))", "1.5"), Ok("avg((1, 2e0)) instance of xs:double", "true"), Ok("avg((xs:float(1), xs:float(2))) instance of xs:float", "true"), Ok("avg((xs:float(1), 2)) instance of xs:float", "true"),
            // untypedAtomic is cast to xs:double.
            Ok("avg((xs:untypedAtomic('1'), xs:untypedAtomic('2'))) instance of xs:double", "true"), Ok("avg([1, 2, 3])", "2"),
            // §14.4.3 fn:max.
            Ok("max((3,4,5))", "5"), Ok("max([3,4,5])", "5"), Ok("max((xs:integer(5), xs:float(5.0), xs:double(0))) instance of xs:double", "true"), Ok("max((xs:integer(5), xs:float(5.0), xs:double(0)))", "5"), Ok("max((fn:current-date(), xs:date(\"2100-01-01\")))", "2100-01-01"), Ok("max((\"a\", \"b\", \"c\"))", "c"), Ok("max((1, xs:float(2))) instance of xs:float", "true"), Ok("string(max((1, xs:double('NaN'), 3)))", "NaN"), Ok("string(max((1, xs:float('NaN')))) ", "NaN"), Ok("max((1, xs:float('NaN'))) instance of xs:float", "true"), Ok("max((xs:dayTimeDuration('PT1H'), xs:dayTimeDuration('PT2H')))", "PT2H"), Ok("max((xs:yearMonthDuration('P1Y'), xs:yearMonthDuration('P2M')))", "P1Y"), Ok("max((true(), false()))", "true"), Ok("max((xs:time('10:00:00'), xs:time('09:00:00')))", "10:00:00"), Ok("max(('a', 'B'), 'http://www.w3.org/2005/xpath-functions/collation/codepoint')", "a"),
            // An xs:anyURI among strings is promoted to xs:string (§14.4.3 rules).
            Ok("max((xs:anyURI('b'), 'a')) instance of xs:string", "true"), Ok("max((xs:anyURI('b'), 'a'))", "b"), Ok("max((xs:untypedAtomic('7'), 3)) instance of xs:double", "true"), Ok("max((1.5, 2)) instance of xs:decimal", "true"), Ok("max((1.5, 2))", "2"), Ok("count(max(()))", "0"),
            // §14.4.4 fn:min.
            Ok("min((3,4,5))", "3"), Ok("min([3,4,5])", "3"), Ok("min((xs:integer(5), xs:float(5), xs:double(10))) instance of xs:double", "true"), Ok("min((xs:integer(5), xs:float(5), xs:double(10)))", "5"), Ok("min((fn:current-date(), xs:date(\"1900-01-01\")))", "1900-01-01"), Ok("min((\"a\", \"b\", \"c\"))", "a"),
            // equal minimal items: which one is returned is implementation-dependent.
            Ok("min(('b', 'A', 'a'), 'http://www.w3.org/2013/collation/UCA?strength=primary') = ('A', 'a')", "true"), Ok("min((xs:untypedAtomic('3'), 7)) instance of xs:double", "true"), Ok("string(min((xs:double('NaN'), 1)))", "NaN"),
            // §14.4.5 fn:sum.
            Ok("sum((xs:yearMonthDuration(\"P20Y\"), xs:yearMonthDuration(\"P10M\")))", "P20Y10M"), Ok("sum((xs:dayTimeDuration(\"PT1H\"), xs:dayTimeDuration(\"PT30M\")))", "PT1H30M"), Ok("sum((3, 4, 5))", "12"), Ok("sum(())", "0"), Ok("sum(()) instance of xs:integer", "true"), Ok("count(sum((),()))", "0"), Ok("sum((1 to 100)[. lt 0], 0)", "0"), Ok("sum((xs:yearMonthDuration(\"P20Y\"), xs:yearMonthDuration(\"P10M\")), \"ein Augenblick\")", "P20Y10M"), Ok("sum([1, 2, 3])", "6"), Ok("sum([[1, 2], [3, 4]])", "10"), Ok("sum((1.5, 2.25))", "3.75"), Ok("sum((1.5, 2.25)) instance of xs:decimal", "true"), Ok("sum((1, 2.5e0)) instance of xs:double", "true"), Ok("sum((xs:float(1), 2)) instance of xs:float", "true"), Ok("sum((xs:untypedAtomic('1'), 2)) instance of xs:double", "true"), Ok("sum(xs:unsignedShort(3)) instance of xs:unsignedShort", "true"), Ok("sum((99999999999999999999, 1))", "100000000000000000000")
);
        Run(
            // FORG0006: mixing non-numeric / unordered types.
            Err("sum(('a', 'b'))", "FORG0006"), Err("avg(('a', 'b'))", "FORG0006"), Err("sum((xs:yearMonthDuration('P1Y'), xs:dayTimeDuration('PT1H')))", "FORG0006"), Err("sum((xs:duration('P1Y'), xs:duration('P1M')))", "FORG0006"), Err("sum((1, xs:dayTimeDuration('PT1H')))", "FORG0006"), Err("max((1, 'a'))", "FORG0006"), Err("min((xs:date('2000-01-01'), 1))", "FORG0006"), Err("max((xs:duration('P1Y'), xs:duration('P1M')))", "FORG0006"), Err("max((QName('', 'a'), QName('', 'b')))", "FORG0006"), Err("max((xs:gYear('2000'), xs:gYear('2001')))", "FORG0006"), Err("max((xs:yearMonthDuration('P1Y'), xs:dayTimeDuration('PT1H')))", "FORG0006"),
            // untypedAtomic is cast to xs:double first.
            Err("max((xs:untypedAtomic('x'), 1))", "FORG0001"), Err("max(('a'), 'http://example.com/no-such-collation')", "FOCH0002"), Err("min(('a'), 'http://example.com/no-such-collation')", "FOCH0002")
);
    }

    /// <summary>
    /// F&amp;O 3.1 §16.2 higher-order sequence functions and §14.2.4 fn:sort, with the
    /// REC examples.
    /// </summary>
    [TestMethod]
    public void SeqSpecHigherOrder()
    {
        Run(Ok("string-join(for-each(1 to 5, function($a) { $a * $a }), \",\")", "1,4,9,16,25"), Ok("string-join(for-each((\"john\", \"jane\"), fn:string-to-codepoints#1), \",\")", "106,111,104,110,106,97,110,101"), Ok("string-join(for-each((\"23\", \"29\"), xs:int#1), \",\")", "23,29"),
            // a map is a function item of arity 1.
            Ok("string-join(for-each((\"a\", \"b\"), map{\"a\": 1, \"b\": 2}), \",\")", "1,2"), Ok("string-join(for-each((1, 2), [\"x\", \"y\"]), \",\")", "x,y"), Ok("string-join(filter(1 to 10, function($a) {$a mod 2 = 0}), \",\")", "2,4,6,8,10"), Ok("count(filter((), fn:lang(\"en\", ?)))", "0"), Ok("string-join(filter((1, 2), map{1: true(), 2: false()}), \",\")", "1"), Ok("fold-left(1 to 5, 0, function($a, $b) { $a + $b })", "15"), Ok("fold-left((2,3,5,7), 1, function($a, $b) { $a * $b })", "210"), Ok("fold-left((true(), false(), false()), false(), function($a, $b) { $a or $b })", "true"), Ok("fold-left((true(), false(), false()), false(), function($a, $b) { $a and $b })", "false"), Ok("string-join(fold-left(1 to 5, (), function($a, $b) {($b, $a)}), \",\")", "5,4,3,2,1"), Ok("fold-left(1 to 5, \"\", fn:concat(?, \".\", ?))", ".1.2.3.4.5"), Ok("fold-left(1 to 5, \"$zero\", fn:concat(\"$f(\", ?, \", \", ?, \")\"))", "$f($f($f($f($f($zero, 1), 2), 3), 4), 5)"), Ok("fold-left(1 to 5, map{}, function($map, $n) {map:put($map, $n, $n*2)})(4)", "8"), Ok("fold-right(1 to 5, 0, function($a, $b) { $a + $b })", "15"), Ok("fold-right(1 to 5, \"\", fn:concat(?, \".\", ?))", "1.2.3.4.5."), Ok("fold-right(1 to 5, \"$zero\", concat(\"$f(\", ?, \", \", ?, \")\"))", "$f(1, $f(2, $f(3, $f(4, $f(5, $zero)))))"), Ok("string-join(for-each-pair((\"a\", \"b\", \"c\"), (\"x\", \"y\", \"z\"), concat#2), \",\")", "ax,by,cz"), Ok("string-join(for-each-pair(1 to 5, 1 to 5, function($a, $b){10*$a + $b}), \",\")", "11,22,33,44,55"),
            // the shorter sequence bounds the result.
            Ok("string-join(for-each-pair(1 to 3, 1 to 2, function($a, $b){$a + $b}), \",\")", "2,4"),
            // §14.2.4? fn:sort examples (F&O 3.1 §16.2.?? fn:sort).
            Ok("string-join(sort((1, 4, 6, 5, 3)), \",\")", "1,3,4,5,6"), Ok("string-join(sort((1, -2, 5, 10, -10, 10, 8), (), fn:abs#1), \",\")", "1,-2,5,8,10,-10,10"), Ok("string-join(sort((\"b\", \"A\", \"a\")), \",\")", "A,a,b"), Ok("string-join(sort((\"b\", \"A\", \"a\", \"B\"), \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\"), \",\")", "A,a,b,B"),
            // NaN sorts before every other value; a shorter key sorts first.
            Ok("string-join(sort((3, xs:double('NaN'), 1)), \",\")", "NaN,1,3"), Ok("string-join(for-each(sort(([2,1],[1],[1,1]), (), function($a){$a}), function($a){string-join($a?*, '')}), \",\")", "1,11,21"), Ok("string-join(sort((xs:untypedAtomic('b'), 'a')), \",\")", "a,b"), Ok("count(sort(()))", "0")
);
        Run(
            // a function argument must be a single function of the declared arity.
            Err("for-each((1), (abs#1, abs#1))", "XPTY0004"), Err("for-each((1), 1)", "XPTY0004"), Err("for-each((1), concat#2)", "XPTY0004"), Err("filter((1), abs#1)", "XPTY0004"), Err("filter((1), function($a){($a, $a)})", "XPTY0004"), Err("fold-left((1), 0, abs#1)", "XPTY0004"), Err("fold-right((1), 0, abs#1)", "XPTY0004"), Err("for-each-pair((1), (2), abs#1)", "XPTY0004"), Err("sort((1,2), (), concat#2)", "XPTY0004"),
            // keys must be mutually comparable.
            Err("sort((1, \"a\"))", "XPTY0004"), Err("sort(('a'), 'http://example.com/no-such-collation')", "FOCH0002"),
            // errors raised by the callback propagate.
            Err("for-each((0), function($a){1 idiv $a})", "FOAR0001"), Err("filter((0), function($a){1 idiv $a = 1})", "FOAR0001"), Err("fold-left((0), 0, function($a, $b){1 idiv $b})", "FOAR0001"), Err("fold-right((0), 0, function($a, $b){1 idiv $a})", "FOAR0001"), Err("for-each-pair((0), (0), function($a, $b){1 idiv $a})", "FOAR0001"), Err("sort((0, 1), (), function($a){1 idiv $a})", "FOAR0001")
);
    }

    /// <summary>F&amp;O 3.1 §4.8 math functions (the subset registered in seqfuncs.go).</summary>
    [TestMethod]
    public void SeqSpecMath()
    {
        Run(Ok("math:pi()", "3.141592653589793"), Ok("count(math:sqrt(()))", "0"), Ok("math:sqrt(0.0e0)", "0"), Ok("string(math:sqrt(-0.0e0))", "-0"), Ok("math:sqrt(1.0e6)", "1000"), Ok("string(math:sqrt(-2.0e0))", "NaN"), Ok("string(math:sqrt(xs:double('INF')))", "INF"), Ok("math:sin(0)", "0"), Ok("math:cos(0)", "1"), Ok("math:exp(0)", "1"), Ok("abs(math:exp(1) - 2.718281828459045e0) lt 1e-15", "true"), Ok("math:log(1)", "0"), Ok("string(math:log(0))", "-INF"), Ok("string(math:log(-1))", "NaN"), Ok("math:log10(1.0e3)", "3"), Ok("string(math:log10(0))", "-INF"), Ok("count(math:pow((), 93.7))", "0"), Ok("math:pow(2, 3)", "8"), Ok("math:pow(-2, 3)", "-8"), Ok("math:pow(2, -3)", "0.125"), Ok("math:pow(0, 0)", "1"), Ok("string(math:pow(0e0, -3))", "INF"), Ok("math:pow(16, 0.5e0)", "4"), Ok("string(math:pow(-1, 0.5))", "NaN"), Ok("math:pow(xs:double('NaN'), 0)", "1"), Ok("math:pow(-1, xs:double('INF'))", "1")
);
    }

    /// <summary>F&amp;O 3.1 §17.1 map functions registered in seqfuncs.go.</summary>
    [TestMethod]
    public void SeqSpecMapFunctions()
    {
        Run(Ok("map:get(map{1:\"yes\", 2:\"no\"}, 1)", "yes"), Ok("count(map:get(map{1:\"yes\", 2:\"no\"}, 3))", "0"), Ok("count(map:get(map{1:\"yes\", 2:\"no\", 3:()}, 3))", "0"), Ok("map:contains(map{1:\"yes\", 2:\"no\"}, 1)", "true"), Ok("map:contains(map{1:\"yes\", 2:\"no\"}, 3)", "false"), Ok("map:contains(map{\"xyz\":23}, \"xyz\")", "true"), Ok("map:contains(map{\"abc\":23, \"xyz\":()}, \"xyz\")", "true"), Ok("map:contains(map{}, \"xyz\")", "false"),
            // keys compare with op:same-key: 1 and 1.0 are the same key.
            Ok("map:contains(map{1: \"a\"}, 1.0)", "true"), Ok("map:size(map{})", "0"), Ok("map:size(map{\"true\":1, \"false\":0})", "2"), Ok("string-join(for-each(sort(map:keys(map{1:\"yes\", 2:\"no\"})), string#1), \",\")", "1,2"), Ok("map:put(map{\"Su\":\"Sunday\"}, \"Mo\", \"Monday\")(\"Mo\")", "Monday"), Ok("map:size(map:put(map{\"Su\":\"Sunday\"}, \"Su\", \"Sonntag\"))", "1"), Ok("map:put(map{\"Su\":\"Sunday\"}, \"Su\", \"Sonntag\")(\"Su\")", "Sonntag"),
            // the original map is unchanged.
            Ok("let $m := map{\"a\":1} return (map:put($m, \"b\", 2), map:size($m))[2]", "1"), Ok("map:size(map:remove(map{0:\"Sun\", 1:\"Mon\", 2:\"Tue\"}, 1))", "2"), Ok("map:contains(map:remove(map{0:\"Sun\", 1:\"Mon\", 2:\"Tue\"}, 1), 1)", "false"), Ok("map:size(map:remove(map{0:\"Sun\", 1:\"Mon\", 2:\"Tue\"}, 23))", "3"), Ok("map:size(map:remove(map{0:\"Sun\", 1:\"Mon\", 2:\"Tue\"}, (0, 2)))", "1"), Ok("map:size(map:remove(map{0:\"Sun\", 1:\"Mon\", 2:\"Tue\"}, ()))", "3"), Ok("map:entry(\"M\", \"Monday\")(\"M\")", "Monday"), Ok("map:size(map:entry(\"M\", \"Monday\"))", "1"),
            // map:merge (§17.1.1) and its duplicates option.
            Ok("map:size(map:merge(()))", "0"), Ok("map:size(map:merge((map:entry(0, \"no\"), map:entry(1, \"yes\"))))", "2"), Ok("map:merge((map{0:\"a\"}, map{0:\"b\"}))(0)", "a"), Ok("map:merge((map{0:\"a\"}, map{0:\"b\"}), map{\"duplicates\":\"use-first\"})(0)", "a"), Ok("map:merge((map{0:\"a\"}, map{0:\"b\"}), map{\"duplicates\":\"use-last\"})(0)", "b"), Ok("string-join(map:merge((map{0:\"a\"}, map{0:\"b\"}), map{\"duplicates\":\"combine\"})(0), \",\")", "a,b"), Ok("map:merge((map{0:\"a\"}, map{0:\"b\"}), map{\"duplicates\":\"use-any\"})(0) = (\"a\", \"b\")", "true"), Ok("map:merge((map{0:\"a\"}, map{1:\"b\"}), map{\"duplicates\":\"reject\"})(1)", "b"), Ok("map:merge((map{0:\"a\"}), map{})(0)", "a"), Ok("string-join(sort(map:for-each(map{1:\"yes\", 2:\"no\"}, function($k, $v){$v})), \",\")", "no,yes"), Ok("sum(map:for-each(map{1:10, 2:20}, function($k, $v){$k + $v}))", "33")
);
        Run(Err("map:get((map{}, map{}), 1)", "XPTY0004"), Err("map:get(1, 1)", "XPTY0004"), Err("map:get(map{}, ())", "XPTY0004"), Err("map:get(map{}, (1, 2))", "XPTY0004"), Err("map:contains((), 1)", "XPTY0004"), Err("map:contains(map{}, (1, 2))", "XPTY0004"), Err("map:put((), 1, 2)", "XPTY0004"), Err("map:put(map{}, (), 2)", "XPTY0004"), Err("map:remove((), 1)", "XPTY0004"), Err("map:entry((), 1)", "XPTY0004"), Err("map:merge((map{0:\"a\"}, map{0:\"b\"}), map{\"duplicates\":\"reject\"})", "FOJS0003"), Err("map:merge((map{0:\"a\"}), map{\"duplicates\":\"bogus\"})", "FOJS0005"), Err("map:merge((map{0:\"a\"}), ())", "XPTY0004"), Err("map:for-each(map{1:0}, function($k, $v){1 idiv $v})", "FOAR0001")
);
    }

    /// <summary>F&amp;O 3.1 §17.3 array functions registered in seqfuncs.go.</summary>
    [TestMethod]
    public void SeqSpecArrayFunctions()
    {
        Run(Ok("array:size([\"a\", \"b\", \"c\"])", "3"), Ok("array:size([\"a\", [\"b\", \"c\"]])", "2"), Ok("array:size([ ])", "0"), Ok("array:size([[ ]])", "1"), Ok("array:get([\"a\", \"b\", \"c\"], 2)", "b"), Ok("array:get([\"a\", [\"b\", \"c\"]], 2)(1)", "b"), Ok("array:size(array:append([\"a\", \"b\", \"c\"], \"d\"))", "4"), Ok("array:get(array:append([\"a\", \"b\", \"c\"], \"d\"), 4)", "d"), Ok("array:size(array:append([\"a\", \"b\", \"c\"], (\"d\", \"e\")))", "4"), Ok("array:size(array:append([\"a\", \"b\", \"c\"], [\"d\", \"e\"]))", "4"), Ok("string-join(array:flatten([1, 4, 6, 5, 3]), \",\")", "1,4,6,5,3"), Ok("string-join(array:flatten(([1, 2, 5], [[10, 11], 12], [], 13)), \",\")", "1,2,5,10,11,12,13"), Ok("string-join(array:flatten([(1,0), (1,1), (0,1), (0,0)]), \",\")", "1,0,1,1,0,1,0,0"), Ok("array:size(array:join(()))", "0"), Ok("array:size(array:join([1, 2, 3]))", "3"), Ok("array:size(array:join(([\"a\", \"b\"], [\"c\", \"d\"])))", "4"), Ok("array:size(array:join(([\"a\", \"b\"], [\"c\", \"d\"], [ ])))", "4"), Ok("array:size(array:join(([\"a\", \"b\"], [\"c\", \"d\"], [[\"e\", \"f\"]])))", "5"), Ok("string-join(array:flatten(array:for-each([\"A\", \"B\", 1, 2], function($z) {$z instance of xs:integer})), \",\")", "false,false,true,true"), Ok("array:size(array:for-each([\"the cat\", \"sat\", \"on the mat\"], fn:tokenize#1))", "3"), Ok("count(array:for-each([\"the cat\", \"sat\", \"on the mat\"], fn:tokenize#1)(3))", "3")
);
        Run(Err("array:get([\"a\"], 0)", "FOAY0001"), Err("array:get([\"a\"], 2)", "FOAY0001"), Err("array:get([], 1)", "FOAY0001"), Err("array:get([\"a\"], (1, 1))", "XPTY0004"), Err("array:get([\"a\"], 1.0)", "XPTY0004"), Err("array:get(map{}, 1)", "XPTY0004"), Err("array:for-each([1], concat#2)", "XPTY0004"), Err("array:for-each([0], function($a){1 idiv $a})", "FOAR0001")
);
    }

    /// <summary>
    /// Aggregates and sequence functions over nodes: atomization yields
    /// xs:untypedAtomic, which aggregates cast to xs:double (F&amp;O 3.1 §14.4).
    /// </summary>
    [TestMethod]
    public void SeqSpecNodes()
    {
        Run(SqDoc, Ok("sum(//n[@v != 2]/@v)", "4"), Ok("sum(//n/@v) instance of xs:double", "true"), Ok("max(//n/@v)", "3"), Ok("min(//n/@v)", "1"), Ok("avg(//n/@v)", "2"), Ok("count(distinct-values(//n/@v))", "3"), Ok("string-join(index-of(//n/@v, '1'), ',')", "2"), Ok("count(subsequence(//n, //n[2]))", "3"), Ok("string-join(remove(//n/@v, //n[2]), ',')", "1,2")
);
        Run(SqDoc, Err("sum(//n)", "FORG0001"), Err("remove((1,2), //n[3])", "FORG0001")
);
    }
}
