// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Eval;

/// <summary>
/// The coerced function of XPath 3.1 section 3.1.5.3: it has the expected
/// signature and wraps a function item (function, map or array) whose own type
/// is not a subtype of the expected one. The caller converts the arguments to
/// the expected parameter types and the result to the expected return type; the
/// wrapped function then applies its own conversions.
/// </summary>
public sealed class CoercedFunctionItem : AbstractFunctionItem
{
    private readonly IXdmItem wrapped;
    private readonly ItemType expected;

    /// <summary>
    /// Create a coerced function that wraps a function item with the expected
    /// signature.
    /// </summary>
    public CoercedFunctionItem(IXdmItem wrapped, ItemType expected)
    {
        this.wrapped = wrapped;
        this.expected = expected;
    }

    /// <summary>Get the wrapped function item.</summary>
    public IXdmItem Wrapped => this.wrapped;


    public override XdmQName? Name => this.wrapped is IXdmFunction func ? func.Name : null;

    public override int Arity => this.expected.ParamTypes == null ? 0 : this.expected.ParamTypes.Count;

    public override List<SeqType> ParamTypes => this.expected.ParamTypes == null ? [] : this.expected.ParamTypes;

    public override SeqType ReturnType => this.expected.ReturnType!;

    /// <summary>
    /// Call the wrapped item through
    /// List), so
    /// that the arguments (already converted to the expected parameter types) are
    /// converted again to the wrapped function's own parameter types, a map or
    /// array is looked up with its single argument, and the result is checked
    /// against the wrapped function's return type.
    /// </summary>
    public override XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
    {
        return XPathEvaluator.CallFunction(ctx, this.wrapped, args);
    }

    public override string ToString()
    {
        return "coerced(" + this.wrapped + ")";
    }
}
