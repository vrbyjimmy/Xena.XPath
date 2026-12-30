// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>Test class for XPathOperators.</summary>
[TestClass]
public sealed class XPathOperatorsTest
{
    private static XdmSequence Seq(params IXdmItem[] items)
    {
        return XdmSequence.Of(items);
    }

    private static XdmSequence IntImpl(long n)
    {
        return XdmSequence.Of(XdmAtomic.Integer(n));
    }

    private static XdmSequence Str(string s)
    {
        return XdmSequence.Of(XdmAtomic.String(s));
    }

    private static string StringImpl(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length != 0)
                sb.Append(' ');
            sb.Append(Atomizer.GetStringValue(item));
        }
        return sb.ToString();
    }

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static void AssertError(string code, Action action)
    {
        try
        {
            action();
            Assert.Fail("Expected " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code);
        }
    }

    [TestMethod]
    public void TestGeneralCompare()
    {
        var ctx = new DynamicContext(new StaticContext());
        var doc = ParseImpl("<r><a>1</a><a>2</a></r>");
        var nodes = XPathEvaluator.Evaluate(XPathParser.Parse("r/a", new StaticContext()), ctx.WithFocus(doc, 1, 1));
        // Atomisation, untypedAtomic against a number, existential semantics
        Assert.IsTrue(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, nodes, IntImpl(2), ctx));
        Assert.IsFalse(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, nodes, IntImpl(3), ctx));
        Assert.IsTrue(XPathOperators.GeneralCompare(ComparisonOp.GeneralNe, nodes, IntImpl(1), ctx));
        Assert.IsTrue(XPathOperators.GeneralCompare(ComparisonOp.GeneralLt, nodes, Str("2"), ctx));
        Assert.IsFalse(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, XdmSequence.Empty, IntImpl(1), ctx));
        AssertError("XPTY0004", () => XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, IntImpl(1), Str("1"), ctx));

        // The equality index for a long sequence gives the same answers
        List<IXdmItem> many = new();
        for (var i = 0; i < 200; ++i)
            many.Add(XdmAtomic.Integer(i));
        var @long = XdmSequence.Of(many);
        Assert.IsTrue(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, @long, IntImpl(150), ctx));
        Assert.IsTrue(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, XdmSequence.Of(XdmAtomic.Double(150)), @long, ctx));
        Assert.IsFalse(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, @long, IntImpl(250), ctx));

        // The default collation of the static context
        var caseBlind = new DynamicContext(new StaticContext().SetDefaultCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri));
        Assert.IsTrue(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, Str("abc"), Str("ABC"), caseBlind));
        Assert.IsFalse(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, Str("abc"), Str("ABC"), ctx));

        // XPath 1.0 compatibility: a string compared with a number as a number
        var compat = new DynamicContext(new StaticContext().SetXPath10Compatibility(true));
        Assert.IsTrue(XPathOperators.GeneralCompare(ComparisonOp.GeneralEq, IntImpl(1), Str("1"), compat));

        Assert.Throws<ArgumentException>(() => XPathOperators.GeneralCompare(ComparisonOp.ValueEq, IntImpl(1), IntImpl(1), ctx));
    }

    [TestMethod]
    public void TestValueAndNodeCompare()
    {
        var ctx = new DynamicContext(new StaticContext());
        Assert.AreEqual("true", StringImpl(XPathOperators.ValueCompare(ComparisonOp.ValueLt, IntImpl(1), IntImpl(2), ctx)));
        Assert.AreEqual("", StringImpl(XPathOperators.ValueCompare(ComparisonOp.ValueEq, XdmSequence.Empty, IntImpl(2), ctx)));
        // untypedAtomic is compared as a string
        Assert.AreEqual("true", StringImpl(XPathOperators.ValueCompare(ComparisonOp.ValueEq, XdmSequence.Of(XdmAtomic.Untyped("a")), Str("a"), ctx)));
        AssertError("XPTY0004", () => XPathOperators.ValueCompare(ComparisonOp.ValueEq, XdmSequence.Of(XdmAtomic.Untyped("1")), IntImpl(1), ctx));
        AssertError("XPTY0004", () => XPathOperators.ValueCompare(ComparisonOp.ValueEq, Seq(XdmAtomic.Integer(1), XdmAtomic.Integer(2)), IntImpl(1), ctx));

        var doc = ParseImpl("<r><a/><b/></r>");
        var a = doc.GetChildAtIndex(0).GetChildAtIndex(0);
        var b = doc.GetChildAtIndex(0).GetChildAtIndex(1);
        Assert.AreEqual("true", StringImpl(XPathOperators.NodeCompare(ComparisonOp.NodePrecedes, Seq(a), Seq(b))));
        Assert.AreEqual("false", StringImpl(XPathOperators.NodeCompare(ComparisonOp.NodeIs, Seq(a), Seq(b))));
        Assert.AreEqual("", StringImpl(XPathOperators.NodeCompare(ComparisonOp.NodeIs, XdmSequence.Empty, Seq(b))));
        AssertError("XPTY0004", () => XPathOperators.NodeCompare(ComparisonOp.NodeIs, IntImpl(1), Seq(b)));

        // compare dispatches by the kind of the operator
        Assert.AreEqual("true", StringImpl(XPathOperators.Compare(ComparisonOp.GeneralGe, IntImpl(2), IntImpl(2), ctx)));
        Assert.AreEqual("false", StringImpl(XPathOperators.Compare(ComparisonOp.ValueNe, IntImpl(2), IntImpl(2), ctx)));
        Assert.AreEqual("true", StringImpl(XPathOperators.Compare(ComparisonOp.NodeFollows, Seq(b), Seq(a), ctx)));
    }

    [TestMethod]
    public void TestArithmetic()
    {
        var ctx = new DynamicContext(new StaticContext());
        Assert.AreEqual("5", StringImpl(XPathOperators.Arithmetic(BinaryOp.Add, IntImpl(2), IntImpl(3), ctx)));
        Assert.AreEqual("2.5", StringImpl(XPathOperators.Arithmetic(BinaryOp.Divide, IntImpl(5), IntImpl(2), ctx)));
        Assert.AreEqual("2", StringImpl(XPathOperators.Arithmetic(BinaryOp.IntegerDivide, IntImpl(5), IntImpl(2), ctx)));
        Assert.AreEqual("", StringImpl(XPathOperators.Arithmetic(BinaryOp.Add, XdmSequence.Empty, IntImpl(3), ctx)));
        // untypedAtomic is cast to xs:double
        var sum = XPathOperators.Arithmetic(BinaryOp.Add, XdmSequence.Of(XdmAtomic.Untyped("1")), IntImpl(1), ctx);
        Assert.AreEqual(AtomicType.Double, ((XdmAtomic)sum[0]).Type);
        AssertError("XPTY0004", () => XPathOperators.Arithmetic(BinaryOp.Add, Str("1"), IntImpl(1), ctx));
        AssertError("FOAR0001", () => XPathOperators.Arithmetic(BinaryOp.IntegerDivide, IntImpl(1), IntImpl(0), ctx));
        AssertError("XPTY0004", () => XPathOperators.Arithmetic(BinaryOp.Add, Seq(XdmAtomic.Integer(1), XdmAtomic.Integer(2)), IntImpl(1), ctx));

        // XPath 1.0 compatibility: the first item, strings and empty operands as numbers
        var compat = new DynamicContext(new StaticContext().SetXPath10Compatibility(true));
        Assert.AreEqual("3", StringImpl(XPathOperators.Arithmetic(BinaryOp.Add, Str("1"), IntImpl(2), compat)));
        Assert.AreEqual("NaN", StringImpl(XPathOperators.Arithmetic(BinaryOp.Add, XdmSequence.Empty, IntImpl(2), compat)));
        Assert.AreEqual("3", StringImpl(XPathOperators.Arithmetic(BinaryOp.Add, Seq(XdmAtomic.Integer(1), XdmAtomic.Integer(5)), IntImpl(2), compat)));

        Assert.AreEqual("-3", StringImpl(XPathOperators.UnaryArithmetic(true, IntImpl(3), ctx)));
        Assert.AreEqual("3", StringImpl(XPathOperators.UnaryArithmetic(false, IntImpl(3), ctx)));
        Assert.AreEqual("", StringImpl(XPathOperators.UnaryArithmetic(true, XdmSequence.Empty, ctx)));
        AssertError("XPTY0004", () => XPathOperators.UnaryArithmetic(false, Str("a"), ctx));

        Assert.Throws<ArgumentException>(() => XPathOperators.Arithmetic(BinaryOp.And, IntImpl(1), IntImpl(1), ctx));
    }

    [TestMethod]
    public void TestCast()
    {
        var sc = new StaticContext();
        var ctx = new DynamicContext(sc);
        var @int = XPathParser.ParseSequenceType("xs:integer", sc);
        var intOpt = XPathParser.ParseSequenceType("xs:integer?", sc);
        Assert.AreEqual("12", StringImpl(XPathOperators.Cast(Str("12"), @int, ctx)));
        Assert.AreEqual("", StringImpl(XPathOperators.Cast(XdmSequence.Empty, intOpt, ctx)));
        AssertError("XPTY0004", () => XPathOperators.Cast(XdmSequence.Empty, @int, ctx));
        AssertError("FORG0001", () => XPathOperators.Cast(Str("x"), @int, ctx));
        Assert.IsTrue(XPathOperators.Castable(Str("12"), @int, ctx));
        Assert.IsFalse(XPathOperators.Castable(Str("x"), @int, ctx));
        Assert.IsFalse(XPathOperators.Castable(XdmSequence.Empty, @int, ctx));
        Assert.IsTrue(XPathOperators.Castable(XdmSequence.Empty, intOpt, ctx));
        Assert.IsFalse(XPathOperators.Castable(Seq(XdmAtomic.Integer(1), XdmAtomic.Integer(2)), @int, ctx));
        // A node is atomised first
        var doc = ParseImpl("<r>42</r>");
        Assert.AreEqual("42", StringImpl(XPathOperators.Cast(Seq(doc), @int, ctx)));
    }

    [TestMethod]
    public void TestCallFunction()
    {
        var sc = new StaticContext();
        var ctx = new DynamicContext(sc);
        var substring = XPathOperators.GetFunctionDef(ctx, new XdmQName(XdmConstants.NsFn, "substring", ""), 2);
        // Function conversion: untypedAtomic to xs:string, xs:integer promoted to xs:double
        Assert.AreEqual("llo", StringImpl(XPathOperators.CallFunction(substring, ctx, [XdmSequence.Of(XdmAtomic.Untyped("hello")), IntImpl(3)])));
        // A node argument is atomised
        var doc = ParseImpl("<r>hello</r>");
        Assert.AreEqual("ello", StringImpl(XPathOperators.CallFunction(substring, ctx, [Seq(doc), IntImpl(2)])));
        // A type error names the function and the argument
        try
        {
            XPathOperators.CallFunction(substring, ctx, [Str("a"), Str("b")]);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPTY0004", ex.Code);
            Assert.IsTrue(ex.Description!.StartsWith("fn:substring, argument 2: ", StringComparison.Ordinal), ex.Description);
        }
        AssertError("XPST0017", () => XPathOperators.GetFunctionDef(ctx, new XdmQName(XdmConstants.NsFn, "substring", ""), 7));

        // XPath 1.0 compatibility: a sequence for a single string takes its first item
        var compat = new DynamicContext(new StaticContext().SetXPath10Compatibility(true));
        var stringLength = XPathOperators.GetFunctionDef(compat, new XdmQName(XdmConstants.NsFn, "string-length", ""), 1);
        Assert.AreEqual("2", StringImpl(XPathOperators.CallFunction(stringLength, compat, [Seq(XdmAtomic.String("ab"), XdmAtomic.String("cde"))])));
        AssertError("XPTY0004", () => XPathOperators.CallFunction(stringLength, ctx, [Seq(XdmAtomic.String("ab"), XdmAtomic.String("cde"))]));

        Assert.Throws<ArgumentException>(() => XPathOperators.CallFunction(substring, ctx, [Str("a")]));
    }
}
