// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>Function family: fn:true, fn:false, fn:not, fn:boolean.</summary>
public sealed class FnBoolean
{
    private static readonly XdmSequence TrueSeq = XdmSequence.Of(XdmAtomic.True);
    private static readonly XdmSequence FalseSeq = XdmSequence.Of(XdmAtomic.False);

    /// <summary>
    /// The implementation of <c>fn:boolean</c>. The evaluator recognises it
    /// in a static call and evaluates the argument only as far as its effective
    /// boolean value needs.
    /// </summary>
    public static readonly XPathFunction Boolean = (ctx, args) => Atomizer.GetEffectiveBooleanValue(args[0]) ? TrueSeq
        : FalseSeq;

    /// <summary>
    /// The implementation of <c>fn:not</c>. The evaluator recognises it in
    /// a static call and evaluates the argument only as far as its effective
    /// boolean value needs.
    /// </summary>
    public static readonly XPathFunction Not = (ctx, args) => Atomizer.GetEffectiveBooleanValue(args[0]) ? FalseSeq
        : TrueSeq;

    private static readonly FnBoolean Instance = new FnBoolean();

    private FnBoolean()
    { }

    /// <summary>
    /// Register <c>fn:true()</c>, <c>fn:false()</c> (F&amp;O 3.1
    /// section 7.1), <c>fn:boolean($arg as item()*) as xs:boolean</c> and
    /// <c>fn:not($arg as item()*) as xs:boolean</c> (section 7.3), the last
    /// two as <c>Boolean</c> and <c>Not</c>. The effective boolean value
    /// raises FORG0006 for a sequence that has none.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "true", "() as xs:boolean", (ctx, args) => TrueSeq);
        lib.Register(ns, "false", "() as xs:boolean", (ctx, args) => FalseSeq);
        lib.Register(ns, "boolean", "(item()*) as xs:boolean", Boolean);
        lib.Register(ns, "not", "(item()*) as xs:boolean", Not);
    }
}
