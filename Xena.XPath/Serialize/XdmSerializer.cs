// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Fn;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Serialize;

/// <summary>
/// Serializes XDM sequences (Serialization 3.1) with the output methods xml,
/// xhtml, html, text, json and adaptive. The result is a Java string; the
/// encoding parameter only decides which characters are written as character
/// references or escapes.
/// </summary>
public sealed class XdmSerializer
{
    private static readonly XdmSerializer Instance = new XdmSerializer();

    private XdmSerializer()
    {}

    /// <summary>
    /// Check the parameter combinations that are errors before anything is
    /// written. Only the xml and xhtml methods are checked; for the other methods
    /// nothing happens.
    /// </summary>
    internal static void CheckParams(SerializationParams @params)
    {
        var method = @params.Method;
        var xmlLike = SerializationParams.MethodXml.Equals(method) ||
            SerializationParams.MethodXhtml.Equals(method);
        var version = @params.Version;
        if (xmlLike && version != null && !"1.0".Equals(version) && !"1.1".Equals(version))
            throw XPathException.Of("SESU0013", "Unsupported XML version '" + version + "'");
        if (xmlLike && @params.IsOmitXmlDeclaration)
        {
            if (!SerializationParams.StandaloneOmit.Equals(@params.Standalone))
                throw XPathException.Of("SEPM0009", "standalone requires an XML declaration");
            if (version != null && !"1.0".Equals(version) && @params.DoctypeSystem != null)
                throw XPathException.Of("SEPM0009", "XML version " + version + " with doctype-system requires an XML declaration");
        }
        if (xmlLike && @params.IsUndeclarePrefixes && !@params.IsXml11)
            throw XPathException.Of("SEPM0010", "undeclare-prefixes requires XML version 1.1");
    }

    /// <summary>
    /// Move the collected text, if any, as one string to the output list and
    /// clear the buffer. Nothing is added for an empty buffer.
    /// </summary>
    private static void FlushText(StringBuilder text, List<object> @out)
    {
        if (text.Length > 0)
            @out.Add(text.ToString());
        text.Length = 0;
    }

    /// <summary>
    /// Sequence normalisation (Serialization 3.1 section 2) for the xml, xhtml,
    /// html and text methods.
    /// </summary>
    internal static List<object> Normalize(XdmSequence seq, string? itemSeparator)
    {
        var flat = seq.IsEmpty ? XdmSequence.Of(XdmAtomic.String("")) : FnArray.Flatten(seq);
        var ret = new List<object>();
        var text = new StringBuilder();
        var prevString = false;
        for (var i = 0; i < flat.Count; ++i)
        {
            var item = flat[i];
            if (i > 0)
            {
                if (itemSeparator != null)
                    text.Append(itemSeparator);
                else
                    if (prevString && item is XdmAtomic)
                        text.Append(' ');
            }
            prevString = false;
            if (item is XdmAtomic atomic)
            {
                text.Append(atomic.Lexical);
                prevString = true;
            }
            else
                if (item is IXdmNode node)
                {
                    switch (node.Kind)
                    {
                        case XdmNodeKind.Attribute:
                        case XdmNodeKind.Namespace:
                            throw XPathException.Of("SENR0001", "An attribute or namespace node cannot be serialized on its own");
                        case XdmNodeKind.Text:
                            if (node.DisableOutputEscaping)
                            {
                                // Kept as a node, so that the writer does not escape it
                                FlushText(text, ret);
                                ret.Add(node);
                            }
                            else
                                text.Append(node.Value);
                            break;
                        case XdmNodeKind.Document:
                            foreach (var child in node.GetAllChildren())
                            {
                                if (child.Kind == XdmNodeKind.Text && !child.DisableOutputEscaping)
                                    text.Append(child.Value);
                                else
                                {
                                    FlushText(text, ret);
                                    ret.Add(child);
                                }
                            }
                            break;
                        default:
                            FlushText(text, ret);
                            ret.Add(node);
                            break;
                    }
                }
                else
                    throw XPathException.Of("SENR0001", "A function item cannot be serialized with this output method");
        }
        FlushText(text, ret);
        return ret;
    }

    /// <summary>
    /// Append text with the rules of the text output method: the character map
    /// and normalisation are applied, every other character is written as it is.
    /// </summary>
    internal static void AppendTextMethod(StringBuilder sb, string s, OutputCharset charset)
    {
        charset.MapAndEscape(sb, s, (target, run) => {
            for (var i = 0; i < run.Length;)
            {
                var cp = run.CodePointAt(i);
                i += Arith.CharCount(cp);
                if (!charset.CanEncode(cp))
                    throw XPathException.Of("SERE0008", "The character U+" +
                        cp.ToString("x", CultureInfo.InvariantCulture) +
                        " cannot be represented in the output encoding");
                target.AppendCodePoint(cp);
            }
        });
    }

    /// <summary>
    /// The text output method (Serialization 3.1 section 8) on a normalised
    /// sequence: the strings and the string values of element and text nodes are
    /// concatenated, comments and processing instructions are dropped, and the
    /// result goes through <c>AppendTextMethod</c>.
    /// </summary>
    private static string SerializeText(List<object> items, OutputCharset charset)
    {
        var raw = new StringBuilder();
        foreach (var item in items)
            if (item is string text)
                raw.Append(text);
            else
            {
                var node = (IXdmNode)item;
                if (node.Kind == XdmNodeKind.Element || node.Kind == XdmNodeKind.Text)
                    raw.Append(node.StringValue);
            }
        var ret = new StringBuilder(raw.Length);
        AppendTextMethod(ret, raw.ToString(), charset);
        return ret.ToString();
    }

    /// <summary>
    /// Append a JSON string literal with the escaping of the JSON output method
    /// (also used by fn:xml-to-json).
    /// </summary>
    public static void AppendJsonString(StringBuilder sb, string s)
    {
        JsonWriter.AppendString(sb, s, null, false);
    }

    /// <summary>
    /// Check the parameters, write the byte order mark (as U+FEFF) if requested
    /// and dispatch to the writer of the output method. The xml, xhtml, html and
    /// text methods work on the normalised sequence (see <c>Normalize</c>),
    /// json and adaptive on the raw sequence.
    /// </summary>
    private static void SerializeImpl(XdmSequence seq, SerializationParams @params, StringBuilder sb, TextWriter? target, bool checkCommentEncoding)
    {
        ArgumentNullException.ThrowIfNull(seq);
        ArgumentNullException.ThrowIfNull(@params);
        CheckParams(@params);
        var charset = new OutputCharset(@params);
        if (@params.IsByteOrderMark)
            sb.Append('\uFEFF');
        var method = @params.Method;
        switch (method)
        {
            case SerializationParams.MethodJson:
                new JsonWriter(@params, charset, sb).Write(seq);
                break;
            case SerializationParams.MethodAdaptive:
                new AdaptiveWriter(@params, charset, sb).Write(seq);
                break;
            case SerializationParams.MethodText:
                sb.Append(SerializeText(Normalize(seq, @params.ItemSeparator), charset));
                break;
            case SerializationParams.MethodXml:
            case SerializationParams.MethodXhtml:
            case SerializationParams.MethodHtml:
            {
                var markup = new MarkupWriter(@params, charset, sb, method, target);
                markup.SetCheckCommentEncoding(checkCommentEncoding);
                markup.Write(Normalize(seq, @params.ItemSeparator));
                break;
            }
            default:
                throw XPathException.Of("SEPM0016", "Unsupported serialization method '" + method + "'");
        }
    }

    /// <summary>Serialize a sequence.</summary>
    public static string Serialize(XdmSequence seq, SerializationParams @params)
    {
        var sb = new StringBuilder();
        SerializeImpl(seq, @params, sb, null, true);
        return sb.ToString();
    }

    /// <summary>
    /// Serialize a node for the adaptive method, which writes it with the xml method: as
    /// SerializationParams), but a character the encoding cannot
    /// represent in a comment or processing instruction is written as it is instead of raising
    /// SERE0008, as the adaptive method is meant to serialize any instance without an error
    /// (Serialization 3.1 section 10).
    /// </summary>
    internal static string SerializeForAdaptive(XdmSequence seq, SerializationParams @params)
    {
        var sb = new StringBuilder();
        SerializeImpl(seq, @params, sb, null, false);
        return sb.ToString();
    }

    /// <summary>
    /// Serialize a sequence to a writer. The characters are the same as those
    /// SerializationParams) returns; the xml,
    /// xhtml and html methods write them in pieces, the others at the end. The
    /// writer is flushed but not closed. On an error, part of the output may
    /// have been written.
    /// </summary>
    public static void Serialize(XdmSequence seq, SerializationParams @params, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        var sb = new StringBuilder();
        SerializeImpl(seq, @params, sb, writer, true);
        try
        {
            writer.Write(sb);
            writer.Flush();
        }
        catch (IOException ex)
        {
            throw new IOException(ex.Message, ex);
        }
    }

    /// <summary>Get the Java charset for the encoding parameter.</summary>
    public static Encoding GetEncodingCharset(SerializationParams @params)
    {
        ArgumentNullException.ThrowIfNull(@params);
        return OutputCharset.GetCharset(@params);
    }
}
