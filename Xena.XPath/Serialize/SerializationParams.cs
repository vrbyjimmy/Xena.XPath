// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath.Numerics;
using Xena.XPath.Xdm;

namespace Xena.XPath.Serialize;

/// <summary>
/// The serialization parameters of Serialization 3.1 section 3. The defaults
/// are those of <c>fn:serialize</c> (F&amp;O 3.1 section 14.7.3), e.g.
/// <c>omit-xml-declaration</c> is <c>true</c>. Instances are
/// mutable; the setters return this for chaining.
/// </summary>
public sealed class SerializationParams
{
    /// <summary>The namespace of the serialization parameter elements.</summary>
    public const string NsOutput = "http://www.w3.org/2010/xslt-xquery-serialization";

    /// <summary>The <c>xml</c> output method.</summary>
    public const string MethodXml = "xml";
    /// <summary>The <c>xhtml</c> output method.</summary>
    public const string MethodXhtml = "xhtml";
    /// <summary>The <c>html</c> output method.</summary>
    public const string MethodHtml = "html";
    /// <summary>The <c>text</c> output method.</summary>
    public const string MethodText = "text";
    /// <summary>The <c>json</c> output method.</summary>
    public const string MethodJson = "json";
    /// <summary>The <c>adaptive</c> output method.</summary>
    public const string MethodAdaptive = "adaptive";

    /// <summary>The <c>standalone</c> value <c>yes</c>.</summary>
    public const string StandaloneYes = "yes";
    /// <summary>The <c>standalone</c> value <c>no</c>.</summary>
    public const string StandaloneNo = "no";
    /// <summary>The <c>standalone</c> value <c>omit</c> (no standalone declaration is written).</summary>
    public const string StandaloneOmit = "omit";

    private string method = MethodXml;
    private bool allowDuplicateNames = false;
    private bool byteOrderMark = false;
    private readonly HashSet<XdmQName> cdataSectionElements = new();
    private string? doctypePublic;
    private string? doctypeSystem;
    private string encoding = "UTF-8";
    private bool escapeUriAttributes = true;
    private BigDecimal? htmlVersion;
    private bool includeContentType = true;
    private bool indent = false;
    private string? itemSeparator;
    private string jsonNodeOutputMethod = MethodXml;
    private string? mediaType;
    private string normalizationForm = "none";
    private bool omitXmlDeclaration = true;
    private string standalone = StandaloneOmit;
    private readonly HashSet<XdmQName> suppressIndentation = new();
    private bool undeclarePrefixes = false;
    private Dictionary<int, string> characterMap = new();
    private string? version;

    /// <summary>Create serialisation parameters with the defaults of <c>fn:serialize</c>.</summary>
    public SerializationParams()
    {}

    /// <summary>Copy constructor.</summary>
    public SerializationParams(SerializationParams other)
    {
        ArgumentNullException.ThrowIfNull(other);
        this.method = other.method;
        this.allowDuplicateNames = other.allowDuplicateNames;
        this.byteOrderMark = other.byteOrderMark;
        this.cdataSectionElements.UnionWith(other.cdataSectionElements);
        this.doctypePublic = other.doctypePublic;
        this.doctypeSystem = other.doctypeSystem;
        this.encoding = other.encoding;
        this.escapeUriAttributes = other.escapeUriAttributes;
        this.htmlVersion = other.htmlVersion;
        this.includeContentType = other.includeContentType;
        this.indent = other.indent;
        this.itemSeparator = other.itemSeparator;
        this.jsonNodeOutputMethod = other.jsonNodeOutputMethod;
        this.mediaType = other.mediaType;
        this.normalizationForm = other.normalizationForm;
        this.omitXmlDeclaration = other.omitXmlDeclaration;
        this.standalone = other.standalone;
        this.suppressIndentation.UnionWith(other.suppressIndentation);
        this.undeclarePrefixes = other.undeclarePrefixes;
        foreach (var entry in other.characterMap)
            this.characterMap[entry.Key] = entry.Value;
        this.version = other.version;
    }

    /// <summary>Get the output method.</summary>
    public string Method => this.method;

    /// <summary>Set the output method.</summary>
    public SerializationParams SetMethod(string method)
    {
        ArgumentException.ThrowIfNullOrEmpty(method);
        this.method = method;
        return this;
    }

    /// <summary>Get the allow-duplicate-names parameter.</summary>
    public bool IsAllowDuplicateNames => this.allowDuplicateNames;

    /// <summary>Set the allow-duplicate-names parameter.</summary>
    public SerializationParams SetAllowDuplicateNames(bool b)
    {
        this.allowDuplicateNames = b;
        return this;
    }

    /// <summary>Get the byte-order-mark parameter.</summary>
    public bool IsByteOrderMark => this.byteOrderMark;

    /// <summary>Set the byte-order-mark parameter.</summary>
    public SerializationParams SetByteOrderMark(bool b)
    {
        this.byteOrderMark = b;
        return this;
    }

    /// <summary>Get the cdata-section-elements parameter.</summary>
    public HashSet<XdmQName> AllCdataSectionElements => new(this.cdataSectionElements);

    /// <summary>Check if an element name is one of the cdata-section-elements.</summary>
    public bool IsCdataSectionElement(XdmQName name)
    {
        return this.cdataSectionElements.Contains(name);
    }

    /// <summary>Add an element name to the cdata-section-elements.</summary>
    public SerializationParams AddCdataSectionElement(XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        this.cdataSectionElements.Add(name);
        return this;
    }

    /// <summary>Get the doctype-public parameter.</summary>
    public string? DoctypePublic => this.doctypePublic;

    /// <summary>Set the doctype-public parameter.</summary>
    public SerializationParams SetDoctypePublic(string? s)
    {
        this.doctypePublic = s;
        return this;
    }

    /// <summary>Get the doctype-system parameter.</summary>
    public string? DoctypeSystem => this.doctypeSystem;

    /// <summary>Set the doctype-system parameter.</summary>
    public SerializationParams SetDoctypeSystem(string? s)
    {
        this.doctypeSystem = s!;
        return this;
    }

    /// <summary>Get the encoding parameter.</summary>
    public string Encoding => this.encoding;

    /// <summary>Set the encoding parameter.</summary>
    public SerializationParams SetEncoding(string s)
    {
        ArgumentNullException.ThrowIfNull(s);
        this.encoding = s;
        return this;
    }

    /// <summary>Get the escape-uri-attributes parameter.</summary>
    public bool IsEscapeUriAttributes => this.escapeUriAttributes;

    /// <summary>Set the escape-uri-attributes parameter.</summary>
    public SerializationParams SetEscapeUriAttributes(bool b)
    {
        this.escapeUriAttributes = b;
        return this;
    }

    /// <summary>Get the html-version parameter.</summary>
    public BigDecimal? HtmlVersion => this.htmlVersion;

    /// <summary>Set the html-version parameter.</summary>
    public SerializationParams SetHtmlVersion(BigDecimal? a)
    {
        this.htmlVersion = a;
        return this;
    }

    /// <summary>Get the include-content-type parameter.</summary>
    public bool IsIncludeContentType => this.includeContentType;

    /// <summary>Set the include-content-type parameter.</summary>
    public SerializationParams SetIncludeContentType(bool b)
    {
        this.includeContentType = b;
        return this;
    }

    /// <summary>Get the indent parameter.</summary>
    public bool IsIndent => this.indent;

    /// <summary>Set the indent parameter.</summary>
    public SerializationParams SetIndent(bool b)
    {
        this.indent = b;
        return this;
    }

    /// <summary>Get the item-separator parameter.</summary>
    public string? ItemSeparator => this.itemSeparator;

    /// <summary>Set the item-separator parameter.</summary>
    public SerializationParams SetItemSeparator(string? s)
    {
        this.itemSeparator = s;
        return this;
    }

    /// <summary>Get the json-node-output-method parameter.</summary>
    public string JsonNodeOutputMethod => this.jsonNodeOutputMethod;

    /// <summary>Set the json-node-output-method parameter.</summary>
    public SerializationParams SetJsonNodeOutputMethod(string s)
    {
        ArgumentException.ThrowIfNullOrEmpty(s);
        this.jsonNodeOutputMethod = s;
        return this;
    }

    /// <summary>Get the media-type parameter.</summary>
    public string? MediaType => this.mediaType;

    /// <summary>Set the media-type parameter.</summary>
    public SerializationParams SetMediaType(string? s)
    {
        this.mediaType = s;
        return this;
    }

    /// <summary>Get the normalization-form parameter.</summary>
    public string NormalizationForm => this.normalizationForm;

    /// <summary>Set the normalization-form parameter.</summary>
    public SerializationParams SetNormalizationForm(string s)
    {
        ArgumentNullException.ThrowIfNull(s);
        this.normalizationForm = s;
        return this;
    }

    /// <summary>Get the omit-xml-declaration parameter.</summary>
    public bool IsOmitXmlDeclaration => this.omitXmlDeclaration;

    /// <summary>Set the omit-xml-declaration parameter.</summary>
    public SerializationParams SetOmitXmlDeclaration(bool b)
    {
        this.omitXmlDeclaration = b;
        return this;
    }

    /// <summary>Get the standalone parameter.</summary>
    public string Standalone => this.standalone;

    /// <summary>Set the standalone parameter.</summary>
    public SerializationParams SetStandalone(string s)
    {
        ArgumentNullException.ThrowIfNull(s);
        this.standalone = s;
        return this;
    }

    /// <summary>Get the suppress-indentation parameter.</summary>
    public HashSet<XdmQName> AllSuppressIndentation => new(this.suppressIndentation);

    /// <summary>Check if an element name is one of the suppress-indentation elements.</summary>
    public bool IsSuppressIndentation(XdmQName name)
    {
        return this.suppressIndentation.Contains(name);
    }

    /// <summary>Add an element name to the suppress-indentation elements.</summary>
    public SerializationParams AddSuppressIndentation(XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        this.suppressIndentation.Add(name);
        return this;
    }

    /// <summary>Get the undeclare-prefixes parameter.</summary>
    public bool IsUndeclarePrefixes => this.undeclarePrefixes;

    /// <summary>Set the undeclare-prefixes parameter.</summary>
    public SerializationParams SetUndeclarePrefixes(bool b)
    {
        this.undeclarePrefixes = b;
        return this;
    }

    /// <summary>Get a copy of the character map.</summary>
    public Dictionary<int, string> CharacterMap => new(this.characterMap);

    /// <summary>Check if a character map is present.</summary>
    public bool HasCharacterMap => this.characterMap.Count != 0;

    /// <summary>Get the replacement of a code point from the character map.</summary>
    public string? GetCharacterMapping(int codePoint)
    {
        return this.characterMap.GetValueOrDefault((codePoint));
    }

    /// <summary>Replace the whole character map.</summary>
    public SerializationParams SetCharacterMap(Dictionary<int, string> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        this.characterMap.Clear();
        foreach (var entry in map)
            this.characterMap[entry.Key] = entry.Value;
        return this;
    }

    /// <summary>Add or replace one character mapping.</summary>
    public SerializationParams AddCharacterMapping(int codePoint, string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        this.characterMap[(codePoint)] = replacement;
        return this;
    }

    /// <summary>Get the version parameter.</summary>
    public string? Version => this.version;

    /// <summary>Set the version parameter.</summary>
    public SerializationParams SetVersion(string? s)
    {
        this.version = s;
        return this;
    }

    /// <summary>Check if the XML version to write is 1.1.</summary>
    public bool IsXml11 => "1.1".Equals(this.version);
}
