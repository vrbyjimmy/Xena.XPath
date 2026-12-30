// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.FnCoreTestHelper;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/fn_hof_spec_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FnHofSpecTest
{
    /// <summary>
    /// Covers fn:function-name, fn:function-arity,
    /// fn:function-lookup and fn:apply (F&amp;O 3.1 §16.1/§16.2) with the REC's
    /// examples, function items from every built-in namespace, and the
    /// documented error codes.
    /// </summary>
    [TestMethod]
    public void HofSpec()
    {
        CoreRun(
            // §16.1.2 fn:function-name
            Ok("local-name-from-QName(function-name(fn:substring#2))", "substring"), Ok("namespace-uri-from-QName(function-name(fn:substring#2))", "http://www.w3.org/2005/xpath-functions"), Ok("namespace-uri-from-QName(function-name(math:pi#0))", "http://www.w3.org/2005/xpath-functions/math"), Ok("namespace-uri-from-QName(function-name(map:get#2))", "http://www.w3.org/2005/xpath-functions/map"), Ok("namespace-uri-from-QName(function-name(array:size#1))", "http://www.w3.org/2005/xpath-functions/array"), Ok("namespace-uri-from-QName(function-name(xs:integer#1))", "http://www.w3.org/2001/XMLSchema"), Ok("local-name-from-QName(function-name(xs:integer#1))", "integer"), Ok("function-name(function($node){count($node/*)})", "()"), Ok("function-name(substring(?, 1, 1))", "()"), Ok("function-name(map{})", "()"), Err("function-name((abs#1, abs#1))", "XPTY0004"), Err("function-name(1)", "XPTY0004"),
            // §16.1.3 fn:function-arity
            Ok("function-arity(fn:substring#2)", "2"), Ok("function-arity(function($node){name($node)})", "1"), Ok("let $initial := fn:substring(?, 1, 1) return function-arity($initial)", "1"), Ok("function-arity(map{})", "1"), Ok("function-arity([1, 2])", "1"), Err("function-arity(())", "XPTY0004"), Err("function-arity('abs')", "XPTY0004"),
            // §16.1.1 fn:function-lookup
            Ok("function-lookup(xs:QName('fn:substring'), 2)('abcd', 2)", "bcd"), Ok("function-lookup(xs:QName('fn:abs'), 1)(-3)", "3"), Ok("function-lookup(QName('http://www.w3.org/2005/xpath-functions/math', 'sqrt'), 1)(4)", "2"), Ok("function-lookup(QName('http://www.w3.org/2005/xpath-functions/map', 'size'), 1)(map{1:2})", "1"), Ok("function-lookup(QName('http://www.w3.org/2005/xpath-functions/array', 'size'), 1)([1, 2, 3])", "3"), Ok("function-lookup(QName('http://www.w3.org/2001/XMLSchema', 'integer'), 1)('12') + 1", "13"), Ok("function-arity(function-lookup(xs:QName('fn:concat'), 4))", "4"),
            // no such function, wrong arity, no namespace: the empty sequence
            Ok("function-lookup(xs:QName('fn:abs'), 3)", "()"), Ok("function-lookup(QName('', 'abs'), 1)", "()"), Ok("function-lookup(QName('http://example.com/none', 'f'), 0)", "()"), Ok("function-lookup(QName('http://www.w3.org/2005/xpath-functions', 'no-such-function'), 1)", "()"), Ok("function-lookup(QName('http://www.w3.org/2005/xpath-functions/math', 'no-such'), 1)", "()"),
            // $name as xs:QName and $arity as xs:integer are required singletons
            Err("function-lookup((), 1)", "XPTY0004"), Err("function-lookup('fn:abs', 1)", "XPTY0004"), Err("function-lookup(xs:QName('fn:abs'), ())", "XPTY0004"), Err("function-lookup((xs:QName('fn:abs'), xs:QName('fn:abs')), 1)", "XPTY0004"),
            // §16.2.1 fn:apply
            Ok("apply(fn:concat#3, [\"a\", \"b\", \"c\"])", "abc"), Ok("apply(function($a, $b){$a * $b}, [6, 7])", "42"), Ok("apply(map{'k': 'v'}, ['k'])", "v"), Err("apply(abs#1, [1, 2])", "FOAP0001"), Err("apply(abs#1, [])", "FOAP0001"), Err("apply(abs#1, 1)", "XPTY0004"), Err("apply(1, [1])", "XPTY0004")
);
    }
}
