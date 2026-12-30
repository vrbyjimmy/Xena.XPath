// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>Function family: fn:position, fn:last, fn:current-dateTime, fn:current-date, fn:current-time, fn:implicit-timezone, fn:default-collation, fn:default-language, fn:static-base-uri.</summary>
public sealed class FnContext
{
    /// <summary>The value of <c>fn:default-language()</c>.</summary>
    public static readonly string DefaultLanguage = DynamicContext.StandardLanguage;

    /// <summary>
    /// The implementation of the XSLT function <c>fn:current</c> (XSLT 3.0 section 20.4.1),
    /// registered by <c>phoxtrot-xslt</c>: the item that was the context item when the outermost
    /// XPath expression of the instruction or pattern started (DynamicContext.getCurrentItem()),
    /// XTDE1360 if it is absent. It is here so that the evaluator can recognise it by identity: its
    /// value does not change with the focus inside the expression.
    /// </summary>
    public static readonly XPathFunction XsltCurrent = (ctx, args) =>
    {
        var item = ctx.CurrentItem;
        if (item == null)
            throw new XPathException("XTDE1360", "current() is called while the current item is absent");
        return XdmSequence.Of(item);
    };

    private static readonly FnContext Instance = new FnContext();

    private FnContext()
    { }

    private static void RequireFocus(DynamicContext ctx)
    {
        if (ctx.ContextItem == null)
            throw XPathException.NoContext("The focus is absent");
    }

    /// <summary>
    /// Append an integer in decimal, padded with leading zeros to at least the
    /// given number of digits; a negative value gets a minus sign in front of the
    /// padded digits.
    /// </summary>
    private static void AppendPadded(StringBuilder sb, int value, int digits)
    {
        var s = Convert.ToString(Math.Abs(value), CultureInfo.InvariantCulture);
        if (value < 0)
            sb.Append('-');
        for (var i = s.Length; i < digits; ++i)
            sb.Append('0');
        sb.Append(s);
    }

    /// <summary>
    /// Append the date part <c>YYYY-MM-DD</c> (the year has at least four
    /// digits and a minus sign if negative).
    /// </summary>
    private static void AppendDate(StringBuilder sb, DateTimeOffset dt)
    {
        AppendPadded(sb, dt.Year, 4);
        sb.Append('-');
        AppendPadded(sb, dt.Month, 2);
        sb.Append('-');
        AppendPadded(sb, dt.Day, 2);
    }

    /// <summary>
    /// Append the time part <c>hh:mm:ss</c>, followed by a fraction of the
    /// second with the trailing zeros removed if the nanoseconds are not zero.
    /// </summary>
    private static void AppendTime(StringBuilder sb, DateTimeOffset dt)
    {
        AppendPadded(sb, dt.Hour, 2);
        sb.Append(':');
        AppendPadded(sb, dt.Minute, 2);
        sb.Append(':');
        AppendPadded(sb, dt.Second, 2);
        var nanos = (int)(dt.Ticks % TimeSpan.TicksPerSecond) * 100;
        if (nanos != 0)
        {
            var frac = new StringBuilder();
            AppendPadded(frac, nanos, 9);
            var len = frac.Length;
            while (frac[len - 1] == '0')
                len--;
            sb.Append('.').Append(frac, 0, len);
        }
    }

    /// <summary>
    /// Append the offset as <c>Z</c> for zero, else as <c>+hh:mm</c>
    /// or <c>-hh:mm</c>; seconds of the offset are cut off.
    /// </summary>
    private static void AppendTimezone(StringBuilder sb, DateTimeOffset dt)
    {
        var minutes = (int)dt.Offset.TotalMinutes;
        if (minutes == 0)
        {
            sb.Append('Z');
            return;
        }
        sb.Append(minutes < 0 ? '-' : '+');
        AppendPadded(sb, Math.Abs(minutes) / 60, 2);
        sb.Append(':');
        AppendPadded(sb, Math.Abs(minutes) % 60, 2);
    }


    internal static string GetLexical(DateTimeOffset dt, AtomicType type)
    {
        var sb = new StringBuilder();
        if (type != AtomicType.Time)
            AppendDate(sb, dt);
        if (type == AtomicType.DateTime)
            sb.Append('T');
        if (type != AtomicType.Date)
            AppendTime(sb, dt);
        AppendTimezone(sb, dt);
        return sb.ToString();
    }


    private static XdmSequence Current(DynamicContext ctx, AtomicType type)
    {
        var lexicalType = type == AtomicType.DateTimeStamp ? AtomicType.DateTime : type;
        var lexical = GetLexical(ctx.CurrentDateTime, lexicalType);
        return XdmSequence.Of(XdmAtomic.Of(type, XdmDateTimeValue.Parse(type, lexical)));
    }

    /// <summary>
    /// Register the context functions of F&amp;O 3.1 section 15:
    /// <c>fn:position()</c> and <c>fn:last()</c> (focus-dependent,
    /// XPDY0002 without a context item), <c>fn:current-dateTime()</c> (as
    /// xs:dateTimeStamp), <c>fn:current-date()</c> and
    /// <c>fn:current-time()</c> from the fixed date/time of the run
    /// (DynamicContext.getCurrentDateTime()),
    /// <c>fn:implicit-timezone()</c> from the implicit timezone of the run,
    /// <c>fn:default-collation()</c> which is always the codepoint
    /// collation, <c>fn:default-language()</c> from the dynamic context and
    /// <c>fn:static-base-uri()</c> (empty if the static context has no base
    /// URI).
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "position", "() as xs:integer", (ctx, args) =>
        {
            RequireFocus(ctx);
            return XdmSequence.Of(XdmAtomic.Integer(ctx.Position));
        }, true);
        lib.Register(ns, "last", "() as xs:integer", (ctx, args) =>
        {
            RequireFocus(ctx);
            return XdmSequence.Of(XdmAtomic.Integer(ctx.Size));
        }, true);
        lib.Register(ns, "current-dateTime", "() as xs:dateTimeStamp", (ctx, args) => Current(ctx, AtomicType.DateTimeStamp));
        lib.Register(ns, "current-date", "() as xs:date", (ctx, args) => Current(ctx, AtomicType.Date));
        lib.Register(ns, "current-time", "() as xs:time", (ctx, args) => Current(ctx, AtomicType.Time));
        lib.Register(ns, "implicit-timezone", "() as xs:dayTimeDuration", (ctx, args) => XdmSequence.Of(XdmAtomic.Of(AtomicType.DayTimeDuration, XdmDurationValue.Of(0, BigDecimal.ValueOf(ctx.ImplicitTimezoneMinutes *
            60L)))));
        lib.Register(ns, "default-collation", "() as xs:string", (ctx, args) => XdmSequence.Of(XdmAtomic.String(CollationRegistry.CodepointUri)));
        lib.Register(ns, "default-language", "() as xs:language", (ctx, args) => XdmSequence.Of(XdmAtomic.Of(AtomicType.Language, ctx.DefaultLanguage)));
        lib.Register(ns, "static-base-uri", "() as xs:anyURI?", (ctx, args) =>
        {
            var baseUri = ctx.StaticContext.BaseUri;
            return baseUri == null ? XdmSequence.Empty : XdmSequence.Of(XdmAtomic.AnyUri(baseUri));
        });
    }
}
