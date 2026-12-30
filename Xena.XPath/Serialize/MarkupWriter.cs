// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Serialize;

/// <summary>
/// Writes a normalised sequence (nodes and strings) with the xml, xhtml or html output method
/// (Serialization 3.1 sections 5 to 7). The tree is walked iteratively, so deep trees cannot
/// overflow the stack.
/// </summary>
sealed class MarkupWriter
{
    internal const string NsXhtml = "http://www.w3.org/1999/xhtml";
    private static readonly HashSet<string> HtmlFamilyNs = [NsXhtml,
        "http://www.w3.org/2000/svg",
        "http://www.w3.org/1998/Math/MathML"];
    private static readonly HashSet<string> VoidElements = ["area",
        "base",
        "br",
        "col",
        "embed",
        "hr",
        "img",
        "input",
        "link",
        "meta",
        "param",
        "source",
        "track",
        "wbr",
        "basefont",
        "frame",
        "isindex"];
    private static readonly HashSet<string> BooleanAttrs = ["checked",
        "compact",
        "declare",
        "defer",
        "disabled",
        "ismap",
        "multiple",
        "noresize",
        "noshade",
        "nowrap",
        "readonly",
        "selected"];
    private static readonly HashSet<string> InlineElements = ["a",
        "abbr",
        "acronym",
        "applet",
        "audio",
        "b",
        "basefont",
        "bdi",
        "bdo",
        "big",
        "br",
        "button",
        "canvas",
        "cite",
        "code",
        "data",
        "datalist",
        "del",
        "dfn",
        "em",
        "embed",
        "font",
        "i",
        "iframe",
        "img",
        "input",
        "ins",
        "kbd",
        "label",
        "map",
        "mark",
        "math",
        "meter",
        "noscript",
        "object",
        "output",
        "picture",
        "progress",
        "q",
        "ruby",
        "s",
        "samp",
        "script",
        "select",
        "slot",
        "small",
        "span",
        "strike",
        "strong",
        "sub",
        "sup",
        "svg",
        "template",
        "textarea",
        "time",
        "tt",
        "u",
        "var",
        "video",
        "wbr"];
    private static readonly HashSet<string> FormattedElements = ["pre", "script", "style", "title", "textarea"];
    private static Dictionary<string, HashSet<string>> UriAttrs;
    /*
      * The ASCII characters that text content (TEXT_AS_IS) and attribute values
      * (ATTR_AS_IS) write as they are with every method and encoding: the
      * printable ones except the escaped ones, and for text also tab and LF.
      */
    private static readonly bool[] TextAsIs = new bool[0x80];
    private static readonly bool[] AttrAsIs = new bool[0x80];
    static MarkupWriter()
    {
        for (var c = 0x20; c < 0x7F; c++)
        {
            TextAsIs[c] = c != '&' && c != '<' && c != '>';
            AttrAsIs[c] = c != '&' && c != '<' && c != '>' && c != '"';
        }
        TextAsIs['\t'] = true;
        TextAsIs['\n'] = true;
        var map = new Dictionary<string, HashSet<string>>();
        map["a"] = ["href"];
        map["applet"] = ["codebase"];
        map["area"] = ["href"];
        map["base"] = ["href"];
        map["blockquote"] = ["cite"];
        map["body"] = ["background"];
        map["button"] = ["formaction"];
        map["del"] = ["cite"];
        map["form"] = ["action"];
        map["frame"] = ["longdesc", "src"];
        map["head"] = ["profile"];
        map["iframe"] = ["longdesc", "src"];
        map["img"] = ["longdesc", "src", "usemap", "lowsrc", "dynsrc"];
        map["input"] = ["src", "usemap", "formaction"];
        map["ins"] = ["cite"];
        map["link"] = ["href"];
        map["object"] = ["classid", "codebase", "data", "usemap"];
        map["q"] = ["cite"];
        map["script"] = ["src"];
        map["audio"] = ["src"];
        map["video"] = ["src", "poster"];
        map["source"] = ["src"];
        map["track"] = ["src"];
        map["table"] = ["background"];
        map["tbody"] = ["background"];
        map["td"] = ["background"];
        map["tfoot"] = ["background"];
        map["th"] = ["background"];
        map["thead"] = ["background"];
        map["tr"] = ["background"];
        map["xmp"] = ["href"];
        UriAttrs = map;
    }

    /// <summary>
    /// An element whose start tag is written and whose children are being written: the index of the
    /// next child, the qualified name for the end tag, the size of the namespace undo log before the
    /// start tag, and the indentation decisions taken when it was opened.
    /// </summary>
    private sealed class Frame
    {
        internal readonly IXdmNode element;
        internal readonly int depth;
        // null for a prefixed element written by the plain path: its name is written from the element
        internal readonly string? qName;
        internal readonly int undoMark;
        internal readonly bool indentClose;
        internal readonly bool setsSuppress;
        internal readonly bool mayIndentChildren;
        internal int next = 0;
        // Incremental writing: the start tag lacks its closing '>' until the first content arrives
        internal bool startTagOpen = false;

        internal Frame(IXdmNode element, int depth, string? qName, int undoMark, bool indentClose, bool setsSuppress, bool mayIndentChildren)
        {
            this.element = element;
            this.depth = depth;
            this.qName = qName;
            this.undoMark = undoMark;
            this.indentClose = indentClose;
            this.setsSuppress = setsSuppress;
            this.mayIndentChildren = mayIndentChildren;
        }
    }

    /// <summary>Buffered characters written to the target writer when it has one.</summary>
    internal const int FlushSize = 16 * 1024;

    private readonly SerializationParams @params;
    private readonly OutputCharset charset;
    private readonly StringBuilder sb;
    private readonly TextWriter? target;
    private readonly bool html;
    private readonly bool xhtml;
    private readonly bool html5;
    private readonly bool xml11;
    private readonly bool indent;
    // Text and attribute values need neither the character map nor Unicode normalisation
    private readonly bool directEscape;
    // The cdata-section-elements and suppress-indentation parameters name elements
    private readonly bool hasCdataElements;
    private readonly bool hasSuppressIndentation;
    // The plain path (see _writePlainStartTag) is taken for this serialization
    private readonly bool plain;
    // The number of start tags the plain path wrote, for tests
    private int plainStartTagCount = 0;
    // Output namespace scope with an undo log
    private Dictionary<string, string> scope = new();
    private readonly List<string?[]> undo = new();
    private bool suppress = false;
    private bool doctypeDone = false;
    // false only for the nodes of the adaptive method, which writes comments and PIs unchecked
    private bool checkCommentEncoding = true;
    // The elements opened by openElement, innermost first
    private readonly Stack<Frame> open = new();

    internal MarkupWriter(SerializationParams @params, OutputCharset charset, StringBuilder sb, string method)
        : this(@params, charset, sb, method, null)
    {
    }

    internal MarkupWriter(SerializationParams? @params, OutputCharset charset, StringBuilder sb, string method, TextWriter? target)
    {
        this.@params = @params!;
        this.charset = charset;
        this.sb = sb;
        this.target = target;
        this.html = SerializationParams.MethodHtml.Equals(method);
        this.xhtml = SerializationParams.MethodXhtml.Equals(method);
        this.html5 = (this.html || this.xhtml) && GetHtmlVersion(@params!, this.html).CompareTo(BigDecimal.ValueOf(5)) >= 0;
        this.xml11 = !this.html && @params!.IsXml11;
        this.indent = @params!.IsIndent;
        this.directEscape = !@params.HasCharacterMap && "none".Equals(@params.NormalizationForm);
        this.hasCdataElements = @params.AllCdataSectionElements.Count != 0;
        this.hasSuppressIndentation = @params.AllSuppressIndentation.Count != 0;
        // Decided once: what the plain path leaves out must not apply to any element
        this.plain = SerializationParams.MethodXml.Equals(method) &&
            this.directEscape &&
            !this.hasCdataElements &&
            !this.hasSuppressIndentation &&
            !this.indent;
        this.scope["xml"] = XdmConstants.NsXml;
    }

    internal bool IsPlain => this.plain;

    internal int PlainStartTagCount => this.plainStartTagCount;

    /// <summary>
    /// Decide whether a character the encoding cannot represent in a comment or processing instruction
    /// is SERE0008 (the default, Serialization 3.1 sections 5.1.3, 6.1.3 and 7.4.2) or is written as it is.
    /// The adaptive method switches the check off for the nodes it writes with the xml method, as it
    /// is meant to serialize any instance without an error (Serialization 3.1 section 10, W3C XSLT
    /// test output-0707).
    /// </summary>
    internal void SetCheckCommentEncoding(bool check)
    {
        this.checkCommentEncoding = check;
    }

    /// <summary>
    /// The HTML version that decides between the HTML5 and the older rules: the html-version parameter
    /// if set, else for the html method the version parameter if it is a decimal number, else 4. For
    /// the xhtml method the version parameter is the XML version and is not consulted.
    /// </summary>
    private static BigDecimal GetHtmlVersion(SerializationParams @params, bool htmlMethod)
    {
        if (@params.HtmlVersion != null)
            return @params.HtmlVersion.Value;
        if (htmlMethod && @params.Version != null)
            try
            {
                return BigDecimal.Parse(@params.Version.Trim());
            }
            catch (FormatException)
            {
                // fall through
            }
        return BigDecimal.ValueOf(4);
    }

    /// <summary>Append a decimal character reference <c>&amp;#n;</c>.</summary>
    private static void CharRef(StringBuilder sb, int cp)
    {
        sb.Append("&#").Append(cp).Append(';');
    }

    private static bool IsAlwaysReferenced(int cp)
    {
        return (cp >= 0x1 && cp <= 0x1F && cp != 0x9 && cp != 0xA && cp != 0xD) ||
            (cp >= 0x7F && cp <= 0x9F) ||
            cp == 0x2028;
    }

    private static bool IsXmlChar(int cp, bool xml11)
    {
        if (cp < 0x20)
            return cp == 0x9 || cp == 0xA || cp == 0xD || (xml11 && cp != 0);
        if (cp < 0xD800)
            return true;
        if (cp < 0xE000)
            return false;
        return cp != 0xFFFE && cp != 0xFFFF;
    }

    private static bool IsLiteralXmlChar(int cp, bool xml11)
    {
        if (xml11 &&
            ((cp >= 0x1 && cp <= 0x1F && cp != 0x9 && cp != 0xA && cp != 0xD) || (cp >= 0x7F && cp <= 0x9F && cp != 0x85)))
            return false;
        return IsXmlChar(cp, xml11);
    }


    private XPathException CreateSere0006(int cp, string where)
    {
        return XPathException.Of("SERE0006", "The character #x" +
            cp.ToString("x", CultureInfo.InvariantCulture).ToUpperInvariant() +
            " cannot be serialized as XML " +
            (this.xml11 ? "1.1" : "1.0") +
            where);
    }

    /// <summary>
    /// With the xml and xhtml methods: a character that is no character of the XML version of the
    /// output (see boolean)) cannot be written in any form, not even as a
    /// character reference (Serialization 3.1 section 5.1.1). Nothing is checked with the html method.
    /// </summary>
    private void CheckXmlChar(int cp)
    {
        if (!this.html && !IsXmlChar(cp, this.xml11))
            throw CreateSere0006(cp, "");
    }

    /// <summary>
    /// The common per-character tail of text and attribute escaping: characters outside the encoding
    /// become character references, and so do with the xml and xhtml methods the control characters
    /// #x1 to #x1F (XML 1.1 only), #x7F to #x9F and LINE SEPARATOR (see
    /// <c>IsAlwaysReferenced</c>), with the html method the C1 controls #x80 to #x9F.
    /// </summary>
    private void AppendChar(StringBuilder sb, int cp)
    {
        // Fast path: from U+00A0 on, only LINE SEPARATOR is one of the control
        // characters checked here, so the rest needs the encoding check only,
        // bar the few code points from U+D800 on that are no XML characters
        if (cp < 0xA0 || cp == 0x2028)
        {
            if (this.html)
            {
                if (cp >= 0x80 && cp <= 0x9F)
                {
                    CharRef(sb, cp);
                    return;
                }
            }
            else
            {
                CheckXmlChar(cp);
                if (IsAlwaysReferenced(cp))
                {
                    CharRef(sb, cp);
                    return;
                }
            }
        }
        else
            // Surrogates without their pair, U+FFFE and U+FFFF are no XML characters
            if (cp >= 0xD800 && (cp <= 0xDFFF || cp == 0xFFFE || cp == 0xFFFF))
                CheckXmlChar(cp);

        if (!this.charset.CanEncode(cp))
            CharRef(sb, cp);
        else
            if (this.html && cp == 0xA0)
                sb.Append("&nbsp;");
            else
                sb.AppendCodePoint(cp);
    }

    /// <summary>
    /// Escape text content: <c>&amp;</c>, <c>&lt;</c> and <c>&gt;</c> become entity
    /// references, CR becomes <c>&amp;#13;</c> (written as it is with the html method), and
    /// every other character goes through int).
    /// </summary>
    private void EscapeText(StringBuilder sb, string s)
    {
        var len = s.Length;
        // The start of the run of characters written as they are, not yet appended
        var runStart = 0;
        for (var i = 0; i < len;)
        {
            var c = s[i];
            // Fast path: an ASCII character without escaping extends the run, which
            // is appended in one go
            if (c < 0x80 && TextAsIs[c])
            {
                i++;
                continue;
            }
            if (runStart < i)
                sb.Append(s, runStart, i - runStart);
            var cp = s.CodePointAt(i);
            i += Arith.CharCount(cp);
            runStart = i;
            switch (cp)
            {
                case '&':
                    sb.Append("&amp;");
                    break;
                case '<':
                    sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                case '\r':
                    if (this.html)
                        sb.Append('\r');
                    else
                        sb.Append("&#13;");
                    break;
                default:
                    AppendChar(sb, cp);
                    break;
            }
        }
        if (runStart < len)
            sb.Append(s, runStart, len - runStart);
    }

    /// <summary>
    /// Write the content of an HTML <c>script</c> or <c>style</c> element with the html
    /// method, where character references are not recognised: nothing is escaped (Serialization 3.1
    /// section 7.1).
    /// </summary>
    private void EscapeRaw(StringBuilder sb, string s)
    {
        for (var i = 0; i < s.Length;)
        {
            var cp = s.CodePointAt(i);
            i += Arith.CharCount(cp);
            if (!this.charset.CanEncode(cp))
                throw XPathException.Of("SERE0008", "The character U+" +
                    cp.ToString("x", CultureInfo.InvariantCulture) +
                    " cannot be represented in the output encoding inside an HTML script or style element");
            sb.AppendCodePoint(cp);
        }
    }

    /// <summary>
    /// Write text with disable-output-escaping: written as it is, except that a character the encoding
    /// cannot represent is written as a character reference, since the request to disable output
    /// escaping is ignored for it (XSLT 3.0 section 26.2). With the xml and xhtml methods a character
    /// the XML version does not allow literally cannot be written: a character reference would not
    /// be the unescaped text that was asked for (Serialization 3.1 section 5.1.1).
    /// </summary>
    private void WriteUnescaped(StringBuilder sb, string s)
    {
        for (var i = 0; i < s.Length;)
        {
            var cp = s.CodePointAt(i);
            i += Arith.CharCount(cp);
            // Fast path: printable ASCII is allowed literally by both XML versions
            // and can be encoded by every output encoding
            if (cp >= 0x20 && cp < 0x7F)
                sb.Append((char)cp);
            else
                if (!this.html && !IsLiteralXmlChar(cp, this.xml11))
                    throw CreateSere0006(cp, " in text with disable-output-escaping");
                else
                    if (!this.charset.CanEncode(cp))
                        CharRef(sb, cp);
                    else
                        sb.AppendCodePoint(cp);
        }
    }

    /// <summary>
    /// Escape an attribute value (also used for namespace declarations): <c>&amp;</c>,
    /// <c>&lt;</c>, <c>&gt;</c>, <c>"</c>, tab, LF and CR are escaped, every other
    /// character goes through int). With the html method an
    /// ampersand directly followed by <c>{</c>, and <c>&lt;</c>, tab and LF are written as
    /// they are.
    /// </summary>
    private void EscapeAttr(StringBuilder sb, string s)
    {
        var len = s.Length;
        // The start of the run of characters written as they are, not yet appended
        var runStart = 0;
        for (var i = 0; i < len;)
        {
            var c = s[i];
            // Fast path: an ASCII character without escaping extends the run, which
            // is appended in one go
            if (c < 0x80 && AttrAsIs[c])
            {
                i++;
                continue;
            }
            if (runStart < i)
                sb.Append(s, runStart, i - runStart);
            var cp = s.CodePointAt(i);
            i += Arith.CharCount(cp);
            runStart = i;
            switch (cp)
            {
                case '&':
                    // HTML: an ampersand directly followed by '{' is not escaped
                    if (this.html && i < s.Length && s[i] == '{')
                        sb.Append('&');
                    else
                        sb.Append("&amp;");
                    break;
                case '<':
                    if (this.html)
                        sb.Append('<');
                    else
                        sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                case '"':
                    sb.Append("&#34;");
                    break;
                case '\t':
                    if (this.html)
                        sb.Append('\t');
                    else
                        sb.Append("&#9;");
                    break;
                case '\n':
                    if (this.html)
                        sb.Append('\n');
                    else
                        sb.Append("&#10;");
                    break;
                case '\r':
                    sb.Append("&#13;");
                    break;
                default:
                    AppendChar(sb, cp);
                    break;
            }
        }
        if (runStart < len)
            sb.Append(s, runStart, len - runStart);
    }

    /// <summary>
    /// Escape a URI attribute value for escape-uri-attributes (Serialization 3.1 sections 6 and 7):
    /// the value is normalised to NFC, encoded as UTF-8, and every byte outside the printable ASCII
    /// range 32 to 126 is written as <c>%HH</c> with upper-case hex digits. Spaces are kept.
    /// </summary>
    private static string EscapeUri(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value.Normalize(NormalizationForm.FormC));
        var sb = new StringBuilder(bytes.Length);
        foreach (var b in bytes)
        {
            var n = b & 0xff;
            if (n >= 32 && n <= 126)
                sb.Append((char)n);
            else
                sb.Append('%').Append(n.ToString("X2", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Whether the HTML rules apply to a node: with the html method an element in no namespace, or
    /// (HTML5) in the XHTML namespace; with the xhtml method an element in the XHTML namespace; never
    /// with the xml method.
    /// </summary>
    private bool IsHtmlElement(IXdmNode? node)
    {
        if (node == null || node.Kind != XdmNodeKind.Element)
            return false;

        var ns = node.Name!.NamespaceUri;
        if (this.html)
            return ns.Length == 0 || (this.html5 && NsXhtml.Equals(ns));
        if (this.xhtml)
            return NsXhtml.Equals(ns);
        return false;
    }

    private bool IsInline(IXdmNode? node)
    {
        return IsHtmlElement(node) && InlineElements.Contains(node!.Name!.LocalName.ToLowerInvariant());
    }

    private static bool IsWhitespace(string s)
    {
        // Unlike XmlWhitespace.isAllXmlWhitespace, the empty string counts as whitespace only
        return s.Length == 0 || XsdLexical.IsAllXmlWhitespace(s);
    }

    /// <summary>
    /// Whether indentation may add whitespace between the children of an element: not inside the HTML
    /// elements pre, script, style, title and textarea, and not if the element has a text child with
    /// non-whitespace content (mixed content).
    /// </summary>
    private bool MayIndentIn(IXdmNode element)
    {
        if (IsHtmlElement(element) &&
            FormattedElements.Contains(element.Name!.LocalName.ToLowerInvariant()))
            return false;

        for (var i = 0; i < element.ChildCount; ++i)
        {
            var child = element.GetChildAtIndex(i);
            if (child.Kind == XdmNodeKind.Text && !IsWhitespace(child.Value!))
                return false;
        }
        return true;
    }

    private static bool HasElementChildren(IXdmNode element)
    {
        for (var i = 0; i < element.ChildCount; ++i)
            if (element.GetChildAtIndex(i).Kind == XdmNodeKind.Element)
                return true;
        return false;
    }

    private static IXdmNode? LastChild(IXdmNode element)
    {
        var n = element.ChildCount;
        return n == 0 ? null : element.GetChildAtIndex(n - 1);
    }

    /// <summary>Write the buffer to the target writer.</summary>
    internal void FlushBuffer()
    {
        if (this.target != null && this.sb.Length > 0)
        {
            try
            {
                this.target.Write(this.sb);
            }
            catch (IOException ex)
            {
                throw new IOException(ex.Message, ex);
            }
            this.sb.Length = 0;
        }
    }

    /// <summary>
    /// Write the buffer to the target writer once it holds at least <c>FlushSize</c> characters;
    /// without a target writer nothing happens.
    /// </summary>
    private void FlushIfFull()
    {
        if (this.sb.Length >= FlushSize)
            FlushBuffer();
    }

    /// <summary>Append a line feed and two spaces of indentation per depth level.</summary>
    private void Newline(int depth)
    {
        this.sb.Append('\n');
        for (var i = 0; i < depth; ++i)
            this.sb.Append("  ");
    }

    /// <summary>
    /// Bind a prefix in the output namespace scope, recording the previous binding in the undo log,
    /// and append the declaration (<c>xmlns="uri"</c> for the empty prefix) to
    /// <c>aDecls</c>. An empty URI declares an undeclaration.
    /// </summary>
    private void Bind(string prefix, string uri, StringBuilder decls)
    {
        this.undo.Add(new string?[] { prefix, this.scope.GetValueOrDefault(prefix) });
        this.scope[prefix] = uri;
        decls.Append(prefix.Length == 0 ? " xmlns" : " xmlns:" + prefix).Append("=\"");
        EscapeAttr(decls, uri);
        decls.Append('"');
    }

    /// <summary>
    /// Undo the bindings recorded since the undo log had the size <c>nMark</c>, newest first,
    /// restoring the previous binding or removing a prefix that was not bound before.
    /// </summary>
    private void Unwind(int mark)
    {
        for (var i = this.undo.Count - 1; i >= mark; --i)
        {
            var entry = this.undo[i];
            this.undo.RemoveAt(i);
            if (entry[1] == null)
                this.scope.Remove(entry[0]!);
            else
                this.scope[entry[0]!] = entry[1]!;
        }
    }

    private bool IsBound(string prefix, string uri)
    {
        var cur = this.scope.GetValueOrDefault(prefix);
        return cur == null ? uri.Length == 0 : cur.Equals(uri);
    }


    private string GetPrefix(XdmQName name, bool attribute, StringBuilder decls)
    {
        var uri = name.NamespaceUri;
        var prefix = name.Prefix;
        if (attribute && prefix.Length == 0)
        {
            // Attributes need a prefix: reuse one bound to the URI
            foreach (var entry in this.scope)
                if (entry.Key.Length != 0 && entry.Value.Equals(uri))
                    return entry.Key;
            prefix = "ns0";
        }

        if (IsBound(prefix, uri))
            return prefix;

        // Avoid redefining a prefix already declared on this element
        if (this.scope.ContainsKey(prefix) &&
            decls.ToString().Contains(prefix.Length == 0 ? " xmlns=" : " xmlns:" + prefix + "=", StringComparison.Ordinal))
        {
            var @base = prefix.Length == 0 ? "ns" : prefix;
            var n = 0;
            do
            {
                prefix = @base + "_" + n++;
            } while (this.scope.ContainsKey(prefix) && !IsBound(prefix, uri));
            if (IsBound(prefix, uri))
                return prefix;
        }
        Bind(prefix, uri, decls);
        return prefix;
    }

    private static bool IsContentTypeMeta(IXdmNode node)
    {
        if (node.Kind != XdmNodeKind.Element || !"meta".Equals(node.Name!.LocalName, StringComparison.OrdinalIgnoreCase))
            return false;

        foreach (var attr in node.GetAllAttributes())
            if (!attr.Name!.HasNamespace &&
                "http-equiv".Equals(attr.Name.LocalName, StringComparison.OrdinalIgnoreCase) &&
                "content-type".Equals(attr.Value!.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }


    private string GetContentTypeValue()
    {
        var mediaType = this.@params.MediaType != null ? @params.MediaType : "text/html";
        return mediaType + "; charset=" + this.@params.Encoding;
    }

    private bool IsHead(IXdmNode? node)
    {
        return node != null &&
            node.Kind == XdmNodeKind.Element &&
            "head".Equals(node.Name!.LocalName, StringComparison.OrdinalIgnoreCase) &&
            ((this.html && !node.Name.HasNamespace) || NsXhtml.Equals(node.Name.NamespaceUri));
    }

    /// <summary>Write a start tag up to (not including) the closing '&gt;'.</summary>
    private string WriteStartTag(IXdmNode element, bool top)
    {
        var name = element.Name;
        var normalisePrefixes = this.html5 && (this.html || this.xhtml);
        var decls = new StringBuilder();
        var undeclaresDefault = false;

        // Below the top only the own declarations, as a view without copying
        var namespaces = top ? element.GetInScopeNamespaces() : element.DeclaredNamespaces;
        foreach (var entry in namespaces)
        {
            var prefix = entry.Key;
            var uri = entry.Value;
            if ("xml".Equals(prefix))
                continue;
            if (normalisePrefixes && prefix.Length != 0 && HtmlFamilyNs.Contains(uri))
                continue;
            if (uri.Length == 0)
            {
                if (prefix.Length == 0)
                {
                    // Default namespace undeclaration: handled with the element name
                    undeclaresDefault = true;
                    continue;
                }
                if (this.@params.IsUndeclarePrefixes && this.xml11 && this.scope.ContainsKey(prefix))
                    Bind(prefix, "", decls);
                continue;
            }
            if (!IsBound(prefix, uri))
                Bind(prefix, uri, decls);
        }

        string qName;
        if (!name!.HasNamespace)
        {
            if (!IsBound("", ""))
                Bind("", "", decls);
            qName = name.LocalName;
        }
        else
            if (normalisePrefixes && HtmlFamilyNs.Contains(name.NamespaceUri))
            {
                if (!IsBound("", name.NamespaceUri))
                    Bind("", name.NamespaceUri, decls);
                qName = name.LocalName;
            }
            else
            {
                var prefix = GetPrefix(name, false, decls);
                qName = prefix.Length == 0 ? name.LocalName : prefix + ":" + name.LocalName;
                // A prefixed element that undeclares the default namespace while one
                // is in scope in the output
                if (undeclaresDefault && prefix.Length != 0 && !IsBound("", ""))
                    Bind("", "", decls);
            }

        var htmlElement = IsHtmlElement(element);
        var fixContentType = (this.html || this.xhtml) &&
            this.@params.IsIncludeContentType &&
            IsHead(element.Parent) &&
            IsContentTypeMeta(element);
        var attrs = new StringBuilder();
        // The lower-case names are only needed by the HTML and XHTML methods
        var htmlRules = this.html || this.xhtml;
        var localLC = htmlRules ? name.LocalName.ToLowerInvariant() : null;
        foreach (var attr in element.GetAllAttributes())
        {
            var attrName = attr.Name;
            if (fixContentType && !attrName!.HasNamespace && "content".Equals(attrName.LocalName, StringComparison.OrdinalIgnoreCase))
                continue;
            var attrQName = attrName!.LocalName;
            if (attrName.HasNamespace)
                attrQName = GetPrefix(attrName, true, decls) + ":" + attrName.LocalName;
            var value = attr.Value;
            var attrLC = htmlRules ? attrName.LocalName.ToLowerInvariant() : null;
            if (this.html &&
                htmlElement &&
                !attrName.HasNamespace &&
                BooleanAttrs.Contains(attrLC!) &&
                value!.Equals(attrName.LocalName, StringComparison.OrdinalIgnoreCase))
            {
                attrs.Append(' ').Append(attrQName);
                continue;
            }
            attrs.Append(' ').Append(attrQName).Append("=\"");
            var uriAttrs = htmlRules ? UriAttrs.GetValueOrDefault(localLC!) : null;
            if (htmlRules &&
                htmlElement &&
                this.@params.IsEscapeUriAttributes &&
                !attrName.HasNamespace &&
                uriAttrs != null &&
                uriAttrs.Contains(attrLC!))
                EscapeAttr(attrs, EscapeUri(value!));
            else
                // Fast path: without character map and normalisation nothing but the escaping applies
                if (this.directEscape)
                    EscapeAttr(attrs, value!);
                else
                    this.charset.MapAndEscape(attrs, value!, this.EscapeAttr);
            attrs.Append('"');
        }
        if (fixContentType)
        {
            attrs.Append(" content=\"");
            this.charset.MapAndEscape(attrs, GetContentTypeValue(), this.EscapeAttr);
            attrs.Append('"');
        }
        this.sb.Append('<').Append(qName).Append(decls).Append(attrs);
        return qName;
    }

    /// <summary>
    /// The plain path of a start tag: for a serialization that takes it (see <c>IsPlain</c>: the
    /// xml method without character map, Unicode normalisation, cdata-section-elements,
    /// suppress-indentation and indentation, decided once) the start tag of an element below the top
    /// level is written straight into the buffer, up to (not including) the closing '&gt;': the name
    /// as the element has it, the namespace declarations of the element as the general path binds
    /// them, and the attributes in their order, read by index and escaped in place. No temporary
    /// buffer, no copy of the attribute list, none of the html and xhtml tests. This gives the same
    /// characters as boolean) as long as neither the element name nor
    /// an attribute name needs a declaration or a prefix of the serializer's choice; if one does, what
    /// was written and bound is taken back and <c>false</c> returned, so that the general path
    /// writes the start tag. On an error the written part is taken back too, as the general path
    /// writes nothing of a start tag before it is complete.
    /// </summary>
    private bool WritePlainStartTag(IXdmNode element)
    {
        var name = element.Name;
        var start = this.sb.Length;
        var undoMark = this.undo.Count;
        try
        {
            this.sb.Append('<');
            if (name!.HasPrefix)
                this.sb.Append(name.Prefix).Append(':');
            this.sb.Append(name.LocalName);

            // The own declarations as the general path binds them, written in place
            var undeclaresDefault = false;
            if (element.HasDeclaredNamespaces)
                foreach (var entry in element.DeclaredNamespaces)
                {
                    var prefix = entry.Key;
                    var uri = entry.Value;
                    if ("xml".Equals(prefix))
                        continue;
                    if (uri.Length == 0)
                    {
                        if (prefix.Length == 0)
                            undeclaresDefault = true;
                        else
                            if (this.@params.IsUndeclarePrefixes && this.xml11 && this.scope.ContainsKey(prefix))
                                Bind(prefix, "", this.sb);
                        continue;
                    }
                    if (!IsBound(prefix, uri))
                        Bind(prefix, uri, this.sb);
                }

            // The name as written must be bound now, else the general path declares it
            bool nameBound;
            if (name.HasNamespace)
                nameBound = IsBound(name.Prefix, name.NamespaceUri) &&
                    (!undeclaresDefault || !name.HasPrefix || IsBound("", ""));
            else
                nameBound = !name.HasPrefix && IsBound("", "");
            if (!nameBound)
            {
                this.sb.Length = start;
                Unwind(undoMark);
                return false;
            }

            var attrCount = element.AttributeCount;
            for (var i = 0; i < attrCount; ++i)
            {
                var attr = element.GetAttributeAtIndex(i);
                var attrName = attr.Name;
                this.sb.Append(' ');
                if (attrName!.HasNamespace)
                {
                    // An unprefixed or unbound attribute name gets a prefix of the general path's choice
                    if (!attrName.HasPrefix || !IsBound(attrName.Prefix, attrName.NamespaceUri))
                    {
                        this.sb.Length = start;
                        Unwind(undoMark);
                        return false;
                    }
                    this.sb.Append(attrName.Prefix).Append(':');
                }
                this.sb.Append(attrName.LocalName).Append("=\"");
                EscapeAttr(this.sb, attr.Value!);
                this.sb.Append('"');
            }
        }
        catch (XPathException)
        {
            this.sb.Length = start;
            throw;
        }
        this.plainStartTagCount++;
        return true;
    }


    private string GetContentTypeMeta()
    {
        var sb = new StringBuilder("<meta http-equiv=\"Content-Type\" content=\"");
        this.charset.MapAndEscape(sb, GetContentTypeValue(), this.EscapeAttr);
        sb.Append(this.xhtml ? "\" />" : "\">");
        return sb.ToString();
    }

    private bool HeadNeedsMeta(IXdmNode element)
    {
        if ((this.html || this.xhtml) && this.@params.IsIncludeContentType && IsHead(element))
        {
            foreach (var child in element.GetAllChildren())
                if (IsContentTypeMeta(child))
                    return false;
            return true;
        }
        return false;
    }


    private static XdmQName PlainName(XdmQName name)
    {
        return name.HasPrefix ? new XdmQName(name.NamespaceUri, name.LocalName) : name;
    }

    /// <summary>
    /// Write text as CDATA sections (cdata-section-elements). The text is normalised; a
    /// <c>]]&gt;</c> inside is split over two sections, and a character the encoding cannot
    /// represent ends the current section and is written as a character reference between sections
    /// (Serialization 3.1 section 5.1.5). The same holds for the characters that must be character
    /// references to survive the round trip (section 5): CR and those of
    /// <c>IsAlwaysReferenced</c>. The character map is not applied.
    /// </summary>
    private void WriteCData(string text)
    {
        var s = this.charset.Normalize(text);
        var run = new StringBuilder();
        for (var i = 0; i < s.Length;)
        {
            var cp = s.CodePointAt(i);
            i += Arith.CharCount(cp);
            // Fast path: a printable ASCII character is always written as it is
            bool asIs;
            if (cp >= 0x20 && cp < 0x7F)
                asIs = true;
            else
            {
                CheckXmlChar(cp);
                asIs = cp != 0xD && !IsAlwaysReferenced(cp) && this.charset.CanEncode(cp);
            }
            if (!asIs)
            {
                if (run.Length > 0)
                {
                    this.sb.Append("<![CDATA[").Append(run.ToString().Replace("]]>", "]]]]><![CDATA[>")).Append("]]>");
                    run.Length = 0;
                }
                CharRef(this.sb, cp);
            }
            else
                run.AppendCodePoint(cp);
        }
        if (run.Length > 0 || s.Length == 0)
            this.sb.Append("<![CDATA[").Append(run.ToString().Replace("]]>", "]]]]><![CDATA[>")).Append("]]>");
    }

    /// <summary>
    /// Write text content: nothing for the empty string; as CDATA if the parent is in
    /// cdata-section-elements (not with the html method); unescaped for the content of an HTML
    /// <c>script</c> or <c>style</c> element with the html method (SERE0008 for a
    /// character the encoding cannot represent); escaped otherwise. Character map and normalisation
    /// are applied in the last two cases.
    /// </summary>
    private void WriteText(string text, IXdmNode? parent)
    {
        if (text.Length == 0)
            return;
        // Fast path: without cdata-section-elements no name is looked up (and no unprefixed copy made)
        if (parent != null && this.hasCdataElements && !this.html && this.@params.IsCdataSectionElement(PlainName(parent.Name!)))
        {
            WriteCData(text);
            return;
        }
        if (this.html &&
            parent != null &&
            IsHtmlElement(parent) &&
            ("script".Equals(parent.Name!.LocalName, StringComparison.OrdinalIgnoreCase) ||
            "style".Equals(parent.Name.LocalName, StringComparison.OrdinalIgnoreCase)))
        {
            this.charset.MapAndEscape(this.sb, text, this.EscapeRaw);
            return;
        }
        // Fast path: without character map and normalisation nothing but the escaping applies
        if (this.directEscape)
            EscapeText(this.sb, text);
        else
            this.charset.MapAndEscape(this.sb, text, this.EscapeText);
    }

    /// <summary>
    /// Append the target or data of a processing instruction or the content of a comment, where
    /// neither XML nor HTML recognises character references: written as it is.
    /// </summary>
    private void AppendUnreferenced(string s, string context)
    {
        for (var i = 0; i < s.Length;)
        {
            var cp = s.CodePointAt(i);
            i += Arith.CharCount(cp);
            // Fast path: printable ASCII is allowed literally by both XML versions
            // and can be encoded by every output encoding (OutputCharset.canEncode)
            if (cp >= 0x20 && cp < 0x7F)
                continue;
            if (!this.html && !IsLiteralXmlChar(cp, this.xml11))
                throw CreateSere0006(cp, " inside " + context);
            if (this.checkCommentEncoding && cp >= 0x80 && !this.charset.CanEncode(cp))
                throw XPathException.Of("SERE0008", "The character U+" +
                    cp.ToString("x", CultureInfo.InvariantCulture) +
                    " cannot be represented in the output encoding inside " +
                    context);
        }
        this.sb.Append(s);
    }

    /// <summary>
    /// Write a text, comment or processing instruction node; other node kinds are ignored. Text with
    /// disable-output-escaping is written as it is, bar the characters the encoding cannot represent
    /// (see String)). Comments and processing instructions are
    /// written without any escaping; a character the encoding cannot represent there is SERE0008 (see
    /// String)). A processing instruction ends with
    /// <c>&gt;</c> instead of <c>?&gt;</c> with the html method.
    /// </summary>
    private void WriteLeaf(IXdmNode node, IXdmNode? parent)
    {
        switch (node.Kind)
        {
            case XdmNodeKind.Text:
                if (node.DisableOutputEscaping)
                    WriteUnescaped(this.sb, node.Value!);
                else
                    WriteText(node.Value!, parent);
                break;
            case XdmNodeKind.Comment:
                this.sb.Append("<!--");
                AppendUnreferenced(node.Value!, "a comment");
                this.sb.Append("-->");
                break;
            case XdmNodeKind.ProcessingInstruction:
                this.sb.Append("<?");
                AppendUnreferenced(node.Name!.LocalName, "a processing instruction");
                if (node.Value!.Length != 0)
                {
                    this.sb.Append(' ');
                    AppendUnreferenced(node.Value, "a processing instruction");
                }
                this.sb.Append(this.html ? ">" : "?>");
                break;
            default:
                break;
        }
    }

    private bool IsSuppressed(IXdmNode element)
    {
        // Fast path: without suppress-indentation no name is looked up (and no unprefixed copy made)
        return this.hasSuppressIndentation && this.@params.IsSuppressIndentation(PlainName(element.Name!));
    }

    /// <summary>
    /// Finish the start tag of an element without children (written up to, not including, the closing
    /// '&gt;') as the output method writes an empty element: with a Content-Type <c>meta</c>
    /// element as only content if one is given; with the html method an HTML element as start tag only
    /// (void element) or start and end tag; with the xhtml method an HTML element as
    /// <c>&lt;br /&gt;</c> (void element) or start and end tag; anything else as empty-element
    /// tag.
    /// </summary>
    private void FinishEmptyElement(IXdmNode element, string? qName, string? meta)
    {
        if (meta != null)
            this.sb.Append('>').Append(meta).Append("</").Append(qName).Append('>');
        else
            if (this.html && IsHtmlElement(element))
            {
                if (VoidElements.Contains(element.Name!.LocalName.ToLowerInvariant()))
                    this.sb.Append('>');
                else
                    this.sb.Append("></").Append(qName).Append('>');
            }
            else
                if (this.xhtml && (IsHtmlElement(element) || (this.html5 && !element.Name!.HasNamespace)))
                {
                    if (VoidElements.Contains(element.Name!.LocalName.ToLowerInvariant()))
                        this.sb.Append(" />");
                    else
                        this.sb.Append("></").Append(qName).Append('>');
                }
                else
                    this.sb.Append("/>");
    }

    /// <summary>
    /// Open an element: write its start tag and either finish it (no children) or return a frame for
    /// its children. With <c>bForceOpen</c> the element is treated as having children although
    /// it has none yet (its content is written incrementally): unless a Content-Type
    /// <c>meta</c> element is added, its start tag is left without the closing '&gt;', which
    /// <c>CompleteStartTag</c> adds before the first content and <c>CloseElement</c> turns
    /// into the form of an empty element if no content came.
    /// </summary>
    private Frame? OpenElementImpl(IXdmNode element, int depth, IXdmNode? prev, bool parentMayIndent, bool top, bool forceOpen)
    {
        var triggersSuppress = !this.suppress && IsSuppressed(element);
        var indentClose = this.indent &&
            !this.suppress &&
            !triggersSuppress &&
            HasElementChildren(element) &&
            MayIndentIn(element) &&
            !IsInline(LastChild(element));
        if (this.indent && !this.suppress && depth > 0 && parentMayIndent && !IsInline(element) && !IsInline(prev))
            Newline(depth);
        var mark = this.undo.Count;
        string? qName;
        // Fast path: the plain path writes the start tag in place; the end tag
        // of a prefixed element is then written from the element's name
        if (this.plain && !top && WritePlainStartTag(element))
            qName = element.Name!.HasPrefix ? null : element.Name.LocalName;
        else
            qName = WriteStartTag(element, top);
        var meta = this.plain ? null : HeadNeedsMeta(element) ? GetContentTypeMeta() : null;
        if (!forceOpen && element.ChildCount == 0)
        {
            FinishEmptyElement(element, qName, meta);
            Unwind(mark);
            return null;
        }
        var leaveOpen = forceOpen && meta == null;
        if (!leaveOpen)
        {
            this.sb.Append('>');
            if (meta != null)
                this.sb.Append(meta);
        }
        if (triggersSuppress)
            this.suppress = true;
        var ret = new Frame(element, depth, qName, mark, indentClose, triggersSuppress, this.indent && MayIndentIn(element));
        ret.startTagOpen = leaveOpen;
        return ret;
    }

    /// <summary>
    /// Write the end tag of an element opened by
    /// boolean), preceded by a line
    /// break if indentation decided so, drop the namespace bindings of its start tag and end the
    /// suppress-indentation region the element started. An element opened incrementally that got no
    /// content is finished as an empty element instead (see
    /// String)), as the plain serializer writes it.
    /// </summary>
    private void CloseElementImpl(Frame frame)
    {
        if (frame.startTagOpen)
            FinishEmptyElement(frame.element, frame.qName, null);
        else
        {
            if (frame.indentClose)
                Newline(frame.depth);
            this.sb.Append("</");
            if (frame.qName != null)
                this.sb.Append(frame.qName);
            else
            {
                // A prefixed element of the plain path: the name as the element has it
                var name = frame.element.Name;
                this.sb.Append(name!.Prefix).Append(':').Append(name.LocalName);
            }
            this.sb.Append('>');
        }
        Unwind(frame.undoMark);
        if (frame.setsSuppress)
            this.suppress = false;
    }

    /// <summary>
    /// Write an element with its subtree, iteratively with an explicit stack of frames, so that the
    /// depth of the tree is not limited by the Java stack. The buffer is moved to the target writer
    /// when it is full.
    /// </summary>
    private void WriteElement(IXdmNode root, IXdmNode? prev, int depth, bool parentMayIndent, bool top)
    {
        var stack = new Stack<Frame>();
        var rootFrame = OpenElementImpl(root, depth, prev, parentMayIndent, top, false);
        if (rootFrame != null)
            stack.Push(rootFrame);
        while (stack.Count != 0)
        {
            FlushIfFull();
            var frame = stack.Peek();
            var element = frame.element;
            if (frame.next >= element.ChildCount)
            {
                stack.Pop();
                CloseElementImpl(frame);
                continue;
            }
            var index = frame.next++;
            var child = element.GetChildAtIndex(index);
            if (child.Kind == XdmNodeKind.Element)
            {
                var childFrame = OpenElementImpl(child, frame.depth + 1, index > 0 ? element.GetChildAtIndex(index - 1) : null, frame.mayIndentChildren, false, false);
                if (childFrame != null)
                    stack.Push(childFrame);
            }
            else
                WriteLeaf(child, element);
        }
    }

    /// <summary>Write a top-level element with its subtree at depth 0.</summary>
    private void WriteElement(IXdmNode root, IXdmNode? prev)
    {
        WriteElement(root, prev, 0, true, true);
    }


    private static string Quote(string s)
    {
        if (s.IndexOf('"') < 0)
            return "\"" + s + "\"";
        if (s.IndexOf('\'') >= 0)
            throw XPathException.Of("SEPM0016", "The value '" + s + "' contains both an apostrophe and a quotation mark");
        return "'" + s + "'";
    }

    /// <summary>
    /// Write the document type declaration before the first top-level element. With the html method:
    /// if doctype-public or doctype-system is set, <c>&lt;!DOCTYPE html</c> (HTML5: the
    /// element's local name) with PUBLIC and optional system literal or SYSTEM; otherwise, for HTML5
    /// and a first element <c>html</c> in no namespace, <c>&lt;!DOCTYPE
    /// html&gt;</c>. With xml and xhtml: if doctype-system is set, the element's lexical name with
    /// PUBLIC (if doctype-public is set too) or SYSTEM; otherwise, for xhtml with HTML5 and a first
    /// element <c>html</c> in the XHTML namespace, <c>&lt;!DOCTYPE
    /// html&gt;</c>. doctype-public alone is ignored with xml and xhtml.
    /// </summary>
    private void WriteDoctype(IXdmNode firstElement)
    {
        var system = this.@params.DoctypeSystem;
        var @public = this.@params.DoctypePublic;
        var local = firstElement.Name!.LocalName;
        if (this.html)
        {
            if (system != null || @public != null)
            {
                this.sb.Append("<!DOCTYPE ").Append(this.html5 ? local : "html");
                if (@public != null)
                {
                    this.sb.Append(" PUBLIC ").Append(Quote(@public));
                    if (system != null)
                        this.sb.Append(' ').Append(Quote(system));
                }
                else
                    this.sb.Append(" SYSTEM ").Append(Quote(system!));
                this.sb.Append('>');
            }
            else
                if (this.html5 && "html".Equals(local, StringComparison.OrdinalIgnoreCase) && !firstElement.Name.HasNamespace)
                    this.sb.Append("<!DOCTYPE ").Append(local).Append('>');
            return;
        }
        if (system != null)
        {
            var qName = firstElement.Name.LexicalName;
            this.sb.Append("<!DOCTYPE ").Append(qName);
            if (@public != null)
                this.sb.Append(" PUBLIC ").Append(Quote(@public)).Append(' ').Append(Quote(system));
            else
                this.sb.Append(" SYSTEM ").Append(Quote(system));
            this.sb.Append('>');
        }
        else
            if (this.xhtml &&
            this.html5 &&
            "html".Equals(local, StringComparison.OrdinalIgnoreCase) &&
            NsXhtml.Equals(firstElement.Name.NamespaceUri))
                this.sb.Append("<!DOCTYPE ").Append(local).Append('>');
    }

    /// <summary>
    /// Write the document type declaration before the first top-level element; later top-level
    /// elements get none.
    /// </summary>
    private void BeforeTopLevelElement(IXdmNode element)
    {
        if (!this.doctypeDone)
        {
            WriteDoctype(element);
            this.doctypeDone = true;
        }
    }

    /// <summary>Write the XML declaration, if the parameters ask for one.</summary>
    internal void WriteDeclaration()
    {
        if (!this.html && !this.@params.IsOmitXmlDeclaration)
        {
            this.sb.Append("<?xml version=\"").Append(this.xml11 ? "1.1" : "1.0").Append("\" encoding=\"");
            this.sb.Append(this.@params.Encoding).Append('"');
            if (!SerializationParams.StandaloneOmit.Equals(this.@params.Standalone))
                this.sb.Append(" standalone=\"").Append(this.@params.Standalone).Append('"');
            this.sb.Append("?>");
        }
    }

    /// <summary>Write the normalised sequence.</summary>
    internal void Write(List<object> items)
    {
        WriteDeclaration();
        object? prev = null;
        foreach (var item in items)
        {
            FlushIfFull();
            if (item is string text)
                WriteText(text, null);
            else
            {
                var node = (IXdmNode)item;
                if (node.Kind == XdmNodeKind.Element)
                {
                    BeforeTopLevelElement(node);
                    WriteElement(node, prev is IXdmNode prevNode ? prevNode : null);
                }
                else
                    WriteLeaf(node, null);
            }
            prev = item;
        }
    }

    /// <summary>
    /// Incremental writing: add the closing '&gt;' to the start tag of the innermost open element if
    /// it still lacks it, as content follows now. Any written node counts as content, as a child does
    /// for the plain serializer.
    /// </summary>
    private void CompleteStartTag()
    {
        var parent = this.open.TryPeek(out var top) ? top : null;
        if (parent != null && parent.startTagOpen)
        {
            this.sb.Append('>');
            parent.startTagOpen = false;
        }
    }

    /// <summary>
    /// Incremental writing: write the start tag of an element whose content follows through
    /// <c>WriteNode</c> and <c>OpenElement</c>, and which is closed by
    /// <c>CloseElement</c>. The closing '&gt;' of the start tag is only written with the first
    /// content, so that an element closed without content gets the form of an empty element. The element is a child of the innermost open element, or a top-level
    /// node if none is open. Its name, attributes and namespaces must be final. Indentation is not
    /// supported.
    /// </summary>
    internal void OpenElement(IXdmNode element)
    {
        CompleteStartTag();
        var parent = this.open.TryPeek(out var top) ? top : null;
        if (parent == null)
            BeforeTopLevelElement(element);
        var frame = OpenElementImpl(element, parent == null ? 0 : parent.depth + 1, null, parent == null || parent.mayIndentChildren, parent == null, true);
        this.open.Push(frame!);
    }

    /// <summary>Incremental writing: write the end tag of the innermost open element.</summary>
    internal void CloseElement()
    {
        if (this.open.Count == 0)
            throw new InvalidOperationException("No element is open");
        CloseElementImpl(this.open.Pop());
    }

    /// <summary>
    /// Incremental writing: write a complete node as the next child of the innermost open element, or
    /// as a top-level node if none is open.
    /// </summary>
    internal void WriteNode(IXdmNode node)
    {
        CompleteStartTag();
        var parent = this.open.TryPeek(out var top) ? top : null;
        if (node.Kind == XdmNodeKind.Element)
        {
            if (parent == null)
            {
                BeforeTopLevelElement(node);
                WriteElement(node, null);
            }
            else
                WriteElement(node, null, parent.depth + 1, parent.mayIndentChildren, false);
        }
        else
            WriteLeaf(node, parent == null ? null : parent.element);
    }
}
