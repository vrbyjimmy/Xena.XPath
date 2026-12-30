// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;

namespace Xena.XPath.Eval;

/// <summary>
/// A function item for a function of a FunctionLibrary:
/// the result of a named function reference or of
/// <c>fn:function-lookup</c>. A function that depends on the focus or on
/// other parts of the dynamic context runs with the context captured when the
/// item was created.
/// </summary>
public sealed class BuiltInFunctionItem : AbstractFunctionItem
{
    private readonly FunctionDef def;
    private readonly DynamicContext? capturedCtx;

    /// <summary>Create a function item for a built-in function definition.</summary>
    public BuiltInFunctionItem(FunctionDef def, DynamicContext? capturedCtx)
    {
        ArgumentNullException.ThrowIfNull(def);
        this.def = def;
        this.capturedCtx = capturedCtx;
    }

    /// <summary>Get the definition of the built-in function.</summary>
    public FunctionDef FunctionDef => this.def;

    public override XdmQName Name => this.def.Name;

    public override int Arity => this.def.Arity;

    public override List<SeqType> ParamTypes => this.def.ParamTypes;

    public override SeqType ReturnType => this.def.ReturnType;

    internal override bool IsResultTrusted => true;

    /// <summary>
    /// Run the dynamic-call implementation of the function definition with the
    /// context captured at creation, or with the caller's context if none was
    /// captured.
    /// </summary>
    public override XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
    {
        return this.def.DynamicCallImpl(this.capturedCtx != null ? capturedCtx : ctx, args);
    }

    public override string ToString()
    {
        return this.def.Name.EQName + "#" + Arity;
    }
}
