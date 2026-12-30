// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.FnCoreTestHelper;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/fn_maparray_spec_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FnMaparraySpecTest
{
    /// <summary>
    /// Covers the array: functions of F&amp;O 3.1 §17.3 and map:find
    /// (§17.1.9) with the REC's own examples; array results are compared with
    /// deep-equal against the expected array constructor.
    /// </summary>
    [TestMethod]
    public void MapArraySpec()
    {
        var abcd = "[\"a\", \"b\", \"c\", \"d\"]";
        CoreRun(
            // §17.3.5 array:subarray
            Ok("deep-equal(array:subarray(" + abcd + ", 2), [\"b\", \"c\", \"d\"])", "true"), Ok("deep-equal(array:subarray(" + abcd + ", 5), [])", "true"), Ok("deep-equal(array:subarray(" + abcd + ", 2, 0), [])", "true"), Ok("deep-equal(array:subarray(" + abcd + ", 2, 1), [\"b\"])", "true"), Ok("deep-equal(array:subarray(" + abcd + ", 2, 2), [\"b\", \"c\"])", "true"), Ok("deep-equal(array:subarray(" + abcd + ", 5, 0), [])", "true"), Ok("deep-equal(array:subarray([], 1, 0), [])", "true"), Err("array:subarray(" + abcd + ", 0)", "FOAY0001"), Err("array:subarray(" + abcd + ", 6)", "FOAY0001"), Err("array:subarray(" + abcd + ", 2, -1)", "FOAY0002"), Err("array:subarray(" + abcd + ", 2, 4)", "FOAY0001"), Err("array:subarray('a', 1)", "XPTY0004"),
            // §17.3.6 array:remove
            Ok("deep-equal(array:remove([\"a\"], 1), [])", "true"), Ok("deep-equal(array:remove(" + abcd + ", 1), [\"b\", \"c\", \"d\"])", "true"), Ok("deep-equal(array:remove([\"a\", \"b\"], 2), [\"a\"])", "true"), Ok("deep-equal(array:remove(" + abcd + ", 1 to 3), [\"d\"])", "true"), Ok("deep-equal(array:remove([], ()), [])", "true"), Err("array:remove([\"a\"], 2)", "FOAY0001"), Err("array:remove([\"a\"], 0)", "FOAY0001"), Err("array:remove(1, 1)", "XPTY0004"),
            // §17.3.7 array:insert-before
            Ok("deep-equal(array:insert-before(" + abcd + ", 3, (\"x\", \"y\")), [\"a\", \"b\", (\"x\", \"y\"), \"c\", \"d\"])", "true"), Ok("deep-equal(array:insert-before(" + abcd + ", 5, (\"x\", \"y\")), [\"a\", \"b\", \"c\", \"d\", (\"x\", \"y\")])", "true"), Ok("deep-equal(array:insert-before(" + abcd + ", 3, [\"x\", \"y\"]), [\"a\", \"b\", [\"x\", \"y\"], \"c\", \"d\"])", "true"), Ok("deep-equal(array:insert-before([], 1, 'x'), ['x'])", "true"), Err("array:insert-before(" + abcd + ", 6, 'x')", "FOAY0001"), Err("array:insert-before(" + abcd + ", 0, 'x')", "FOAY0001"), Err("array:insert-before('a', 1, 'x')", "XPTY0004"),
            // §17.3.4 array:put
            Ok("deep-equal(array:put([\"a\", \"b\", \"c\"], 2, \"d\"), [\"a\", \"d\", \"c\"])", "true"), Ok("deep-equal(array:put([\"a\", \"b\", \"c\"], 2, (\"d\", \"e\")), [\"a\", (\"d\", \"e\"), \"c\"])", "true"), Ok("deep-equal(array:put([\"a\"], 1, [\"d\", \"e\"]), [[\"d\", \"e\"]])", "true"),
            // the input array is unchanged
            Ok("let $a := [\"a\", \"b\"], $b := array:put($a, 1, \"z\") return ($a(1), $b(1))", "a|z"), Err("array:put([], 1, 'x')", "FOAY0001"), Err("array:put([\"a\"], 2, 'x')", "FOAY0001"), Err("array:put('a', 1, 'x')", "XPTY0004"),
            // §17.3.9/§17.3.10 array:head / array:tail
            Ok("array:head([5, 6, 7, 8])", "5"), Ok("deep-equal(array:head([[\"a\", \"b\"], [\"c\", \"d\"]]), [\"a\", \"b\"])", "true"), Ok("deep-equal(array:head([(\"a\", \"b\"), (\"c\", \"d\")]), (\"a\", \"b\"))", "true"), Err("array:head([])", "FOAY0001"), Err("array:head(1)", "XPTY0004"), Ok("deep-equal(array:tail([5, 6, 7, 8]), [6, 7, 8])", "true"), Ok("deep-equal(array:tail([5]), [])", "true"), Err("array:tail([])", "FOAY0001"), Err("array:tail(1)", "XPTY0004"),
            // §17.3.11 array:reverse
            Ok("deep-equal(array:reverse(" + abcd + "), [\"d\", \"c\", \"b\", \"a\"])", "true"), Ok("deep-equal(array:reverse([(\"a\", \"b\"), (\"c\", \"d\")]), [(\"c\", \"d\"), (\"a\", \"b\")])", "true"), Ok("deep-equal(array:reverse([(1 to 5)]), [(1, 2, 3, 4, 5)])", "true"), Ok("deep-equal(array:reverse([]), [])", "true"), Err("array:reverse(1)", "XPTY0004"),
            // §17.3.14 array:filter
            Ok("deep-equal(array:filter([\"A\", \"B\", 1, 2], function($x) {$x instance of xs:integer}), [1, 2])", "true"), Ok("deep-equal(array:filter([\"the\", \"cat\", \"sat\", \"on\", \"the\", \"mat\"], function($s){fn:string-length($s) gt 1}), [\"the\", \"cat\", \"sat\", \"on\", \"the\", \"mat\"])", "true"), Ok("deep-equal(array:filter([\"A\", \"B\", \"\", 0, 1], boolean#1), [\"A\", \"B\", 1])", "true"),
            // the predicate must return a single xs:boolean
            Err("array:filter([\"a\"], function($x) {$x})", "XPTY0004"), Err("array:filter(1, boolean#1)", "XPTY0004"), Err("array:filter([\"a\"], abs#1)", "XPTY0004"), Err("array:filter([\"a\"], concat#2)", "XPTY0004"),
            // §17.3.15/§17.3.16 array:fold-left / array:fold-right
            Ok("array:fold-left([true(), true(), false()], true(), function($x, $y){$x and $y})", "false"), Ok("array:fold-left([true(), true(), false()], false(), function($x, $y){$x or $y})", "true"), Ok("deep-equal(array:fold-left([1, 2, 3], [], function($x, $y){[$x, $y]}), [[[[], 1], 2], 3])", "true"), Ok("array:fold-left([], 7, function($x, $y){$x + $y})", "7"), Err("array:fold-left([1], 0, function($x, $y){error()})", "FOER0000"), Err("array:fold-left(1, 0, function($x, $y){$x})", "XPTY0004"), Err("array:fold-left([1], 0, abs#1)", "XPTY0004"), Ok("array:fold-right([true(), true(), false()], true(), function($x, $y){$x and $y})", "false"), Ok("array:fold-right([true(), true(), false()], false(), function($x, $y){$x or $y})", "true"), Ok("deep-equal(array:fold-right([1, 2, 3], [], function($x, $y){[$x, $y]}), [1, [2, [3, []]]])", "true"), Err("array:fold-right([1], 0, function($x, $y){error()})", "FOER0000"), Err("array:fold-right(1, 0, function($x, $y){$x})", "XPTY0004"), Err("array:fold-right([1], 0, abs#1)", "XPTY0004"),
            // §17.3.17 array:for-each-pair
            Ok("deep-equal(array:for-each-pair([\"A\", \"B\", \"C\"], [1, 2, 3], function($x, $y) { array {$x, $y}}), [[\"A\", 1], [\"B\", 2], [\"C\", 3]])", "true"), Ok("let $A := [\"A\", \"B\", \"C\", \"D\"] return deep-equal(array:for-each-pair($A, array:tail($A), concat#2), [\"AB\", \"BC\", \"CD\"])", "true"), Ok("deep-equal(array:for-each-pair([1, 2], [10, 20, 30], function($x, $y){$x + $y}), [11, 22])", "true"), Err("array:for-each-pair([1], [2], function($x, $y){error()})", "FOER0000"), Err("array:for-each-pair(1, [2], concat#2)", "XPTY0004"), Err("array:for-each-pair([1], 2, concat#2)", "XPTY0004"), Err("array:for-each-pair([1], [2], abs#1)", "XPTY0004"),
            // §17.3.19 array:sort
            Ok("deep-equal(array:sort([1, 4, 6, 5, 3]), [1, 3, 4, 5, 6])", "true"), Ok("deep-equal(array:sort([1, -2, 5, 10, -10, 10, 8], (), fn:abs#1), [1, -2, 5, 8, 10, -10, 10])", "true"), Ok("deep-equal(array:sort([(1, 0), (1, 1), (0, 1), (0, 0)]), [(0, 0), (0, 1), (1, 0), (1, 1)])", "true"),
            // a key that is a prefix of another sorts first
            Ok("deep-equal(array:sort([(1, 2), 1, ()]), [(), 1, (1, 2)])", "true"),
            // NaN sorts before every other numeric value
            Ok("array:sort([2, xs:double('NaN'), 1])?* ! string(.)", "NaN|1|2"), Ok("array:sort([xs:double('NaN'), xs:double('NaN')])?* ! string(.)", "NaN|NaN"), Ok("array:sort([\"b\", \"a\", \"C\"])?* ! string(.)", "C|a|b"), Ok("array:sort([\"b\", \"a\", \"C\"], \"http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive\")?* ! string(.)", "a|b|C"), Ok("array:sort([\"b\", \"a\", \"C\"], \"http://www.w3.org/2005/xpath-functions/collation/codepoint\")?* ! string(.)", "C|a|b"),
            // stable for equal keys
            Ok("array:sort([\"b1\", \"a1\", \"b2\", \"a2\"], (), substring(?, 1, 1))?* ! string(.)", "a1|a2|b1|b2"), Err("array:sort([1, \"a\"])", "XPTY0004"), Err("array:sort([xs:date('2001-01-01'), 1])", "XPTY0004"), Err("array:sort([1, 2], (), function($x){error()})", "FOER0000"), Err("array:sort([\"a\", \"b\"], \"http://example.com/no-such-collation\")", "FOCH0002"), Err("array:sort(1)", "XPTY0004"),
            // §17.1.9 map:find
            Ok("let $responses := [map{0:'no', 1:'yes'}, map{0:'non', 1:'oui'}, map{0:'nein', 1:('ja', 'doch')}] return deep-equal(map:find($responses, 0), ['no', 'non', 'nein'])", "true"), Ok("let $responses := [map{0:'no', 1:'yes'}, map{0:'non', 1:'oui'}, map{0:'nein', 1:('ja', 'doch')}] return deep-equal(map:find($responses, 1), ['yes', 'oui', ('ja', 'doch')])", "true"), Ok("let $responses := [map{0:'no', 1:'yes'}, map{0:'non', 1:'oui'}, map{0:'nein', 1:('ja', 'doch')}] return deep-equal(map:find($responses, 2), [])", "true"), Ok("let $inventory := map{\"name\":\"car\", \"id\":\"QZ123\", \"parts\": [map{\"name\":\"engine\", \"id\":\"YW678\", \"parts\":[]}]} return array:size(map:find($inventory, \"parts\"))", "2"), Ok("deep-equal(map:find((1, \"a\"), \"a\"), [])", "true")
);
    }
}
