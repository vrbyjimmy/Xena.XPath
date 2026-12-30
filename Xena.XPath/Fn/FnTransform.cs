// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:transform. It is always in the function library, as F&amp;O 3.1 has it
/// (<c>function-lookup</c> finds it); without an XSLT processor (<see cref="Handler"/>) a call raises
/// FOXT0004, as F&amp;O 3.1 section 16.3.2 specifies for a processor whose XSLT is not available.
/// </summary>
public sealed class FnTransform
{
    private static readonly FnTransform Instance = new FnTransform();

    private FnTransform()
    { }

    /// <summary>Gets or sets the XSLT processor that implements <c>fn:transform</c> (none unless a host sets one).</summary>
    public static ITransformHandler? Handler { get; set; }

    /// <summary>
    /// Register <c>fn:transform($options as map(*)) as map(*)</c> (F&amp;O
    /// 3.1 section 16.3.2): the call is passed on to ITransformHandler.transform
    /// of <see cref="Handler"/> unchanged; without a processor it raises FOXT0004.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        lib.Register(XdmConstants.NsFn, "transform", "(map(*)) as map(*)", (ctx, args) =>
        {
            var handler = Handler ?? throw new XPathException("FOXT0004", "fn:transform: no XSLT processor is available");
            return XdmSequence.Of(handler.Transform(ctx, (XdmMap)args[0].First));
        });
    }
}
