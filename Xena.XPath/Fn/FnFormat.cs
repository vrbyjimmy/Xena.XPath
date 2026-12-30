// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:format-integer, format-number, format-date,
/// format-dateTime, format-time. The algorithms live in FormatInteger,
/// FormatNumber and FormatDateTime; named decimal formats are
/// looked up in the static context
/// (<c>StaticContext.GetDecimalFormat</c>).
/// </summary>
public sealed class FnFormat
{
    private static readonly FnFormat Instance = new FnFormat();

    private FnFormat()
    { }


    private static XdmAtomic? Arg(List<XdmSequence> args, int index)
    {
        if (index >= args.Count)
            return null;
        var seq = args[index];
        return seq.IsEmpty ? null : (XdmAtomic)seq.First;
    }


    private static string? StringArg(List<XdmSequence> args, int index)
    {
        var arg = Arg(args, index);
        return arg == null ? null : arg.StringValue;
    }

    private static XdmSequence StringImpl(string s)
    {
        return XdmSequence.Of(XdmAtomic.String(s));
    }

    /// <summary>
    /// <c>fn:format-integer($value as xs:integer?, $picture as xs:string[,
    /// $lang as xs:string?]) as xs:string</c> (F&amp;O 3.1 section 4.6.1). An
    /// empty value gives the zero-length string without the picture being looked
    /// at; an absent language or an empty sequence falls back to the default
    /// language of the dynamic context. The work is done by
    /// FormatInteger.
    /// </summary>
    private static XdmSequence FormatInteger(DynamicContext ctx, List<XdmSequence> args)
    {
        var value = Arg(args, 0);
        var picture = StringArg(args, 1);
        if (value == null)
            return StringImpl("");
        var language = StringArg(args, 2);
        return StringImpl(Fn.FormatInteger.Format(value.BigIntegerValue, picture == null ? "" : picture, language != null ? language : ctx.DefaultLanguage));
    }

    /// <summary>
    /// Resolve a decimal format name (EQName, lexical QName or NCName) against
    /// the static context.
    /// </summary>
    public static FormatDecimalFormat ResolveDecimalFormat(StaticContext @static, string nameText)
    {
        var s = XdmDateTimeValue.TrimXmlWhitespace(nameText);
        XdmQName name;
        if (s.StartsWith("Q{", StringComparison.Ordinal))
        {
            var end = s.IndexOf('}');
            if (end < 0 || !XmlNames.IsNCName(s[(end + 1)..]))
                throw new XPathException("FODF1280", "Invalid decimal format name '" + nameText + "'");
            name = new XdmQName(JavaText.Strip(s[2..end]), s[(end + 1)..]);
        }
        else
        {
            var colon = s.IndexOf(':');
            if (colon >= 0)
            {
                var prefix = s[0..colon];
                var local = s[(colon + 1)..];
                if (!XmlNames.IsNCName(prefix) || !XmlNames.IsNCName(local))
                    throw new XPathException("FODF1280", "Invalid decimal format name '" + nameText + "'");
                var uri = @static.GetNamespaceUri(prefix);
                if (uri == null)
                    throw new XPathException("FODF1280", "Unbound prefix in decimal format name '" + nameText + "'");
                name = new XdmQName(uri, local, prefix);
            }
            else
            {
                if (!XmlNames.IsNCName(s))
                    throw new XPathException("FODF1280", "Invalid decimal format name '" + nameText + "'");
                name = new XdmQName(s);
            }
        }
        var ret = @static.GetDecimalFormat(name);
        if (ret == null)
            throw new XPathException("FODF1280", "No decimal format named '" + nameText + "'");
        return ret;
    }

    /// <summary>
    /// <c>fn:format-number($value as xs:numeric?, $picture as xs:string[,
    /// $decimal-format-name as xs:string?]) as xs:string</c> (F&amp;O 3.1
    /// section 4.7.2). An absent, empty or zero-length format name selects the
    /// unnamed decimal format of the static context, any other name is resolved
    /// with String). An empty value
    /// is passed on as <c>null</c> and formats as NaN. The work is done by
    /// FormatNumber.
    /// </summary>
    private static XdmSequence FormatNumber(DynamicContext ctx, List<XdmSequence> args)
    {
        var @static = ctx.StaticContext;
        var formatName = StringArg(args, 2);
        // A zero-length name means the unnamed decimal format, like an absent one
        // (F&O 3.1 section 4.7.2: a name is only used "if present and non-empty")
        var df = formatName == null || formatName.Length == 0 ? @static.DefaultDecimalFormat
            : ResolveDecimalFormat(@static, formatName);
        var picture = StringArg(args, 1);
        return StringImpl(Fn.FormatNumber.Format(Arg(args, 0)!, picture == null ? "" : picture, df));
    }

    /// <summary>
    /// Create the implementation of <c>fn:format-dateTime</c>,
    /// <c>fn:format-date</c> or <c>fn:format-time</c> (F&amp;O 3.1
    /// section 9.8) with two or five arguments: <c>($value, $picture[,
    /// $language, $calendar, $place])</c>. An empty value gives the empty
    /// sequence; an absent language or an empty sequence falls back to the
    /// default language of the dynamic context; calendar and place are passed on
    /// as given (<c>null</c> if absent or empty). The work is done by
    /// FormatDateTime.
    /// </summary>
    private static XPathFunction FormatDateTime(AtomicType type)
    {
        return (ctx, args) =>
        {
            var value = Arg(args, 0);
            if (value == null)
                return XdmSequence.Empty;
            var picture = StringArg(args, 1);
            var language = StringArg(args, 2);
            return StringImpl(Fn.FormatDateTime.Format((XdmDateTimeValue)value.Value, type, picture == null ? "" : picture, language != null ? language : ctx.DefaultLanguage, StringArg(args, 3), StringArg(args, 4)));
        };
    }

    /// <summary>
    /// Register <c>fn:format-integer</c> (arity 2 and 3),
    /// <c>fn:format-number</c> (arity 2 and 3) and
    /// <c>fn:format-dateTime</c>, <c>fn:format-date</c> and
    /// <c>fn:format-time</c> (arity 2 and 5).
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "format-integer", "(xs:integer?, xs:string) as xs:string", FnFormat.FormatInteger);
        lib.Register(ns, "format-integer", "(xs:integer?, xs:string, xs:string?) as xs:string", FnFormat.FormatInteger);
        lib.Register(ns, "format-number", "(xs:numeric?, xs:string) as xs:string", FnFormat.FormatNumber);
        lib.Register(ns, "format-number", "(xs:numeric?, xs:string, xs:string?) as xs:string", FnFormat.FormatNumber);
        lib.Register(ns, "format-dateTime", "(xs:dateTime?, xs:string) as xs:string?", FormatDateTime(AtomicType.DateTime));
        lib.Register(ns, "format-dateTime", "(xs:dateTime?, xs:string, xs:string?, xs:string?, xs:string?) as xs:string?", FormatDateTime(AtomicType.DateTime));
        lib.Register(ns, "format-date", "(xs:date?, xs:string) as xs:string?", FormatDateTime(AtomicType.Date));
        lib.Register(ns, "format-date", "(xs:date?, xs:string, xs:string?, xs:string?, xs:string?) as xs:string?", FormatDateTime(AtomicType.Date));
        lib.Register(ns, "format-time", "(xs:time?, xs:string) as xs:string?", FormatDateTime(AtomicType.Time));
        lib.Register(ns, "format-time", "(xs:time?, xs:string, xs:string?, xs:string?, xs:string?) as xs:string?", FormatDateTime(AtomicType.Time));
    }
}
