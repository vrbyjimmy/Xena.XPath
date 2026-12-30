// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Test class for class FnFormat. Most cases are taken from the W3C
/// QT3 test suite (format-integer, format-number, format-date, format-dateTime,
/// format-time).
/// </summary>
[TestClass]
public sealed class FnFormatTest
{
    private static readonly FunctionLibrary Lib = new FunctionLibrary();
    static FnFormatTest()
    {
        FnFormat.Register(Lib);
    }

    private static XdmSequence SImpl(string s)
    {
        return s == null ? XdmSequence.Empty : XdmSequence.Of(XdmAtomic.String(s));
    }

    private static string? CallCtx(DynamicContext ctx, string name, params XdmSequence[] args)
    {
        var def = Lib.GetFunction(new XdmQName(XdmConstants.NsFn, name), args.Length);
        Assert.IsNotNull(def, name + "#" + args.Length);
        var res = def.Impl(ctx, [.. args]);
        return res.IsEmpty ? null : ((XdmAtomic)res.First).StringValue;
    }

    private static string CallImpl(string name, params XdmSequence[] args)
    {
        return CallCtx(new DynamicContext(new StaticContext()), name, args)!;
    }

    private static void Err(string code, string name, params XdmSequence[] args)
    {
        try
        {
            CallImpl(name, args);
            Assert.Fail("Expected " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code);
        }
    }

    private static string Fi(long n, string picture)
    {
        return CallImpl("format-integer", XdmSequence.Of(XdmAtomic.Integer(n)), SImpl(picture));
    }

    private static string Fi(long n, string picture, string lang)
    {
        return CallImpl("format-integer", XdmSequence.Of(XdmAtomic.Integer(n)), SImpl(picture), SImpl(lang));
    }

    private static XdmSequence Dec(string s)
    {
        return XdmSequence.Of(XdmAtomic.Decimal(BigDecimal.Parse(s)));
    }

    private static XdmSequence DblImpl(double d)
    {
        return XdmSequence.Of(XdmAtomic.Double(d));
    }

    private static string FnName(XdmSequence value, string picture)
    {
        return CallImpl("format-number", value, SImpl(picture));
    }

    private static XdmSequence V(AtomicType type, string lexical)
    {
        return XdmSequence.Of(XdmAtomic.Of(type, XdmDateTimeValue.Parse(type, lexical)));
    }

    private static string Fname(AtomicType type)
    {
        return type == AtomicType.Date ? "format-date" : type == AtomicType.Time ? "format-time" : "format-dateTime";
    }

    private static string Fd(AtomicType type, string lexical, string picture)
    {
        return CallImpl(Fname(type), V(type, lexical), SImpl(picture));
    }

    private static string Fd(AtomicType type, string lexical, string picture, string? lang, string? cal, string? place)
    {
        return CallImpl(Fname(type), V(type, lexical), SImpl(picture), SImpl(lang!), SImpl(cal!), SImpl(place!));
    }

    private static string DateImpl(string lexical, string picture)
    {
        return Fd(AtomicType.Date, lexical, picture);
    }

    private static string Dt(string lexical, string picture)
    {
        return Fd(AtomicType.DateTime, lexical, picture);
    }

    private static string TimeImpl(string lexical, string picture)
    {
        return Fd(AtomicType.Time, lexical, picture);
    }

    [TestMethod]
    public void TestFormatInteger()
    {
        Assert.AreEqual("123", Fi(123, "1"));
        Assert.AreEqual("123", Fi(123, "001"));
        Assert.AreEqual("00123", Fi(123, "00001"));
        Assert.AreEqual("-123", Fi(-123, "9"));
        Assert.AreEqual("-00123", Fi(-123, "99999"));
        Assert.AreEqual("000", Fi(0, "000"));
        Assert.AreEqual("007", Fi(7, "000"));
        Assert.AreEqual("-045", Fi(-45, "000"));
        Assert.AreEqual("1,234,567", Fi(1234567, "#,##0"));
        Assert.AreEqual("d", Fi(4, "a"));
        Assert.AreEqual("AB", Fi(28, "A"));
        Assert.AreEqual("xiv", Fi(14, "i"));
        Assert.AreEqual("MCMLXXXIV", Fi(1984, "I"));
        Assert.AreEqual("5000", Fi(5000, "I"));
        Assert.AreEqual("١٢", Fi(12, "١"));
        Assert.AreEqual("Ten", Fi(10, "Ww"));
        Assert.AreEqual("TEN", Fi(10, "W"));
        Assert.AreEqual("ten", Fi(10, "w"));
        Assert.AreEqual("1,500,000", Fi(1500000, "0,000"));
        Assert.AreEqual("1,500,000", Fi(1500000, "#,###,000"));
        Assert.AreEqual("1500000", Fi(1500000, "#"));
        Assert.AreEqual("1500000", Fi(1500000, "#a"));
        Assert.AreEqual("1500𐄀0,00", Fi(1500000, "###𐄀0,00"));
        Assert.AreEqual("602)347-826", Fi(602347826, "#(000)000-000"));
        Assert.AreEqual("SECOND", Fi(2, "W;o"));
        Assert.AreEqual("Erster", Fi(1, "Ww;o(-er)", "de"));
        Assert.AreEqual("Deuxième", Fi(2, "Ww;o", "fr"));
        Assert.AreEqual("Quinto", Fi(5, "Ww;o(-o)", "it"));
        Assert.AreEqual("Quinta", Fi(5, "Ww;o(-a)", "it"));
        Assert.AreEqual("1st", Fi(1, "1;o(-en)"));
        Assert.AreEqual("One", Fi(1, "Ww;t"));
        Assert.AreEqual("1234th", Fi(1234, "()Ww;o"));
        Assert.AreEqual("1234", Fi(1234, "\n"));
        Assert.AreEqual("𐒡,𐒢𐒣𐒤", Fi(1234, "#,𐒠𐒠𐒠"));
        Assert.AreEqual("-85th", Fi(-85, "1;o"));
        Assert.AreEqual("-Fifth", Fi(-5, "Ww;o"));
        Assert.AreEqual("Zero", Fi(0, "Ww"));
        Assert.AreEqual("③", Fi(3, "①"));
        Assert.AreEqual("⑶", Fi(3, "⑴"));
        Assert.AreEqual("⒊", Fi(3, "⒈"));
        Assert.AreEqual("Γ", Fi(3, "Α"));
        Assert.AreEqual("γ", Fi(3, "α"));
        Assert.AreEqual("二千二十五", Fi(2025, "一"));
        Assert.AreEqual("12 345 678 901", Fi(12345678901L, "# 000"));
        Assert.AreEqual("123", Fi(123, "#0"));
        Assert.AreEqual("001", Fi(1, "001;"));
        Assert.AreEqual("1;234", Fi(1234, "#;##1;"));
        Assert.AreEqual("Eleven", Fi(11, "Ww", "en"));
        Assert.AreEqual("Eleven", Fi(11, "Ww", "@*!+%"));
        Assert.AreEqual("Zwanzigste", Fi(20, "Ww;o(%spellout-ordinal)", "de"));
        Assert.AreEqual("zeroth", Fi(0, "w;o"));
        Assert.AreEqual("one hundredth", Fi(100, "w;o"));
        Assert.AreEqual("12345,6,78,9", Fi(123456789, "0,0,00,0"));
        Assert.AreEqual("1,23,45,67,89", Fi(123456789, "00,00,00"));
        Assert.AreEqual("12345,67,89", Fi(123456789, "000,00,00"));
        Assert.AreEqual("-8,500th", Fi(-8500, "#,##1;o"));
        Assert.AreEqual("one thousand nine hundred and ninety", Fi(1990, "w"));
        Assert.AreEqual("two thousand and first", Fi(2001, "w;o"));
        Assert.AreEqual("DREISSIG", Fi(30, "W", "de"));
        Assert.AreEqual("", CallImpl("format-integer", XdmSequence.Empty, SImpl("Ww")));
        Assert.AreEqual("123456789012345678901234567890", CallImpl("format-integer", XdmSequence.Of(XdmAtomic.Integer(BigInteger.Parse("123456789012345678901234567890", CultureInfo.InvariantCulture))), SImpl("1")));
        foreach (var bad in new string[] { "", "0,000,", "11#0,000", ",123", "0,00,,000", "1;o(-er)z", "Ww;o()(", "123١", "0#", ";", "1o", "Ww;o(" })
            Err("FODF1310", "format-integer", XdmSequence.Of(XdmAtomic.Integer(1)), SImpl(bad));
    }

    [TestMethod]
    public void TestFormatNumber()
    {
        Assert.AreEqual("087,504.481200", FnName(Dec("87504.4812"), "000,000.000000"));
        Assert.AreEqual("1,235,464.8812", FnName(Dec("1235464.8812"), "##,###,000.000###"));
        Assert.AreEqual("-102,136.4812", FnName(Dec("-102136.4812"), "000,000.000###"));
        Assert.AreEqual("87,504.4812", FnName(Dec("-87504.4812"), "000,000.000###;###,###.000###"));
        Assert.AreEqual("48.57%", FnName(Dec("0.4857"), "###.###%"));
        Assert.AreEqual("485.7‰", FnName(Dec("0.4857"), "###.###‰"));
        Assert.AreEqual("¤95.4857", FnName(Dec("95.4857"), "¤###.####"));
        Assert.AreEqual("PREFIX185.2812SUFFIX", FnName(Dec("185.2812"), "PREFIX##00.000###SUFFIX"));
        Assert.AreEqual("Infinity", FnName(DblImpl(double.PositiveInfinity), "###############################"));
        Assert.AreEqual("-Infinity", FnName(DblImpl(double.NegativeInfinity), "###############################"));
        Assert.AreEqual("NaN", FnName(DblImpl(double.NaN), "#############"));
        Assert.AreEqual("NaN", FnName(XdmSequence.Empty, "###.###"));
        Assert.AreEqual("-26,931.4", FnName(Dec("-26931.4"), "+###,###.###;-###,###.###"));
        Assert.AreEqual("26,931.4", FnName(Dec("-26931.4"), "###,###.###;###,###.###"));
        Assert.AreEqual("9876,543,21.00", FnName(Dec("987654321"), "###,##0,00.00"));
        Assert.AreEqual("239236.59", FnName(Dec("239236.588"), "00000.00"));
        Assert.AreEqual("10,000000,000000,000000,000000", FnName(DblImpl(1e25), "#,######"));
        Assert.AreEqual("10000000000000000000000000", FnName(DblImpl(1e25), "#####################"));
        Assert.AreEqual("1234567890.123", FnName(Dec("1234567890.123456"), "000.000"));
        Assert.AreEqual("12.34", FnName(Dec("12.34"), "##.##"));
        Assert.AreEqual("123,456,789.34", FnName(Dec("123456789.34"), "#,###.##"));
        Assert.AreEqual("0,012.34", FnName(Dec("12.34"), "9,999.99"));
        Assert.AreEqual("042", FnName(XdmSequence.Of(XdmAtomic.Integer(42)), "001"));
        Assert.AreEqual("12346", FnName(Dec("12345.678"), "9."));
        Assert.AreEqual("12345.7", FnName(Dec("12345.678"), ".9"));
        Assert.AreEqual(".2", FnName(Dec("0.2"), ".#"));
        Assert.AreEqual("1.2346e004", FnName(Dec("12345.678"), "9.9999e999"));
        Assert.AreEqual("12345.6780eDog", FnName(Dec("12345.678"), "9.9999eDog"));
        Assert.AreEqual("1.2345e04", FnName(XdmSequence.Of(XdmAtomic.Integer(12345)), "9.9999e99"));
        Assert.AreEqual("5.0000e-02", FnName(Dec("0.05"), "9.9999e99"));
        Assert.AreEqual("1.2345e09", FnName(DblImpl(123.45e7), "9.9999e99"));
        Assert.AreEqual("9.00001000020000345e-01", FnName(Dec("0.900001000020000345"), "9.99999999999999999e99"));
        Assert.AreEqual("1.23456789012345678e17", FnName(Dec("123456789012345678"), "9.99999999999999999e99"));
        Assert.AreEqual("123.46e02", FnName(Dec("12345.678"), "999.99e99"));
        Assert.AreEqual("12.35e03", FnName(Dec("12345.678"), "#99.99e99"));
        Assert.AreEqual("0.12e05", FnName(Dec("12345.678"), "#.99e99"));
        Assert.AreEqual("0.5e02", FnName(Dec("45.234"), "#.#e99"));
        Assert.AreEqual(".2e0", FnName(Dec("0.2"), ".#e9"));
        Assert.AreEqual(".200e0", FnName(Dec("0.2"), ".999e9"));
        Assert.AreEqual("0.2e0", FnName(Dec("0.2"), "#.e9"));
        Assert.AreEqual("2e-1", FnName(Dec("0.2"), "9e9"));
        Assert.AreEqual("123e02", FnName(Dec("12345.678"), "999.e99"));
        Assert.AreEqual("-123.46e02", FnName(Dec("-12345.678"), "999.99e99"));
        Assert.AreEqual("-1.23e-04", FnName(Dec("-0.00012345678"), "9.99e99"));
        Assert.AreEqual("end1.2346e04end", FnName(Dec("12345.678"), "end9.9999e99end"));
        Assert.AreEqual("12345.6,78,9", FnName(Dec("12345.6789012345"), "#.#,##,#"));
        Assert.AreEqual("12345.67,89,01", FnName(Dec("12345.6789012345"), "#.##,##,##"));
        Assert.AreEqual("0", FnName(Dec("0.2"), "#"));
        Assert.AreEqual(".2", FnName(Dec("0.2"), "#.0"));
        Assert.AreEqual("0", FnName(Dec("0.2"), "#."));
        Assert.AreEqual("this.2", FnName(Dec("0.2"), "this.#"));
        Assert.AreEqual("0suffix", FnName(Dec("0.2"), "#.suffix"));
        Assert.AreEqual("000.2", FnName(Dec("0.2"), "000.0"));
        Assert.AreEqual(".0", FnName(XdmSequence.Of(XdmAtomic.Integer(0)), "###.###"));
        Assert.AreEqual("0.1e1", FnName(Dec("1.2"), "#e0"));
        Assert.AreEqual("2e-1", FnName(Dec("0.2"), "0e0"));
        Assert.AreEqual(".1e1", FnName(Dec("1.2"), ".#e0"));
        Assert.AreEqual("2.0e-1", FnName(Dec("0.2"), "0.0e0"));
        Assert.AreEqual("200.0e-3", FnName(Dec("0.2"), "000.0e0"));
        Assert.AreEqual(".2e-2", FnName(Dec("0.002"), ".0e0"));
        Assert.AreEqual("1.0e0", FnName(Dec("0.99999999"), ".#e0"));
        Assert.AreEqual("1e0", FnName(Dec("0.99999999"), "#.#e0"));
        Assert.AreEqual("10.0e-1", FnName(Dec("0.99999999"), "0.0e0"));
        Assert.AreEqual("6421,20", FnName(XdmSequence.Of(XdmAtomic.Integer(642120)), "####,##"));
        Assert.AreEqual("64,21,20", FnName(XdmSequence.Of(XdmAtomic.Integer(642120)), "##,##"));
        Assert.AreEqual("6,4,2,1,2,0", FnName(XdmSequence.Of(XdmAtomic.Integer(642120)), "#,#,#"));
        Assert.AreEqual("6421,2,0", FnName(XdmSequence.Of(XdmAtomic.Integer(642120)), "##,#,#"));
        Assert.AreEqual("0.0e0", FnName(DblImpl(0.0), "0.0e0"));
        Assert.AreEqual("-0.0e0", FnName(DblImpl(-0.0), "0.0e0"));
        Assert.AreEqual("0e00", FnName(XdmSequence.Of(XdmAtomic.Integer(0)), "0e01"));
        Assert.AreEqual("0e0", FnName(XdmSequence.Of(XdmAtomic.Integer(0)), "#.#e9"));
        Assert.AreEqual("-0", FnName(DblImpl(-0.0), "#"));
        Assert.AreEqual("100", FnName(DblImpl(1e2), "#,000"));
        Assert.AreEqual("1.00", FnName(DblImpl(0.9952832031249997), "###,##0.00"));
        Assert.AreEqual("1,2,3,4,5,6,7,8,9", FnName(Dec("123456789"), "#,#"));
        Assert.AreEqual("1,23,45,67,89", FnName(Dec("123456789"), "#,##,00"));
        Assert.AreEqual("123,456,78,9", FnName(Dec("123456789"), "####,###,##,0"));
        Assert.AreEqual("Infinity%", FnName(DblImpl(1e308), "0%"));
        Assert.AreEqual("-Infinity%", FnName(DblImpl(-1e308), "0%"));
        Assert.AreEqual("0.10", FnName(DblImpl(0.1), "0.00"));
        Assert.AreEqual(".00", FnName(DblImpl(0), "#.00"));
        Assert.AreEqual(".0", FnName(DblImpl(0), "#.##"));
        Assert.AreEqual("57%", FnName(XdmSequence.Of(XdmAtomic.Float(0.57f)), "0%"));
        foreach (var bad in new string[] { "9.9999E999", "9.99e99e99", "9.9999e999%", "9.9999e,", ".e99", "#,.##", "#.,##", "#,", "#,,###", "#.#,,#", "000.##0", "fred.ginger", "#;#;#", "##.##.##", "#%%", "#%‰", "0$0" })
            Err("FODF1310", "format-number", Dec("1"), SImpl(bad));
    }

    [TestMethod]
    public void TestFormatNumberDecimalFormats()
    {
        var sc = new StaticContext();
        sc.DeclareNamespace("b", "http://a.ns/");
        var euro = FormatDecimalFormat.NewBuilder()
                                                                                                                  .DecimalSeparator(',')
                                                                                                                  .GroupingSeparator('.')
                                                                                                                  .Build();
        sc.AddDecimalFormat(new XdmQName("http://a.ns/", "test"), euro);
        sc.AddDecimalFormat(new XdmQName("foo"), FormatDecimalFormat.NewBuilder()
                                                                                          .Infinity("off-the-scale")
                                                                                          .Nan("non-numeric")
                                                                                          .MinusSign('_')
                                                                                          .ZeroDigit(0x0660)
                                                                                          .Digit('!')
                                                                                          .PatternSeparator('\\')
                                                                                          .Build());
        var ctx = new DynamicContext(sc);
        Assert.AreEqual("0.012,34", CallCtx(ctx, "format-number", Dec("12.34"), SImpl("0.000,00"), SImpl(" b:test ")));
        Assert.AreEqual("0.012,34", CallCtx(ctx, "format-number", Dec("12.34"), SImpl("0.000,00"), SImpl("Q{http://a.ns/}test ")));
        Assert.AreEqual("off-the-scale", CallCtx(ctx, "format-number", DblImpl(double.PositiveInfinity), SImpl("!!!"), SImpl("foo")));
        Assert.AreEqual("non-numeric", CallCtx(ctx, "format-number", DblImpl(double.NaN), SImpl("!!!"), SImpl("foo")));
        Assert.AreEqual("_٢٦,٩٣١.٤", CallCtx(ctx, "format-number", Dec("-26931.4"), SImpl("!!!,!!!.!!!"), SImpl("foo")));
        Assert.AreEqual("-\u0662\u0666,\u0669\u0663\u0661.\u0664", CallCtx(ctx, "format-number", Dec("-26931.4"), SImpl("+!!,!!!.!!!\\-!!!,!!!.!!!"), SImpl("foo")));
        Assert.AreEqual("+\u0662\u0666,\u0669\u0663\u0661.\u0664", CallCtx(ctx, "format-number", Dec("26931.4"), SImpl("+!!,!!!.!!!\\-!!!,!!!.!!!"), SImpl("foo")));
        // Empty name: default format
        Assert.AreEqual("12.34", CallCtx(ctx, "format-number", Dec("12.34"), SImpl("#.##"), XdmSequence.Empty));
        try
        {
            CallCtx(ctx, "format-number", Dec("1"), SImpl("#"), SImpl("foo:bar"));
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FODF1280", ex.Code);
        }
        try
        {
            CallCtx(ctx, "format-number", Dec("1"), SImpl("#"), SImpl("BadFormat"));
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FODF1280", ex.Code);
        }
    }

    [TestMethod]
    public void TestFormatDateBasics()
    {
        var d = "2003-09-07";
        Assert.AreEqual("2003-09-7", DateImpl(d, "[Y]-[M01]-[D]"));
        Assert.AreEqual("9-7-2003", DateImpl(d, "[M]-[D]-[Y]"));
        Assert.AreEqual("7 IX 2003", DateImpl(d, "[D1] [MI] [Y]"));
        Assert.AreEqual("[2003-09-07]", DateImpl(d, "[[[Y]-[M01]-[D01]]]"));
        Assert.AreEqual("[2003-09-07]", DateImpl(d, "[[[Y0001]-[M01]-[D01]]]"));
        Assert.AreEqual("(03-09-07)", DateImpl(d, "([Y01]-[M01]-[D01])"));
        Assert.AreEqual("๒๐๐๓-๐๙-๗", DateImpl(d, "[Y๐๐๐๑]-[M๐๑]-[D๑]"));
        Assert.AreEqual("0985", DateImpl("0985-03-01", "[Y,4-4]"));
        Assert.AreEqual("985", DateImpl("0985-03-01", "[Y,3-4]"));
        Assert.AreEqual("85", DateImpl("0985-03-01", "[Y,2-2]"));
        Assert.AreEqual("985", DateImpl("0985-03-01", "[Y,*-4]"));
        Assert.AreEqual("0003", DateImpl("0985-03-01", "[M,4-4]"));
        Assert.AreEqual("03", DateImpl("0985-03-01", "[M,2-5]"));
        Assert.AreEqual("3", DateImpl("0985-03-01", "[M,*-2]"));
        Assert.AreEqual("003", DateImpl("0985-03-01", "[M,3]"));
        Assert.AreEqual("18 05 2012", DateImpl("2012-05-18", "[ D 01 ] [M 0 1] [ Y 0 0 0 1 ]"));
        Assert.AreEqual("2;012", DateImpl("2012-05-18", "[Y9;999]"));
        Assert.AreEqual("2,012", DateImpl("2012-05-18", "[Y9,999,*]"));
        Assert.AreEqual("2,01-2", DateImpl("2012-05-18", "[Y9,99-9,*]"));
        Assert.AreEqual("1200", DateImpl("1200-01-01", "[Y###9]"));
        Assert.AreEqual("900", DateImpl("0900-01-01", "[Y###9]"));
        Assert.AreEqual("0000000000000000000002012", DateImpl("2012-05-18", "[Y9999,25]"));
        Assert.AreEqual("32", DateImpl("2016-02-01", "[d]"));
        // Absurd widths are clamped
        Assert.AreEqual(1000, DateImpl("2016-02-01", "[Y,999999999]").Length);
        Assert.AreEqual("54321", DateImpl("654321-01-01", "[Y#0,2-5]"));
        Assert.AreEqual("1.6", DateImpl("2016-01-01", "[Y#.0]"));
        Assert.AreEqual("dcccxvii", DateImpl("0817-01-01", "[Yi,4-4]"));
        Assert.AreEqual("MCMLI", DateImpl("1951-01-01", "[YI]"));
        // ISO week, ISO day of week, week of month
        Assert.AreEqual("18", Fd(AtomicType.Date, "2004-05-01", "[W]", null, "ISO", null));
        Assert.AreEqual("53", DateImpl("2005-01-01", "[W]"));
        Assert.AreEqual("04", Fd(AtomicType.Date, "2004-01-01", "[F01]", null, "Q{}ISO", null));
        Assert.AreEqual("1", DateImpl("2005-12-04", "[w]"));
        Assert.AreEqual("2", DateImpl("2005-12-07", "[w]"));
        foreach (var bad in new string[] { "[bla]", "[Y999#]", "[Y##9#]", "[Y#.0,4-3]", "[yY]", "[Y", "[]", "[Y,0-2]" })
            Err("FOFD1340", "format-date", V(AtomicType.Date, "2012-05-18"), SImpl(bad));
        foreach (var bad in new string[] { "[H]", "[h]", "[P]", "[m]", "[s]", "[f]" })
            Err("FOFD1350", "format-date", V(AtomicType.Date, "2012-05-18"), SImpl(bad));
        Assert.AreEqual(null, CallImpl("format-date", XdmSequence.Empty, SImpl("[Y]")));
    }

    [TestMethod]
    public void TestFormatDatePlainDigitPictures()
    {
        // Pictures of ASCII digits only take a fast path without parsing the digit pattern; the values are those of the
        // parsing path
        Assert.AreEqual("21.11.0985", DateImpl("0985-11-21", "[D01].[M01].[Y0001]"));
        Assert.AreEqual("021", DateImpl("0985-11-21", "[D001]"));
        Assert.AreEqual("0011", DateImpl("0985-11-21", "[M0001]"));
        Assert.AreEqual("85", DateImpl("0985-11-21", "[Y01]"));
        Assert.AreEqual("00985", DateImpl("0985-11-21", "[Y00001]"));
        Assert.AreEqual("0985", DateImpl("0985-11-21", "[Y01,4-4]"));
        Assert.AreEqual("011", DateImpl("0985-11-21", "[M1,3]"));
        Assert.AreEqual("325", DateImpl("0985-11-21", "[d001]"));
        Assert.AreEqual("11", DateImpl("0985-11-21", "[M10]"));
        Assert.AreEqual("21st", DateImpl("0985-11-21", "[D1o]"));
        Assert.AreEqual("9th", DateImpl("12345-01-09", "[D1o]"));
        Assert.AreEqual("12345", DateImpl("12345-01-09", "[Y00001]"));
        Assert.AreEqual("07:08:09.500", TimeImpl("07:08:09.5", "[H01]:[m01]:[s01].[f001]"));
        Assert.AreEqual("059", TimeImpl("23:59:59", "[s001]"));
        Assert.AreEqual("50", TimeImpl("07:08:09.5", "[f01]"));
    }

    [TestMethod]
    public void TestFormatDateTimezones()
    {
        Assert.AreEqual("-14:00", DateImpl("1985-03-01-14:00", "[Z]"));
        Assert.AreEqual("+05:30", DateImpl("1985-03-01+05:30", "[Z]"));
        Assert.AreEqual("GMT-13:30", DateImpl("1985-03-01-13:30", "[z]"));
        Assert.AreEqual("GMT-14", DateImpl("1985-03-01-14:00", "[z0]"));
        Assert.AreEqual("GMT-13:30", DateImpl("1985-03-01-13:30", "[z0]"));
        Assert.AreEqual("GMT+00:00", DateImpl("1985-03-01Z", "[z]"));
        Assert.AreEqual("Y", DateImpl("1985-03-01-12:00", "[ZZ]"));
        Assert.AreEqual("N", DateImpl("1985-03-01-01:00", "[ZZ]"));
        Assert.AreEqual("Z", DateImpl("1985-03-01Z", "[ZZ]"));
        Assert.AreEqual("A", DateImpl("1985-03-01+01:00", "[ZZ]"));
        Assert.AreEqual("I", DateImpl("1985-03-01+09:00", "[ZZ]"));
        Assert.AreEqual("K", DateImpl("1985-03-01+10:00", "[ZZ]"));
        Assert.AreEqual("M", DateImpl("1985-03-01+12:00", "[ZZ]"));
        Assert.AreEqual("J", DateImpl("1987-12-13", "[ZZ]"));
        Assert.AreEqual("+05:30", DateImpl("1987-12-13+05:30", "[ZZ]"));
        Assert.AreEqual("+13:00", DateImpl("1987-12-13+13:00", "[ZZ]"));
        Assert.AreEqual("GMT-14~00", DateImpl("1985-03-01-14:00", "[z00~00]"));
        Assert.AreEqual("+٠٥:٣٠", DateImpl("2012-05-18+05:30", "[Z٠٠:٠٠]"));
        Assert.AreEqual("-9:30", DateImpl("1985-03-01-09:30", "[Z0:01]"));
        Assert.AreEqual("-930", DateImpl("1985-03-01-09:30", "[Z999]"));
        Assert.AreEqual("+1400", DateImpl("1985-03-01+14:00", "[Z999]"));
        Assert.AreEqual("-09", DateImpl("1985-03-01-09:00", "[Z99]"));
        Assert.AreEqual("-09:30", DateImpl("1985-03-01-09:30", "[Z99]"));
        Assert.AreEqual("-9", DateImpl("1985-03-01-09:00", "[Z0t]"));
        Assert.AreEqual("Z", DateImpl("1985-03-01Z", "[Z0t]"));
        Assert.AreEqual("GMT-14", DateImpl("1985-03-01-14:00", "[z,2-2]"));
        Assert.AreEqual("", DateImpl("1985-03-01", "[Z]"));
    }

    [TestMethod]
    public void TestFormatDateNames()
    {
        string[] months = { "JANUARY", "FEBRUARY", "MARCH", "APRIL", "MAY", "JUNE", "JULY", "AUGUST", "SEPTEMBER", "OCTOBER", "NOVEMBER", "DECEMBER" };
        string[] monthsDe = { "Jan", "Feb", "Mär", "Apr", "Mai", "Jun", "Jul", "Aug", "Sep", "Okt", "Nov", "Dez" };
        for (var i = 1; i <= 12; ++i)
        {
            var date = "2004-" + (i < 10 ? "0" : "") + i + "-01";
            Assert.AreEqual(months[i - 1], Fd(AtomicType.Date, date, "[MN]", "en", null, null));
            Assert.AreEqual(months[i - 1][0..3], Fd(AtomicType.Date, date, "[MN,3-3]", "en", null, null));
            Assert.AreEqual(monthsDe[i - 1], Fd(AtomicType.Date, date, "[MNn,3-3]", "de", null, null));
        }
        Assert.AreEqual("MÄRZ", Fd(AtomicType.Date, "2004-03-01", "[MN]", "de", null, null));
        Assert.AreEqual("märz", Fd(AtomicType.Date, "2004-03-01", "[Mn]", "de", null, null));
        // 2003-12-08 is a Monday
        string[] days = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        string[] daysDe = { "Mo", "Di", "Mi", "Do", "Fr", "Sa", "So" };
        for (var i = 0; i < 7; ++i)
        {
            var lex = 8 + i < 10 ? "2003-12-0" + (8 + i) : "2003-12-" + (8 + i);
            Assert.AreEqual(days[i], Fd(AtomicType.Date, lex, "[FNn]", "en", null, null));
            Assert.AreEqual(days[i][0..3], Fd(AtomicType.Date, lex, "[FNn,3-3]", "en", null, null));
            Assert.AreEqual(days[i][0..3], Fd(AtomicType.Date, lex, "[FNn,3-4]", "en", null, null));
            Assert.AreEqual(daysDe[i], Fd(AtomicType.Date, lex, "[FNn,2-2]", "de", null, null));
        }
        Assert.AreEqual("lundi 8 décembre 2003", Fd(AtomicType.Date, "2003-12-08", "[Fn] [D] [Mn] [Y]", "fr", null, null));
        Assert.AreEqual("Lunedì 8 Dicembre 2003", Fd(AtomicType.Date, "2003-12-08", "[FNn] [D] [MNn] [Y]", "it", null, null));
        Assert.AreEqual("1st 2nd 3rd 11th 22nd", DateImpl("2003-12-01", "[D1o]") +
            " " +
            DateImpl("2003-12-02", "[D1o]") +
            " " +
            DateImpl("2003-12-03", "[D1o]") +
            " " +
            DateImpl("2003-12-11", "[D1o]") +
            " " +
            DateImpl("2003-12-22", "[D1o]"));
        Assert.AreEqual("1991st", DateImpl("1991-12-01", "[Y1o]"));
        Assert.AreEqual("2000th", DateImpl("2000-12-01", "[Y0001o]"));
        Assert.AreEqual("TWENTY-ONE", DateImpl("2003-12-21", "[DW]"));
        Assert.AreEqual("twenty-first", DateImpl("2003-12-21", "[Dwo]"));
        Assert.AreEqual("Thirty-One", DateImpl("2003-12-31", "[DWw]"));
        Assert.AreEqual("einunddreißigste", Fd(AtomicType.Date, "2003-12-31", "[Dwo]", "de", null, null));
        Assert.AreEqual("1990AD", DateImpl("1990-12-01", "[Y][EN]"));
        Assert.AreEqual("55BC", DateImpl("-0055-12-01", "[Y][EN]"));
        // Unsupported language: English with a marker, only if language data was
        // used
        Assert.AreEqual("[Language: en]March", Fd(AtomicType.Date, "2006-03-01", "[MNn]", "xib", null, null));
        Assert.AreEqual("03", Fd(AtomicType.Date, "2006-03-01", "[M01]", "xib", null, null));
        // Calendars
        Assert.AreEqual("[Calendar: AD]03", Fd(AtomicType.Date, "2006-03-01", "[M01]", "en", "CB", null));
        Assert.AreEqual("[Calendar: AD]03", Fd(AtomicType.Date, "2006-03-01", "[M01]", "en", "Q{http://calendar.example.com/non-existent-calendar}CB", null));
        Assert.AreEqual("[Calendar: AD]03", Fd(AtomicType.Date, "2006-03-01", "[M01]", "en", "cal:CB", null));
        Assert.AreEqual("03", Fd(AtomicType.Date, "2006-03-01", "[M01]", "en", "AD", null));
        foreach (var cal in new string[] { "Q{}ZODIAC", "ZODIAC", ":w", "Q{}1" })
            Err("FOFD1340", "format-date", V(AtomicType.Date, "2006-03-01"), SImpl("[M01]"), SImpl("en"), SImpl(cal), XdmSequence.Empty);
    }

    [TestMethod]
    public void TestFormatDateTime()
    {
        var t = "2011-07-01T09:15:06.456";
        Assert.AreEqual("09:15", Dt(t, "[H01]:[m01]"));
        Assert.AreEqual("9:15", Dt(t, "[H]:[m]"));
        Assert.AreEqual("9:15:06", Dt(t, "[H]:[m]:[s]"));
        Assert.AreEqual("9:15:6", Dt(t, "[H]:[m]:[s1]"));
        Assert.AreEqual("9:15:06:456", Dt(t, "[H]:[m]:[s01]:[f001]"));
        Assert.AreEqual("9:15:06.4", Dt(t, "[H]:[m]:[s].[f,1-1]"));
        Assert.AreEqual("9:15:06.45", Dt(t, "[H]:[m]:[s].[f01]"));
        Assert.AreEqual("2011-07-01T09:15:06.456", Dt(t, "[Y0001]-[M01]-[D01]T[H01]:[m01]:[s01].[f001]"));
        Assert.AreEqual("miv ", Dt("1004-01-01T12:00:00", "[Yi,4-4]"));
        Assert.AreEqual("4560", Dt("0985-03-01T09:15:06.456", "[f,4-4]"));
        Assert.AreEqual("45", Dt("0985-03-01T09:15:06.456", "[f,*-2]"));
        Assert.AreEqual("9:15 am", Dt(t, "[h]:[m01] [P]"));
        Assert.AreEqual("12 pm", Dt("2011-07-01T12:00:00", "[h] [P]"));
        Assert.AreEqual("12 AM", Dt("2011-07-01T00:00:00", "[h] [PN]"));
        Assert.AreEqual("a", Dt("2011-07-01T00:00:00", "[PNn,1-1]").ToLowerInvariant());
        Assert.AreEqual("Gregorian", Dt(t, "[C]"));
        // $place with an Olson timezone name, DST included
        Assert.AreEqual("15 February 2015 @ 13:00 +01:00", Fd(AtomicType.DateTime, "2015-02-15T12:00:00Z", "[D] [MNn] [Y0001] @ [H01]:[m01] [Z]", "en", null, "Europe/Paris"));
        Assert.AreEqual("15 August 2015 @ 14:00 +02:00", Fd(AtomicType.DateTime, "2015-08-15T12:00:00Z", "[D] [MNn] [Y0001] @ [H01]:[m01] [Z]", "en", null, "Europe/Paris"));
        Assert.AreEqual("15 February 2015 @ 13:00 CET", Fd(AtomicType.DateTime, "2015-02-15T12:00:00Z", "[D] [MNn] [Y0001] @ [H01]:[m01] [ZN]", "en", null, "Europe/Paris"));
        Assert.AreEqual("15 August 2015 @ 14:00 CEST", Fd(AtomicType.DateTime, "2015-08-15T12:00:00Z", "[D] [MNn] [Y0001] @ [H01]:[m01] [ZN]", "en", null, "Europe/Paris"));
        Assert.AreEqual("08:00 EDT", Fd(AtomicType.DateTime, "2015-08-15T12:00:00Z", "[H01]:[m01] [ZN]", "en", null, "America/New_York"));
        // Without timezone, $place is ignored
        Assert.AreEqual("12:00", Fd(AtomicType.DateTime, "2015-08-15T12:00:00", "[H01]:[m01]", "en", null, "America/New_York"));
        // An unknown place is ignored
        Assert.AreEqual("12:00", Fd(AtomicType.DateTime, "2015-08-15T12:00:00Z", "[H01]:[m01]", "en", null, "Nowhere/Never"));
        Err("FOFD1340", "format-dateTime", V(AtomicType.DateTime, t), SImpl("[bla]"));
    }

    [TestMethod]
    public void TestFormatTime()
    {
        var t = "09:15:06.456";
        Assert.AreEqual("09:15:06", TimeImpl(t, "[H01]:[m01]:[s01]"));
        Assert.AreEqual("015", TimeImpl(t, "[m,3]"));
        Assert.AreEqual("456", TimeImpl(t, "[f,2-5]"));
        Assert.AreEqual("๔๕๖", TimeImpl(t, "[f๐๐๐]"));
        Assert.AreEqual("٩:١٥:٠٦:٤٥٦", TimeImpl(t, "[H٠]:[m٠]:[s٠٠]:[f٠٠٠]"));
        Assert.AreEqual("am/Am/AM", TimeImpl(t, "[Pn]/[PNn]/[PN]"));
        Assert.AreEqual("pm/Pm/PM", TimeImpl("15:15:06.456", "[Pn]/[PNn]/[PN]"));
        Assert.AreEqual("0060", TimeImpl("09:15:06.006", "[f,4-4]"));
        Assert.AreEqual("00", TimeImpl("09:15:06.006", "[f,2-2]"));
        Assert.AreEqual("0", TimeImpl("09:15:06.006", "[f,*-2]"));
        Assert.AreEqual("006", TimeImpl("09:15:06.006", "[f,3]"));
        Assert.AreEqual("1", TimeImpl("09:15:06.100", "[f,1-4]"));
        Assert.AreEqual("10", TimeImpl("09:15:06.100", "[f,2-5]"));
        Assert.AreEqual("100", TimeImpl("09:15:06.100", "[f,3]"));
        Assert.AreEqual("123", TimeImpl("12:01:01.123", "[f]"));
        Assert.AreEqual("12", TimeImpl("12:01:01.123", "[f99]"));
        Assert.AreEqual("123", TimeImpl("12:01:01.123", "[f99#]"));
        Assert.AreEqual("12", TimeImpl("12:01:01.12", "[f99#]"));
        Assert.AreEqual("120", TimeImpl("12:01:01.12", "[f777]"));
        Assert.AreEqual("12", TimeImpl("12:01:01.127", "[f01]"));
        Assert.AreEqual("1'3'5", TimeImpl("12:01:01.135", "[f0'0'0]"));
        Assert.AreEqual("13'5", TimeImpl("12:01:01.135", "[f00'0]"));
        Assert.AreEqual("135000", TimeImpl("12:01:01.135", "[f,6-*]"));
        Assert.AreEqual("00", TimeImpl("12:01:01", "[f,2-4]"));
        Assert.AreEqual("0", TimeImpl("12:01:01", "[f]"));
        Assert.AreEqual("123", TimeImpl("12:01:01.123", "[f111,2-2]"));
        Assert.AreEqual("١~٢~٣", TimeImpl("12:01:01.123", "[f٠~٠~٠]"));
        Assert.AreEqual("123", TimeImpl("12:01:01.123", "[ f 0 0 0 ]"));
        Assert.AreEqual("100", TimeImpl("12:01:01.1", "[f1###,3-3]"));
        Assert.AreEqual("50", TimeImpl("12:01:01.5", "[f1###,2-3]"));
        Assert.AreEqual("123456789012", TimeImpl("12:01:01.123456789012", "[f]"));
        foreach (var bad in new string[] { "[f#99]", "[f1,0-3]", "[f1,*-0]", "[f1,3-2]", "[f#9٠]", "[H9#]", "[y]" })
            Err("FOFD1340", "format-time", V(AtomicType.Time, "12:01:01.123"), SImpl(bad));
        foreach (var bad in new string[] { "[Y]", "[M]", "[d]", "[D]", "[F]", "[W]", "[w]", "[E]" })
            Err("FOFD1350", "format-time", V(AtomicType.Time, "12:01:01.123"), SImpl(bad));
    }

    [TestMethod]
    public void TestAllRegistered()
    {
        foreach (var s in new string[] { "format-integer#2", "format-integer#3", "format-number#2", "format-number#3", "format-dateTime#2", "format-dateTime#5", "format-date#2", "format-date#5", "format-time#2", "format-time#5" })
        {
            var hash = s.IndexOf('#');
            Assert.IsTrue(Lib.GetFunction(new XdmQName(XdmConstants.NsFn, s[0..hash]), int.Parse(s[(hash + 1)..], CultureInfo.InvariantCulture)) != null, s);
        }
    }
}
