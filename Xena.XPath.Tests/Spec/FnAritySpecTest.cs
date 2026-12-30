// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/fn_arity_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FnAritySpecTest
{
    private const string NsFn = "http://www.w3.org/2005/xpath-functions";
    private const string NsMath = "http://www.w3.org/2005/xpath-functions/math";
    private const string NsMap = "http://www.w3.org/2005/xpath-functions/map";
    private const string NsArray = "http://www.w3.org/2005/xpath-functions/array";
    private const string NsXs = "http://www.w3.org/2001/XMLSchema";
    private static readonly int? I0 = (0);
    private static readonly int? I1 = (1);
    private static readonly int? I2 = (2);
    private static readonly int? Variadic = (-1);
    private const int MaxProbe = 50;

    /// <summary>
    /// Function arities come from the F&amp;O 3.1 signatures; a call or reference at
    /// an arity no signature defines is XPST0017 (XPath 3.1 §3.1.5), and
    /// fn:function-lookup at such an arity returns the empty sequence (§16.1.2).
    /// </summary>
    [TestMethod]
    public void ArityDirectCalls()
    {
        Run(Err("abs()", "XPST0017"), Err("abs(1, 2)", "XPST0017"), Err("string(1, 2)", "XPST0017"), Err("math:pi(1)", "XPST0017"), Err("math:atan2(1)", "XPST0017"), Err("concat('a')", "XPST0017")
);
        Run(Ok("concat('a', 'b', 'c', 'd', 'e')", "abcde"), Ok("string-join(('a', 'b'))", "ab"), Ok("math:atan2(0e0, 1e0)", "0")
);
    }

    [TestMethod]
    public void ArityFunctionLookup()
    {
        Run(
            // format-date exists only with 2 and 5 arguments.
            Ok("exists(function-lookup(xs:QName('fn:format-date'), 2))", "true"), Ok("exists(function-lookup(xs:QName('fn:format-date'), 3))", "false"), Ok("exists(function-lookup(xs:QName('fn:format-date'), 4))", "false"), Ok("exists(function-lookup(xs:QName('fn:format-date'), 5))", "true"), Ok("exists(function-lookup(xs:QName('fn:round'), 2))", "true"), Ok("exists(function-lookup(xs:QName('fn:round'), 3))", "false"), Ok("exists(function-lookup(xs:QName('math:atan2'), 2))", "true"), Ok("exists(function-lookup(xs:QName('math:atan2'), 1))", "false"), Ok("exists(function-lookup(xs:QName('xs:integer'), 1))", "true"), Ok("exists(function-lookup(xs:QName('xs:integer'), 2))", "false"), Ok("exists(function-lookup(xs:QName('fn:concat'), 7))", "true"), Ok("function-lookup(xs:QName('fn:concat'), 3)('a', 'b', 'c')", "abc")
);
    }

    /// <summary>
    /// Port of go-xslt's <c>StdFuncArity</c> test against
    /// FunctionLibrary.getDefault(): the lowest and highest arity of a
    /// known function (-1 for "variadic"), or unknown.
    /// </summary>
    [TestMethod]
    public void ArityStdFuncArity()
    {
        object?[][] cases = [ [ NsFn, "abs", I1, I1, true ],
                                                                    [ NsFn, "round", I1, I2, true ],
                                                                    [ NsFn, "concat", I2, Variadic, true ],
                                                                    [ NsMath, "pi", I0, I0, true ],
                                                                    [ NsMath, "atan2", I2, I2, true ],
                                                                    [ NsMap, "merge", I1, I2, true ],
                                                                    [ NsMap, "get", I2, I2, true ],
                                                                    [ NsArray, "join", I1, I1, true ],
                                                                    [ NsArray, "for-each", I2, I2, true ],
                                                                    [ NsXs, "integer", I1, I1, true ],
                                                                    [ NsXs, "NMTOKENS", I1, I1, true ],
                                                                    [ NsFn, "no-such-function", I0, I0, false ],
                                                                    [ NsMath, "no-such-function", I0, I0, false ],
                                                                    [ NsMap, "no-such-function", I0, I0, false ],
                                                                    [ NsArray, "no-such-function", I0, I0, false ],
                                                                    [ NsXs, "noSuchType", I0, I0, false ],
                                                                    [ "http://example.com/other", "f", I0, I0, false ] ];
        var lib = FunctionLibrary.Default;
        List<string> errors = new();
        foreach (var @case in cases)
        {
            var name = new XdmQName((string)@case[0]!, (string)@case[1]!);
            var known = ((bool?)@case[4]!).Value;
            var lo = -1;
            var hi = -1;
            for (var n = 0; n <= MaxProbe; n++)
                if (lib.GetFunction(name, n) != null)
                {
                    if (lo < 0)
                        lo = n;
                    hi = n;
                }
            if (hi == MaxProbe)
                hi = Variadic!.Value;
            var gotKnown = lo >= 0;
            if (gotKnown != known ||
                (known && (lo != ((int?)@case[2]!).Value || hi != ((int?)@case[3]!).Value)))
                errors.Add(name + " = " + lo + ", " + hi + ", " + gotKnown + "; want " + @case[2] + ", " + @case[3] + ", " + known);
        }
        Assert.IsTrue(errors.Count == 0, errors.ToString());
    }

    /// <summary>
    /// Port of go-xslt's <c>StdArityOK</c> test against
    /// FunctionLibrary.getDefault().
    /// </summary>
    [TestMethod]
    public void ArityStdArityOK()
    {
        object?[][] cases = [ [ NsFn, "format-date", I2!, true ],
                                                                    [ NsFn, "format-date", (3), false ],
                                                                    [ NsFn, "format-date", (4), false ],
                                                                    [ NsFn, "format-date", (5), true ],
                                                                    [ NsFn, "format-dateTime", (3), false ],
                                                                    [ NsFn, "format-time", (5), true ],
                                                                    [ NsFn, "concat", I1, false ],
                                                                    [ NsFn, "concat", (100), true ],
                                                                    [ NsFn, "abs", I0, false ],
                                                                    [ NsFn, "abs", I1, true ],
                                                                    [ NsMath, "pi", I0, true ],
                                                                    [ NsMath, "pi", I1, false ],
                                                                    [ NsMap, "merge", I2, true ],
                                                                    [ NsMap, "merge", (3), false ],
                                                                    [ NsArray, "size", I1, true ],
                                                                    [ NsXs, "integer", I1, true ],
                                                                    [ NsXs, "integer", I2, false ],
                                                                    [ NsFn, "no-such-function", I1, false ] ];
        var lib = FunctionLibrary.Default;
        List<string> errors = new();
        foreach (var @case in cases)
        {
            var name = new XdmQName((string)@case[0]!, (string)@case[1]!);
            var got = lib.GetFunction(name, ((int?)@case[2]!).Value) != null;
            if (got != ((bool?)@case[3]!).Value)
                errors.Add(name + "#" + @case[2] + " = " + got + ", want " + @case[3]);
        }
        Assert.IsTrue(errors.Count == 0, errors.ToString());
    }

    /// <summary>
    /// Named function references carry the declared F&amp;O signature, so function
    /// tests judge them by it (XPath 3.1 §2.5.6.3: parameter types are
    /// contravariant, the result type covariant).
    /// </summary>
    [TestMethod]
    public void AritySignedReferences()
    {
        Run(Ok("name#1 instance of function(node()?) as xs:string", "true"), Ok("name#1 instance of function(item()) as xs:string", "false"), Ok("abs#1 instance of function(xs:numeric?) as xs:numeric?", "true"), Ok("abs#1 instance of function(xs:integer) as xs:numeric?", "true"), Ok("abs#1 instance of function(xs:string) as xs:numeric?", "false"), Ok("count#1 instance of function(item()*) as xs:integer", "true"), Ok("count#1 instance of function(item()*) as xs:string", "false"), Ok("true#0 instance of function() as xs:boolean", "true"), Ok("concat#2 instance of function(xs:anyAtomicType?, xs:anyAtomicType?) as xs:string", "true"), Ok("substring#2 instance of function(xs:string?, xs:double) as xs:string", "true"), Ok("filter#2 instance of function(item()*, function(item()) as xs:boolean) as item()*", "true"), Ok("filter#2 instance of function(function(*), item()*) as item()*", "false"), Ok("math:pi#0 instance of function() as xs:double", "true"), Ok("function-arity(math:pi#0)", "0")
);
    }
}
