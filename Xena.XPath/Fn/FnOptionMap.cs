// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Parser;
using Xena.XPath.Value;

namespace Xena.XPath.Fn;

/// <summary>
/// Reads option maps by the option parameter conventions of F&amp;O 3.1 section
/// 1.5: an option value is converted to the required type with the function
/// conversion rules, a type mismatch is XPTY0004, and options the function
/// does not know are ignored.
/// </summary>
public sealed class FnOptionMap
{
    /// <summary>The required type <c>xs:string</c> of a string option.</summary>
    public static readonly SeqType String = Type("xs:string");
    /// <summary>The required type <c>xs:boolean</c> of a boolean option.</summary>
    public static readonly SeqType Boolean = Type("xs:boolean");
    /// <summary>
    /// The required type <c>function(xs:string) as xs:string</c>, e.g. of
    /// the <c>fallback</c> option of <c>fn:parse-json</c>.
    /// </summary>
    public static readonly SeqType Function1 = Type("function(xs:string) as xs:string");

    private static readonly FnOptionMap Instance = new FnOptionMap();

    private FnOptionMap()
    { }


    private static SeqType Type(string type)
    {
        return XPathParser.ParseSequenceType(type, new StaticContext());
    }

    /// <summary>Get an option of an option map, converted to the required type.</summary>
    public static XdmSequence? GetOption(XdmMap options, string name, SeqType type, DynamicContext ctx)
    {
        var value = options.Get(XdmAtomic.String(name));
        if (value == null)
            return null;
        return SequenceTypeMatcher.Convert(value, type, ctx, "XPTY0004");
    }

    /// <summary>Get a boolean option of an option map.</summary>
    public static bool GetBoolean(XdmMap options, string name, bool @default, DynamicContext ctx)
    {
        var value = GetOption(options, name, Boolean, ctx);
        return value == null ? @default : ((XdmAtomic)value[0]).BooleanValue;
    }

    /// <summary>Get a string option of an option map.</summary>
    public static string? GetString(XdmMap options, string name, string? @default, DynamicContext ctx)
    {
        var value = GetOption(options, name, String, ctx);
        return value == null ? @default : ((XdmAtomic)value[0]).StringValue;
    }
}
