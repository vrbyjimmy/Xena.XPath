// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

using ItemKind = Xena.XPath.Ast.ItemType.ItemKind;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Factory methods for building expression trees in tests, and guards that
/// skip a test while a workstream it depends on is still a stub.
/// </summary>
public sealed class ExprTestHelper
{
    private static readonly ExprTestHelper Instance = new ExprTestHelper();

    private ExprTestHelper()
    { }

    public static IXdmNode Parse(string xml)
    {
        return XdmParser.Parse(xml);
    }

    public static DynamicContext Ctx()
    {
        return new DynamicContext(new StaticContext());
    }

    public static DynamicContext Ctx(IXdmItem item)
    {
        return Ctx().WithFocus(item, 1, 1);
    }

    public static XdmSequence EvalExpr(IExpr expr, DynamicContext? ctx)
    {
        return XPathEvaluator.Evaluate(expr, ctx!);
    }

    public static XdmSequence EvalExpr(IExpr expr)
    {
        return EvalExpr(expr, Ctx());
    }

    public static void AssertError(string code, Action runnable)
    {
        try
        {
            runnable();
            Assert.Fail("Expected error " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, ex.Message);
        }
    }

    public static void AssertEvalError(string code, IExpr expr, DynamicContext ctx)
    {
        AssertError(code, () => EvalExpr(expr, ctx));
    }

    public static void AssertEvalError(string code, IExpr expr)
    {
        AssertEvalError(code, expr, Ctx());
    }

    public static List<long> Ints(XdmSequence seq)
    {
        var ret = new long[seq.Count];
        for (var i = 0; i < ret.Length; ++i)
            ret[i] = (((XdmAtomic)seq[i]).BigIntegerValue.LongValueExact());
        return [.. ret];
    }

    public static List<long> Longs(params long[] values)
    {
        var ret = new long[values.Length];
        for (var i = 0; i < ret.Length; ++i)
            ret[i] = (values[i]);
        return [.. ret];
    }

    public static string Names(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            var node = (IXdmNode)item;
            if (node.IsElement || node.IsAttribute)
                sb.Append(node.Name!.LocalName);
            else
                if (node.IsDocument)
                    sb.Append("#doc");
                else
                    sb.Append(node.StringValue);
        }
        return sb.ToString();
    }

    public static string Texts(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(item is IXdmNode node ? node.StringValue : ((XdmAtomic)item).StringValue);
        }
        return sb.ToString();
    }

    public static bool BoolValue(XdmSequence seq)
    {
        Assert.AreEqual(1, seq.Count);
        return ((XdmAtomic)seq[0]).BooleanValue;
    }

    public static string StringValue(XdmSequence seq)
    {
        Assert.AreEqual(1, seq.Count);
        return ((XdmAtomic)seq[0]).StringValue;
    }

    public static XdmQName Qn(string local)
    {
        return new XdmQName(local);
    }

    public static XdmQName FnName(string local)
    {
        return new XdmQName(XdmConstants.NsFn, local);
    }

    public static IExpr Lit(long n)
    {
        return new IExpr.LiteralExpr(XdmAtomic.Integer(n));
    }

    public static IExpr Lit(BigInteger a)
    {
        return new IExpr.LiteralExpr(XdmAtomic.Integer(a));
    }

    public static IExpr Lit(XdmAtomic a)
    {
        return new IExpr.LiteralExpr(a);
    }

    public static IExpr Str(string s)
    {
        return new IExpr.LiteralExpr(XdmAtomic.String(s));
    }

    public static IExpr Dbl(double d)
    {
        return new IExpr.LiteralExpr(XdmAtomic.Double(d));
    }

    public static IExpr var(string s)
    {
        return new IExpr.VarRefExpr(Qn(s));
    }

    public static IExpr Dot()
    {
        return new IExpr.ContextItemExpr();
    }

    public static IExpr Seq(params IExpr[] a)
    {
        return new IExpr.SequenceExpr([.. a]);
    }

    public static IExpr Range(IExpr a, IExpr b)
    {
        return new IExpr.RangeExpr(a, b);
    }

    public static IExpr Bin(BinaryOp e, IExpr a, IExpr b)
    {
        return new IExpr.BinaryExpr(e, a, b);
    }

    public static IExpr Cmp(ComparisonOp e, IExpr a, IExpr b)
    {
        return new IExpr.ComparisonExpr(e, a, b);
    }

    public static IExpr Call(XdmQName name, params IExpr[] args)
    {
        return new IExpr.FunctionCallExpr(name, [.. args]);
    }

    public static IExpr DynCall(IExpr @base, params IExpr[] args)
    {
        return new IExpr.DynamicCallExpr(@base, [.. args]);
    }

    public static IExpr Hole()
    {
        return new IExpr.PlaceholderExpr();
    }

    public static IExpr Let(string var, IExpr value, IExpr body)
    {
        return new IExpr.LetExpr([new IExpr.Binding(Qn(var), null, value)], body);
    }

    public static IExpr ForExpr(string var, IExpr @in, IExpr body)
    {
        return new IExpr.ForExpr([new IExpr.Binding(Qn(var), null, @in)], body);
    }

    public static IExpr Inline(IExpr body, params string[] @params)
    {
        var p = new IExpr.Param[@params.Length];
        for (var i = 0; i < p.Length; ++i)
            p[i] = new IExpr.Param(Qn(@params[i]), null);
        return new IExpr.InlineFunctionExpr([.. p], null, body);
    }

    public static IExpr InlineTyped(IExpr body, SeqType returnType, params IExpr.Param[] @params)
    {
        return new IExpr.InlineFunctionExpr([.. @params], returnType, body);
    }

    public static NodeTest NameTest(string local)
    {
        return new NodeTest(NodeTestKind.Name, false, false, false, Qn(local), null, false, null);
    }

    public static NodeTest AnyName()
    {
        return new NodeTest(NodeTestKind.Name, true, false, false, null, null, false, null);
    }

    public static IExpr.StepExpr Step(Axis axis, NodeTest test, params IExpr[] preds)
    {
        return new IExpr.StepExpr(axis, true, test, [.. preds], null);
    }

    public static IExpr.StepExpr Child(string local, params IExpr[] preds)
    {
        return Step(Axis.Child, NameTest(local), preds);
    }

    public static IExpr.StepExpr Postfix(IExpr expr, params IExpr[] preds)
    {
        return new IExpr.StepExpr(null, false, null, [.. preds], expr);
    }

    public static IExpr.StepExpr DescOrSelf()
    {
        return Step(Axis.DescendantOrSelf, NodeTest.AnyNode);
    }

    public static IExpr Path(params IExpr.StepExpr[] steps)
    {
        return new IExpr.PathExpr(null, false, [.. steps]);
    }

    public static IExpr AbsPath(params IExpr.StepExpr[] steps)
    {
        return new IExpr.PathExpr(null, true, [.. steps]);
    }

    public static IExpr PathFrom(IExpr start, params IExpr.StepExpr[] steps)
    {
        return new IExpr.PathExpr(start, false, [.. steps]);
    }

    public static IExpr Filter(IExpr primary, params IExpr[] preds)
    {
        return new IExpr.FilterExpr(primary, [.. preds]);
    }

    public static SeqType AtomicSeqType(AtomicType e, Occurrence occ)
    {
        return SeqType.Of(ItemType.Atomic(e), occ);
    }

    public static ItemType FuncType(SeqType @return, params SeqType[] @params)
    {
        return new ItemType(ItemKind.Function, null, null, false, [.. @params], @return, null, null, null);
    }

    public static ItemType MapType(AtomicType key, SeqType value)
    {
        return new ItemType(ItemKind.Map, null, null, false, null, null, key, value, null);
    }

    public static ItemType ArrayType(SeqType member)
    {
        return new ItemType(ItemKind.Array, null, null, false, null, null, null, member, null);
    }
}
