// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Eval;

/// <summary>Base class of the function items the evaluator creates.</summary>
public abstract class AbstractFunctionItem : IXdmFunction
{
    /// <summary>Default constructor for subclasses.</summary>
    public AbstractFunctionItem()
    { }

    /// <inheritdoc/>
    public abstract XdmQName? Name { get; }

    /// <inheritdoc/>
    public abstract int Arity { get; }

    /// <inheritdoc/>
    public abstract List<SeqType> ParamTypes { get; }

    /// <inheritdoc/>
    public abstract SeqType ReturnType { get; }

    internal virtual bool IsResultTrusted => false;

    /// <inheritdoc/>
    public abstract XdmSequence Call(DynamicContext ctx, List<XdmSequence> args);
}
