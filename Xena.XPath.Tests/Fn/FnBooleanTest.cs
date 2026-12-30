// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Eval.ExprTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnBoolean.</summary>
[TestClass]
public sealed class FnBooleanTest
{
    [TestMethod]
    public void TestBasics()
    {
        Assert.IsTrue(BoolValue(EvalExpr(Call(FnName("true")))));
        Assert.IsFalse(BoolValue(EvalExpr(Call(FnName("false")))));
        Assert.IsTrue(BoolValue(EvalExpr(Call(FnName("boolean"), Str("a")))));
        Assert.IsFalse(BoolValue(EvalExpr(Call(FnName("boolean"), Seq()))));
        Assert.IsTrue(BoolValue(EvalExpr(Call(FnName("not"), Lit(0)))));
        Assert.IsFalse(BoolValue(EvalExpr(Call(FnName("not"), Path(Child("a"))), Ctx(Parse("<a/>")))));
        AssertEvalError("FORG0006", Call(FnName("boolean"), Seq(Lit(1), Lit(2))));
    }
}
