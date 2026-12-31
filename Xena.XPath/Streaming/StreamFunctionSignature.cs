// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;

namespace Xena.XPath.Streaming;

/// <summary>
/// What XSLT 3.0 section 19.8.5 needs to know about a stylesheet function at a
/// call site: its category and the usages its signature gives each argument.
/// The constraints each category places on the function body are checked where
/// the declaration itself is analysed, not here.
/// </summary>
public sealed record StreamFunctionSignature(StreamFunctionCategory Category, IReadOnlyList<StreamUsage> ParamUsages, StreamUsage FirstAdjust, bool FirstParamNodes, bool Streamable)
{
    /// <summary>The usages of the parameters, in order (a copy of the list given).</summary>
    public IReadOnlyList<StreamUsage> ParamUsages { get; init; } = [.. ParamUsages];

    /// <summary>
    /// Create the signature of a function of a category from the declared types of its
    /// parameters: each parameter gets its type-determined usage.
    /// </summary>
    public static StreamFunctionSignature CreateForParameterTypes(StreamFunctionCategory category, IReadOnlyList<SeqType> paramTypes)
    {
        ArgumentNullException.ThrowIfNull(paramTypes);
        var usages = new List<StreamUsage>();
        foreach (var type in paramTypes)
            usages.Add(XPathStreamability.GetTypeDeterminedUsage(type));
        var first = paramTypes.Count == 0 ? null : paramTypes[0];
        return new StreamFunctionSignature(category, usages, XPathStreamability.GetTypeAdjustedUsage(first), paramTypes.Count != 0 && XPathStreamability.IsAdmittingNodes(first), category != StreamFunctionCategory.Unclassified);
    }

    /// <summary>Get the usage of a parameter; navigation for an index out of range.</summary>
    public StreamUsage GetUsage(int index)
    {
        if (index >= 0 && index < ParamUsages.Count)
            return ParamUsages[index];
        return StreamUsage.Navigation;
    }
}
