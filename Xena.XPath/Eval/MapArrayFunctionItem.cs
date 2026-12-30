// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Eval;

/// <summary>
/// Presents a map (signature <c>function(xs:anyAtomicType) as item()*</c>)
/// or an array (<c>function(xs:integer) as item()*</c>) as a function,
/// e.g. as the base of a partial application.
/// </summary>
sealed class MapArrayFunctionItem : AbstractFunctionItem
{
    private readonly IXdmItem mapOrArray;

    internal MapArrayFunctionItem(IXdmItem mapOrArray)
    {
        if (!(mapOrArray is XdmMap) && !(mapOrArray is XdmArray))
            throw new ArgumentException("Neither a map nor an array");
        this.mapOrArray = mapOrArray;
    }

    public override XdmQName? Name => null;

    public override int Arity => 1;


    public override List<SeqType> ParamTypes
    {
        get
        {
            return [this.mapOrArray is XdmMap ? SequenceTypeMatcher.AnyAtomicOne
                : SequenceTypeMatcher.IntegerOne];
        }
    }

    public override SeqType ReturnType => SeqType.Any;

    internal override bool IsResultTrusted => true;

    /// <summary>
    /// Look the argument up in the map (the empty sequence for an absent key) or
    /// the array (FOAY0001 for an index out of bounds), through
    /// List).
    /// </summary>
    public override XdmSequence Call(DynamicContext ctx, List<XdmSequence> args)
    {
        return XPathEvaluator.CallFunction(ctx, this.mapOrArray, args);
    }
}
