// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:in-scope-prefixes, fn:namespace-uri-for-prefix.
/// <c>fn:doc-available</c> is registered by FnResource.
/// </summary>
public sealed class FnNode
{
    private static readonly FnNode Instance = new FnNode();

    private FnNode()
    { }

    /// <summary>
    /// Register <c>fn:in-scope-prefixes($element as element()) as
    /// xs:string*</c> (F&amp;O 3.1 section 10.2.6), which returns the prefixes
    /// of the key set of IXdmNode.getInScopeNamespaces() of the element
    /// as strings, and <c>fn:namespace-uri-for-prefix($prefix as xs:string?,
    /// $element as element()) as xs:anyURI?</c> (section 10.2.5), which treats
    /// an empty sequence as the empty prefix and returns the empty sequence if
    /// the prefix is not bound on the element.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "in-scope-prefixes", "(element()) as xs:string*", (ctx, args) =>
        {
            var element = (IXdmNode)args[0][0];
            var builder = new XdmSequence.Builder();
            foreach (var prefix in element.GetInScopeNamespaces().Keys)
                builder.Add(XdmAtomic.String(prefix));
            return builder.Build();
        });
        lib.Register(ns, "namespace-uri-for-prefix", "(xs:string?, element()) as xs:anyURI?", (ctx, args) =>
        {
            var prefixArg = args[0];
            var prefix = prefixArg.IsEmpty ? "" : ((XdmAtomic)prefixArg[0]).StringValue;
            var element = (IXdmNode)args[1][0];
            var uri = element.LookupNamespaceUri(prefix);
            return uri == null ? XdmSequence.Empty : XdmSequence.Of(XdmAtomic.AnyUri(uri));
        });
    }
}
