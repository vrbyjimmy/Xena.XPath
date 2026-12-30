// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Serialize;

/// <summary>
/// The JSON output method (Serialization 3.1 section 9). Nested maps and arrays
/// are processed with an explicit work stack.
/// </summary>
sealed class JsonWriter
{
    /// <summary>
    /// A value still to be written on the work stack, with the nesting depth
    /// used for indentation.
    /// </summary>
    private sealed record Task(XdmSequence Value, int Depth)
    {}

    /// <summary>
    /// The maximum number of members of an object whose names are checked for duplicates by comparing
    /// each with those before it; larger objects use a hash set.
    /// </summary>
    internal const int MaxLinearDuplicateCheck = 8;

    /*
      * The ASCII characters a JSON string holds as they are: the printable ones except the quotation
      * mark, the reverse solidus and the solidus.
      */
    private static readonly bool[] AsIs = new bool[0x80];
    static JsonWriter()
    {
        for (var c = 0x20; c < 0x7F; c++)
            AsIs[c] = c != '"' && c != '\\' && c != '/';
    }

    private readonly SerializationParams @params;
    private readonly OutputCharset charset;
    private readonly StringBuilder sb;

    internal JsonWriter(SerializationParams @params, OutputCharset charset, StringBuilder sb)
    {
        this.@params = @params;
        this.charset = charset;
        this.sb = sb;
    }

    /// <summary>
    /// Append one character of a JSON string that is not written as part of a run: the quotation mark,
    /// the reverse solidus, the solidus and the control characters with their escapes, the other
    /// control characters #x0 to #x1F and #x7F to #x9F as a <c>u</c> escape with four upper-case
    /// hexadecimal digits, a character the encoding cannot represent as the <c>u</c> escapes (lower
    /// case) of its UTF-16 code units, every other character as it is.
    /// </summary>
    private static void AppendCharacter(StringBuilder target, int cp, OutputCharset? charset)
    {
        switch (cp)
        {
            case '"':
                target.Append("\\\"");
                break;
            case '\\':
                target.Append("\\\\");
                break;
            case '/':
                target.Append("\\/");
                break;
            case '\b':
                target.Append("\\b");
                break;
            case '\f':
                target.Append("\\f");
                break;
            case '\n':
                target.Append("\\n");
                break;
            case '\r':
                target.Append("\\r");
                break;
            case '\t':
                target.Append("\\t");
                break;
            default:
                if (cp < 0x20 || (cp >= 0x7F && cp <= 0x9F))
                {
                    // F&O 3.1 §17.5.4 (xml-to-json): upper-case hexadecimal
                    target.Append("\\u").Append(cp.ToString("X4", CultureInfo.InvariantCulture));
                }
                else
                    if (charset != null && !charset.CanEncode(cp))
                    {
                        foreach (var c in JavaCharacter.ToString(cp))
                            target.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                        target.AppendCodePoint(cp);
                break;
        }
    }

    /// <summary>
    /// Append the characters of a JSON string, escaped (see
    /// OutputCharset)). Runs of characters that need no
    /// escape are appended in one piece.
    /// </summary>
    private static void AppendEscaped(StringBuilder target, string run, OutputCharset? charset)
    {
        // From U+00A0 on nothing is escaped if the encoding can represent every character
        var encodesAll = charset == null || charset.CanEncodeAll();
        var len = run.Length;
        // The start of the run of characters written as they are, not yet appended
        var runStart = 0;
        for (var i = 0; i < len;)
        {
            var c = run[i];
            // Fast path: a character without escaping extends the run, which is
            // appended in one go (a surrogate as one of the pair or on its own,
            // as the code point would be written)
            if (c < 0x80 ? AsIs[c] : (encodesAll && c >= 0xA0))
            {
                i++;
                continue;
            }
            if (runStart < i)
                target.Append(run, runStart, i - runStart);
            var cp = run.CodePointAt(i);
            i += Arith.CharCount(cp);
            runStart = i;
            AppendCharacter(target, cp, charset);
        }
        if (runStart < len)
            target.Append(run, runStart, len - runStart);
    }

    /// <summary>Append a JSON string literal.</summary>
    internal static void AppendString(StringBuilder sb, string s, OutputCharset? charset, bool applyCharMap)
    {
        sb.Append('"');
        if (charset == null)
            AppendEscaped(sb, s, null);
        else
            if (applyCharMap && charset.HasCharacterMap)
                charset.MapAndEscape(sb, s, (target, run) => AppendEscaped(target, run, charset));
            else
            {
                // Without a character map, mapAndEscape would only normalise
                AppendEscaped(sb, charset.Normalize(s), charset);
            }
        sb.Append('"');
    }


    private string GetNewline(int depth)
    {
        if (!this.@params.IsIndent)
            return "";
        var sb = new StringBuilder(1 + 2 * depth).Append('\n');
        for (var i = 0; i < depth; ++i)
            sb.Append("  ");
        return sb.ToString();
    }

    /// <summary>
    /// Serialize a node with the method of the json-node-output-method parameter
    /// (Serialization 3.1 section 9): the other parameters are taken over,
    /// but without XML declaration, indentation, item separator and byte order
    /// mark. The caller writes the result as a JSON string.
    /// </summary>
    private string SerializeNode(IXdmNode node)
    {
        if (node.Kind == XdmNodeKind.Attribute || node.Kind == XdmNodeKind.Namespace)
            throw XPathException.Of("SENR0001", "An attribute or namespace node cannot be serialized as JSON");
        var nodeParams = new SerializationParams(this.@params);
        nodeParams.SetMethod(SerializationParamsReader.CheckJsonNodeOutputMethod(this.@params.JsonNodeOutputMethod));
        nodeParams.SetOmitXmlDeclaration(true);
        nodeParams.SetIndent(false);
        nodeParams.SetItemSeparator(null);
        nodeParams.SetByteOrderMark(false);
        return XdmSerializer.Serialize(XdmSequence.Of(node), nodeParams);
    }

    /// <summary>
    /// Write an atomic value: a numeric value as its lexical form, a boolean as
    /// <c>true</c> or <c>false</c>, every other value as a JSON
    /// string of its lexical form with the character map applied.
    /// </summary>
    private void WriteAtomic(XdmAtomic atomic)
    {
        var type = atomic.Type;
        if (type.IsNumeric)
        {
            var d = atomic.GetAsDouble();
            if ((type == AtomicType.Double || type == AtomicType.Float) && (double.IsNaN(d) || double.IsInfinity(d)))
                throw XPathException.Of("SERE0020", "The number " + atomic.Lexical + " cannot be serialized as JSON");
            this.sb.Append(atomic.Lexical);
        }
        else
            if (type == AtomicType.Boolean)
                this.sb.Append(atomic.BooleanValue ? "true" : "false");
            else
                AppendString(this.sb, atomic.Lexical, this.charset, true);
    }

    /// <summary>
    /// Check the member names of an object for duplicates (Serialization 3.1 section 9, SERE0022, without
    /// allow-duplicate-names). The first name, in the order of the members, that equals a name before
    /// it is reported.
    /// </summary>
    private static void CheckDuplicateNames(string[] names)
    {
        var count = names.Length;
        // Fast path: a small object compares each name with those before it
        // instead of building a hash set
        if (count <= MaxLinearDuplicateCheck)
        {
            for (var i = 1; i < count; ++i)
                for (var j = 0; j < i; ++j)
                    if (names[i].Equals(names[j]))
                        throw XPathException.Of("SERE0022", "The map has two keys with the string value '" + names[i] + "'");
            return;
        }
        var seen = new HashSet<string>(count);
        foreach (var name in names)
            if (!seen.Add(name))
                throw XPathException.Of("SERE0022", "The map has two keys with the string value '" + name + "'");
    }

    /// <summary>Write a value.</summary>
    internal void Write(XdmSequence value)
    {
        var stack = new Stack<object>();
        stack.Push(new Task(value, 0));
        while (stack.Count != 0)
        {
            var top = stack.Pop();
            if (top is string literal)
            {
                this.sb.Append(literal);
                continue;
            }
            var task = (Task)top;
            var seq = task.Value;
            if (seq.IsEmpty)
            {
                this.sb.Append("null");
                continue;
            }
            if (seq.Count > 1)
                throw XPathException.Of("SERE0023", "A sequence of " + seq.Count + " items cannot be serialized as JSON");
            var item = seq[0];
            var depth = task.Depth;
            if (item is XdmMap map)
            {
                if (map.IsEmpty)
                {
                    this.sb.Append("{}");
                    continue;
                }
                this.sb.Append('{');
                var entries = map.AllEntries;
                // The member names, each computed once
                var names = new string[entries.Count];
                for (var i = 0; i < names.Length; ++i)
                    names[i] = entries[i].Key.Lexical;
                // Fast path: with allow-duplicate-names nothing is checked
                if (!this.@params.IsAllowDuplicateNames)
                    CheckDuplicateNames(names);
                // Push in reverse order
                stack.Push(GetNewline(depth) + "}");
                for (var i = entries.Count - 1; i >= 0; --i)
                {
                    var entry = entries[i];
                    stack.Push(new Task(entry.Value, depth + 1));
                    var key = new StringBuilder();
                    if (i > 0)
                        key.Append(',');
                    key.Append(GetNewline(depth + 1));
                    AppendString(key, names[i], this.charset, true);
                    key.Append(this.@params.IsIndent ? ": " : ":");
                    stack.Push(key.ToString());
                }
            }
            else
                if (item is XdmArray array)
                {
                    if (array.IsEmpty)
                    {
                        this.sb.Append("[]");
                        continue;
                    }
                    this.sb.Append('[');
                    stack.Push(GetNewline(depth) + "]");
                    for (var i = array.Count - 1; i >= 0; --i)
                    {
                        stack.Push(new Task(array.Get(i), depth + 1));
                        stack.Push((i > 0 ? "," : "") + GetNewline(depth + 1));
                    }
                }
                else
                    if (item is IXdmNode node)
                        AppendString(this.sb, SerializeNode(node), this.charset, false);
                    else
                        if (item is XdmAtomic atomic)
                            WriteAtomic(atomic);
                        else
                            throw XPathException.Of("SERE0021", "A function item cannot be serialized as JSON");
        }
    }
}
