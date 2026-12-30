// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Specification tests of atomic values: canonical lexical forms, map keys, conversions and document order, ported from go-xslt's <c>atomic_value_test.go</c>.</summary>
[TestClass]
public sealed class AtomicValueSpecTest
{
    /// <summary>
    /// Checks the canonical lexical forms of F&amp;O 3.1
    /// §19.1.2.1 (casting numerics to xs:string): xs:double/xs:float use decimal
    /// notation for 1e-6 &lt;= |x| &lt; 1e6 and otherwise a mantissa with a decimal
    /// point and a bare exponent; xs:decimal has no exponent and no superfluous
    /// trailing zeros.
    /// </summary>
    [TestMethod]
    public void TyCanonicalLexical()
    {
        Run(Env(), Ok("string(xs:double('1e6'))", "1.0E6"), Ok("string(xs:double('1.5e-7'))", "1.5E-7"), Ok("string(xs:double('-2.5e10'))", "-2.5E10"), Ok("string(xs:double('123456.5'))", "123456.5"), Ok("string(xs:float('1e7'))", "1.0E7"), Ok("string(xs:double('-0'))", "-0"), Ok("string(xs:double('0'))", "0"), Ok("string(xs:double('INF'))", "INF"), Ok("string(xs:double('-INF'))", "-INF"), Ok("string(xs:decimal('1.50'))", "1.5"), Ok("string(xs:decimal('-0.000000000000000000000000019999'))", "-0.000000000000000000000000019999"), Ok("string(xs:decimal('100'))", "100"), Ok("string(xs:decimal('0.125'))", "0.125")
);
    }

    /// <summary>
    /// Checks op:same-key (F&amp;O 3.1 §17.1.1), which decides
    /// whether two atomic values are the same map key.
    /// </summary>
    [TestMethod]
    public void TyMapSameKey()
    {
        Run(Env(),
        // Numerics compare in the exact value space; NaN is the same key as NaN.
                  Ok("map{xs:double('NaN'): 1}(xs:float('NaN'))", "1"), Ok("map{xs:double('INF'): 'p', xs:double('-INF'): 'n'}(xs:float('-INF'))", "n"), Ok("map{xs:double('INF'): 'p', xs:double('-INF'): 'n'}(xs:float('INF'))", "p"), Ok("map{1: 'a'}(1.0)", "a"), Ok("map{1: 'a'}(xs:double(1))", "a"), Ok("map{1.5: 'a'}(xs:float(1.5))", "a"), Ok("count(map{xs:double('1.1'): 'd'}(1.1))", "0"), Err("map:size(map{1: 'a', 1.0: 'b'})", "XQDY0137"), // duplicate keys in a constructor (XPath 3.1 §3.11.1.1)
        // Booleans are not numbers.
                  Ok("map{true(): 'y'}(true())", "y"), Ok("map{false(): 'n'}(false())", "n"), Ok("count(map{true(): 'y'}(1))", "0"),
        // QNames compare by expanded name, not prefix.
                  Ok("map{QName('urn:a', 'p:x'): 1}(QName('urn:a', 'q:x'))", "1"), Ok("count(map{QName('urn:a', 'x'): 1}(QName('urn:b', 'x')))", "0"), Ok("count(map{QName('urn:a', 'x'): 1}('x'))", "0"),
        // xs:string, xs:anyURI and xs:untypedAtomic compare by codepoints.
                  Ok("map{'a': 1}(xs:anyURI('a'))", "1"), Ok("map{'a': 1}(xs:untypedAtomic('a'))", "1"), Ok("map{'a': 1}(xs:token('a'))", "1"), Ok("count(map{'1': 1}(1))", "0"),
        // Durations by value, across subtypes.
                  Ok("map{xs:yearMonthDuration('P1Y'): 1}(xs:duration('P12M'))", "1"), Ok("map{xs:dayTimeDuration('PT60S'): 1}(xs:duration('PT1M'))", "1"), Ok("count(map{xs:dayTimeDuration('PT1S'): 1}(xs:dayTimeDuration('PT2S')))", "0"),
        // Date/time values: same instant and same timezone presence.
                  Ok("map{xs:time('17:00:00Z'): 1}(xs:time('12:00:00-05:00'))", "1"), Ok("map{xs:date('2000-01-01'): 1}(xs:date('2000-01-01'))", "1"), Ok("count(map{xs:date('2000-01-01'): 1}(xs:date('2000-01-01Z')))", "0"), Ok("count(map{xs:date('2000-01-01'): 1}(xs:dateTime('2000-01-01T00:00:00')))", "0"), Ok("map{xs:dateTimeStamp('2000-01-01T00:00:00Z'): 1}(xs:dateTime('2000-01-01T00:00:00Z'))", "1"),
        // Binary values: same type and same octets.
                  Ok("map{xs:hexBinary('0F'): 1}(xs:hexBinary('0f'))", "1"), Ok("count(map{xs:hexBinary('0F'): 1}(xs:base64Binary('Dw==')))", "0"), Ok("map{xs:base64Binary('Dw=='): 1}(xs:base64Binary('Dw=='))", "1"),
        // map:put with a same key replaces the entry, key included
        // (F&O 3.1 §17.1.6).
                  Ok("map:keys(map:put(map{3: 'a'}, xs:float(3), 'b')) instance of xs:float", "true"), Ok("map:put(map{3: 'a'}, xs:float(3), 'b')(3)", "b"), Ok("map:size(map:put(map{3: 'a'}, 3.0, 'b'))", "1")
);

        // go-xslt also checks its Go map API (Put, Get, Contains, Copy) here; no counterpart.
    }

    /// <summary>
    /// Checks the effective boolean value (XPath 3.1 §2.4.3, FORG0006 for values
    /// that have none) and fn:number. go-xslt tests its Go conversion helpers
    /// (EffectiveBoolErr, ToBool, ToNumber, ToString, ToNodeSet) directly; these
    /// are the cases that have an XPath 3.1 counterpart.
    /// </summary>
    [TestMethod]
    public void TyConversions()
    {
        Run(Env("<r><a>x</a><b> 4.5 </b></r>"), Ok("boolean(())", "false"), Ok("boolean((/r/a, /r/b))", "true"), Ok("boolean((/r/a, 1))", "true"), Err("boolean((1, 2))", "FORG0006"), Ok("boolean(true())", "true"), Ok("boolean('')", "false"), Ok("boolean('x')", "true"), Ok("boolean(xs:double('NaN'))", "false"), Ok("boolean(2e0)", "true"), Ok("boolean(false())", "false"), Ok("boolean(xs:untypedAtomic('u'))", "true"), Ok("boolean(xs:anyURI(''))", "false"), Ok("boolean(0)", "false"), Ok("boolean(0.5)", "true"), Err("boolean(xs:date('2000-01-01'))", "FORG0006"), Err("boolean(map{})", "FORG0006"), Ok("number(1.5e0)", "1.5"), Ok("number(true())", "1"), Ok("number(false())", "0"), Ok("number(' 3.5 ')", "3.5"), Ok("number(/r/b)", "4.5"), Ok("number(4)", "4"), Ok("number(0.25)", "0.25"), Ok("number('7')", "7"), Ok("number('')", "NaN"), Ok("number('abc')", "NaN"), Ok("number(/r/a)", "NaN"), Ok("number(())", "NaN"));
    }

    /// <summary>
    /// Checks document order (duplicates removed) on a tree built in memory,
    /// whose nodes carry no order numbers: XDM 3.1 §2.4 puts a node's namespace
    /// and attribute nodes after it and before its children, and ancestors
    /// before descendants.
    /// </summary>
    [TestMethod]
    public void TyDocumentOrderUnnumbered()
    {
        var root = IXdmNode.CreateElement(new XdmQName("root"));
        var a = IXdmNode.CreateElement(new XdmQName("a"));
        root.AppendChild(a);
        root.AppendChild(IXdmNode.CreateElement(new XdmQName("b")));
        root.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), "1"));
        var c = IXdmNode.CreateElement(new XdmQName("c"));
        c.AppendChild(IXdmNode.CreateText("t"));
        a.AppendChild(c);
        Run(Env().WithContextItem(root), Ok("string-join((b, a/c, @x, a, ., a/c, b) / name(), ',')", "b,c,x,a,root,c,b"), Ok("string-join((b | a/c | @x | a | . | a/c | b) ! name(), ',')", "root,x,a,c,b"), Ok("string((b | a/c)[1])", "t"));
    }
}
