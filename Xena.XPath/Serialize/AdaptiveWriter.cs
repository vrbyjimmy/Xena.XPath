// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath.Fn;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Serialize;

/// <summary>
/// The adaptive output method (Serialization 3.1 section 10). Nested maps and
/// arrays are processed with an explicit work stack.
/// </summary>
sealed class AdaptiveWriter
{
    /// <summary>
    /// A map entry value or array member on the work stack: written without
    /// parentheses if it is a single item, otherwise as a parenthesised,
    /// comma-separated list (<c>()</c> for the empty sequence).
    /// </summary>
    private sealed record Member(XdmSequence Value)
    {}

    private readonly SerializationParams @params;
    private readonly OutputCharset charset;
    private readonly StringBuilder sb;

    internal AdaptiveWriter(SerializationParams @params, OutputCharset charset, StringBuilder sb)
    {
        this.@params = @params;
        this.charset = charset;
        this.sb = sb;
    }

    /// <summary>
    /// Format an xs:double like
    /// <c>format-number($d, '0.0##########################e0')</c>.
    /// </summary>
    internal static string FormatDouble(double d)
    {
        if (double.IsNaN(d))
            return "NaN";
        if (double.IsInfinity(d))
            return d > 0 ? "INF" : "-INF";
        if (d == 0)
            return (1 / d < 0 ? "-" : "") + "0.0e0";
        var bd = BigDecimal.Parse(JavaNumberText.DoubleToString(d)).StripTrailingZeros();
        var digits = bd.Unscaled.Abs().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var exp = digits.Length - 1 - bd.Scale;
        var sb = new StringBuilder();
        if (bd.Signum < 0)
            sb.Append('-');
        sb.Append(digits[0]).Append('.');
        sb.Append(digits.Length > 1 ? digits[1..] : "0");
        sb.Append('e').Append(exp);
        return sb.ToString();
    }


    private static string GetConventionalPrefix(string namespaceUri)
    {
        switch (namespaceUri)
        {
            case XdmConstants.NsFn:
                return "fn";
            case XdmConstants.NsXs:
                return "xs";
            case FunctionLibrary.NsMath:
                return "math";
            case FunctionLibrary.NsMap:
                return "map";
            case FunctionLibrary.NsArray:
                return "array";
            default:
                return "";
        }
    }

    /// <summary>
    /// Append a string in double quotes with every quote doubled, the way an
    /// XPath string literal is written. The character map and normalisation
    /// apply; characters outside the encoding are written as they are.
    /// </summary>
    private void AppendQuoted(StringBuilder sb, string s)
    {
        sb.Append('"');
        this.charset.MapAndEscape(sb, s, (target, run) => target.Append(run.Replace("\"", "\"\"")));
        sb.Append('"');
    }

    /// <summary>
    /// Append an attribute or namespace node value in double quotes, with
    /// <c>&amp;</c>, <c>&lt;</c> and <c>"</c> escaped as
    /// entity references. The character map and normalisation apply.
    /// </summary>
    private void AppendAttrValue(StringBuilder sb, string s)
    {
        sb.Append('"');
        this.charset.MapAndEscape(sb, s, (target, run) => {
            for (var i = 0; i < run.Length; ++i)
            {
                var c = run[i];
                switch (c)
                {
                    case '&':
                        target.Append("&amp;");
                        break;
                    case '<':
                        target.Append("&lt;");
                        break;
                    case '"':
                        target.Append("&quot;");
                        break;
                    default:
                        target.Append(c);
                        break;
                }
            }
        });
        sb.Append('"');
    }

    /// <summary>
    /// Write a node. An attribute is written as <c>name="value"</c>, with
    /// an EQName if it has a namespace but no prefix; a namespace node as
    /// <c>xmlns="uri"</c> or <c>xmlns:prefix="uri"</c>. Every other
    /// node is serialized with the xml method and the same parameters, but
    /// without item separator and byte order mark, and with comments and
    /// processing instructions written without the encoding check.
    /// </summary>
    private void WriteNode(IXdmNode node)
    {
        if (node.Kind == XdmNodeKind.Attribute)
        {
            var name = node.Name;
            if (name!.HasNamespace && !name.HasPrefix)
                this.sb.Append(name.EQName);
            else
                this.sb.Append(name.LexicalName);
            this.sb.Append('=');
            AppendAttrValue(this.sb, node.Value!);
            return;
        }
        if (node.Kind == XdmNodeKind.Namespace)
        {
            this.sb.Append(node.Name == null ? "xmlns" : "xmlns:" + node.Name.LocalName).Append('=');
            AppendAttrValue(this.sb, node.Value!);
            return;
        }
        var nodeParams = new SerializationParams(this.@params);
        nodeParams.SetMethod(SerializationParams.MethodXml);
        nodeParams.SetItemSeparator(null);
        nodeParams.SetByteOrderMark(false);
        this.sb.Append(XdmSerializer.SerializeForAdaptive(XdmSequence.Of(node), nodeParams));
    }

    /// <summary>
    /// Write an atomic value in the adaptive form: a boolean as
    /// <c>true()</c> or <c>false()</c>; strings, xs:untypedAtomic and
    /// xs:anyURI (and the types derived from them) quoted; an xs:double through
    /// <c>FormatDouble</c>; xs:decimal and its subtypes as their
    /// lexical form; an xs:QName or xs:NOTATION as <c>Q{uri}local</c>;
    /// every other type as a constructor call of its primitive type, e.g.
    /// <c>xs:date("2024-01-01")</c>. An xs:float takes the last form.
    /// </summary>
    private void WriteAtomic(XdmAtomic atomic)
    {
        var type = atomic.Type;
        if (type == AtomicType.Boolean)
            this.sb.Append(atomic.BooleanValue ? "true()" : "false()");
        else
            if (type.IsStringFamily || type == AtomicType.UntypedAtomic || type.IsDerivedFrom(AtomicType.AnyUri))
                AppendQuoted(this.sb, atomic.StringValue);
            else
                if (type == AtomicType.Double)
                    this.sb.Append(FormatDouble(atomic.GetAsDouble()));
                else
                    if (type.IsDerivedFrom(AtomicType.Decimal))
                        this.sb.Append(atomic.Lexical);
                    else
                        if (type == AtomicType.QName || type == AtomicType.Notation)
                        {
                            var name = (XdmQName)atomic.Value;
                            this.sb.Append("Q{").Append(name.NamespaceUri).Append('}').Append(name.LocalName);
                        }
                        else
                        {
                            // Serialization 3.1 §10: "xs:TYPE" names the primitive type
                            var primitive = type;
                            while (primitive.Parent is { } parent && parent != AtomicType.AnyAtomicType)
                                primitive = parent;
                            this.sb.Append(primitive.QualifiedName).Append('(');
                            AppendQuoted(this.sb, atomic.Lexical);
                            this.sb.Append(')');
                        }
    }

    /// <summary>
    /// Write a function item as <c>name#arity</c>: the name with its
    /// conventional prefix for the standard namespaces, as an EQName for other
    /// namespaces, as the local name without namespace, and
    /// <c>(anonymous-function)</c> for a function without a name.
    /// </summary>
    private void WriteFunction(IXdmFunction func)
    {
        var name = func.Name;
        if (name == null)
            this.sb.Append("(anonymous-function)");
        else
        {
            var prefix = GetConventionalPrefix(name.NamespaceUri);
            if (prefix.Length != 0)
                this.sb.Append(prefix).Append(':').Append(name.LocalName);
            else
                if (name.HasNamespace)
                    this.sb.Append(name.EQName);
                else
                    this.sb.Append(name.LocalName);
        }
        this.sb.Append('#').Append(func.Arity);
    }

    /// <summary>
    /// Write the items of a sequence separated by the item separator (default a
    /// newline).
    /// </summary>
    internal void Write(XdmSequence seq)
    {
        var sep = this.@params.ItemSeparator != null ? @params.ItemSeparator : "\n";
        var stack = new Stack<object>();
        for (var i = seq.Count - 1; i >= 0; --i)
        {
            stack.Push(seq[i]);
            if (i > 0)
                stack.Push(sep);
        }
        while (stack.Count != 0)
        {
            var top = stack.Pop();
            if (top is string literal)
                this.sb.Append(literal);
            else
                if (top is Member member)
                {
                    var value = member.Value;
                    if (value.IsSingleton)
                        stack.Push(value[0]);
                    else
                    {
                        stack.Push(")");
                        for (var i = value.Count - 1; i >= 0; --i)
                        {
                            stack.Push(value[i]);
                            if (i > 0)
                                stack.Push(",");
                        }
                        stack.Push("(");
                    }
                }
                else
                {
                    var item = (IXdmItem)top;
                    if (item is XdmMap map)
                    {
                        this.sb.Append("map{");
                        stack.Push("}");
                        var entries = map.AllEntries;
                        for (var i = entries.Count - 1; i >= 0; --i)
                        {
                            var entry = entries[i];
                            stack.Push(new Member(entry.Value));
                            stack.Push(":");
                            stack.Push(entry.Key);
                            if (i > 0)
                                stack.Push(",");
                        }
                    }
                    else
                        if (item is XdmArray array)
                        {
                            this.sb.Append('[');
                            stack.Push("]");
                            for (var i = array.Count - 1; i >= 0; --i)
                            {
                                stack.Push(new Member(array.Get(i)));
                                if (i > 0)
                                    stack.Push(",");
                            }
                        }
                        else
                            if (item is IXdmNode node)
                                WriteNode(node);
                            else
                                if (item is XdmAtomic atomic)
                                    WriteAtomic(atomic);
                                else
                                    if (item is IXdmFunction func)
                                        WriteFunction(func);
                }
        }
    }
}
