// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Xdm;

namespace Xena.XPath.Value;

/// <summary>
/// A function item: a named function reference, an inline function, a partial
/// application or a map or array used as a function.
/// </summary>
public interface IXdmFunction : IXdmItem
{
    /// <summary>Get the name of the function.</summary>
    XdmQName? Name { get; }

    /// <summary>Get the arity of the function.</summary>
    int Arity { get; }

    /// <summary>Get the declared parameter types.</summary>
    List<SeqType> ParamTypes { get; }

    /// <summary>Get the declared result type.</summary>
    SeqType ReturnType { get; }

    /// <summary>
    /// Invoke the function. The arguments are already converted to the parameter
    /// types (function conversion rules); the result is not yet checked against
    /// the return type.
    /// </summary>
    XdmSequence Call(DynamicContext ctx, List<XdmSequence> args);
}
