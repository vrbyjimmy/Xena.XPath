// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Numerics;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Serialize;

/// <summary>
/// Builds SerializationParams from the two forms <c>fn:serialize</c>
/// accepts (F&amp;O 3.1 section 14.7.3): an option map, or an
/// <c>output:serialization-parameters</c> element.
/// </summary>
public sealed class SerializationParamsReader
{
    private static readonly SeqType BooleanOpt = TypeImpl("xs:boolean?");
    private static readonly SeqType StringOpt = TypeImpl("xs:string?");
    private static readonly SeqType DecimalOpt = TypeImpl("xs:decimal?");
    private static readonly SeqType QnameStar = TypeImpl("xs:QName*");
    private static readonly SeqType AnyAtomicOpt = TypeImpl("xs:anyAtomicType?");
    private static readonly SeqType CharmapOpt = TypeImpl("map(xs:string, xs:string)?");

    private static readonly HashSet<string> ParamNames = ["allow-duplicate-names",
        "byte-order-mark",
        "cdata-section-elements",
        "doctype-public",
        "doctype-system",
        "encoding",
        "escape-uri-attributes",
        "html-version",
        "include-content-type",
        "indent",
        "item-separator",
        "json-node-output-method",
        "media-type",
        "method",
        "normalization-form",
        "omit-xml-declaration",
        "standalone",
        "suppress-indentation",
        "undeclare-prefixes",
        "use-character-maps",
        "version"];
    private static readonly HashSet<string> Methods = [SerializationParams.MethodXml,
        SerializationParams.MethodXhtml,
        SerializationParams.MethodHtml,
        SerializationParams.MethodText,
        SerializationParams.MethodJson,
        SerializationParams.MethodAdaptive];

    private static readonly SerializationParamsReader Instance = new SerializationParamsReader();

    private SerializationParamsReader()
    {}


    private static SeqType TypeImpl(string type)
    {
        return XPathParser.ParseSequenceType(type, new StaticContext());
    }

    /// <summary>
    /// Bring a normalization-form value into the form OutputCharset
    /// expects: the value is trimmed and compared case-insensitively; NFC, NFD,
    /// NFKC and NFKD come back in upper case, none and fully-normalized in lower
    /// case. fully-normalized is accepted here but rejected with SESU0011 when
    /// the output is written.
    /// </summary>
    private static string NormaliseNormalizationForm(string value, string errorCode)
    {
        var s = value.Trim();
        switch (s.ToUpperInvariant())
        {
            case "NFC":
            case "NFD":
            case "NFKC":
            case "NFKD":
                return s.ToUpperInvariant();
            case "NONE":
                return "none";
            case "FULLY-NORMALIZED":
                return "fully-normalized";
            default:
                throw XPathException.Of(errorCode, "Invalid normalization-form '" + value + "'");
        }
    }


    private static string CheckMethod(string method, string errorCode)
    {
        if (!Methods.Contains(method))
            throw XPathException.Of(errorCode, "Unsupported serialization method '" + method + "'");
        return method;
    }

    /// <summary>
    /// The json-node-output-method serializes a node, so it can not be json or adaptive (Serialization 3.1 section 9:
    /// a node of either would be written by the same method again, without end).
    /// </summary>
    internal static string CheckJsonNodeOutputMethod(string method)
    {
        if (method is "json" or "adaptive")
            throw XPathException.Of("SEPM0016", "The json-node-output-method can not be '" + method + "'");
        return method;
    }

    /// <summary>
    /// method and json-node-output-method have the type
    /// <c>union(xs:string, xs:QName)</c>.
    /// </summary>
    private static string? GetMethodValue(XdmSequence value, DynamicContext ctx)
    {
        var conv = SequenceTypeMatcher.Convert(value, AnyAtomicOpt, ctx, "XPTY0004");
        if (conv.IsEmpty)
            return null;
        var atomic = (XdmAtomic)conv[0];
        if (atomic.Type == AtomicType.QName)
        {
            var name = (XdmQName)atomic.Value;
            if (name.HasNamespace)
                throw XPathException.Of("SEPM0016", "Unsupported serialization method " + name.EQName);
            return CheckMethod(name.LocalName, "SEPM0016");
        }
        if (!atomic.IsStringLike)
            throw XPathException.Type("The serialization method must be a string or a QName");
        return CheckMethod(atomic.StringValue, "SEPM0016");
    }


    private static XdmAtomic? Single(XdmSequence value)
    {
        return value.IsEmpty ? null : (XdmAtomic)value[0];
    }

    /// <summary>
    /// Apply one entry of the map form. The value is converted with the function
    /// conversion rules to the type F&amp;O 3.1 section 14.7.3 gives the option:
    /// xs:boolean? for the boolean parameters and standalone, xs:QName* for
    /// cdata-section-elements and suppress-indentation, xs:decimal? for
    /// html-version, xs:string or xs:QName for method and
    /// json-node-output-method, map(xs:string, xs:string)? for
    /// use-character-maps and xs:string? for the rest. An empty value keeps the
    /// default, except that it sets standalone to omit. QName lists and the
    /// character map add to what the parameters hold.
    /// </summary>
    private static void ApplyMapParam(SerializationParams @params, string name, XdmSequence raw, DynamicContext ctx)
    {
        switch (name)
        {
            case "allow-duplicate-names":
            case "byte-order-mark":
            case "escape-uri-attributes":
            case "include-content-type":
            case "indent":
            case "omit-xml-declaration":
            case "undeclare-prefixes":
            case "standalone":
            {
                var @bool = Single(SequenceTypeMatcher.Convert(raw, BooleanOpt, ctx, "XPTY0004"));
                if (@bool == null)
                {
                    if ("standalone".Equals(name))
                        @params.SetStandalone(SerializationParams.StandaloneOmit);
                    return;
                }
                var b = @bool.BooleanValue;
                switch (name)
                {
                    case "allow-duplicate-names":
                        @params.SetAllowDuplicateNames(b);
                        break;
                    case "byte-order-mark":
                        @params.SetByteOrderMark(b);
                        break;
                    case "escape-uri-attributes":
                        @params.SetEscapeUriAttributes(b);
                        break;
                    case "include-content-type":
                        @params.SetIncludeContentType(b);
                        break;
                    case "indent":
                        @params.SetIndent(b);
                        break;
                    case "omit-xml-declaration":
                        @params.SetOmitXmlDeclaration(b);
                        break;
                    case "undeclare-prefixes":
                        @params.SetUndeclarePrefixes(b);
                        break;
                    default:
                        @params.SetStandalone(b ? SerializationParams.StandaloneYes : SerializationParams.StandaloneNo);
                        break;
                }
                return;
            }
            case "cdata-section-elements":
            case "suppress-indentation":
            {
                foreach (var item in SequenceTypeMatcher.Convert(raw, QnameStar, ctx, "XPTY0004"))
                {
                    var qName = (XdmQName)((XdmAtomic)item).Value;
                    if ("cdata-section-elements".Equals(name))
                        @params.AddCdataSectionElement(qName);
                    else
                        @params.AddSuppressIndentation(qName);
                }
                return;
            }
            case "html-version":
            {
                var dec = Single(SequenceTypeMatcher.Convert(raw, DecimalOpt, ctx, "XPTY0004"));
                if (dec != null)
                    @params.SetHtmlVersion(dec.Value is BigDecimal bd ? bd
                                                                                                                                                                      : new BigDecimal(dec.BigIntegerValue));
                return;
            }
            case "method":
            {
                var s = GetMethodValue(raw, ctx);
                if (s != null)
                    @params.SetMethod(s);
                return;
            }
            case "json-node-output-method":
            {
                var s = GetMethodValue(raw, ctx);
                if (s != null)
                    @params.SetJsonNodeOutputMethod(CheckJsonNodeOutputMethod(s));
                return;
            }
            case "use-character-maps":
            {
                var conv = SequenceTypeMatcher.Convert(raw, CharmapOpt, ctx, "XPTY0004");
                if (conv.IsEmpty)
                    return;
                foreach (var entry in ((XdmMap)conv[0]).Entries())
                {
                    var @char = entry.Key.StringValue;
                    if (Arith.CodePointCount(@char) != 1)
                        throw XPathException.Of("SEPM0016", "A character map key must be a single character: '" + @char + "'");
                    @params.AddCharacterMapping(Arith.CodePointAt(@char, 0), ((XdmAtomic)entry.Value[0]).StringValue);
                }
                return;
            }
            default:
            {
                var str = Single(SequenceTypeMatcher.Convert(raw, StringOpt, ctx, "XPTY0004"));
                if (str == null)
                    return;
                var s = str.StringValue;
                switch (name)
                {
                    case "doctype-public":
                        @params.SetDoctypePublic(s);
                        break;
                    case "doctype-system":
                        @params.SetDoctypeSystem(s);
                        break;
                    case "encoding":
                        @params.SetEncoding(s);
                        break;
                    case "item-separator":
                        @params.SetItemSeparator(s);
                        break;
                    case "media-type":
                        @params.SetMediaType(s);
                        break;
                    case "normalization-form":
                        @params.SetNormalizationForm(NormaliseNormalizationForm(s, "SEPM0016"));
                        break;
                    case "version":
                        @params.SetVersion(s);
                        break;
                    default:
                        break;
                }
                break;
            }
        }
    }

    /// <summary>
    /// Read the map form. Entries whose key is not the name of a standard
    /// parameter (including keys of type xs:QName) are ignored.
    /// </summary>
    public static SerializationParams FromMap(XdmMap map, DynamicContext ctx)
    {
        var ret = new SerializationParams();
        foreach (var name in new string[] { "method", "allow-duplicate-names", "byte-order-mark", "cdata-section-elements", "doctype-public", "doctype-system", "encoding", "escape-uri-attributes", "html-version", "include-content-type", "indent", "item-separator", "json-node-output-method", "media-type", "normalization-form", "omit-xml-declaration", "standalone", "suppress-indentation", "undeclare-prefixes", "use-character-maps", "version" })
        {
            var value = map.Get(XdmAtomic.String(name));
            if (value != null)
                ApplyMapParam(ret, name, value, ctx);
        }
        return ret;
    }

    /// <summary>
    /// Parse a boolean of the element form after trimming: yes, true and 1 are
    /// <c>true</c>, no, false and 0 are <c>false</c>.
    /// </summary>
    private static bool ParseBoolean(string value, string name)
    {
        switch (value.Trim())
        {
            case "yes":
            case "true":
            case "1":
                return true;
            case "no":
            case "false":
            case "0":
                return false;
            default:
                throw XPathException.Of("SEPM0017", "Invalid boolean value '" + value + "' for parameter '" + name + "'");
        }
    }

    /// <summary>
    /// Resolve a QName of the element form: an EQName
    /// <c>Q{uri}local</c> is taken as it is (the local part is not
    /// checked), a prefixed name is resolved against the in-scope namespaces of
    /// the context element, and an unprefixed name is in the default namespace
    /// of the context element if requested, otherwise in no namespace.
    /// </summary>
    private static XdmQName ResolveQName(string lexical, IXdmNode context, bool useDefaultNamespace)
    {
        var prefix = "";
        var local = lexical;
        if (lexical.StartsWith("Q{", StringComparison.Ordinal))
        {
            var end = lexical.IndexOf('}');
            if (end < 0)
                throw XPathException.Of("SEPM0017", "Invalid EQName '" + lexical + "'");
            return new XdmQName(lexical[2..end], lexical[(end + 1)..]);
        }
        var colon = lexical.IndexOf(':');
        if (colon >= 0)
        {
            prefix = lexical[0..colon];
            local = lexical[(colon + 1)..];
        }
        if (local.Length == 0 || local.IndexOf(':') >= 0)
            throw XPathException.Of("SEPM0017", "Invalid QName '" + lexical + "'");
        if (prefix.Length == 0)
        {
            var defaultUri = useDefaultNamespace ? context.LookupNamespaceUri("") : null;
            return defaultUri == null ? new XdmQName(local) : new XdmQName(defaultUri, local);
        }
        var uri = context.LookupNamespaceUri(prefix);
        if (uri == null)
            throw XPathException.Of("SEPM0017", "Unbound prefix '" + prefix + "' in '" + lexical + "'");
        return new XdmQName(uri, local, prefix);
    }

    /// <summary>
    /// Read an <c>output:use-character-maps</c> element: its
    /// <c>output:character-map</c> children each map the code point of
    /// their <c>character</c> attribute to their <c>map-string</c>
    /// attribute. Whitespace text, comments, processing instructions and
    /// attributes in a namespace are ignored.
    /// </summary>
    private static void ReadCharacterMaps(SerializationParams @params, IXdmNode element)
    {
        if (element.AttributeCount > 0)
            throw XPathException.Of("SEPM0017", "use-character-maps must not have attributes");
        var seen = new HashSet<int>();
        foreach (var child in element.GetAllChildren())
        {
            if (child.Kind == XdmNodeKind.Text)
            {
                if (child.Value!.Trim().Length != 0)
                    throw XPathException.Of("SEPM0017", "Text is not allowed in use-character-maps");
                continue;
            }
            if (child.Kind != XdmNodeKind.Element)
                continue;
            if (!child.Name!.IsSameName(SerializationParams.NsOutput, "character-map"))
                throw XPathException.Of("SEPM0017", "Unexpected element " + child.Name + " in use-character-maps");
            string? @char = null;
            string? mapString = null;
            foreach (var attr in child.GetAllAttributes())
            {
                var attrName = attr.Name;
                if (attrName!.IsSameName("", "character"))
                    @char = attr.Value!;
                else
                    if (attrName.IsSameName("", "map-string"))
                        mapString = attr.Value!;
                    else
                        if (!attrName.HasNamespace)
                            throw XPathException.Of("SEPM0017", "Unexpected attribute " + attrName + " on character-map");
            }
            if (@char == null || mapString == null)
                throw XPathException.Of("SEPM0017", "character-map needs the attributes character and map-string");
            if (Arith.CodePointCount(@char) != 1)
                throw XPathException.Of("SEPM0017", "character-map/@character must be a single character");
            var cp = Arith.CodePointAt(@char, 0);
            if (!seen.Add(cp))
                throw XPathException.Of("SEPM0018", "Character '" + @char + "' is mapped more than once");
            @params.AddCharacterMapping(cp, mapString);
        }
    }

    /// <summary>
    /// Apply one parameter element of the element form. The value is trimmed,
    /// except for item-separator. Booleans are parsed by
    /// String), standalone also accepts omit,
    /// QName lists are split at whitespace and resolved against the element,
    /// and method and json-node-output-method are resolved as QNames. QName
    /// lists add to what the parameters hold.
    /// </summary>
    private static void ApplyElementParam(SerializationParams @params, string name, string rawValue, IXdmNode element)
    {
        var value = "item-separator".Equals(name) ? rawValue : rawValue.Trim();
        switch (name)
        {
            case "allow-duplicate-names":
                @params.SetAllowDuplicateNames(ParseBoolean(value, name));
                break;
            case "byte-order-mark":
                @params.SetByteOrderMark(ParseBoolean(value, name));
                break;
            case "escape-uri-attributes":
                @params.SetEscapeUriAttributes(ParseBoolean(value, name));
                break;
            case "include-content-type":
                @params.SetIncludeContentType(ParseBoolean(value, name));
                break;
            case "indent":
                @params.SetIndent(ParseBoolean(value, name));
                break;
            case "omit-xml-declaration":
                @params.SetOmitXmlDeclaration(ParseBoolean(value, name));
                break;
            case "undeclare-prefixes":
                @params.SetUndeclarePrefixes(ParseBoolean(value, name));
                break;
            case "standalone":
                if ("omit".Equals(value))
                    @params.SetStandalone(SerializationParams.StandaloneOmit);
                else
                    @params.SetStandalone(ParseBoolean(value, name) ? SerializationParams.StandaloneYes
                                                                                                                              : SerializationParams.StandaloneNo);
                break;
            case "cdata-section-elements":
            case "suppress-indentation":
                foreach (var token in value.Split([' ', '\t', '\n', '\v', '\f', '\r'], StringSplitOptions.RemoveEmptyEntries))
                    if (token.Length != 0)
                    {
                        var qName = ResolveQName(token, element, true);
                        if ("cdata-section-elements".Equals(name))
                            @params.AddCdataSectionElement(qName);
                        else
                            @params.AddSuppressIndentation(qName);
                    }
                break;
            case "html-version":
                try
                {
                    @params.SetHtmlVersion(BigDecimal.Parse(value));
                }
                catch (FormatException)
                {
                    throw XPathException.Of("SEPM0017", "Invalid html-version '" + value + "'");
                }
                break;
            case "method":
            case "json-node-output-method":
            {
                var qName = ResolveQName(value, element, false);
                if (qName.HasNamespace)
                    throw XPathException.Of("SEPM0016", "Unsupported serialization method " + qName.EQName);
                var method = CheckMethod(qName.LocalName, "SEPM0017");
                if ("method".Equals(name))
                    @params.SetMethod(method);
                else
                    @params.SetJsonNodeOutputMethod(CheckJsonNodeOutputMethod(method));
                break;
            }
            case "doctype-public":
                @params.SetDoctypePublic(value);
                break;
            case "doctype-system":
                @params.SetDoctypeSystem(value);
                break;
            case "encoding":
                @params.SetEncoding(value);
                break;
            case "item-separator":
                @params.SetItemSeparator(value);
                break;
            case "media-type":
                @params.SetMediaType(value);
                break;
            case "normalization-form":
                @params.SetNormalizationForm(NormaliseNormalizationForm(value, "SEPM0017"));
                break;
            case "version":
                @params.SetVersion(value);
                break;
            default:
                throw new InvalidOperationException(name);
        }
    }

    /// <summary>Check if an item is a serialisation parameters element.</summary>
    public static bool IsParamsElement(IXdmItem item)
    {
        return item is IXdmNode node &&
            node.Kind == XdmNodeKind.Element &&
            node.Name!.IsSameName(SerializationParams.NsOutput, "serialization-parameters");
    }

    /// <summary>
    /// Read the element form: an <c>output:serialization-parameters</c>
    /// element that must be valid against the schema for serialization
    /// parameters.
    /// </summary>
    public static SerializationParams FromElement(IXdmNode element)
    {
        var ret = new SerializationParams();
        foreach (var attr in element.GetAllAttributes())
            if (!attr.Name!.HasNamespace)
                throw XPathException.Of("SEPM0017", "Unexpected attribute " + attr.Name + " on serialization-parameters");
        var seen = new HashSet<XdmQName>();
        foreach (var child in element.GetAllChildren())
        {
            if (child.Kind == XdmNodeKind.Text)
            {
                if (child.Value!.Trim().Length != 0)
                    throw XPathException.Of("SEPM0017", "Text is not allowed in serialization-parameters");
                continue;
            }
            if (child.Kind != XdmNodeKind.Element)
                continue;
            var name = child.Name;
            if (!seen.Add(new XdmQName(name!.NamespaceUri, name.LocalName)))
                throw XPathException.Of("SEPM0019", "Serialization parameter " + name + " is given more than once");
            if (!name.HasNamespace)
                throw XPathException.Of("SEPM0017", "Serialization parameter " + name + " is in no namespace");
            if (!SerializationParams.NsOutput.Equals(name.NamespaceUri))
            {
                // An implementation-defined parameter that is not supported
                continue;
            }
            var local = name.LocalName;
            if (!ParamNames.Contains(local))
                throw XPathException.Of("SEPM0017", "Unknown serialization parameter '" + local + "'");
            if ("use-character-maps".Equals(local))
            {
                ReadCharacterMaps(ret, child);
                continue;
            }
            string? value = null;
            foreach (var attr in child.GetAllAttributes())
            {
                if (attr.Name!.IsSameName("", "value"))
                    value = attr.Value!;
                else
                    if (!attr.Name.HasNamespace)
                        throw XPathException.Of("SEPM0017", "Unexpected attribute " + attr.Name + " on " + local);
            }
            foreach (var grandChild in child.GetAllChildren())
                if (grandChild.Kind == XdmNodeKind.Element ||
                    (grandChild.Kind == XdmNodeKind.Text && grandChild.Value!.Trim().Length != 0))
                    throw XPathException.Of("SEPM0017", "Serialization parameter " + local + " must be empty");
            if (value == null)
                throw XPathException.Of("SEPM0017", "Serialization parameter " + local + " has no value attribute");
            ApplyElementParam(ret, local, value, child);
        }
        return ret;
    }
}
