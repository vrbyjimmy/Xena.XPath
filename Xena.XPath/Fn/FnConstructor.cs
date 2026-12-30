// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: the constructor functions xs:TYPE($arg) for every built-in
/// atomic type (F&amp;O 3.1 section 18), including the union type xs:numeric
/// and xs:error, and the built-in list types xs:NMTOKENS, xs:IDREFS and
/// xs:ENTITIES. There are no constructor functions for the abstract types
/// xs:anyAtomicType and xs:NOTATION.
/// </summary>
public sealed class FnConstructor
{
    private static readonly FnConstructor Instance = new FnConstructor();

    private FnConstructor()
    { }

    /// <summary>
    /// The constructor function of an atomic type: cast the optional argument to
    /// the target type, with the static context of the call (for the namespaces a
    /// cast to xs:QName needs).
    /// </summary>
    private static XdmSequence Construct(DynamicContext ctx, List<XdmSequence> args, AtomicType target)
    {
        var arg = args[0];
        if (arg.IsEmpty)
            return XdmSequence.Empty;
        return XdmSequence.Of(AtomicCaster.Cast((XdmAtomic)arg[0], target, ctx.StaticContext));
    }

    /// <summary>
    /// The constructor function of a built-in list type (F&amp;O 3.1 section
    /// 18.3, casting rules of section 19.3.6): split the string value of the
    /// argument at XML whitespace (space, tab, line feed, carriage return) and
    /// cast every token from string to the item type.
    /// </summary>
    private static XdmSequence ConstructList(DynamicContext ctx, List<XdmSequence> args, AtomicType itemType)
    {
        var arg = args[0];
        if (arg.IsEmpty)
            return XdmSequence.Empty;
        var value = (XdmAtomic)arg[0];
        if (!value.IsStringLike || value.Type == AtomicType.AnyUri)
            throw XPathException.Type("Cannot cast " +
                value.Type.QualifiedName +
                " to the list type of " +
                itemType.QualifiedName);
        var s = value.StringValue;
        var builder = new XdmSequence.Builder();
        var start = -1;
        for (var i = 0; i <= s.Length; ++i)
        {
            var ws = i == s.Length || XsdLexical.IsXmlWhitespace(s[i]);
            if (ws)
            {
                if (start >= 0)
                {
                    builder.Add(AtomicCaster.CastFromString(s[start..i], itemType, ctx.StaticContext));
                    start = -1;
                }
            }
            else
                if (start < 0)
                    start = i;
        }
        if (builder.Count == 0)
            throw XPathException.InvalidValue("A value of a list type must have at least one item");
        return builder.Build();
    }

    /// <summary>
    /// Register a constructor function <c>xs:TYPE($arg as xs:anyAtomicType?)
    /// as xs:TYPE?</c> for every EAtomicType except xs:anyAtomicType
    /// and xs:NOTATION, and <c>xs:NMTOKENS</c>, <c>xs:IDREFS</c> and
    /// <c>xs:ENTITIES</c> with a result of the item type and cardinality
    /// <c>*</c>.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsXs;
        foreach (var typeType in Enum.GetValues<AtomicType>())
        {
            if (typeType == AtomicType.AnyAtomicType || typeType == AtomicType.Notation)
                continue;
            var typeText = typeType.QualifiedName;
            lib.Register(ns, typeType.LocalName, "(xs:anyAtomicType?) as " + typeText + "?", (ctx, args) => Construct(ctx, args, typeType));
        }
        lib.Register(ns, "NMTOKENS", "(xs:anyAtomicType?) as xs:NMTOKEN*", (ctx, args) => ConstructList(ctx, args, AtomicType.NmToken));
        lib.Register(ns, "IDREFS", "(xs:anyAtomicType?) as xs:IDREF*", (ctx, args) => ConstructList(ctx, args, AtomicType.IdRef));
        lib.Register(ns, "ENTITIES", "(xs:anyAtomicType?) as xs:ENTITY*", (ctx, args) => ConstructList(ctx, args, AtomicType.Entity));
    }
}
