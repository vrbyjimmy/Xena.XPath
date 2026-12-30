// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Value;

/// <summary>Test class for class DateTimeOps.</summary>
[TestClass]
public sealed class DateTimeOpsTest
{
    private static DynamicContext Ctx(int implicitTz)
    {
        var ret = new DynamicContext(new StaticContext());
        ret.SetImplicitTimezoneMinutes(implicitTz);
        return ret;
    }

    private static XdmAtomic AImpl(AtomicType type, string lexical)
    {
        if (type.IsDurationFamily)
            return XdmAtomic.Of(type, XdmDurationValue.Parse(type, lexical));
        return XdmAtomic.Of(type, XdmDateTimeValue.Parse(type, lexical));
    }

    private static XdmAtomic Dt(string s)
    {
        return AImpl(AtomicType.DateTime, s);
    }

    private static XdmAtomic DateImpl(string s)
    {
        return AImpl(AtomicType.Date, s);
    }

    private static XdmAtomic TimeImpl(string s)
    {
        return AImpl(AtomicType.Time, s);
    }

    private static XdmAtomic Ymd(string s)
    {
        return AImpl(AtomicType.YearMonthDuration, s);
    }

    private static XdmAtomic Dtd(string s)
    {
        return AImpl(AtomicType.DayTimeDuration, s);
    }

    private static string Lex(XdmAtomic a)
    {
        var v = a.Value;
        if (v is XdmDateTimeValue dt)
            return dt.ToLexical(a.Type);
        if (v is XdmDurationValue dur)
            return dur.ToLexical(a.Type);
        if (v is BigDecimal bd)
            return bd.ToPlainString();
        return v.ToString()!;
    }

    private static string Op(BinaryOp op, XdmAtomic l, XdmAtomic r, int tz)
    {
        var ret = DateTimeOps.Arithmetic(op, l, r, Ctx(tz));
        return ret!.Type.LocalName + ":" + Lex(ret);
    }

    private static string Op(BinaryOp op, XdmAtomic l, XdmAtomic r)
    {
        return Op(op, l, r, 0);
    }

    private static void Err(string code, BinaryOp op, XdmAtomic l, XdmAtomic r)
    {
        try
        {
            DateTimeOps.Arithmetic(op, l, r, Ctx(0));
            Assert.Fail("Expected " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code);
        }
    }

    [TestMethod]
    public void TestNotApplicable()
    {
        Assert.IsNull(DateTimeOps.Arithmetic(BinaryOp.Add, XdmAtomic.Integer(1), XdmAtomic.Integer(2), Ctx(0)));
    }

    [TestMethod]
    public void TestDurationArithmetic()
    {
        var Add = BinaryOp.Add;
        var Sub = BinaryOp.Subtract;
        Assert.AreEqual("yearMonthDuration:P6Y2M", Op(Add, Ymd("P2Y11M"), Ymd("P3Y3M")));
        Assert.AreEqual("yearMonthDuration:-P4M", Op(Sub, Ymd("P2Y11M"), Ymd("P3Y3M")));
        Assert.AreEqual("dayTimeDuration:P8DT5M", Op(Add, Dtd("P2DT12H5M"), Dtd("P5DT12H")));
        Assert.AreEqual("dayTimeDuration:PT59.403S", Op(Add, Dtd("PT3.1S"), Dtd("PT56.303S")));
        Assert.AreEqual("dayTimeDuration:P1DT1H", Op(Sub, Dtd("P2DT12H"), Dtd("P1DT11H")));
        Err("XPTY0004", Add, Ymd("P1Y"), Dtd("P1D"));
        Err("XPTY0004", Add, AImpl(AtomicType.Duration, "P1Y"), AImpl(AtomicType.Duration, "P1Y"));
        Err("XPTY0004", BinaryOp.IntegerDivide, Dtd("P1D"), Dtd("P1D"));
        Err("FODT0002", Add, AImpl(AtomicType.YearMonthDuration, "P768614336404564650Y"), AImpl(AtomicType.YearMonthDuration, "P1Y"));
    }

    [TestMethod]
    public void TestDurationDivideDuration()
    {
        var Div = BinaryOp.Divide;
        Assert.AreEqual("decimal:-2.5", Op(Div, Ymd("P3Y4M"), Ymd("-P1Y4M")));
        Assert.AreEqual("decimal:12006", Op(Div, Ymd("P1000Y6M"), Ymd("P0Y1M")));
        Assert.AreEqual("decimal:0", Op(Div, Ymd("P0M"), Ymd("P1M")));
        Assert.AreEqual("decimal:0.1", Op(Div, Ymd("P3Y36M"), Ymd("P60Y")));
        Assert.AreEqual("decimal:1.437834967320261437908496732026144", Op(Div, Dtd("P2DT53M11S"), Dtd("P1DT10H")));
        Assert.AreEqual("decimal:1339199", Op(Div, Dtd("P15DT11H59M59S"), Dtd("PT1S")));
        Err("FOAR0001", Div, Ymd("P2Y"), Ymd("P0Y"));
        Err("FOAR0001", Div, Dtd("P2D"), Dtd("PT0S"));
    }

    [TestMethod]
    public void TestDurationTimesNumber()
    {
        var Mul = BinaryOp.Multiply;
        var Div = BinaryOp.Divide;
        Assert.AreEqual("yearMonthDuration:P6Y9M", Op(Mul, Ymd("P2Y11M"), XdmAtomic.Double(2.3)));
        Assert.AreEqual("yearMonthDuration:P6Y9M", Op(Mul, XdmAtomic.Double(2.3), Ymd("P2Y11M")));
        Assert.AreEqual("yearMonthDuration:-P3M", Op(Mul, Ymd("P1M"), XdmAtomic.Double(-3.5)));
        Assert.AreEqual("yearMonthDuration:P1Y11M", Op(Div, Ymd("P2Y11M"), XdmAtomic.Double(1.5)));
        Assert.AreEqual("yearMonthDuration:P3M", Op(Div, Ymd("P5M"), XdmAtomic.Integer(2)));
        Assert.AreEqual("yearMonthDuration:P0M", Op(Div, Ymd("P5M"), XdmAtomic.Integer(-10)));
        Assert.AreEqual("dayTimeDuration:PT9.3S", Op(Mul, Dtd("PT3.1S"), XdmAtomic.Integer(3)));
        Assert.AreEqual("dayTimeDuration:P6DT7H40M", Op(Mul, Dtd("PT2H10M"), XdmAtomic.Double(70.0)));
        Assert.AreEqual("dayTimeDuration:PT4H33M", Op(Mul, Dtd("PT2H10M"), XdmAtomic.Double(2.1)));
        Assert.AreEqual("dayTimeDuration:PT17H40M7S", Op(Div, Dtd("P1DT2H30M10.5S"), XdmAtomic.Double(1.5)));
        Assert.AreEqual("dayTimeDuration:PT0S", Op(Div, Dtd("P1D"), XdmAtomic.Double(double.PositiveInfinity)));
        Assert.AreEqual("dayTimeDuration:PT0.3333333333333333333333333333333333S", Op(Div, Dtd("PT1S"), XdmAtomic.Integer(3)));
        Assert.AreEqual("dayTimeDuration:PT1.5S", Op(Mul, Dtd("PT1S"), XdmAtomic.Decimal(BigDecimal.Parse("1.5"))));
        Err("FOCA0005", Mul, Dtd("P1D"), XdmAtomic.Double(double.NaN));
        Err("FOCA0005", Div, Ymd("P1M"), XdmAtomic.Double(double.NaN));
        Err("FODT0002", Mul, Dtd("P1D"), XdmAtomic.Double(double.PositiveInfinity));
        Err("FODT0002", Div, Dtd("P1D"), XdmAtomic.Double(0));
        Err("FODT0002", Mul, Ymd("P1M"), XdmAtomic.Double(1e300));
        Err("XPTY0004", Mul, AImpl(AtomicType.Duration, "P1D"), XdmAtomic.Integer(2));
        Err("XPTY0004", Div, XdmAtomic.Integer(2), Dtd("P1D"));
    }

    [TestMethod]
    public void TestDateTimeMinusDateTime()
    {
        var Sub = BinaryOp.Subtract;
        Assert.AreEqual("dayTimeDuration:P337DT2H12M", Op(Sub, Dt("2000-10-30T06:12:00"), Dt("1999-11-28T09:00:00Z"), -300));
        Assert.AreEqual("dayTimeDuration:P337D", Op(Sub, DateImpl("2000-10-30"), DateImpl("1999-11-28"), 0));
        Assert.AreEqual("dayTimeDuration:P336DT19H", Op(Sub, DateImpl("2000-10-30"), DateImpl("1999-11-28Z"), 300));
        Assert.AreEqual("dayTimeDuration:P5DT7H", Op(Sub, DateImpl("2000-10-15-05:00"), DateImpl("2000-10-10+02:00")));
        Assert.AreEqual("dayTimeDuration:PT2H12M", Op(Sub, TimeImpl("11:12:00Z"), TimeImpl("04:00:00-05:00")));
        Assert.AreEqual("dayTimeDuration:PT0S", Op(Sub, TimeImpl("11:00:00-05:00"), TimeImpl("21:30:00+05:30")));
        Assert.AreEqual("dayTimeDuration:P1D", Op(Sub, TimeImpl("17:00:00-06:00"), TimeImpl("08:00:00+09:00")));
        Assert.AreEqual("dayTimeDuration:-PT23H59M59S", Op(Sub, TimeImpl("24:00:00"), TimeImpl("23:59:59")));
        Assert.AreEqual("dayTimeDuration:-P732676D", Op(Sub, DateImpl("0001-01-01"), DateImpl("2007-01-01")));
        Err("XPTY0004", Sub, DateImpl("2000-10-30"), Dt("1999-11-28T09:00:00Z"));
        Err("XPTY0004", Sub, AImpl(AtomicType.GYear, "2000"), AImpl(AtomicType.GYear, "1999"));
        Err("XPTY0004", BinaryOp.Add, DateImpl("2000-10-30"), DateImpl("1999-11-28"));
    }

    [TestMethod]
    public void TestDateTimePlusDuration()
    {
        var Add = BinaryOp.Add;
        var Sub = BinaryOp.Subtract;
        Assert.AreEqual("dateTime:2001-12-30T11:12:00", Op(Add, Dt("2000-10-30T11:12:00"), Ymd("P1Y2M")));
        Assert.AreEqual("dateTime:2000-11-02T12:27:00", Op(Add, Dt("2000-10-30T11:12:00"), Dtd("P3DT1H15M")));
        Assert.AreEqual("dateTime:1999-08-30T11:12:00", Op(Sub, Dt("2000-10-30T11:12:00"), Ymd("P1Y2M")));
        Assert.AreEqual("dateTime:2000-10-27T10:57:00", Op(Sub, Dt("2000-10-30T11:12:00"), Dtd("P3DT0H15M")));
        // End-of-month clamping
        Assert.AreEqual("date:1999-02-28", Op(Sub, DateImpl("2000-02-29"), Ymd("P1Y")));
        Assert.AreEqual("date:2000-02-29Z", Op(Add, DateImpl("2000-01-31Z"), Ymd("P1M")));
        Assert.AreEqual("date:2001-02-28", Op(Add, DateImpl("2000-01-31"), Ymd("P13M")));
        Assert.AreEqual("date:2000-09-30", Op(Add, DateImpl("2000-10-31"), Ymd("-P1M")));
        Assert.AreEqual("date:2001-12-30", Op(Add, DateImpl("2000-10-30"), Ymd("P1Y2M")));
        Assert.AreEqual("date:2004-11-01Z", Op(Add, DateImpl("2004-10-30Z"), Dtd("P2DT2H30M0S")));
        Assert.AreEqual("date:2000-10-26", Op(Sub, DateImpl("2000-10-30"), Dtd("P3DT1H15M")));
        Assert.AreEqual("date:2000-10-30", Op(Add, DateImpl("2000-10-30"), Dtd("PT23H")));
        Assert.AreEqual("date:2000-10-29", Op(Sub, DateImpl("2000-10-30"), Dtd("PT1H")));
        // Year 0 / BCE
        Assert.AreEqual("date:-0001-12-31", Op(Sub, DateImpl("0000-01-01"), Dtd("P1D")));
        Assert.AreEqual("date:0000-02-28", Op(Add, DateImpl("-0001-02-28"), Ymd("P1Y")));
        Assert.AreEqual("date:0000-02-29", Op(Add, DateImpl("0000-01-31"), Ymd("P1M")));
        // Commutative addition
        Assert.AreEqual("dateTime:2001-12-30T11:12:00Z", Op(Add, Ymd("P1Y2M"), Dt("2000-10-30T11:12:00Z")));
        // op:add-dayTimeDuration-to-dateTime returns an xs:dateTime, also for an
        // xs:dateTimeStamp operand (F&O 3.1 section 10.8.10)
        Assert.AreEqual("dateTime:2000-10-31T11:12:00Z", Op(Add, AImpl(AtomicType.DateTimeStamp, "2000-10-30T11:12:00Z"), Dtd("P1D")));
        // xs:time wraps around midnight
        Assert.AreEqual("time:12:27:00", Op(Add, TimeImpl("11:12:00"), Dtd("P3DT1H15M")));
        Assert.AreEqual("time:00:12:00-05:00", Op(Add, TimeImpl("23:12:00-05:00"), Dtd("P3DT1H")));
        Assert.AreEqual("time:10:57:00", Op(Sub, TimeImpl("11:12:00"), Dtd("P3DT0H15M")));
        Assert.AreEqual("time:22:58:00Z", Op(Sub, TimeImpl("08:20:00Z"), Dtd("PT9H22M")));
        Err("XPTY0004", Add, TimeImpl("11:12:00"), Ymd("P1Y"));
        Err("XPTY0004", Sub, Dtd("P1D"), DateImpl("2000-10-30"));
        Err("XPTY0004", Add, AImpl(AtomicType.GYear, "2000"), Ymd("P1Y"));
        Err("XPTY0004", Add, DateImpl("2000-10-30"), AImpl(AtomicType.Duration, "P1D"));
        Err("FODT0001", Add, DateImpl("999999999-12-31"), Dtd("P1D"));
        Err("FODT0001", Add, DateImpl("999999999-12-31"), Ymd("P1M"));
    }

    [TestMethod]
    public void TestCast()
    {
        var dt = Dt("2004-05-06T07:08:09.5-05:00");
        Assert.AreEqual("2004-05-06-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.Date)));
        Assert.AreEqual("07:08:09.5-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.Time)));
        Assert.AreEqual("2004-05-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.GYearMonth)));
        Assert.AreEqual("2004-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.GYear)));
        Assert.AreEqual("--05-06-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.GMonthDay)));
        Assert.AreEqual("---06-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.GDay)));
        Assert.AreEqual("--05-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.GMonth)));
        Assert.AreEqual("2004-05-06T07:08:09.5-05:00", Lex(DateTimeOps.Cast(dt, AtomicType.DateTimeStamp)));
        Assert.AreEqual("2004-05-06T00:00:00", Lex(DateTimeOps.Cast(DateImpl("2004-05-06"), AtomicType.DateTime)));
        Assert.AreEqual("2004", Lex(DateTimeOps.Cast(DateImpl("2004-05-06"), AtomicType.GYear)));
        // A cast g* value equals the parsed literal
        Assert.AreEqual(0, ((XdmDateTimeValue)DateTimeOps.Cast(dt, AtomicType.GYear).Value).CompareTo(XdmDateTimeValue.Parse(AtomicType.GYear, "2004-05:00"), AtomicType.GYear, 0));
        Assert.AreEqual("P1Y2M", Lex(DateTimeOps.Cast(AImpl(AtomicType.Duration, "P1Y2M3DT4H"), AtomicType.YearMonthDuration)));
        Assert.AreEqual("P3DT4H", Lex(DateTimeOps.Cast(AImpl(AtomicType.Duration, "P1Y2M3DT4H"), AtomicType.DayTimeDuration)));
        Assert.AreEqual("PT0S", Lex(DateTimeOps.Cast(Ymd("P1Y"), AtomicType.DayTimeDuration)));
        Assert.AreEqual("P1Y", Lex(DateTimeOps.Cast(Ymd("P1Y"), AtomicType.Duration)));
        try
        {
            DateTimeOps.Cast(DateImpl("2004-05-06"), AtomicType.Time);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPTY0004", ex.Code);
        }
        try
        {
            DateTimeOps.Cast(AImpl(AtomicType.GYear, "2004"), AtomicType.Date);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPTY0004", ex.Code);
        }
        try
        {
            DateTimeOps.Cast(DateImpl("2004-05-06"), AtomicType.DayTimeDuration);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPTY0004", ex.Code);
        }
        try
        {
            DateTimeOps.Cast(Dt("2004-05-06T00:00:00"), AtomicType.DateTimeStamp);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FORG0001", ex.Code);
        }
    }
}
