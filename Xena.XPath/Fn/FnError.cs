// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:error and fn:trace. The output of <c>fn:trace</c>
/// goes to a pluggable TraceListener; by default it is logged at debug
/// level.
/// </summary>
public sealed class FnError
{

    /// <summary>The default code of <c>fn:error</c>.</summary>
    public static readonly XdmQName Foer0000 = new XdmQName(XPathException.ErrorNamespace, "FOER0000", "err");

    /// <summary>The default trace listener: logs at debug level.</summary>
    public static readonly TraceListener DefaultTraceListener = (value, label) => System.Diagnostics.Debug.WriteLine((label == null ? "" : "[" + label + "] ") + GetTraceString(value));

    private static volatile TraceListener traceListener = DefaultTraceListener;

    private static readonly FnError Instance = new FnError();

    private FnError()
    { }


    private static string GetItemString(IXdmItem item)
    {
        try
        {
            return Atomizer.GetStringValue(item);
        }
        catch (XPathException)
        {
            return item.ToString()!;
        }
    }

    /// <summary>Get a readable form of a traced value.</summary>
    public static string GetTraceString(XdmSequence value)
    {
        var sb = new StringBuilder();
        foreach (var item in value)
        {
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(GetItemString(item));
        }
        return sb.ToString();
    }

    /// <summary>Get the trace listener that is currently used.</summary>
    public static TraceListener CurrentTraceListener => traceListener;

    /// <summary>Set the trace listener used from now on.</summary>
    public static void SetTraceListener(TraceListener listener)
    {
        ArgumentNullException.ThrowIfNull(listener);
        traceListener = listener;
    }

    /// <summary>
    /// <c>fn:error</c> with zero to three arguments (F&amp;O 3.1 section
    /// 3.1.1): raise an error whose code is the QName of the first argument, or
    /// <c>Foer0000</c> when there is no argument or it is empty. The
    /// description (second argument) and the error object (third argument) are
    /// passed on as <c>null</c> when the arity does not supply them.
    /// </summary>
    private static XdmSequence Error(List<XdmSequence> args)
    {
        var code = Foer0000;
        if (args.Count != 0 && !args[0].IsEmpty)
            code = (XdmQName)((XdmAtomic)args[0][0]).Value;
        var description = args.Count > 1 ? ((XdmAtomic)args[1][0]).StringValue : null;
        var errorObject = args.Count > 2 ? args[2] : null;
        throw new XPathException(code, description, errorObject);
    }

    /// <summary>
    /// <c>fn:trace($value as item()*[, $label as xs:string]) as item()*</c>
    /// (F&amp;O 3.1 section 3.2.1): pass the value and the label
    /// (<c>null</c> for the one-argument form) to the current trace
    /// listener and return the value unchanged.
    /// </summary>
    private static XdmSequence Trace(List<XdmSequence> args)
    {
        var value = args[0];
        var label = args.Count > 1 ? ((XdmAtomic)args[1][0]).StringValue : null;
        traceListener(value, label);
        return value;
    }

    /// <summary>
    /// Register <c>fn:error</c> with arity 0 to 3 and <c>fn:trace</c>
    /// with arity 1 and 2. The declared return type of <c>fn:error</c> is
    /// <c>item()*</c>, since its real type <c>none</c> is not a
    /// SequenceType.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        // The declared return type of fn:error is "none", which is not a
        // SequenceType; item()* is the closest expressible type
        lib.Register(ns, "error", "() as item()*", (ctx, args) => Error(args));
        lib.Register(ns, "error", "(xs:QName?) as item()*", (ctx, args) => Error(args));
        lib.Register(ns, "error", "(xs:QName?, xs:string) as item()*", (ctx, args) => Error(args));
        lib.Register(ns, "error", "(xs:QName?, xs:string, item()*) as item()*", (ctx, args) => Error(args));
        lib.Register(ns, "trace", "(item()*) as item()*", (ctx, args) => Trace(args));
        lib.Register(ns, "trace", "(item()*, xs:string) as item()*", (ctx, args) => Trace(args));
    }
}
