// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Xdm;

namespace Xena.XPath.Serialize;

/// <summary>
/// Serializes a result tree piece by piece while it is built: complete nodes
/// are written with <c>WriteNode</c>, an element whose content is
/// still to come is opened with <c>StartElement</c> and closed with
/// <c>EndElement</c>. Fed with the children of a document node in order,
/// it writes the same characters as
/// SerializationParams)
/// for that document node.
/// <para/>
/// Only parameter sets whose output does not depend on content not seen yet
/// are supported (<c>IsSupported</c>). The caller must
/// fix the namespaces of the nodes (namespace fixup) before they are written,
/// and does the whole-tree checks of the output method itself.
/// </summary>
public sealed class XdmIncrementalSerializer
{
    private readonly SerializationParams @params;
    private readonly OutputCharset charset;
    private readonly TextWriter? writer;
    private readonly StringBuilder sb = new StringBuilder();
    // null for the text method, which writes no markup
    private readonly MarkupWriter? markup;
    private bool begun;
    private int open;

    /// <summary>Create an incremental serialiser that writes to a writer.</summary>
    public XdmIncrementalSerializer(SerializationParams @params, TextWriter? writer)
    {
        ArgumentNullException.ThrowIfNull(@params);
        ArgumentNullException.ThrowIfNull(writer);
        if (!(IsSupported(@params)))
            throw new ArgumentException("The serialization parameters need the complete result");
        CheckParams(@params);
        this.@params = @params;
        this.charset = new OutputCharset(@params);
        this.writer = writer;
        var method = @params.Method;
        this.markup = SerializationParams.MethodText.Equals(method) ? null
            : new MarkupWriter(@params, this.charset, this.sb, method, writer);
    }

    /// <summary>
    /// Decide whether a parameter set can be served incrementally. Rejected is
    /// everything that needs the complete result before the first character can
    /// be written: indentation and an item separator (they depend on what comes
    /// next), a doctype-system or standalone declaration with the xml and xhtml
    /// methods (SEPM0004 counts the top-level elements), the Content-Type
    /// <c>meta</c> element of the html and xhtml methods (it depends on
    /// the children of <c>head</c>), and, for the text method, a character
    /// map or Unicode normalisation (applied to the result as a whole there).
    /// The json and adaptive methods serialize values, not a tree.
    /// </summary>
    public static bool IsSupported(SerializationParams @params)
    {
        ArgumentNullException.ThrowIfNull(@params);
        if (@params.IsIndent || @params.ItemSeparator != null)
            return false;
        switch (@params.Method)
        {
            case SerializationParams.MethodXml:
                return SerializationParams.StandaloneOmit.Equals(@params.Standalone) && @params.DoctypeSystem == null;
            case SerializationParams.MethodXhtml:
                return SerializationParams.StandaloneOmit.Equals(@params.Standalone) &&
                    @params.DoctypeSystem == null &&
                              !@params.IsIncludeContentType;
            case SerializationParams.MethodHtml:
                return !@params.IsIncludeContentType;
            case SerializationParams.MethodText:
                return !@params.HasCharacterMap && "none".Equals(@params.NormalizationForm);
            default:
                return false;
        }
    }

    /// <summary>Check the parameters as the constructor does, without writing anything.</summary>
    public static void CheckParams(SerializationParams @params)
    {
        ArgumentNullException.ThrowIfNull(@params);
        XdmSerializer.CheckParams(@params);
        new OutputCharset(@params);
    }

    /// <summary>
    /// Write the buffer to the writer (and flush it) once it holds at least
    /// MarkupWriter.FLUSH_SIZE characters.
    /// </summary>
    private void FlushIfFull()
    {
        if (this.sb.Length >= MarkupWriter.FlushSize)
            Flush();
    }

    /// <summary>
    /// Write the prolog once, before the first output: the byte order mark (as
    /// U+FEFF) if requested and, for the markup methods, the XML declaration if
    /// the parameters ask for one. Later calls do nothing.
    /// </summary>
    private void Begin()
    {
        if (this.begun)
            return;
        this.begun = true;
        if (this.@params.IsByteOrderMark)
            this.sb.Append('﻿');
        if (this.markup != null)
            this.markup.WriteDeclaration();
    }

    /// <summary>
    /// Write a complete node as the next child of the innermost open element,
    /// or as a top-level node if none is open.
    /// </summary>
    public void WriteNode(IXdmNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        Begin();
        if (this.markup != null)
            this.markup.WriteNode(node);
        else
            if (node.Kind == XdmNodeKind.Element || node.Kind == XdmNodeKind.Text)
                XdmSerializer.AppendTextMethod(this.sb, node.StringValue, this.charset);
        FlushIfFull();
    }

    /// <summary>
    /// Write the start tag of an element whose children follow. Its name,
    /// attributes and namespaces must be final, its namespaces fixed. If
    /// <c>EndElement</c> follows without content, the element is written as
    /// the plain serializer writes an empty element (e.g. <c>&lt;a/&gt;</c>
    /// with the xml method).
    /// </summary>
    public void StartElement(IXdmNode element)
    {
        if (!(element.Kind == XdmNodeKind.Element))
            throw new ArgumentException("Not an element");
        Begin();
        if (this.markup != null)
            this.markup.OpenElement(element);
        this.open++;
        FlushIfFull();
    }

    /// <summary>Write the end tag of the innermost element opened by startElement.</summary>
    public void EndElement()
    {
        if (this.open == 0)
            throw new InvalidOperationException("No element is open");
        this.open--;
        if (this.markup != null)
            this.markup.CloseElement();
        FlushIfFull();
    }

    /// <summary>Write what is buffered to the writer and flush it.</summary>
    public void Flush()
    {
        try
        {
            if (this.sb.Length > 0)
            {
                this.writer!.Write(this.sb);
                this.sb.Length = 0;
            }
            this.writer!.Flush();
        }
        catch (IOException ex)
        {
            throw new IOException(ex.Message, ex);
        }
    }

    /// <summary>
    /// Finish the output: write the prolog if nothing was written yet and flush
    /// the writer.
    /// </summary>
    public void Finish()
    {
        if (this.open > 0)
            throw new InvalidOperationException(this.open + " elements are still open");
        Begin();
        Flush();
    }
}
