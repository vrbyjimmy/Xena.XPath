// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:resolve-QName, QName, prefix-from-QName,
/// local-name-from-QName, namespace-uri-from-QName.
/// </summary>
public sealed class FnQName
{
    private static readonly FnQName Instance = new FnQName();

    private FnQName()
    { }


    private static XdmQName? GetOptionalQName(XdmSequence seq)
    {
        return seq.IsEmpty ? null : (XdmQName)((XdmAtomic)seq[0]).Value;
    }

    private static XdmSequence NcName(string s)
    {
        return XdmSequence.Of(XdmAtomic.Of(AtomicType.NCName, s));
    }

    private static string[]? SplitLexical(string s)
    {
        var colon = s.IndexOf(':');
        var prefix = colon < 0 ? "" : s[0..colon];
        var local = colon < 0 ? s : s[(colon + 1)..];
        if (!XsdLexical.IsNCName(local) || (colon >= 0 && !XsdLexical.IsNCName(prefix)))
            return null;
        return new string[] { prefix, local };
    }

    /// <summary>
    /// <c>fn:QName($paramURI as xs:string?, $paramQName as xs:string) as
    /// xs:QName</c> (F&amp;O 3.1 section 10.1.2): build a QName from a
    /// namespace URI (empty sequence or empty string for no namespace) and a
    /// lexical QName, keeping the prefix.
    /// </summary>
    private static XdmSequence QnameImpl(List<XdmSequence> args)
    {
        var uriArg = args[0];
        var uri = uriArg.IsEmpty ? "" : ((XdmAtomic)uriArg[0]).StringValue;
        var lexical = ((XdmAtomic)args[1][0]).StringValue;
        var parts = SplitLexical(lexical);
        if (parts == null)
            throw XPathException.Of("FOCA0002", "'" + lexical + "' is not a valid lexical QName");
        if (parts[0].Length != 0 && uri.Length == 0)
            throw XPathException.Of("FOCA0002", "The prefix '" + parts[0] + "' needs a namespace URI");
        return XdmSequence.Of(XdmAtomic.QName(new XdmQName(uri, parts[1], parts[0])));
    }

    /// <summary>
    /// <c>fn:resolve-QName($qname as xs:string?, $element as element()) as
    /// xs:QName?</c> (F&amp;O 3.1 section 10.1.1): resolve the prefix of a
    /// lexical QName against the in-scope namespaces of the element. An
    /// unprefixed name takes the default namespace of the element, or no
    /// namespace if it has none.
    /// </summary>
    private static XdmSequence ResolveQName(List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var lexical = ((XdmAtomic)args[0][0]).StringValue;
        var element = (IXdmNode)args[1][0];
        var parts = SplitLexical(lexical);
        if (parts == null)
            throw XPathException.Of("FOCA0002", "'" + lexical + "' is not a valid lexical QName");
        var uri = element.LookupNamespaceUri(parts[0]);
        if (uri == null && parts[0].Length != 0)
            throw XPathException.Of("FONS0004", "No namespace is bound to the prefix '" + parts[0] + "'");
        return XdmSequence.Of(XdmAtomic.QName(new XdmQName(uri == null ? "" : uri, parts[1], parts[0])));
    }

    /// <summary>
    /// Register the QName functions of F&amp;O 3.1 section 10:
    /// <c>fn:resolve-QName</c>, <c>fn:QName</c>, and the accessors
    /// <c>fn:prefix-from-QName</c> (empty for an empty argument or a QName
    /// without prefix), <c>fn:local-name-from-QName</c> (both as xs:NCName)
    /// and <c>fn:namespace-uri-from-QName</c> (as xs:anyURI, the empty
    /// string for no namespace). The accessors return the empty sequence for an
    /// empty argument.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "resolve-QName", "(xs:string?, element()) as xs:QName?", (ctx, args) => ResolveQName(args));
        lib.Register(ns, "QName", "(xs:string?, xs:string) as xs:QName", (ctx, args) => QnameImpl(args));
        lib.Register(ns, "prefix-from-QName", "(xs:QName?) as xs:NCName?", (ctx, args) =>
        {
            var name = GetOptionalQName(args[0]);
            return name == null || !name.HasPrefix ? XdmSequence.Empty : NcName(name.Prefix);
        });
        lib.Register(ns, "local-name-from-QName", "(xs:QName?) as xs:NCName?", (ctx, args) =>
        {
            var name = GetOptionalQName(args[0]);
            return name == null ? XdmSequence.Empty : NcName(name.LocalName);
        });
        lib.Register(ns, "namespace-uri-from-QName", "(xs:QName?) as xs:anyURI?", (ctx, args) =>
        {
            var name = GetOptionalQName(args[0]);
            return name == null ? XdmSequence.Empty : XdmSequence.Of(XdmAtomic.AnyUri(name.NamespaceUri));
        });
    }
}
