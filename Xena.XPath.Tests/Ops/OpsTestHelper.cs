// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Ops;

namespace Xena.XPath.Tests.Ops;

/// <summary>Shared helpers for the tests of this package.</summary>
sealed class OpsTestHelper
{
    /// <summary>A function item that is never called.</summary>
    internal static readonly IXdmFunction Function = new FunctionImpl();

    private OpsTestHelper()
    { }

    internal static void AssertError(string code, Action runnable)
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

    internal static DynamicContext Ctx()
    {
        return new DynamicContext(new StaticContext());
    }

    internal static XdmAtomic I(long n)
    {
        return XdmAtomic.Integer(n);
    }

    internal static XdmAtomic Dec(string s)
    {
        return XdmAtomic.Decimal(BigDecimal.Parse(s));
    }

    internal static XdmAtomic Dbl(double d)
    {
        return XdmAtomic.Double(d);
    }

    internal static XdmAtomic Flt(float f)
    {
        return XdmAtomic.Float(f);
    }

    internal static XdmAtomic Str(string s)
    {
        return XdmAtomic.String(s);
    }

    internal static XdmAtomic Untyped(string s)
    {
        return XdmAtomic.Untyped(s);
    }

    private sealed class FunctionImpl : IXdmFunction
    {
        public XdmQName? Name => null;

        public int Arity => 0;

        public List<SeqType> ParamTypes => [];

        public SeqType ReturnType
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
        {
            throw new NotSupportedException();
        }
    }
}
