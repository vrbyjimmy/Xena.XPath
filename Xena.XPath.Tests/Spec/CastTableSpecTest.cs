// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Specification tests of the casting table, ported from go-xslt's <c>cast_table_test.go</c>.</summary>
[TestClass]
public sealed class CastTableSpecTest
{
    /// <summary>
    /// TestTyCastingTable walks the F&amp;O 3.1 §19.1 casting table: each row is a
    /// source type, each column a target, and the cell says whether the cast is
    /// always allowed (Y), never allowed (N → XPTY0004), or allowed subject to
    /// the value (M → FORG0001/FOCA0002 when the value does not fit). The
    /// expected results are the canonical lexical forms of §19.1.1–§19.1.6 and
    /// XSD 1.1 Part 2.
    /// </summary>
    [TestMethod]
    public void TyCastingTable()
    {
        Run(Env(),
        // §19.1.2.1 casting to xs:string / xs:untypedAtomic: always allowed,
        // the canonical lexical form of the value.
                  Ok("string(xs:double('1e3') cast as xs:untypedAtomic)", "1000"), Ok("(3.50 cast as xs:untypedAtomic) instance of xs:untypedAtomic", "true"), Ok("xs:hexBinary('0aff') cast as xs:string", "0AFF"), Ok("xs:duration('P1Y13M') cast as xs:string", "P2Y1M"),
        // §19.1.2.2 casting to numeric types.
                  Ok("true() cast as xs:double", "1"), Ok("false() cast as xs:float", "0"), Ok("true() cast as xs:decimal", "1"), Ok("false() cast as xs:decimal", "0"), Ok("true() cast as xs:integer", "1"), Ok("false() cast as xs:integer", "0"), Ok("xs:untypedAtomic(' 12 ') cast as xs:integer", "12"), Ok("'INF' cast as xs:double", "INF"), Ok("'-INF' cast as xs:double", "-INF"), Ok("'NaN' cast as xs:float", "NaN"), Err("'Infinity' cast as xs:double", "FORG0001"), Err("'abc' cast as xs:double", "FORG0001"), Ok("'1.5e2' cast as xs:double", "150"), Ok("xs:float('1.5') cast as xs:double", "1.5"), Ok("1.5 cast as xs:float", "1.5"), Ok("xs:double('-7.9') cast as xs:integer", "-7"), Ok("xs:float('2.5') cast as xs:integer", "2"), Err("xs:double('NaN') cast as xs:integer", "FOCA0002"), Err("xs:double('INF') cast as xs:integer", "FOCA0002"), Err("xs:float('-INF') cast as xs:decimal", "FOCA0002"), Err("xs:double('NaN') cast as xs:decimal", "FOCA0002"), Ok("xs:double('0.5') cast as xs:decimal", "0.5"), Ok("12.75 cast as xs:integer", "12"), Ok("-12.75 cast as xs:integer", "-12"), Ok("7 cast as xs:decimal", "7"), Ok("(7 cast as xs:decimal) instance of xs:integer", "false"), Err("'1e3' cast as xs:decimal", "FORG0001"), Err("'12.5.1' cast as xs:decimal", "FORG0001"), Ok("' -3.25 ' cast as xs:decimal", "-3.25"), Err("'3.0' cast as xs:integer", "FORG0001"), Ok("'99999999999999999999999' cast as xs:integer", "99999999999999999999999"), Err("'12a' cast as xs:integer", "FORG0001"), Err("xs:date('2000-01-01') cast as xs:integer", "XPTY0004"), Err("xs:anyURI('1') cast as xs:double", "XPTY0004"), Err("xs:hexBinary('01') cast as xs:decimal", "XPTY0004"), Err("xs:duration('P1D') cast as xs:float", "XPTY0004"),
        // Derived integer types: value-space bounds (XSD Part 2 §3.4.x).
                  Ok("'127' cast as xs:byte", "127"), Err("'128' cast as xs:byte", "FORG0001"), Err("-129 cast as xs:byte", "FORG0001"), Err("32768 cast as xs:short", "FORG0001"), Err("2147483648 cast as xs:int", "FORG0001"), Err("9223372036854775808 cast as xs:long", "FORG0001"), Err("-1 cast as xs:unsignedInt", "FORG0001"), Err("256 cast as xs:unsignedByte", "FORG0001"), Err("65536 cast as xs:unsignedShort", "FORG0001"), Ok("18446744073709551615 cast as xs:unsignedLong", "18446744073709551615"), Err("18446744073709551616 cast as xs:unsignedLong", "FORG0001"), Err("0 cast as xs:positiveInteger", "FORG0001"), Ok("0 cast as xs:nonNegativeInteger", "0"), Err("1 cast as xs:nonPositiveInteger", "FORG0001"), Err("0 cast as xs:negativeInteger", "FORG0001"), Ok("-5 cast as xs:negativeInteger", "-5"), Ok("(5 cast as xs:short) instance of xs:int", "true"), Ok("(5 cast as xs:unsignedByte) instance of xs:nonNegativeInteger", "true"),
        // §19.1.4 casting to xs:boolean.
                  Ok("0 cast as xs:boolean", "false"), Ok("xs:double('NaN') cast as xs:boolean", "false"), Ok("-0.5 cast as xs:boolean", "true"), Ok("'1' cast as xs:boolean", "true"), Ok("' false ' cast as xs:boolean", "false"), Err("'TRUE' cast as xs:boolean", "FORG0001"),
        // §19.1.5 casting to duration and date/time types.
                  Ok("xs:dateTime('2002-05-31T13:20:00-05:00') cast as xs:date", "2002-05-31-05:00"), Ok("xs:dateTime('2002-05-31T13:20:00-05:00') cast as xs:time", "13:20:00-05:00"), Ok("xs:dateTime('2002-05-31T13:20:00-05:00') cast as xs:gYear", "2002-05:00"), Ok("xs:dateTime('2002-05-31T13:20:00-05:00') cast as xs:gYearMonth", "2002-05-05:00"), Ok("xs:dateTime('2002-05-31T13:20:00-05:00') cast as xs:gMonth", "--05-05:00"), Ok("xs:dateTime('2002-05-31T13:20:00-05:00') cast as xs:gMonthDay", "--05-31-05:00"), Ok("xs:dateTime('2002-05-31T13:20:00-05:00') cast as xs:gDay", "---31-05:00"), Ok("xs:dateTime('2002-05-31T13:20:00Z') cast as xs:dateTimeStamp", "2002-05-31T13:20:00Z"), Ok("xs:date('2002-05-31') cast as xs:dateTime", "2002-05-31T00:00:00"), Ok("xs:date('2002-05-31Z') cast as xs:gMonthDay", "--05-31Z"), Ok("xs:date('2002-05-31') cast as xs:gDay", "---31"), Err("xs:date('2002-05-31') cast as xs:dateTimeStamp", "FORG0001"), Err("xs:date('2002-05-31') cast as xs:time", "XPTY0004"), Err("xs:time('13:20:00') cast as xs:date", "XPTY0004"), Err("xs:gYear('2002') cast as xs:date", "XPTY0004"), Ok("xs:gYear('2002') cast as xs:gYear", "2002"), Err("xs:gMonth('--05') cast as xs:gDay", "XPTY0004"), Err("'2001-01-01T00:00:00' cast as xs:dateTimeStamp", "FORG0001"), Ok("'2001-01-01T00:00:00+01:00' cast as xs:dateTimeStamp", "2001-01-01T00:00:00+01:00"), Err("'2001-13-01' cast as xs:date", "FORG0001"), Err("12 cast as xs:date", "XPTY0004"), Err("true() cast as xs:dateTime", "XPTY0004"), Ok("xs:duration('P1Y2M3DT4H') cast as xs:yearMonthDuration", "P1Y2M"), Ok("xs:duration('P1Y2M3DT4H') cast as xs:dayTimeDuration", "P3DT4H"), Ok("xs:yearMonthDuration('P1Y') cast as xs:dayTimeDuration", "PT0S"), Ok("xs:dayTimeDuration('PT5M') cast as xs:yearMonthDuration", "P0M"), Ok("xs:dayTimeDuration('PT5M') cast as xs:duration", "PT5M"), Err("'P1Y2D' cast as xs:yearMonthDuration", "FORG0001"), Err("'P1Y2D' cast as xs:dayTimeDuration", "FORG0001"), Err("'P1Q' cast as xs:duration", "FORG0001"), Ok("' P2M ' cast as xs:yearMonthDuration", "P2M"), Err("3 cast as xs:duration", "XPTY0004"), Err("xs:date('2000-01-01') cast as xs:dayTimeDuration", "XPTY0004"),
        // §19.1.6 casting to binary types.
                  Ok("xs:hexBinary('48656C6C6F') cast as xs:base64Binary", "SGVsbG8="), Ok("xs:base64Binary('SGVsbG8=') cast as xs:hexBinary", "48656C6C6F"), Ok("xs:base64Binary('SGVsbG8=') cast as xs:base64Binary", "SGVsbG8="), Ok("xs:hexBinary('ff') cast as xs:hexBinary", "FF"), Err("'ABC' cast as xs:hexBinary", "FORG0001"), Err("'zz' cast as xs:hexBinary", "FORG0001"), Err("'@@@' cast as xs:base64Binary", "FORG0001"), Err("1 cast as xs:hexBinary", "XPTY0004"), Err("true() cast as xs:base64Binary", "XPTY0004"),
        // §19.1.7 casting to xs:anyURI and §19.1.3 to xs:QName.
                  Ok("'  http://example.com/a  ' cast as xs:anyURI", "http://example.com/a"), Err("1 cast as xs:anyURI", "XPTY0004"), Ok("xs:anyURI('http://a/') cast as xs:string", "http://a/"), Err("xs:anyURI('x') cast as xs:QName", "XPTY0004"), Err("12 cast as xs:QName", "XPTY0004"), Ok("local-name-from-QName(xs:QName('xs:integer') cast as xs:QName)", "integer"),
        // Abstract and unknown targets are static errors (XPath 3.1 §3.14.2).
                  Err("1 cast as xs:NOTATION", "XPST0080"), Err("1 cast as xs:anyAtomicType", "XPST0080"),
                  // go-xslt expects XPST0051; XPath 3.1 §3.14.2 names XQST0052 for a cast target that is not a known
                  // simple type.
                  Err("1 cast as xs:doesNotExist", "XQST0052"),
        // §19.1.1 casting to (derived) string types applies the whiteSpace
        // facet, then checks the lexical space.
                  Ok("'  a   b  ' cast as xs:token", "a b"), Ok("string-to-codepoints(concat('a', codepoints-to-string(9), 'b') cast as xs:normalizedString)[2]", "32"), Ok("'en-US' cast as xs:language", "en-US"), Err("'abcdefghi' cast as xs:language", "FORG0001"), Ok("'a:b' cast as xs:Name", "a:b"), Err("'1a' cast as xs:Name", "FORG0001"), Err("'a:b' cast as xs:NCName", "FORG0001"), Ok("' id1 ' cast as xs:ID", "id1"), Err("'x y' cast as xs:IDREF", "FORG0001"), Ok("'e1' cast as xs:ENTITY", "e1"), Ok("'-.x' cast as xs:NMTOKEN", "-.x"), Err("'a b' cast as xs:NMTOKEN", "FORG0001"), Ok("true() cast as xs:token", "true"), Ok("12 cast as xs:NMTOKEN", "12"),
                  // go-xslt expects XPTY0004. Every primitive type casts to xs:string, and a cast to a type derived from
                  // it goes through xs:string (F&O 3.1 §19.3), so this cast is allowed; QT3 K2-SeqExprCast-177 and
                  // cbcl-cast-name-002 expect FORG0001 (not XPTY0004) where the lexical form does not fit.
                  Ok("xs:date('2000-01-01') cast as xs:token", "2000-01-01"), Err("xs:date('2000-01-01') cast as xs:Name", "FORG0001"), Ok("('a' cast as xs:NCName) instance of xs:Name", "true"), Ok("('a' cast as xs:NCName) instance of xs:NMTOKEN", "false"),
        // xs:numeric is the union (xs:double, xs:float, xs:decimal) — XPath
        // 3.1 §2.5.5.3; a member-typed value is kept, anything else is cast
        // to the first member that accepts it.
                  Ok("(17 cast as xs:numeric) instance of xs:integer", "true"), Ok("('12' cast as xs:numeric) instance of xs:double", "true"),
        // Empty operand: `cast as T?` gives (), `cast as T` is XPTY0004.
                  Ok("count(() cast as xs:integer?)", "0"), Err("() cast as xs:integer", "XPTY0004"), Err("(1, 2) cast as xs:integer", "XPTY0004"),
        // castable as never raises a dynamic error.
                  Ok("'x' castable as xs:integer", "false"), Ok("'P1Y' castable as xs:yearMonthDuration", "true"), Ok("xs:double('NaN') castable as xs:integer", "false"), Ok("() castable as xs:integer?", "true"), Ok("() castable as xs:integer", "false")
);
    }

    /// <summary>
    /// Pins the exported Go entry points CastTo, Castable,
    /// CallConstructor and AtomicFromItem on the same casting rules.
    /// </summary>
    [TestMethod]
    public void TyCastToAPI()
    {
        // go-xslt tests its Go entry points CastTo, Castable, CallConstructor,
        // AtomicFromItem and ItemAtomTypeTag; the same rules through XPath:
        Run(Env("<r><!--c--><?p data?><e>v</e></r>"), Ok("'42' cast as xs:integer instance of xs:integer", "true"), Ok("true() cast as xs:double", "1"), Ok("(2.5 cast as xs:string) instance of xs:string", "true"), Err("map{} cast as xs:string", "FOTY0013"), Ok("'abc' castable as xs:integer", "false"), Ok("'12' castable as xs:byte", "true"), Ok("xs:integer('7')", "7"), Ok("count(xs:integer(()))", "0"), Err("xs:noSuchType('7')", "XPST0017"), Err("xs:integer('x')", "FORG0001"),
                  // Comment and PI nodes atomize to xs:string (XDM 3.1 §6.6.5/§6.7.5);
                  // element nodes to xs:untypedAtomic (§6.2.5).
                  Ok("data(/r/comment()) instance of xs:string", "true"), Ok("data(/r/processing-instruction()) instance of xs:string", "true"), Ok("data(/r/e) instance of xs:untypedAtomic", "true"));
    }

    /// <summary>
    /// Covers fn:data's atomization of arrays (XPath 3.1 §2.4.2):
    /// an array atomizes to the atomization of its members, recursively.
    /// </summary>
    [TestMethod]
    public void TyAtomize()
    {
        Run(Env(), Ok("string-join(data([1, [2, 3], ()]), ',')", "1,2,3"), Ok("count(data([]))", "0")
);
    }
}
