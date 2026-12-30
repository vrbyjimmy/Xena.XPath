// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ops;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Collation;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Context;

/// <summary>
/// The static context of an expression: in-scope namespaces, default
/// namespaces, base URI, function library and language version switches. Fill it
/// before compiling; treat it as read-only afterwards.
/// </summary>
public sealed class StaticContext
{
    /// <summary>The XML version used unless set otherwise.</summary>
    public static readonly XmlVersion DefaultXmlVersion = XmlVersion.V10;
    /// <summary>The XSD version used unless set otherwise.</summary>
    public static readonly XsdVersion DefaultXsdVersion = XsdVersion.V10;

    /// <summary>
    /// The fields of a static context that evaluation can read (everything except the declared
    /// variables, which only the compilation reads), compared by value; function library, decimal
    /// formats and schema set by identity.
    /// </summary>
    private sealed record RunTimeKey(Dictionary<string, string> Namespaces, string DefaultElementNamespace, string InScopeDefaultNamespace, string DefaultFunctionNamespace, string BaseUri, FunctionLibrary Functions, bool Xpath10Compatibility, string UnknownFunctionErrorCode, bool StaticTyping, ItemType ContextItemStaticType, string DefaultCollation, FormatDecimalFormat DefaultDecimalFormat, Dictionary<XdmQName, FormatDecimalFormat> DecimalFormats, XmlVersion XmlVersion, XsdVersion XsdVersion, bool XsdVersionSet, IXdmSchemaSet SchemaSet)
    {
        // The maps compare by content, as Java's Map.equals of the record of phoxtrot
        public bool Equals(RunTimeKey? other) =>
            other != null &&
            SameEntries(this.Namespaces, other.Namespaces) &&
            this.DefaultElementNamespace == other.DefaultElementNamespace &&
            this.InScopeDefaultNamespace == other.InScopeDefaultNamespace &&
            this.DefaultFunctionNamespace == other.DefaultFunctionNamespace &&
            this.BaseUri == other.BaseUri &&
            this.Functions == other.Functions &&
            this.Xpath10Compatibility == other.Xpath10Compatibility &&
            this.UnknownFunctionErrorCode == other.UnknownFunctionErrorCode &&
            this.StaticTyping == other.StaticTyping &&
            Equals(this.ContextItemStaticType, other.ContextItemStaticType) &&
            this.DefaultCollation == other.DefaultCollation &&
            this.DefaultDecimalFormat == other.DefaultDecimalFormat &&
            SameEntries(this.DecimalFormats, other.DecimalFormats) &&
            this.XmlVersion == other.XmlVersion &&
            this.XsdVersion == other.XsdVersion &&
            this.XsdVersionSet == other.XsdVersionSet &&
            this.SchemaSet == other.SchemaSet;

        public override int GetHashCode()
        {
            // The entries are summed, so that their order does not count
            var namespaces = 0;
            foreach (var entry in this.Namespaces)
                namespaces += entry.Key.GetHashCode(StringComparison.Ordinal) ^ entry.Value.GetHashCode(StringComparison.Ordinal);
            var hash = new HashCode();
            hash.Add(namespaces);
            hash.Add(this.DefaultElementNamespace);
            hash.Add(this.DefaultFunctionNamespace);
            hash.Add(this.BaseUri);
            hash.Add(this.DefaultCollation);
            hash.Add(this.DecimalFormats.Count);
            return hash.ToHashCode();
        }

        private static bool SameEntries<TKey, TValue>(Dictionary<TKey, TValue> left, Dictionary<TKey, TValue> right)
            where TKey : notnull =>
            left.Count == right.Count && left.All(entry => right.TryGetValue(entry.Key, out var value) && Equals(entry.Value, value));
    }

    private Dictionary<string, string> namespaces = new();
    private string defaultElementNamespace = "";
    private string inScopeDefaultNamespace = "";
    private string defaultFunctionNamespace = XdmConstants.NsFn;
    private string? baseUri;
    private FunctionLibrary functions = FunctionLibrary.Default;
    private bool xPath10Compatibility = false;
    private string? unknownFunctionErrorCode;
    private bool staticTyping = false;
    // The XPath 2.0 language check: parse time only, no run-time field
    private XPathLanguageWarningListener? xPath20WarningListener;
    private bool xPath20Strict = false;
    private ItemType? contextItemStaticType;
    // The declared types of variables declared with a type; null for none
    private Dictionary<XdmQName, SeqType>? variableTypes;
    private string defaultCollation = CollationRegistry.CodepointUri;
    private FormatDecimalFormat defaultDecimalFormat = FormatDecimalFormat.Default;
    private Dictionary<XdmQName, FormatDecimalFormat> decimalFormats = new();
    private readonly HashSet<XdmQName> declaredVariables = new();
    // The declared variables bound by slot (declareFrameVariable); null for none
    private Dictionary<XdmQName, VariableSlot>? frameVariables;
    // Further declared variables in a set shared with other static contexts
    // (declareSharedVariables), never changed while in use; null for none
    private HashSet<XdmQName>? sharedVariables;
    // The name of m_aSharedVariables that is not declared; null for none
    private XdmQName? sharedVariableExcluded;
    private XmlVersion xmlVersion = DefaultXmlVersion;
    private XsdVersion xsdVersion = DefaultXsdVersion;
    private bool xsdVersionSet = false;
    private IXdmSchemaSet? schemaSet;
    // The default collation as resolved by getResolvedDefaultCollation; null until the first successful resolution
    private volatile ICollation? resolvedDefaultCollation;
    // The shared key of all static contexts with the same run-time fields (internRunTimeIdentity); null
    // if not interned or changed since
    private object? runTimeIdentity;

    /// <summary>
    /// Create a static context with the prefixes <c>xml</c>,
    /// <c>xs</c>, <c>xsi</c>, <c>fn</c>, <c>math</c>,
    /// <c>map</c>, <c>array</c> and <c>err</c> predeclared, no
    /// default element namespace, <c>fn</c> as default function namespace,
    /// the default function library and the codepoint collation.
    /// </summary>
    public StaticContext()
    {
        this.namespaces["xml"] = XdmConstants.NsXml;
        this.namespaces["xs"] = XdmConstants.NsXs;
        this.namespaces["xsi"] = XdmConstants.NsXsi;
        this.namespaces["fn"] = XdmConstants.NsFn;
        this.namespaces["math"] = "http://www.w3.org/2005/xpath-functions/math";
        this.namespaces["map"] = "http://www.w3.org/2005/xpath-functions/map";
        this.namespaces["array"] = "http://www.w3.org/2005/xpath-functions/array";
        this.namespaces["err"] = "http://www.w3.org/2005/xqt-errors";
    }

    /// <summary>Declare or replace a prefix.</summary>
    public StaticContext DeclareNamespace(string prefix, string namespaceUri)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        ArgumentNullException.ThrowIfNull(namespaceUri);
        this.namespaces[prefix] = namespaceUri;
        return this;
    }

    /// <summary>
    /// Remove all prefix bindings except <c>xml</c>, including the
    /// predeclared ones (XSLT knows only the namespaces in scope in the
    /// stylesheet).
    /// </summary>
    public StaticContext RemoveAllNamespacesExceptXml()
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        foreach (var prefix in this.namespaces.Keys.Where(p => p != "xml").ToList())
            this.namespaces.Remove(prefix);
        return this;
    }

    /// <summary>Look up the namespace URI bound to a prefix.</summary>
    public string? GetNamespaceUri(string prefix)
    {
        return this.namespaces.GetValueOrDefault(prefix);
    }

    /// <summary>
    /// Resolve a name given as a string against the namespaces of this static context, as a variable name written in an
    /// expression is resolved. Three forms are accepted, without leading or trailing whitespace:
    /// <ul>
    /// <li><c>local</c>: an NCName. It is in no namespace: like a variable name, an unprefixed name takes neither
    /// the default element namespace (<c>DefaultElementNamespace</c>) nor the default function namespace.</li>
    /// <li><c>prefix:local</c>: two NCNames. The prefix is looked up with <c>GetNamespaceUri</c> (the
    /// predeclared prefixes such as <c>xml</c> included) and kept in the result.</li>
    /// <li><c>Q{uri}local</c>: an EQName. The URI is taken as the lexer reads a braced URI literal (whitespace
    /// collapsed, no <c>{</c> inside, empty for no namespace); the local part is an NCName.</li>
    /// </ul>
    /// The lexical form is checked before the prefix is looked up.
    /// </summary>
    public XdmQName ResolveQName(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        if (lexical.StartsWith("Q{", StringComparison.Ordinal))
        {
            var end = lexical.IndexOf('}');
            if (end < 0)
                throw XPathException.Of("FOCA0002", "The name '" + lexical + "' has no closing brace");
            var braceUri = lexical[2..end];
            if (braceUri.IndexOf('{') >= 0)
                throw XPathException.Of("FOCA0002", "The URI of the name '" + lexical + "' contains '{'");
            var braceLocal = lexical[(end + 1)..];
            if (!XmlNames.IsNCName(braceLocal))
                throw XPathException.Of("FOCA0002", "The local part of the name '" + lexical + "' is no NCName");
            return new XdmQName(XsdLexical.CollapseWhitespace(braceUri), braceLocal);
        }
        var colon = lexical.IndexOf(':');
        if (colon < 0)
        {
            if (!XmlNames.IsNCName(lexical))
                throw XPathException.Of("FOCA0002", "The name '" + lexical + "' is no NCName");
            // No namespace, as for a variable name: the default element namespace does not apply
            return new XdmQName(lexical);
        }
        var prefix = lexical[0..colon];
        var local = lexical[(colon + 1)..];
        if (!XmlNames.IsNCName(prefix) || !XmlNames.IsNCName(local))
            throw XPathException.Of("FOCA0002", "The name '" + lexical + "' is no QName");
        var uri = this.namespaces.GetValueOrDefault(prefix);
        if (uri == null || uri.Length == 0)
            throw XPathException.Of("XPST0081", "The prefix '" + prefix + "' of the name '" + lexical + "' is not bound to a namespace");
        return new XdmQName(uri, local, prefix);
    }

    /// <summary>Get the default element/type namespace.</summary>
    public string DefaultElementNamespace => this.defaultElementNamespace;

    /// <summary>Set the default element/type namespace.</summary>
    public StaticContext SetDefaultElementNamespace(string namespaceUri)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.defaultElementNamespace = namespaceUri ?? throw new ArgumentNullException(nameof(namespaceUri));
        return this;
    }

    /// <summary>Get the default namespace declared in scope of the expression.</summary>
    public string InScopeDefaultNamespace => this.inScopeDefaultNamespace;

    /// <summary>Set the default namespace declared in scope of the expression.</summary>
    public StaticContext SetInScopeDefaultNamespace(string namespaceUri)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        ArgumentNullException.ThrowIfNull(namespaceUri);
        this.inScopeDefaultNamespace = namespaceUri;
        return this;
    }

    /// <summary>Get the default function namespace.</summary>
    public string DefaultFunctionNamespace => this.defaultFunctionNamespace;

    /// <summary>Set the default function namespace.</summary>
    public StaticContext SetDefaultFunctionNamespace(string namespaceUri)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.defaultFunctionNamespace = namespaceUri ?? throw new ArgumentNullException(nameof(namespaceUri));
        return this;
    }

    /// <summary>Get the static base URI.</summary>
    public string? BaseUri => this.baseUri;

    /// <summary>Set the static base URI.</summary>
    public StaticContext SetBaseUri(string? baseUri)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.baseUri = baseUri!;
        this.resolvedDefaultCollation = null;
        return this;
    }

    /// <summary>Get the function library of this static context.</summary>
    public FunctionLibrary FunctionLibrary => this.functions;

    /// <summary>Set the function library of this static context.</summary>
    public StaticContext SetFunctionLibrary(FunctionLibrary functions)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.functions = functions ?? throw new ArgumentNullException(nameof(functions));
        return this;
    }

    /// <summary>Check whether XPath 1.0 compatibility mode is on.</summary>
    public bool IsXPath10Compatibility => this.xPath10Compatibility;

    /// <summary>Switch XPath 1.0 compatibility mode on or off.</summary>
    public StaticContext SetXPath10Compatibility(bool xPath10Compatibility)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.xPath10Compatibility = xPath10Compatibility;
        return this;
    }

    /// <summary>Get the error code of the fallback error function of a host language.</summary>
    public string? UnknownFunctionErrorCode => this.unknownFunctionErrorCode;

    /// <summary>
    /// Bind the static calls of unknown functions to a fallback error function,
    /// as XSLT 3.0 section 3.9.1 asks for expressions processed with XSLT 1.0
    /// behaviour: a static function call whose name is not in the standard
    /// function namespace (<c>fn</c>) and for which the function library
    /// has no function of that name and arity is then no static error XPST0017;
    /// evaluating it raises a dynamic error with this code (XTDE1425 for XSLT).
    /// Named function references (<c>f#1</c>) and names in the standard
    /// function namespace stay static errors.
    /// </summary>
    public StaticContext SetUnknownFunctionErrorCode(string? unknownFunctionErrorCode)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.unknownFunctionErrorCode = unknownFunctionErrorCode;
        return this;
    }

    /// <summary>Check whether the Static Typing Feature is in effect.</summary>
    public bool IsStaticTyping => this.staticTyping;

    /// <summary>
    /// Opt in to the narrow part of XPath 3.1's optional Static Typing Feature
    /// that this engine implements: axis steps that can be proven, from the axis
    /// and node-test shape alone, to always select nothing raise XPST0005 at
    /// compile time. Off, the same expression evaluates to an empty sequence.
    /// </summary>
    public StaticContext SetStaticTyping(bool staticTyping)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.staticTyping = staticTyping;
        return this;
    }

    /// <summary>Get the listener of the XPath 2.0 language check.</summary>
    public XPathLanguageWarningListener? XPath20WarningListener => this.xPath20WarningListener;

    /// <summary>
    /// Report every XPath 3.0/3.1 construct (<c>!</c>, <c>||</c>, <c>let</c>,
    /// <c>=&gt;</c>, inline functions, named function references, dynamic calls, argument
    /// placeholders, map and array constructors, lookups, <c>Q{uri}local</c> names, function,
    /// map and array tests, <c>namespace-node()</c>, the XSLT 3.0 pattern forms) and every call
    /// of a function that is not in the XPath 2.0 function library (F&amp;O 1.0 and the XSLT 2.0
    /// functions by name and arity, every function of the <c>math</c>, <c>map</c> and
    /// <c>array</c> namespaces) to a listener, after the expression was parsed. The expression
    /// is still compiled as XPath 3.1. For callers that promise XPath 2.0 (an XSLT 2.0 stylesheet, a
    /// Schematron with <c>queryBinding="xslt2"</c>). This is a parse-time setting only: it does
    /// not change how an expression is evaluated.
    /// </summary>
    public StaticContext SetXPath20WarningListener(XPathLanguageWarningListener? listener)
    {
        this.xPath20WarningListener = listener;
        return this;
    }

    /// <summary>Check whether the strict XPath 2.0 language check is on.</summary>
    public bool IsXPath20Strict => this.xPath20Strict;

    /// <summary>
    /// Reject the constructs that <c>SetXPath20WarningListener</c>
    /// reports: the first one is a static error, XPST0003 for syntax and XPST0017 for a function. A
    /// parse-time setting only. With both set, the strict check wins.
    /// </summary>
    public StaticContext SetXPath20Strict(bool xPath20Strict)
    {
        this.xPath20Strict = xPath20Strict;
        return this;
    }

    /// <summary>Get the context item static type.</summary>
    public ItemType? ContextItemStaticType => this.contextItemStaticType;

    /// <summary>
    /// Declare the static type of the context item the expressions will be
    /// evaluated with. Only the Static Typing Feature
    /// (<c>SetStaticTyping</c>) uses it; without a declaration the
    /// context item has the static type <c>item()</c>, so that a relative
    /// path is a type error under the feature. The context item is not checked
    /// against it at run time.
    /// </summary>
    public StaticContext SetContextItemStaticType(ItemType? type)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.contextItemStaticType = type;
        return this;
    }

    /// <summary>Get the in-scope schema definitions.</summary>
    public IXdmSchemaSet? SchemaSet => this.schemaSet;

    /// <summary>
    /// Set the in-scope schema definitions: type names, element and attribute
    /// declarations that <c>element(N, T)</c>,
    /// <c>schema-element(N)</c>, <c>schema-attribute(N)</c>, casts
    /// and constructor functions may refer to.
    /// </summary>
    public StaticContext SetSchemaSet(IXdmSchemaSet? schemaSet)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.schemaSet = schemaSet;
        return this;
    }

    /// <summary>
    /// Declare an in-scope variable, so that a reference to it compiles. The
    /// value is bound in the dynamic context.
    /// </summary>
    public StaticContext DeclareVariable(XdmQName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        this.declaredVariables.Add(name);
        return this;
    }

    /// <summary>
    /// Declare an in-scope variable with its static type, so that a reference to
    /// it compiles and, with the Static Typing Feature
    /// (<c>SetStaticTyping</c>), has that type instead of
    /// <c>item()*</c>. The value is bound in the dynamic context and is not
    /// checked against the type.
    /// </summary>
    public StaticContext DeclareVariable(XdmQName name, SeqType? type)
    {
        DeclareVariable(name);
        if (type != null)
        {
            if (this.variableTypes == null)
                this.variableTypes = new();
            this.variableTypes[name] = type;
        }
        else
            if (this.variableTypes != null)
                this.variableTypes.Remove(name);
        return this;
    }

    /// <summary>Get the declared static type of a variable.</summary>
    public SeqType? GetVariableType(XdmQName? name)
    {
        return this.variableTypes == null || name == null ? null : this.variableTypes.GetValueOrDefault(name);
    }

    /// <summary>
    /// Declare all variables of a set that many static contexts share, such as
    /// the global variables of a stylesheet, without copying it: every name in it
    /// except the excluded one counts as declared, in addition to the variables
    /// declared with <c>DeclareVariable</c>. The set is kept by
    /// reference, so it must not change while this static context is used. A
    /// second call replaces the shared set of the first.
    /// </summary>
    public StaticContext DeclareSharedVariables(HashSet<XdmQName> names, XdmQName? excluded)
    {
        ArgumentNullException.ThrowIfNull(names);
        this.sharedVariables = names;
        this.sharedVariableExcluded = excluded;
        return this;
    }

    /// <summary>
    /// Declare an in-scope variable whose value the host binds in a slot of the VariableFrame
    /// of the dynamic context instead of by name, so that the compiled references read the slot. The
    /// first declaration of a name wins: declare the innermost variable of a name first.
    /// </summary>
    public StaticContext DeclareFrameVariable(VariableSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        DeclareVariable(slot.Name);
        if (this.frameVariables == null)
            this.frameVariables = new();
        this.frameVariables.TryAdd(slot.Name, slot);
        return this;
    }

    /// <summary>Get the slot of a variable that is bound by slot.</summary>
    public VariableSlot? GetFrameVariable(XdmQName? name)
    {
        return this.frameVariables == null || name == null ? null : this.frameVariables.GetValueOrDefault(name);
    }

    /// <summary>Check whether a variable is declared.</summary>
    public bool IsVariableDeclared(XdmQName? name)
    {
        if (name == null)
            return false;
        if (this.declaredVariables.Contains(name))
            return true;
        return this.sharedVariables != null && this.sharedVariables.Contains(name) && !name.Equals(this.sharedVariableExcluded);
    }

    /// <summary>Get the default collation URI.</summary>
    public string DefaultCollation => this.defaultCollation;

    /// <summary>Set the default collation URI.</summary>
    public StaticContext SetDefaultCollation(string collationUri)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        ArgumentException.ThrowIfNullOrEmpty(collationUri);
        // Optimisation: the codepoint collation is kept as the shared constant, so that the functions
        // that check for it per call find it by identity instead of comparing the characters
        this.defaultCollation = CollationRegistry.CodepointUri.Equals(collationUri) ? CollationRegistry.CodepointUri : collationUri;
        this.resolvedDefaultCollation = null;
        return this;
    }

    /// <summary>
    /// Resolve a collation URI as written in a function call: the codepoint collation URI directly, any other URI is
    /// parsed, resolved against the static base URI if it is relative and there is one (with
    /// URI.resolve(URI)), and looked up in the CollationRegistry.
    /// </summary>
    public ICollation ResolveCollation(string uriText)
    {
        // An absolute URI: resolving it changes nothing
        if (CollationRegistry.CodepointUri.Equals(uriText))
            return CollationRegistry.Codepoint;
        var absUri = uriText;
        try
        {
            if (!Uri.TryCreate(uriText, UriKind.Absolute, out _))
            {
                var @base = this.baseUri;
                if (@base != null)
                    absUri = new Uri(new Uri(@base), uriText).ToString();
            }
        }
        catch (Exception ex) when (ex is UriFormatException || ex is ArgumentException)
        {
            throw XPathException.Of("FOCH0002", "Invalid collation URI '" + uriText + "'");
        }
        var ret = CollationRegistry.GetCollation(absUri);
        if (ret == null)
            throw XPathException.Of("FOCH0002", "Unsupported collation '" + uriText + "'");
        return ret;
    }

    /// <summary>
    /// The default collation resolved with <c>ResolveCollation</c>. The first successful resolution is kept
    /// until the default collation or the base URI is set again, so that functions which use the default collation do
    /// not parse its URI on every call; a failure is not kept and raises the error again on every call. Safe for
    /// concurrent readers once the context is filled (the kept value is published through a volatile field, and two
    /// threads that resolve at the same time get equal collations).
    /// </summary>
    public ICollation ResolvedDefaultCollation
    {
        get
        {
            var ret = this.resolvedDefaultCollation;
            if (ret == null)
            {
                ret = ResolveCollation(this.defaultCollation);
                this.resolvedDefaultCollation = ret;
            }
            return ret;
        }
    }

    /// <summary>Get the default decimal format.</summary>
    public FormatDecimalFormat DefaultDecimalFormat => this.defaultDecimalFormat;

    /// <summary>Set the unnamed decimal format.</summary>
    public StaticContext SetDefaultDecimalFormat(FormatDecimalFormat format)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.defaultDecimalFormat = format ?? throw new ArgumentNullException(nameof(format));
        return this;
    }

    /// <summary>Look up a named decimal format.</summary>
    public FormatDecimalFormat? GetDecimalFormat(XdmQName name)
    {
        return this.decimalFormats.GetValueOrDefault(name);
    }

    /// <summary>
    /// Declare or replace a named decimal format (e.g. an XSLT
    /// <c>xsl:decimal-format</c>).
    /// </summary>
    public StaticContext AddDecimalFormat(XdmQName name, FormatDecimalFormat format)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(format);
        this.decimalFormats[name] = format;
        return this;
    }

    /// <summary>Get the XML version.</summary>
    public XmlVersion XmlVersion => this.xmlVersion;

    /// <summary>Set the XML version whose rules apply where XML 1.0 and 1.1 differ.</summary>
    public StaticContext SetXmlVersion(XmlVersion xmlVersion)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.xmlVersion = xmlVersion;
        return this;
    }

    /// <summary>Get the XSD datatype version.</summary>
    public XsdVersion XsdVersion => this.xsdVersion;

    /// <summary>Check whether the XSD version was set explicitly.</summary>
    public bool IsXsdVersionSet => this.xsdVersionSet;

    /// <summary>
    /// Set the XSD datatype version whose rules apply where XSD 1.0 and 1.1
    /// differ.
    /// </summary>
    public StaticContext SetXsdVersion(XsdVersion xsdVersion)
    {
        // Any change of a run-time field ends the run-time equivalence with other contexts
        this.runTimeIdentity = null;
        this.xsdVersion = xsdVersion;
        this.xsdVersionSet = true;
        return this;
    }

    /// <summary>
    /// Give this context the run-time identity that all contexts with the same run-time fields
    /// interned in the same map share (see <c>IsRunTimeEquivalent</c>). Call it when
    /// the context is filled; any later change of a run-time field drops the identity again, so a
    /// changed context is only equivalent to itself.
    /// </summary>
    public StaticContext InternRunTimeIdentity(Dictionary<object, object> identities)
    {
        ArgumentNullException.ThrowIfNull(identities);
        // Copies of the maps, so that a later change of this context cannot change the shared key
        var key = new RunTimeKey(new(this.namespaces), this.defaultElementNamespace, this.inScopeDefaultNamespace, this.defaultFunctionNamespace, this.baseUri!, this.functions, this.xPath10Compatibility, this.unknownFunctionErrorCode!, this.staticTyping, this.contextItemStaticType!, this.defaultCollation, this.defaultDecimalFormat, new(this.decimalFormats), this.xmlVersion, this.xsdVersion, this.xsdVersionSet, this.schemaSet!);
        this.runTimeIdentity = identities.ComputeIfAbsent(key, k => k);
        return this;
    }

    /// <summary>
    /// Two static contexts are equivalent at run time if they are the same or were interned into the
    /// same map with the same run-time fields and not changed since (see
    /// <c>InternRunTimeIdentity</c>). Evaluation gives the same results with either of them, as
    /// evaluation reads no declared variables from the static context, so a dynamic context can keep
    /// its static context for an expression compiled with an equivalent one
    /// (DynamicContext.withStaticContext(StaticContext)).
    /// </summary>
    public bool IsRunTimeEquivalent(StaticContext? other)
    {
        if (other == this)
            return true;
        return other != null && this.runTimeIdentity != null && this.runTimeIdentity == other.runTimeIdentity;
    }
}
