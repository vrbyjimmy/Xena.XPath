// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Specification tests of the date/time, duration and binary lexical forms, ported from go-xslt's <c>datetime_spec_test.go</c>.</summary>
[TestClass]
public sealed class DatetimeSpecTest
{
    /// <summary>
    /// Checks casting strings to the date/time types (F&amp;O
    /// 3.1 §19.2, lexical spaces of XSD 1.1 Part 2 §3.3.7–3.3.15) and their
    /// canonical string forms (F&amp;O §19.1.2.2 / XSD canonical mappings).
    /// </summary>
    [TestMethod]
    public void CaDateTimeLexical()
    {
        Run(Env(), Ok("string(xs:gYear('2000'))", "2000"), Ok("string(xs:gYear('-0012'))", "-0012"), Ok("string(xs:gYear('2000Z'))", "2000Z"), Ok("string(xs:gYear('12345'))", "12345"), Ok("string(xs:gYearMonth('2000-02-05:00'))", "2000-02-05:00"), Ok("string(xs:gMonth('--05'))", "--05"), Ok("string(xs:gMonthDay('--02-29'))", "--02-29"), Ok("string(xs:gDay('---31+14:00'))", "---31+14:00"), Ok("string(xs:date('2000-01-01-05:30'))", "2000-01-01-05:30"), Ok("string(xs:date('2000-01-01+00:00'))", "2000-01-01Z"), Ok("string(xs:dateTimeStamp('2000-01-01T00:00:00Z'))", "2000-01-01T00:00:00Z"), Ok("string(xs:time('24:00:00'))", "00:00:00"), Ok("string(xs:dateTime('2000-12-31T24:00:00'))", "2001-01-01T00:00:00"), Ok("string(xs:time('10:00:00.500'))", "10:00:00.5"), Ok("xs:time('10:00:00.1234567891') gt xs:time('10:00:00.123')", "true"), Ok("string(xs:date(' 2000-01-01 '))", "2000-01-01"), Ok("string(xs:date('0000-01-01'))", "0000-01-01"), Err("xs:gMonthDay('--02-30')", "FORG0001"), Err("xs:gDay('---32')", "FORG0001"), Err("xs:gMonth('--13')", "FORG0001"), Err("xs:gYear('02000')", "FORG0001"), Err("xs:gYear('20')", "FORG0001"), Err("xs:gYearMonth('2000')", "FORG0001"), Err("xs:gMonth('05')", "FORG0001"), Err("xs:gMonthDay('--5-1')", "FORG0001"), Err("xs:gDay('--01')", "FORG0001"), Err("xs:date('2000-13-01')", "FORG0001"), Err("xs:date('2001-02-29')", "FORG0001"), Err("xs:date('2000-01-01+14:01')", "FORG0001"), Err("xs:date('2000-01-01+15:00')", "FORG0001"), Ok("xs:date('2000-01-01-14:00') lt xs:date('2000-01-02+14:00')", "false"), Err("xs:time('24:30:00')", "FORG0001"), Err("xs:time('10:60:00')", "FORG0001"), Err("xs:time('10:00:60')", "FORG0001"), Err("xs:time('10:00')", "FORG0001"), Err("xs:dateTime('2000-01-01')", "FORG0001"), Err("xs:date('1999-02-29')", "FORG0001"), Ok("string(xs:date('2000-02-29'))", "2000-02-29"), Ok("string(xs:date('1900-02-28'))", "1900-02-28"), Err("xs:date('1900-02-29')", "FORG0001"), Err("xs:date('2000-04-31')", "FORG0001"), Err("xs:gYear('1234567890')", "FODT0001")
);
    }

    /// <summary>
    /// Checks casting to the duration types and their
    /// canonical forms (F&amp;O 3.1 §8.1, XSD 1.1 Part 2 §3.3.6 and §E.? duration
    /// canonical mapping: largest units first, zero is PT0S / P0M).
    /// </summary>
    [TestMethod]
    public void CaDurationLexical()
    {
        Run(Env(), Ok("string(xs:duration('-P1Y2M3DT4H'))", "-P1Y2M3DT4H"), Ok("string(xs:duration('P12M'))", "P1Y"), Ok("string(xs:duration('P1M'))", "P1M"), Ok("string(xs:duration('P0Y'))", "PT0S"), Ok("string(xs:duration('PT0.5S'))", "PT0.5S"), Ok("string(xs:duration('-PT1S'))", "-PT1S"), Ok("string(xs:duration('P1YT36H'))", "P1Y1DT12H"), Ok("string(xs:duration(' P1D '))", "P1D"), Ok("string(xs:yearMonthDuration('-P13M'))", "-P1Y1M"), Ok("string(xs:yearMonthDuration('P0Y'))", "P0M"), Ok("string(xs:yearMonthDuration('P2Y'))", "P2Y"), Ok("string(xs:dayTimeDuration('-PT90M'))", "-PT1H30M"), Ok("string(xs:dayTimeDuration('PT0S'))", "PT0S"), Ok("string(xs:dayTimeDuration('P1D'))", "P1D"), Ok("string(xs:dayTimeDuration('PT61.25S'))", "PT1M1.25S"), Ok("string(xs:dayTimeDuration('P200000D'))", "P200000D"), Ok("string(xs:dayTimeDuration('P200000DT1H2M3.5S'))", "P200000DT1H2M3.5S"), Ok("string(xs:dayTimeDuration('P200000DT3S'))", "P200000DT3S"), Ok("string(xs:dayTimeDuration('-P200000DT2M'))", "-P200000DT2M"), Ok("string(xs:dayTimeDuration('PT200000000000S'))", "P2314814DT19H33M20S"), Err("xs:duration('P')", "FORG0001"), Err("xs:duration('PT')", "FORG0001"), Err("xs:duration('P1YT')", "FORG0001"), Err("xs:duration('P1H')", "FORG0001"), Err("xs:duration('1Y')", "FORG0001"), Err("xs:duration('P-1Y')", "FORG0001"), Err("xs:duration('P1.5Y')", "FORG0001")
);
    }

    /// <summary>
    /// Checks casting to xs:hexBinary/xs:base64Binary (XSD 1.1
    /// Part 2 §3.3.16–17: hex digits in pairs, canonical upper case; base64 with
    /// the padding rules of RFC 2045 as restricted by XSD's lexical grammar).
    /// </summary>
    [TestMethod]
    public void CaBinaryLexical()
    {
        Run(Env(), Ok("string(xs:hexBinary('0f'))", "0F"), Ok("string(xs:hexBinary(' 0fA0 '))", "0FA0"), Err("xs:hexBinary('0')", "FORG0001"), Err("xs:hexBinary('0G')", "FORG0001"), Ok("xs:base64Binary('AQID BA==') eq xs:base64Binary('AQIDBA==')", "true"), Ok("string(xs:base64Binary('AQIDBA=='))", "AQIDBA=="), Ok("string(xs:base64Binary(xs:hexBinary('010203')))", "AQID"), Ok("string(xs:hexBinary(xs:base64Binary('AQID')))", "010203"), Err("xs:base64Binary('AR==')", "FORG0001"), Err("xs:base64Binary('A')", "FORG0001"), Err("xs:base64Binary('AQ=')", "FORG0001")
);
    }
}
