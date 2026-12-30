// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using static Xena.XPath.Tests.Eval.ExprTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnContext.</summary>
[TestClass]
public sealed class FnContextTest
{
    [TestMethod]
    public void TestLexical()
    {
        var dt = new DateTimeOffset(2026, 3, 4, 5, 6, 7, 120, new TimeSpan(-5, -30, 0));
        Assert.AreEqual("2026-03-04T05:06:07.12-05:30", FnContext.GetLexical(dt, AtomicType.DateTime));
        Assert.AreEqual("2026-03-04-05:30", FnContext.GetLexical(dt, AtomicType.Date));
        Assert.AreEqual("05:06:07.12-05:30", FnContext.GetLexical(dt, AtomicType.Time));
        var utc = new DateTimeOffset(12, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.AreEqual("0012-01-01T00:00:00Z", FnContext.GetLexical(utc, AtomicType.DateTime));
    }

    [TestMethod]
    public void TestPositionAndLast()
    {
        AssertEvalError("XPDY0002", Call(FnName("position")));
        AssertEvalError("XPDY0002", Call(FnName("last")));
        var ctx = Ctx().WithFocus(XdmAtomic.Integer(1), 2, 5);
        Assert.AreSequenceEqual(Longs(2), Ints(EvalExpr(Call(FnName("position")), ctx)));
        Assert.AreSequenceEqual(Longs(5), Ints(EvalExpr(Call(FnName("last")), ctx)));
    }

    [TestMethod]
    public void TestStaticValues()
    {
        var lang = EvalExpr(Call(FnName("default-language")));
        Assert.AreEqual(AtomicType.Language, ((XdmAtomic)lang[0]).Type);
        Assert.AreEqual("en", ((XdmAtomic)lang[0]).StringValue);
        Assert.AreEqual("http://www.w3.org/2005/xpath-functions/collation/codepoint", StringValue(EvalExpr(Call(FnName("default-collation")))));
        Assert.IsTrue(EvalExpr(Call(FnName("static-base-uri"))).IsEmpty);
        var ctx = Ctx();
        ctx.StaticContext.SetBaseUri("http://example.org/");
        var @base = EvalExpr(Call(FnName("static-base-uri")), ctx);
        Assert.AreEqual(AtomicType.AnyUri, ((XdmAtomic)@base[0]).Type);
        Assert.AreEqual("http://example.org/", ((XdmAtomic)@base[0]).StringValue);
    }

    [TestMethod]
    public void TestCurrentDateTime()
    {
        var ctx = Ctx();
        ctx.SetCurrentDateTime(new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.FromHours(2)));
        var now = Call(FnName("current-dateTime"));
        var dt = (XdmAtomic)EvalExpr(now, ctx)[0];
        Assert.AreEqual(AtomicType.DateTimeStamp, dt.Type);
        Assert.AreEqual("2026-10-24T12:00:00+02:00", dt.Lexical);
        Assert.AreEqual("2026-10-24+02:00", ((XdmAtomic)EvalExpr(Call(FnName("current-date")), ctx)[0]).Lexical);
        Assert.AreEqual("12:00:00+02:00", ((XdmAtomic)EvalExpr(Call(FnName("current-time")), ctx)[0]).Lexical);
        Assert.AreEqual("PT2H", ((XdmAtomic)EvalExpr(Call(FnName("implicit-timezone")), ctx)[0]).Lexical);
    }
}
