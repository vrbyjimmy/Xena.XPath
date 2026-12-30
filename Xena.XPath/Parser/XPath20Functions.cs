// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Fn;
using Xena.XPath.Xdm;

namespace Xena.XPath.Parser;

/// <summary>
/// The function library of XPath 2.0, for the XPath 2.0 language check of the parser: the functions
/// of XQuery 1.0 and XPath 2.0 Functions and Operators (Second Edition) in the <c>fn</c>
/// namespace, and the functions XSLT 2.0 adds to it, by name and arity. The <c>math</c>,
/// <c>map</c> and <c>array</c> namespaces did not exist in XPath 2.0; functions of any
/// other namespace (constructors, extension and stylesheet functions) are not checked.
/// </summary>
sealed class XPath20Functions
{
    // Local name to the arities; fn:concat is variadic (2 or more)
    private static readonly Dictionary<string, HashSet<int>> FnArities = new([E("node-name", 1), E("nilled", 1), E("string", 0, 1), E("data", 1), E("base-uri", 0, 1), E("document-uri", 1), E("error", 0, 1, 2, 3), E("trace", 2), E("abs", 1), E("ceiling", 1), E("floor", 1), E("round", 1), E("round-half-to-even", 1, 2), E("codepoints-to-string", 1), E("string-to-codepoints", 1), E("compare", 2, 3), E("codepoint-equal", 2), E("string-join", 2), E("substring", 2, 3), E("string-length", 0, 1), E("normalize-space", 0, 1), E("normalize-unicode", 1, 2), E("upper-case", 1), E("lower-case", 1), E("translate", 3), E("encode-for-uri", 1), E("iri-to-uri", 1), E("escape-html-uri", 1), E("contains", 2, 3), E("starts-with", 2, 3), E("ends-with", 2, 3), E("substring-before", 2, 3), E("substring-after", 2, 3), E("matches", 2, 3), E("replace", 3, 4), E("tokenize", 2, 3), E("resolve-uri", 1, 2), E("true", 0), E("false", 0), E("not", 1), E("boolean", 1), E("years-from-duration", 1), E("months-from-duration", 1), E("days-from-duration", 1), E("hours-from-duration", 1), E("minutes-from-duration", 1), E("seconds-from-duration", 1), E("year-from-dateTime", 1), E("month-from-dateTime", 1), E("day-from-dateTime", 1), E("hours-from-dateTime", 1), E("minutes-from-dateTime", 1), E("seconds-from-dateTime", 1), E("timezone-from-dateTime", 1), E("year-from-date", 1), E("month-from-date", 1), E("day-from-date", 1), E("timezone-from-date", 1), E("hours-from-time", 1), E("minutes-from-time", 1), E("seconds-from-time", 1), E("timezone-from-time", 1), E("adjust-dateTime-to-timezone", 1, 2), E("adjust-date-to-timezone", 1, 2), E("adjust-time-to-timezone", 1, 2), E("dateTime", 2), E("resolve-QName", 2), E("QName", 2), E("prefix-from-QName", 1), E("local-name-from-QName", 1), E("namespace-uri-from-QName", 1), E("namespace-uri-for-prefix", 2), E("in-scope-prefixes", 1), E("name", 0, 1), E("local-name", 0, 1), E("namespace-uri", 0, 1), E("number", 0, 1), E("lang", 1, 2), E("root", 0, 1), E("index-of", 2, 3), E("remove", 2), E("insert-before", 3), E("reverse", 1), E("subsequence", 2, 3), E("unordered", 1), E("distinct-values", 1, 2), E("empty", 1), E("exists", 1), E("zero-or-one", 1), E("one-or-more", 1), E("exactly-one", 1), E("deep-equal", 2, 3), E("count", 1), E("avg", 1), E("max", 1, 2), E("min", 1, 2), E("sum", 1, 2), E("id", 1, 2), E("idref", 1, 2), E("element-with-id", 1, 2), E("doc", 1), E("doc-available", 1), E("collection", 0, 1), E("position", 0), E("last", 0), E("current-dateTime", 0), E("current-date", 0), E("current-time", 0), E("implicit-timezone", 0), E("default-collation", 0), E("static-base-uri", 0),
                                                                                                                                                              // XSLT 2.0 section 16 and 18
                                                                                                                                                              E("current", 0), E("document", 1, 2), E("key", 2, 3), E("format-number", 2, 3), E("format-dateTime", 2, 5), E("format-date", 2, 5), E("format-time", 2, 5), E("unparsed-text", 1, 2), E("unparsed-text-available", 1, 2), E("system-property", 1), E("element-available", 1), E("function-available", 1, 2), E("type-available", 1), E("generate-id", 0, 1), E("current-group", 0), E("current-grouping-key", 0), E("regex-group", 1), E("unparsed-entity-uri", 1), E("unparsed-entity-public-id", 1)], StringComparer.Ordinal);

    private static readonly XPath20Functions Instance = new XPath20Functions();

    private XPath20Functions()
    { }

    private static KeyValuePair<string, HashSet<int>> E(string localName, params int[] arities)
    {
        var boxed = new int[arities.Length];
        for (var i = 0; i < arities.Length; ++i)
            boxed[i] = (arities[i]);
        return new KeyValuePair<string, HashSet<int>>(localName, [.. boxed]);
    }

    internal static bool IsAllowed(XdmQName name, int arity)
    {
        var namespaceUri = name.NamespaceUri;
        if (XdmConstants.NsFn.Equals(namespaceUri))
        {
            var localName = name.LocalName;
            // fn:concat is variadic
            if (localName.Equals("concat"))
                return arity >= 2;
            var arities = FnArities.GetValueOrDefault(localName);
            return arities != null && arities.Contains((arity));
        }
        return !FunctionLibrary.NsMath.Equals(namespaceUri) &&
            !FunctionLibrary.NsMap.Equals(namespaceUri) &&
            !FunctionLibrary.NsArray.Equals(namespaceUri);
    }
}
