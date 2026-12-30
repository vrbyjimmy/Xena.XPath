// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Eval.ExprTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnHigherOrder.</summary>
[TestClass]
public sealed class FnHigherOrderTest
{
    private static IExpr QnameImpl(XdmQName name)
    {
        return Lit(XdmAtomic.QName(name));
    }

    [TestMethod]
    public void TestForEachAndFilter()
    {
        var @double = Inline(Bin(BinaryOp.Multiply, var("x"), Lit(2)), "x");
        Assert.AreSequenceEqual(Longs(2, 4, 6), Ints(EvalExpr(Call(FnName("for-each"), Range(Lit(1), Lit(3)), @double))));
        var even = Inline(Cmp(ComparisonOp.ValueEq, Bin(BinaryOp.Modulo, var("x"), Lit(2)), Lit(0)), "x");
        Assert.AreSequenceEqual(Longs(2, 4), Ints(EvalExpr(Call(FnName("filter"), Range(Lit(1), Lit(5)), even))));
        // a non-boolean predicate result is a type error
        AssertEvalError("XPTY0004", Call(FnName("filter"), Range(Lit(1), Lit(2)), Inline(var("x"), "x")));
        // wrong arity
        AssertEvalError("XPTY0004", Call(FnName("for-each"), Range(Lit(1), Lit(2)), Inline(var("x"), "x", "y")));
        // a map as the function
        IExpr map = new IExpr.MapConstructorExpr([Lit(1), Lit(2)], [Str("a"), Str("b")]);
        Assert.AreEqual("a b", Texts(EvalExpr(Call(FnName("for-each"), Range(Lit(1), Lit(3)), map))));
    }

    [TestMethod]
    public void TestFolds()
    {
        var concat = Inline(new IExpr.StringConcatExpr([var("a"), var("b")]), "a", "b");
        Assert.AreEqual("abc", StringValue(EvalExpr(Call(FnName("fold-left"), Seq(Str("a"), Str("b"), Str("c")), Str(""), concat))));
        Assert.AreEqual("abc", StringValue(EvalExpr(Call(FnName("fold-right"), Seq(Str("a"), Str("b"), Str("c")), Str(""), concat))));
        var sub = Inline(Bin(BinaryOp.Subtract, var("a"), var("b")), "a", "b");
        // ((0 - 1) - 2) - 3 and 1 - (2 - (3 - 0))
        Assert.AreSequenceEqual(Longs(-6), Ints(EvalExpr(Call(FnName("fold-left"), Range(Lit(1), Lit(3)), Lit(0), sub))));
        Assert.AreSequenceEqual(Longs(2), Ints(EvalExpr(Call(FnName("fold-right"), Range(Lit(1), Lit(3)), Lit(0), sub))));
        Assert.IsTrue(EvalExpr(Call(FnName("fold-left"), Seq(), Seq(), sub)).IsEmpty);
    }

    [TestMethod]
    public void TestForEachPair()
    {
        var add = Inline(Bin(BinaryOp.Add, var("a"), var("b")), "a", "b");
        Assert.AreSequenceEqual(Longs(11, 22), Ints(EvalExpr(Call(FnName("for-each-pair"), Seq(Lit(1), Lit(2), Lit(3)), Seq(Lit(10), Lit(20)), add))));
    }

    [TestMethod]
    public void TestSort()
    {
        Assert.AreSequenceEqual(Longs(1, 2, 3, 5), Ints(EvalExpr(Call(FnName("sort"), Seq(Lit(3), Lit(1), Lit(5), Lit(2))))));
        Assert.AreSequenceEqual(Longs(1, 2, 3), Ints(EvalExpr(Call(FnName("sort"), Seq(Lit(3), Lit(1), Lit(2)), Str("http://www.w3.org/2005/xpath-functions/collation/codepoint")))));
        // by key, descending via negation; the sort is stable
        var neg = Inline(new IExpr.UnaryExpr(true, var("x")), "x");
        Assert.AreSequenceEqual(Longs(5, 3, 1), Ints(EvalExpr(Call(FnName("sort"), Seq(Lit(3), Lit(1), Lit(5)), Seq(), neg))));
        var mod = Inline(Bin(BinaryOp.Modulo, var("x"), Lit(2)), "x");
        Assert.AreSequenceEqual(Longs(4, 2, 3, 1), Ints(EvalExpr(Call(FnName("sort"), Seq(Lit(3), Lit(4), Lit(1), Lit(2)), Seq(), mod))));
        // key sequences compare item by item, a shorter one first
        var keys = Inline(new IExpr.SequenceExpr([Lit(1), var("x")]), "x");
        Assert.AreSequenceEqual(Longs(1, 2), Ints(EvalExpr(Call(FnName("sort"), Seq(Lit(2), Lit(1)), Seq(), keys))));
        AssertEvalError("FOCH0002", Call(FnName("sort"), Seq(Lit(2), Lit(1)), Str("http://unknown/collation")));
        AssertEvalError("XPTY0004", Call(FnName("sort"), Seq(Lit(2), Str("a"))));
    }

    [TestMethod]
    public void TestApply()
    {
        var sub = Inline(Bin(BinaryOp.Subtract, var("a"), var("b")), "a", "b");
        IExpr args = new IExpr.ArrayConstructorExpr([Lit(10), Lit(3)], false);
        Assert.AreSequenceEqual(Longs(7), Ints(EvalExpr(Call(FnName("apply"), sub, args))));
        AssertEvalError("FOAP0001", Call(FnName("apply"), sub, new IExpr.ArrayConstructorExpr([Lit(10)], false)));
    }

    [TestMethod]
    public void TestFunctionNameArityLookup()
    {
        var name = EvalExpr(Call(FnName("function-name"), new IExpr.NamedFunctionRefExpr(FnName("not"), 1)));
        var qName = (XdmQName)((XdmAtomic)name[0]).Value;
        Assert.AreEqual(FnName("not"), qName);
        Assert.AreEqual("fn", qName.Prefix);
        Assert.IsTrue(EvalExpr(Call(FnName("function-name"), Inline(var("x"), "x"))).IsEmpty);
        Assert.AreSequenceEqual(Longs(2), Ints(EvalExpr(Call(FnName("function-arity"), Inline(var("x"), "x", "y")))));
        Assert.AreSequenceEqual(Longs(1), Ints(EvalExpr(Call(FnName("function-arity"), new IExpr.ArrayConstructorExpr([], false)))));
        // function-lookup
        var lookup = Call(FnName("function-lookup"), QnameImpl(FnName("not")), Lit(1));
        Assert.IsTrue(BoolValue(EvalExpr(DynCall(lookup, Seq()))));
        Assert.IsTrue(EvalExpr(Call(FnName("function-lookup"), QnameImpl(FnName("not")), Lit(5))).IsEmpty);
        Assert.IsTrue(EvalExpr(Call(FnName("function-lookup"), QnameImpl(new XdmQName("not")), Lit(1))).IsEmpty);
        // a focus-dependent function captures the focus of the lookup
        var pos = Call(FnName("function-lookup"), QnameImpl(FnName("position")), Lit(0));
        Assert.AreSequenceEqual(Longs(3), Ints(EvalExpr(DynCall(pos), Ctx().WithFocus(XdmAtomic.Integer(1), 3, 4))));
    }

    [TestMethod]
    public void TestLoadXQueryModule()
    {
        // fn-function-lookup-759/762: the function exists, but there is no XQuery
        Assert.AreEqual(1, EvalExpr(Call(FnName("function-lookup"), QnameImpl(FnName("load-xquery-module")), Lit(2))).Count);
        AssertEvalError("FOQM0006", Call(FnName("load-xquery-module"), Str("http://example.org/module")));
    }
}
