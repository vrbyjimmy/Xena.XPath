// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ops;
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;
using Xena.XPath.Serialize;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:parse-json, json-doc, json-to-xml, xml-to-json,
/// serialize, parse-xml, parse-xml-fragment.
/// </summary>
public sealed class FnJson
{
    private static readonly string NsFn = XdmConstants.NsFn;

    /// <summary>
    /// The largest map of fn:xml-to-json whose keys are compared one by one to
    /// find a duplicate; a larger one uses a hash set.
    /// </summary>
    private const int SmallMapSize = 8;

    /// <summary>The resolved options of the JSON parsing functions.</summary>
    private sealed record JsonOptions(string Duplicates, bool Escape, Func<string, string>? Fallback, bool Validate)
    { }

    /// <summary>A container being built while parsing into XDM maps and arrays.</summary>
    private sealed class XdmFrame
    {
        internal readonly XdmMap.Builder? map;
        internal readonly XdmArray.Builder? array;
        internal string? key;

        internal XdmFrame(bool @object)
        {
            this.map = @object ? new XdmMap.Builder() : null;
            this.array = @object ? null : new XdmArray.Builder();
        }
    }

    /// <summary>Builds the XDM value of fn:parse-json.</summary>
    private sealed class XdmHandler : JsonParser.IHandler
    {
        /// <summary>The number of entries of the key atom cache, a power of two.</summary>
        private const int KeyCacheSize = 64;

        private readonly bool reject;
        private readonly bool useLast;
        private readonly Deque<XdmFrame> stack = new();
        // The key atoms of recent keys by the low bits of their hash code: the
        // objects of an array of records repeat the same keys
        private readonly XdmAtomic[] keyCache = new XdmAtomic[KeyCacheSize];
        internal XdmSequence result = XdmSequence.Empty;

        internal XdmHandler(string duplicates)
        {
            this.reject = "reject".Equals(duplicates);
            this.useLast = "use-last".Equals(duplicates);
        }


        private XdmAtomic GetKeyAtom(string key)
        {
            var index = key.GetHashCode() & (KeyCacheSize - 1);
            var cached = this.keyCache[index];
            // Fast path: a key seen before keeps its atom (atoms are immutable and
            // never told apart by identity)
            if (cached != null && cached.StringValue.Equals(key))
                return cached;
            var ret = XdmAtomic.String(key);
            this.keyCache[index] = ret;
            return ret;
        }

        /// <summary>
        /// Put a finished value into the innermost open container: as a member of an
        /// array, or under the pending key of a map, where a key that is already
        /// present raises FOJS0003 with <c>duplicates=reject</c>, replaces the
        /// value with <c>use-last</c> and keeps the first value otherwise. With
        /// no open container it becomes the result.
        /// </summary>
        private void ValueImpl(XdmSequence value)
        {
            var top = this.stack.Peek();
            if (top == null)
                this.result = value;
            else
                if (top.array != null)
                    top.array.Add(value);
                else
                {
                    var key = GetKeyAtom(top.key!);
                    // One lookup per member: put replaces (keeping the position),
                    // putIfAbsent keeps the first value and tells whether it was a
                    // duplicate
                    if (this.useLast)
                        top.map!.Put(key, value);
                    else
                        if (!top.map!.PutIfAbsent(key, value) && this.reject)
                            throw XPathException.Of("FOJS0003", "Duplicate key '" + top.key + "' in the JSON input");
                }
        }

        public void StartObject()
        {
            this.stack.Push(new XdmFrame(true));
        }

        public void Key(string key, bool escaped)
        {
            this.stack.Peek()!.key = key;
        }

        public void EndObject()
        {
            ValueImpl(XdmSequence.Of(this.stack.Pop().map!.Build()));
        }

        public void StartArray()
        {
            this.stack.Push(new XdmFrame(false));
        }

        public void EndArray()
        {
            ValueImpl(XdmSequence.Of(this.stack.Pop().array!.Build()));
        }

        public void String(string value, bool escaped)
        {
            ValueImpl(XdmSequence.Of(XdmAtomic.String(value)));
        }

        /// <summary>
        /// A JSON number becomes an xs:double via Double.parseDouble(String);
        /// a magnitude beyond the double range becomes an infinity.
        /// </summary>
        public void Number(string lexical)
        {
            ValueImpl(XdmSequence.Of(XdmAtomic.Double(double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture))));
        }

        public void Bool(bool value)
        {
            ValueImpl(XdmSequence.Of(XdmAtomic.Bool(value)));
        }

        public void Nul()
        {
            ValueImpl(XdmSequence.Empty);
        }
    }

    /// <summary>A map or array element being built by fn:json-to-xml.</summary>
    private sealed class XmlFrame
    {
        internal readonly IXdmNode element;
        internal readonly bool @object;
        internal readonly HashSet<string>? keys;
        internal string? key;
        internal bool keyEscaped;

        internal XmlFrame(IXdmNode element, bool @object, bool trackKeys)
        {
            this.element = element;
            this.@object = @object;
            this.keys = @object && trackKeys ? new() : null;
        }
    }

    /// <summary>Builds the XML representation of fn:json-to-xml.</summary>
    private sealed class XmlHandler : JsonParser.IHandler
    {
        private readonly string duplicates;
        private readonly Deque<XmlFrame> stack = new();
        internal IXdmNode? result;

        internal XmlHandler(string duplicates)
        {
            this.duplicates = duplicates;
        }


        private static IXdmNode ElementImpl(string? localName)
        {
            return IXdmNode.CreateElement(new XdmQName(NsFn, localName!, ""));
        }

        /// <summary>
        /// Put a finished element into the innermost open <c>fn:map</c> or
        /// <c>fn:array</c> element, or make it the result if there is none. In
        /// a map it gets the pending key as <c>key</c> attribute (plus
        /// <c>escaped-key="true"</c> for an escaped key); keys are compared
        /// after unescaping. A duplicate key raises FOJS0003 with
        /// <c>duplicates=reject</c>, is dropped with <c>use-first</c> and
        /// kept with <c>retain</c>.
        /// </summary>
        private void ValueImpl(IXdmNode element)
        {
            var top = this.stack.Peek();
            if (top == null)
            {
                this.result = element;
                return;
            }
            if (top.@object)
            {
                // Without a key set (duplicates=retain) every member is kept; the
                // parser writes only valid escapes, so _unescape cannot fail here
                if (top.keys != null && !top.keys.Add(top.keyEscaped ? Unescape(top.key!) : top.key!))
                {
                    switch (this.duplicates)
                    {
                        case "reject":
                            throw XPathException.Of("FOJS0003", "Duplicate key '" + top.key + "' in the JSON input");
                        case "use-first":
                            return;
                        default:
                            break;
                    }
                }
                element.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("key"), top.key!));
                if (top.keyEscaped)
                    element.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("escaped-key"), "true"));
            }
            top.element.AppendChild(element);
        }


        private static IXdmNode TextElement(string localName, string text)
        {
            var ret = ElementImpl(localName);
            if (text.Length != 0)
                ret.AppendChild(IXdmNode.CreateText(text));
            return ret;
        }

        public void StartObject()
        {
            this.stack.Push(new XmlFrame(ElementImpl("map"), true, !"retain".Equals(this.duplicates)));
        }

        public void Key(string key, bool escaped)
        {
            var top = this.stack.Peek();
            top!.key = key;
            top.keyEscaped = escaped;
        }

        public void EndObject()
        {
            ValueImpl(this.stack.Pop().element);
        }

        public void StartArray()
        {
            this.stack.Push(new XmlFrame(ElementImpl("array"), false, false));
        }

        public void EndArray()
        {
            ValueImpl(this.stack.Pop().element);
        }

        public void String(string value, bool escaped)
        {
            var element = TextElement("string", value);
            if (escaped)
                element.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("escaped"), "true"));
            ValueImpl(element);
        }

        public void Number(string lexical)
        {
            ValueImpl(TextElement("number", lexical));
        }

        public void Bool(bool value)
        {
            ValueImpl(TextElement("boolean", value ? "true" : "false"));
        }

        public void Nul()
        {
            ValueImpl(ElementImpl("null"));
        }
    }

    private static readonly FnJson Instance = new FnJson();

    private FnJson()
    { }

    /// <summary>
    /// Decode the JSON escape sequences of an escaped string or key. Used to
    /// compare keys.
    /// </summary>
    private static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0)
            return s;
        var sb = new StringBuilder(s.Length);
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (c != '\\')
            {
                sb.Append(c);
                i++;
                continue;
            }
            if (i + 1 >= s.Length)
                throw XPathException.Of("FOJS0007", "Trailing backslash in an escaped string");
            var esc = s[i + 1];
            switch (esc)
            {
                case '"':
                case '\\':
                case '/':
                    sb.Append(esc);
                    break;
                case 'b':
                    sb.Append('\b');
                    break;
                case 'f':
                    sb.Append('\f');
                    break;
                case 'n':
                    sb.Append('\n');
                    break;
                case 'r':
                    sb.Append('\r');
                    break;
                case 't':
                    sb.Append('\t');
                    break;
                case 'u':
                    {
                        if (i + 6 > s.Length)
                            throw XPathException.Of("FOJS0007", "Truncated \\u escape in an escaped string");
                        var n = 0;
                        for (var j = i + 2; j < i + 6; ++j)
                        {
                            var d = JavaCharacter.Digit(s[j], 16);
                            if (d < 0)
                                throw XPathException.Of("FOJS0007", "Invalid \\u escape in an escaped string");
                            n = n * 16 + d;
                        }
                        sb.Append((char)n);
                        i += 6;
                        continue;
                    }
                default:
                    throw XPathException.Of("FOJS0007", "Invalid escape \\" + esc + " in an escaped string");
            }
            i += 2;
        }
        return sb.ToString();
    }

    /// <summary>
    /// Read the options map of <c>fn:parse-json</c>,
    /// <c>fn:json-doc</c> or <c>fn:json-to-xml</c> (F&amp;O 3.1
    /// sections 17.5.1 and 17.5.3). <c>liberal</c> is type-checked but has
    /// no effect (the parser is always strict); <c>validate</c> is only
    /// read for json-to-xml. <c>duplicates</c> defaults to
    /// <c>use-first</c> for parse-json and to <c>retain</c> (or
    /// <c>reject</c> with validation) for json-to-xml. A
    /// <c>fallback</c> function is wrapped so that it is called with the
    /// escape sequence of an invalid character and its string result is inserted.
    /// </summary>
    private static JsonOptions ReadOptions(XdmSequence? optionsArg, DynamicContext ctx, bool jsonToXml)
    {
        if (optionsArg == null || optionsArg.IsEmpty)
            return new JsonOptions(jsonToXml ? "retain" : "use-first", false, null, false);
        var map = (XdmMap)optionsArg[0];
        FnOptionMap.GetBoolean(map, "liberal", false, ctx);
        var validate = jsonToXml && FnOptionMap.GetBoolean(map, "validate", false, ctx);
        var escape = FnOptionMap.GetBoolean(map, "escape", false, ctx);
        var duplicates = FnOptionMap.GetString(map, "duplicates", jsonToXml ? validate ? "reject" : "retain" : "use-first", ctx);
        var validDuplicates = jsonToXml ? "reject".Equals(duplicates) ||
            "use-first".Equals(duplicates) ||
            "retain".Equals(duplicates)
                                                                                                : "reject".Equals(duplicates) ||
                                                                                                    "use-first".Equals(duplicates) ||
                                                                                                    "use-last".Equals(duplicates);
        if (!validDuplicates)
            throw XPathException.Of("FOJS0005", "Invalid value '" + duplicates + "' for option 'duplicates'");
        if (validate && "retain".Equals(duplicates))
            throw XPathException.Of("FOJS0005", "The options validate=true and duplicates=retain cannot be combined");
        var fallback = FnOptionMap.GetOption(map, "fallback", FnOptionMap.Function1, ctx);
        Func<string, string>? fallbackFunc = null;
        if (fallback != null && !fallback.IsEmpty)
        {
            if (escape)
                throw XPathException.Of("FOJS0005", "The options escape=true and fallback cannot be combined");
            var func = fallback[0];
            fallbackFunc = seq =>
            {
                var result = XPathEvaluator.CallFunction(ctx, func, [XdmSequence.Of(XdmAtomic.String(seq))]);
                return ((XdmAtomic)result[0]).StringValue;
            };
        }
        return new JsonOptions(duplicates!, escape, fallbackFunc!, validate);
    }


    private static XdmSequence ParseJson(string json, JsonOptions options)
    {
        var handler = new XdmHandler(options.Duplicates);
        new JsonParser(json, options.Escape, options.Fallback).Parse(handler);
        return handler.result;
    }

    /// <summary>
    /// <c>fn:parse-json($json-text as xs:string?[, $options as map(*)]) as
    /// item()?</c> (F&amp;O 3.1 section 17.5.1).
    /// </summary>
    private static XdmSequence FnParseJson(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var options = ReadOptions(args.Count > 1 ? args[1] : null, ctx, false);
        return ParseJson(((XdmAtomic)args[0][0]).StringValue, options);
    }

    /// <summary>
    /// Resolve the <c>$href</c> of <c>fn:json-doc</c> against the
    /// static base URI with URI.resolve(URI); an absolute URI is returned
    /// as it is.
    /// </summary>
    private static string ResolveUri(string href, DynamicContext ctx)
    {
        try
        {
            if (Uri.TryCreate(href, UriKind.Absolute, out var uri))
                return uri.ToString();
            var @base = ctx.StaticContext.BaseUri;
            if (@base == null)
                throw XPathException.Of("FOUT1170", "Cannot resolve the relative URI '" + href + "' without a base URI");
            return new Uri(new Uri(@base), href).ToString();
        }
        catch (Exception ex) when (ex is UriFormatException || ex is ArgumentException)
        {
            throw XPathException.Of("FOUT1170", "Invalid URI '" + href + "'");
        }
    }

    /// <summary>
    /// <c>fn:json-doc($href as xs:string?[, $options as map(*)]) as
    /// item()?</c> (F&amp;O 3.1 section 17.5.2): read the resource as text
    /// through the resource resolver (without a requested encoding; the result is
    /// not cached) and parse it like <c>fn:parse-json</c>.
    /// </summary>
    private static XdmSequence FnJsonDoc(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var href = ((XdmAtomic)args[0][0]).StringValue;
        var options = ReadOptions(args.Count > 1 ? args[1] : null, ctx, false);
        var uri = ResolveUri(href, ctx);
        var text = ctx.ResourceResolver
            .ResolveText(ResourceUri.Of(uri, href, ctx.StaticContext.BaseUri), null);
        if (text == null)
            throw XPathException.Of("FOUT1170", "Cannot retrieve the resource '" + uri + "'");
        return ParseJson(text, options);
    }

    /// <summary>
    /// <c>fn:json-to-xml($json-text as xs:string?[, $options as map(*)]) as
    /// document-node()?</c> (F&amp;O 3.1 section 17.5.3): build the XML
    /// representation of JSON (section 17.4.2) in the fn namespace as default
    /// namespace, in a new document node with the static base URI. With
    /// <c>validate=true</c> the root is validated against the in-scope
    /// schema definitions, which must declare it.
    /// </summary>
    private static XdmSequence FnJsonToXml(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var options = ReadOptions(args.Count > 1 ? args[1] : null, ctx, true);
        var handler = new XmlHandler(options.Duplicates);
        new JsonParser(((XdmAtomic)args[0][0]).StringValue, options.Escape, options.Fallback).Parse(handler);
        // validate=true needs the schema for the namespace among the in-scope
        // schema definitions (F&O 3.1 section 17.5.1)
        var schemaSet = ctx.StaticContext.SchemaSet;
        var root = handler.result;
        if (options.Validate && (schemaSet == null || schemaSet.GetElementDeclaration(root!.Name!) == null))
            throw XPathException.Of("FOJS0004", "The option validate=true requires a schema-aware processor");
        var doc = IXdmNode.CreateDocument();
        root!.DeclareNamespace("", NsFn);
        doc.AppendChild(root);
        if (options.Validate)
            try
            {
                schemaSet!.ValidateElement(root, null, true);
            }
            catch (Xdm.Schema.XdmValidationException ex)
            {
                throw XPathException.Of("FOJS0004", "The result could not be validated: " + ex.Message);
            }
        doc.BaseUri = ctx.StaticContext.BaseUri;
        doc.AssignDocumentOrder();
        return XdmSequence.Of(doc);
    }

    private static bool IsWhitespaceImpl(string s)
    {
        // Unlike XmlWhitespace.isAllXmlWhitespace, the empty string counts as whitespace only
        return s.Length == 0 || XsdLexical.IsAllXmlWhitespace(s);
    }


    private static XPathException Invalid(string message)
    {
        return XPathException.Of("FOJS0006", "Invalid XML representation of JSON: " + message);
    }

    private static bool GetBooleanAttr(IXdmNode element, string name)
    {
        var attr = element.GetAttribute("", name);
        if (attr == null)
            return false;
        switch (JavaText.TrimControl(attr.Value!))
        {
            case "true":
            case "1":
                return true;
            case "false":
            case "0":
                return false;
            default:
                throw Invalid("attribute " + name + "='" + attr.Value + "' is not an xs:boolean");
        }
    }

    /// <summary>
    /// Check one element of the input of <c>fn:xml-to-json</c> against the
    /// schema of F&amp;O 3.1 appendix C.2, as far as it can be checked locally:
    /// it must be in the fn namespace and be one of map, array, string, number,
    /// boolean or null; attributes in no namespace are restricted to
    /// <c>key</c> and <c>escaped-key</c> (and <c>escaped</c> on
    /// string), attributes in the fn namespace are forbidden, others are ignored;
    /// a child of a map needs a <c>key</c>; map and array may only contain
    /// whitespace text, the simple types no element children.
    /// </summary>
    private static void CheckElement(IXdmNode element, bool inMap)
    {
        var name = element.Name;
        if (!NsFn.Equals(name!.NamespaceUri))
            throw Invalid("element " + name.EQName + " is not in the namespace " + NsFn);
        var local = name.LocalName;
        foreach (var attr in element.GetAllAttributes())
        {
            var attrName = attr.Name;
            if (attrName!.HasNamespace)
            {
                if (NsFn.Equals(attrName.NamespaceUri))
                    throw Invalid("attribute " + attrName.EQName + " is in the namespace " + NsFn);
                continue;
            }
            var attrText = attrName.LocalName;
            // key and escaped-key are only significant within a map but allowed
            // everywhere
            var allowed = "key".Equals(attrText) ||
                "escaped-key".Equals(attrText) ||
                ("string".Equals(local) && "escaped".Equals(attrText));
            if (!allowed)
                throw Invalid("unexpected attribute " + attrText + " on " + local);
        }
        if (inMap && element.GetAttribute("", "key") == null)
            throw Invalid("a child of map has no key attribute");
        switch (local)
        {
            case "map":
            case "array":
                foreach (var child in element.GetAllChildren())
                    if (child.Kind == XdmNodeKind.Text && !IsWhitespaceImpl(child.Value!))
                        throw Invalid("text content in " + local);
                break;
            case "string":
            case "number":
            case "boolean":
            case "null":
                foreach (var child in element.GetAllChildren())
                    if (child.Kind == XdmNodeKind.Element)
                        throw Invalid("element content in " + local);
                break;
            default:
                throw Invalid("unexpected element " + local);
        }
    }

    /// <summary>
    /// Validate an escaped string and return the form to write between quotes:
    /// valid escape sequences are kept, other special characters are escaped.
    /// </summary>
    private static string Reescape(string s)
    {
        // Validates the escape sequences (FOJS0007)
        Unescape(s);
        var sb = new StringBuilder(s.Length);
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (c == '\\')
            {
                var len = s[i + 1] == 'u' ? 6 : 2;
                sb.Append(s, i, len);
                i += len;
                continue;
            }
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '/':
                    sb.Append("\\/");
                    break;
                case '\b':
                    sb.Append("\\b");
                    break;
                case '\f':
                    sb.Append("\\f");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                default:
                    if (c < 0x20 || (c >= 0x7F && c <= 0x9F))
                        sb.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    else
                        sb.Append(c);
                    break;
            }
            i++;
        }
        return sb.ToString();
    }

    /// <summary>
    /// Append a JSON string literal with quotes: an escaped value (attribute
    /// <c>escaped</c> or <c>escaped-key</c>) keeps its valid escape
    /// sequences, see <c>Reescape</c>; any other value is escaped by
    /// XdmSerializer.appendJsonString.
    /// </summary>
    private static void AppendJsonStringImpl(StringBuilder sb, string s, bool escaped)
    {
        if (escaped)
            sb.Append('"').Append(Reescape(s)).Append('"');
        else
            XdmSerializer.AppendJsonString(sb, s);
    }

    /// <summary>
    /// With indentation, append a line feed and two spaces per depth level;
    /// otherwise nothing.
    /// </summary>
    private static void Newline(StringBuilder sb, bool indent, int depth)
    {
        if (indent)
        {
            sb.Append('\n');
            for (var i = 0; i < depth; ++i)
                sb.Append("  ");
        }
    }

    private static bool ContainsKey(string[] keys, int count, string key)
    {
        for (var i = 0; i < count; ++i)
            if (keys[i].Equals(key))
                return true;
        return false;
    }

    /// <summary>A pending element of fn:xml-to-json, or a literal to write.</summary>
    private sealed record XmlTask(IXdmNode? Element, bool InMap, int Depth, string? Literal)
    { }

    /// <summary>
    /// Serialise the XML representation of JSON as JSON text, iteratively: an
    /// explicit stack holds the elements still to write and the literal pieces
    /// (separators, keys, closing brackets) between them, so deep nesting cannot
    /// overflow the Java stack. Every element is checked with
    /// boolean); map keys must be unique after
    /// unescaping; a number must match the JSON-like number pattern (leading
    /// <c>+</c> allowed) and be finite, and is written in the canonical
    /// xs:double form; a boolean accepts <c>true</c>, <c>false</c>,
    /// <c>1</c> and <c>0</c> (trimmed); null must be empty or
    /// whitespace. With indentation every member starts on a new line, indented
    /// by two spaces per level, and keys are followed by <c>": "</c>.
    /// </summary>
    private static string XmlToJson(IXdmNode root, bool indent)
    {
        var sb = new StringBuilder();
        var stack = new Deque<XmlTask>();
        stack.Push(new XmlTask(root, false, 0, null));
        while (stack.Count != 0)
        {
            var task = stack.Pop();
            if (task.Literal != null)
            {
                sb.Append(task.Literal);
                continue;
            }
            var element = task.Element;
            CheckElement(element!, task.InMap);
            var depth = task.Depth;
            switch (element!.Name!.LocalName)
            {
                case "map":
                case "array":
                    {
                        var map = "map".Equals(element.Name.LocalName);
                        var children = new List<IXdmNode>();
                        foreach (var child in element.GetAllChildren())
                            if (child.Kind == XdmNodeKind.Element)
                                children.Add(child);
                        sb.Append(map ? '{' : '[');
                        // The keys of a map so far, to find duplicates: a small map is
                        // scanned, a larger one gets a hash set; an array needs neither
                        var childCount = children.Count;
                        HashSet<string>? keySet = map && childCount > SmallMapSize ? new(childCount) : null;
                        var smallKeys = map && keySet == null ? new string?[childCount] : null;
                        var close = new StringBuilder();
                        if (children.Count != 0)
                            Newline(close, indent, depth);
                        close.Append(map ? '}' : ']');
                        stack.Push(new XmlTask(null, false, 0, close.ToString()));
                        var prefixes = new string[children.Count];
                        for (var i = 0; i < children.Count; ++i)
                        {
                            var child = children[i];
                            var prefix = new StringBuilder();
                            if (i > 0)
                                prefix.Append(',');
                            Newline(prefix, indent, depth + 1);
                            if (map)
                            {
                                var keyAttr = child.GetAttribute("", "key");
                                if (keyAttr == null)
                                    throw Invalid("a child of map has no key attribute");
                                var keyEscaped = GetBooleanAttr(child, "escaped-key");
                                var key = keyAttr.Value;
                                var unescapedKey = keyEscaped ? Unescape(key!) : key;
                                if (keySet != null ? !keySet.Add(unescapedKey!) : ContainsKey(smallKeys!, i, unescapedKey!))
                                    throw Invalid("duplicate key '" + key + "'");
                                if (smallKeys != null)
                                    smallKeys[i] = unescapedKey;
                                AppendJsonStringImpl(prefix, key!, keyEscaped);
                                prefix.Append(indent ? ": " : ":");
                            }
                            prefixes[i] = prefix.ToString();
                        }
                        for (var i = children.Count - 1; i >= 0; --i)
                        {
                            stack.Push(new XmlTask(children[i], map, depth + 1, null));
                            stack.Push(new XmlTask(null, false, 0, prefixes[i]));
                        }
                        break;
                    }
                case "string":
                    AppendJsonStringImpl(sb, element.StringValue, GetBooleanAttr(element, "escaped"));
                    break;
                case "number":
                    {
                        var value = JavaText.TrimControl(element.StringValue);
                        double d;
                        try
                        {
                            d = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
                        }
                        catch (FormatException)
                        {
                            throw Invalid("invalid number '" + value + "'");
                        }
                        if (double.IsNaN(d) || double.IsInfinity(d) || !System.Text.RegularExpressions.Regex.IsMatch(value, "^(?:[+-]?([0-9]+(\\.[0-9]*)?|\\.[0-9]+)([eE][+-]?[0-9]+)?)\\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                            throw Invalid("invalid number '" + value + "'");
                        sb.Append(AtomicLexical.FormatDouble(d));
                        break;
                    }
                case "boolean":
                    switch (JavaText.TrimControl(element.StringValue))
                    {
                        case "true":
                        case "1":
                            sb.Append("true");
                            break;
                        case "false":
                        case "0":
                            sb.Append("false");
                            break;
                        default:
                            throw Invalid("invalid boolean '" + element.StringValue + "'");
                    }
                    break;
                case "null":
                    if (!IsWhitespaceImpl(element.StringValue))
                        throw Invalid("null must be empty");
                    sb.Append("null");
                    break;
                default:
                    throw Invalid("unexpected element " + element.Name.LocalName);
            }
        }
        return sb.ToString();
    }

    /// <summary>
    /// <c>fn:xml-to-json($input as node()?[, $options as map(*)]) as
    /// xs:string?</c> (F&amp;O 3.1 section 17.5.4). A document node must have
    /// exactly one element child and no text other than whitespace; that element
    /// (or the element given) is converted with
    /// boolean). Only the <c>indent</c>
    /// option is read.
    /// </summary>
    private static XdmSequence FnXmlToJson(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var indent = args.Count > 1 &&
            !args[1].IsEmpty &&
            FnOptionMap.GetBoolean((XdmMap)args[1][0], "indent", false, ctx);
        var node = (IXdmNode)args[0][0];
        if (node.Kind == XdmNodeKind.Document)
        {
            IXdmNode? element = null;
            foreach (var child in node.GetAllChildren())
                switch (child.Kind)
                {
                    case XdmNodeKind.Element:
                        if (element != null)
                            throw Invalid("the document has more than one element child");
                        element = child;
                        break;
                    case XdmNodeKind.Text:
                        if (!IsWhitespaceImpl(child.Value!))
                            throw Invalid("the document has text content");
                        break;
                    default:
                        break;
                }
            if (element == null)
                throw Invalid("the document has no element child");
            node = element;
        }
        if (node.Kind != XdmNodeKind.Element)
            throw Invalid("the input must be a document or element node");
        return XdmSequence.Of(XdmAtomic.String(XmlToJson(node, indent)));
    }

    /// <summary>
    /// <c>fn:serialize($arg as item()*[, $params as item()?]) as
    /// xs:string</c> (F&amp;O 3.1 section 14.7.3). The parameters are a map
    /// (read by SerializationParamsReader.fromMap) or an
    /// <c>output:serialization-parameters</c> element; absent or empty
    /// means the defaults. The work is done by XdmSerializer.serialize.
    /// </summary>
    private static XdmSequence FnSerialize(DynamicContext ctx, List<XdmSequence> args)
    {
        SerializationParams? parameters = null;
        if (args.Count > 1 && !args[1].IsEmpty)
        {
            var paramItem = args[1][0];
            if (paramItem is XdmMap map)
                parameters = SerializationParamsReader.FromMap(map, ctx);
            else if (SerializationParamsReader.IsParamsElement(paramItem))
                parameters = SerializationParamsReader.FromElement((IXdmNode)paramItem);
            else
                throw XPathException.Type("The serialization parameters must be a map or an output:serialization-parameters element");
        }

        parameters ??= new SerializationParams();
        return XdmSequence.Of(XdmAtomic.String(XdmSerializer.Serialize(args[0], parameters)));
    }

    private static IXdmNode ParseImpl(string xml, string? baseUri, System.Xml.XmlResolver? entityResolver)
    {
        try
        {
            // Nothing reads the locations of a parsed string
            return XdmParser.Parse(xml, false, baseUri, entityResolver);
        }
        catch (Exception ex) when (ex is System.Xml.XmlException or IOException or UnauthorizedAccessException or System.Net.WebException or NotSupportedException)
        {
            throw new XPathException("FODC0006", "The string is not a well-formed XML document: " + ex.Message, ex);
        }
    }

    /// <summary>
    /// <c>fn:parse-xml($arg as xs:string?) as
    /// document-node(element(*))?</c> (F&amp;O 3.1 section 14.7.1). The
    /// document has no document URI and the static base URI as base URI. The
    /// external DTD subset and external entities are read only through the
    /// entity resolver of the dynamic context
    /// (<see cref="DynamicContext.SetParseXmlEntityResolver"/>), none
    /// without one.
    /// </summary>
    private static XdmSequence FnParseXml(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var baseUri = ctx.StaticContext.BaseUri;
        var doc = ParseImpl(((XdmAtomic)args[0][0]).StringValue, baseUri, ctx.ParseXmlEntityResolver);
        doc.DocumentUri = null;
        doc.BaseUri = baseUri;
        return XdmSequence.Of(doc);
    }

    /// <summary>Deep copy of a node into a new parent, iteratively.</summary>
    private static void CopyChildren(IXdmNode from, IXdmNode to)
    {
        var stack = new Deque<IXdmNode[]>();
        stack.Push(new IXdmNode[] { from, to });
        while (stack.Count != 0)
        {
            var pair = stack.Pop();
            foreach (var child in pair[0].GetAllChildren())
            {
                IXdmNode copy;
                switch (child.Kind)
                {
                    case XdmNodeKind.Element:
                        copy = IXdmNode.CreateElement(child.Name!);
                        foreach (var entry in child.DeclaredNamespaces)
                            copy.DeclareNamespace(entry.Key, entry.Value);
                        foreach (var attr in child.GetAllAttributes())
                        {
                            var attrCopy = IXdmNode.CreateAttribute(attr.Name!, attr.Value!);
                            attrCopy.IdKind = attr.IdKind;
                            copy.AddAttribute(attrCopy);
                        }
                        stack.Push(new IXdmNode[] { child, copy });
                        break;
                    case XdmNodeKind.Text:
                        copy = IXdmNode.CreateText(child.Value!);
                        break;
                    case XdmNodeKind.Comment:
                        copy = IXdmNode.CreateComment(child.Value!);
                        break;
                    case XdmNodeKind.ProcessingInstruction:
                        copy = IXdmNode.CreateProcessingInstruction(child.Name!.LocalName, child.Value!);
                        break;
                    default:
                        continue;
                }
                pair[1].AppendChild(copy);
            }
        }
    }

    /// <summary>
    /// <c>fn:parse-xml-fragment($arg as xs:string?) as document-node()?</c>
    /// (F&amp;O 3.1 section 14.7.2). A leading byte order mark is dropped and a
    /// leading text declaration (<c>&lt;?xml</c> with optional version and
    /// required encoding) is checked and removed; the rest is parsed inside a
    /// wrapper element and its children are copied into a new document node with
    /// the static base URI. A document type declaration cannot occur inside the
    /// wrapper element, so the parser rejects it as not well-formed;
    /// <c>&lt;!DOCTYPE</c> inside a comment or CDATA section is just
    /// content.
    /// </summary>
    private static XdmSequence FnParseXmlFragment(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args[0].IsEmpty)
            return XdmSequence.Empty;
        var s = ((XdmAtomic)args[0][0]).StringValue;
        if (s.StartsWith("\uFEFF", StringComparison.Ordinal))
            s = s[1..];
        if (s.StartsWith("<?xml", StringComparison.Ordinal) && s.Length > 5 && JavaCharacter.IsWhitespace(s[5]))
        {
            var end = s.IndexOf("?>", StringComparison.Ordinal);
            if (end < 0)
                throw XPathException.Of("FODC0006", "Unterminated text declaration");
            var decl = s[0..end];
            if (!System.Text.RegularExpressions.Regex.IsMatch(decl, "^(?:<\\?xml([ \\t\\n\\x0B\\f\\r]+version[ \\t\\n\\x0B\\f\\r]*=[ \\t\\n\\x0B\\f\\r]*(\"1\\.[0-9]+\"|'1\\.[0-9]+'))?[ \\t\\n\\x0B\\f\\r]+encoding[ \\t\\n\\x0B\\f\\r]*=[ \\t\\n\\x0B\\f\\r]*(\"[A-Za-z][A-Za-z0-9._-]*\"|'[A-Za-z][A-Za-z0-9._-]*')[ \\t\\n\\x0B\\f\\r]*)\\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                throw XPathException.Of("FODC0006", "Invalid text declaration in an XML fragment");
            s = s[(end + 2)..];
        }
        // No entity references besides the predefined ones are allowed
        var wrapperDoc = ParseImpl("<fragment-wrapper>" + s + "</fragment-wrapper>", null, null);
        var wrapper = wrapperDoc.GetChildAtIndex(0);
        var doc = IXdmNode.CreateDocument();
        CopyChildren(wrapper, doc);
        doc.BaseUri = ctx.StaticContext.BaseUri;
        doc.AssignDocumentOrder();
        return XdmSequence.Of(doc);
    }

    /// <summary>
    /// Register <c>fn:parse-json</c>, <c>fn:json-doc</c>,
    /// <c>fn:json-to-xml</c> and <c>fn:xml-to-json</c> (each with and
    /// without options), <c>fn:serialize</c> (arity 1 and 2),
    /// <c>fn:parse-xml</c> and <c>fn:parse-xml-fragment</c>.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = NsFn;
        lib.Register(ns, "parse-json", "(xs:string?) as item()?", FnJson.FnParseJson);
        lib.Register(ns, "parse-json", "(xs:string?, map(*)) as item()?", FnJson.FnParseJson);
        lib.Register(ns, "json-doc", "(xs:string?) as item()?", FnJson.FnJsonDoc);
        lib.Register(ns, "json-doc", "(xs:string?, map(*)) as item()?", FnJson.FnJsonDoc);
        lib.Register(ns, "json-to-xml", "(xs:string?) as document-node()?", FnJson.FnJsonToXml);
        lib.Register(ns, "json-to-xml", "(xs:string?, map(*)) as document-node()?", FnJson.FnJsonToXml);
        lib.Register(ns, "xml-to-json", "(node()?) as xs:string?", FnJson.FnXmlToJson);
        lib.Register(ns, "xml-to-json", "(node()?, map(*)) as xs:string?", FnJson.FnXmlToJson);
        lib.Register(ns, "serialize", "(item()*) as xs:string", FnJson.FnSerialize);
        lib.Register(ns, "serialize", "(item()*, item()?) as xs:string", FnJson.FnSerialize);
        lib.Register(ns, "parse-xml", "(xs:string?) as document-node(element(*))?", FnJson.FnParseXml);
        lib.Register(ns, "parse-xml-fragment", "(xs:string?) as document-node()?", FnJson.FnParseXmlFragment);
    }
}
