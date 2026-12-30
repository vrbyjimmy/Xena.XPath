// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Eval;

/// <summary>
/// The function item of an inline function expression: a closure over the variables in scope where
/// it was created. The focus is absent in its body (XPath 3.1 section 3.1.7).
/// </summary>
public sealed class InlineFunctionItem : AbstractFunctionItem
{
    /// <summary>The compiled body of an inline function expression with its frame layout.</summary>
    internal sealed record Body(AbstractCompiledExpr Expr, VariableFrameLayout Layout, VariableSlot[] ParamSlots, XdmQName[] CaptureNames, VariableSlot[] CaptureSlots)
    { }

    private readonly Body body;
    private readonly List<SeqType> paramTypes;
    private readonly SeqType returnType;
    private readonly DynamicContext closure;

    internal InlineFunctionItem(IExpr.InlineFunctionExpr expr, Body body, DynamicContext ctx)
    {
        this.body = body;
        this.paramTypes = new();
        foreach (var param in expr.Params)
            this.paramTypes.Add(param.Type != null ? param.Type : SeqType.Any);
        this.returnType = expr.ReturnType != null ? expr.ReturnType : SeqType.Any;
        // The frame of the host variables is changed in place while their scope runs; the function
        // keeps the bindings of its creation, also beyond that scope
        // The frame of the enclosing expression is changed in place too: the variables the body
        // references are bound by name with their current values, and the frame is not kept
        // (withFrame drops it)
        var frame = ctx.Frame;
        var localFrame = ctx.LocalFrame;
        var closure = ctx.WithFocus(null, 0, 0);
        if (frame != null || localFrame != null)
            closure = closure.WithFrame(frame == null ? null : frame.Snapshot);
        if (localFrame != null)
        {
            var names = body.CaptureNames;
            var slots = body.CaptureSlots;
            for (var i = 0; i < names.Length; ++i)
                closure = closure.WithVariable(names[i], localFrame.Get(slots[i].Index));
        }
        this.closure = closure;
    }

    public override XdmQName? Name => null;

    public override int Arity => this.paramTypes.Count;

    public override List<SeqType> ParamTypes => this.paramTypes;

    public override SeqType ReturnType => this.returnType;

    /// <summary>
    /// Evaluate the body in the captured closure (without focus), in a new frame with each parameter
    /// bound to its argument. The caller's context is ignored.
    /// </summary>
    public override XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
    {
        var bodyCtx = this.closure.WithNewLocalFrame(this.body.Layout);
        var frame = bodyCtx.LocalFrame;
        var paramSlots = this.body.ParamSlots;
        for (var i = 0; i < paramSlots.Length; ++i)
            frame!.Set(paramSlots[i], args[i]);
        return this.body.Expr.Evaluate(bodyCtx);
    }

    public override string ToString()
    {
        return "function#" + Arity;
    }
}
