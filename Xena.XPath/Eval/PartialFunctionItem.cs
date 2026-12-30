// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Eval;

/// <summary>
/// The result of a partial function application (XPath 3.1 section 3.1.5.1):
/// the bound arguments are already converted, the remaining parameters are the
/// placeholders in order. The result is anonymous.
/// </summary>
public sealed class PartialFunctionItem : AbstractFunctionItem
{
    private readonly IXdmFunction @base;
    // null entries are the placeholders
    private readonly XdmSequence[] bound;
    private readonly List<SeqType> paramTypes = new();

    /// <summary>Create the result of a partial function application.</summary>
    public PartialFunctionItem(IXdmFunction @base, XdmSequence[] bound)
    {
        this.@base = @base;
        this.bound = [.. bound];
        var baseTypes = @base.ParamTypes;
        for (var i = 0; i < this.bound.Length; ++i)
            if (this.bound[i] == null)
                this.paramTypes.Add(baseTypes[i]);
    }

    public override XdmQName? Name => null;

    public override int Arity => this.paramTypes.Count;

    public override List<SeqType> ParamTypes => this.paramTypes;

    public override SeqType ReturnType => this.@base.ReturnType;


    internal override bool IsResultTrusted => this.@base is AbstractFunctionItem @base && @base.IsResultTrusted;

    /// <summary>
    /// Call the base function with the bound arguments, each placeholder filled
    /// by the next supplied argument in order. The base function's
    /// List) is invoked directly, so no
    /// further argument conversion happens here.
    /// </summary>
    public override XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
    {
        List<XdmSequence> filled = new(this.bound.Length);
        var supplied = 0;
        foreach (var bound in this.bound)
            filled.Add(bound != null ? bound : args[supplied++]);
        return this.@base.Call(ctx, filled);
    }

    public override string ToString()
    {
        return "partial(" + this.@base + ")#" + Arity;
    }
}
