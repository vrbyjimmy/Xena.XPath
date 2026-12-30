// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath;

/// <summary>
/// One node of the explanation of a compiled expression or stylesheet (see
/// CompiledXPath.explain()): a name, attributes in the order they were set, and child
/// nodes. It describes what the compilation decided (which fast paths an expression, a pattern or a
/// rule uses), not what a run did. It can be written as indented text (<c>AsText</c>) or as
/// XML (<c>AsXml</c>).
/// </summary>
public sealed class ExplainNode
{
    private const string Indent = "  ";

    private readonly string name;
    private OrderedDictionary<string, string> attributes = new();
    private readonly List<ExplainNode> children = new();

    /// <summary>Constructor.</summary>
    public ExplainNode(string name)
    {
        this.name = name;
    }



    public string Name => this.name;

    /// <summary>Set an attribute. A value set before under the same name is replaced and keeps its position.</summary>
    public ExplainNode SetAttribute(string name, string? value)
    {
        if (value == null)
            this.attributes.Remove(name);
        else
            this.attributes[name] = value;
        return this;
    }


    public string? GetAttribute(string? name)
    {
        return name is null ? null : this.attributes.GetValueOrDefault(name);
    }



    public OrderedDictionary<string, string> AllAttributes => new(this.attributes);

    /// <summary>Add a new child node at the end.</summary>
    public ExplainNode AddChild(string name)
    {
        var ret = new ExplainNode(name);
        this.children.Add(ret);
        return ret;
    }

    /// <summary>Add an existing node as the last child.</summary>
    public ExplainNode AddChild(ExplainNode child)
    {
        this.children.Add(child);
        return this;
    }

    public int ChildCount => this.children.Count;



    public List<ExplainNode> AllChildren => [.. this.children];

    /// <summary>Find the first node with a name in this subtree, in document order (this node first).</summary>
    public ExplainNode? FindFirst(string name)
    {
        Deque<ExplainNode> stack = new();
        stack.Push(this);
        while (stack.Count != 0)
        {
            var node = stack.Pop();
            if (node.name.Equals(name))
                return node;
            for (var i = node.children.Count - 1; i >= 0; --i)
                stack.Push(node.children[i]);
        }
        return null;
    }

    private static void AppendTextValue(StringBuilder sb, string value)
    {
        sb.Append('"');
        for (var i = 0; i < value.Length; ++i)
        {
            var c = value[i];
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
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
                    sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }

    private static void AppendXmlValue(StringBuilder sb, string value)
    {
        for (var i = 0; i < value.Length; ++i)
        {
            var c = value[i];
            switch (c)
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
                case '"':
                    sb.Append("&quot;");
                    break;
                case '\n':
                    sb.Append("&#xA;");
                    break;
                case '\r':
                    sb.Append("&#xD;");
                    break;
                case '\t':
                    sb.Append("&#x9;");
                    break;
                default:
                    // Characters that XML 1.0 does not allow are replaced
                    if (c < 0x20 || c == 0xfffe || c == 0xffff)
                        sb.Append('�');
                    else
                        sb.Append(c);
                    break;
            }
        }
    }

    /// <summary>One node of the iterative walks of the writers, with its depth.</summary>
    private sealed record Pending(ExplainNode Node, int Depth, bool Close)
    { }

    /// <summary>
    /// The subtree as indented text: one line per node, its name followed by its attributes as
    /// <c>name="value"</c> (quotes, backslashes and line breaks escaped with a backslash),
    /// children indented by two spaces more than their parent.
    /// </summary>
    public string AsText
    {
        get
        {
            var sb = new StringBuilder();
            Deque<Pending> stack = new();
            stack.Push(new Pending(this, 0, false));
            while (stack.Count != 0)
            {
                var cur = stack.Pop();
                var node = cur.Node;
                sb.Append(Indent.Repeat(cur.Depth)).Append(node.name);
                foreach (var entry in node.attributes)
                {
                    sb.Append(' ').Append(entry.Key).Append('=');
                    AppendTextValue(sb, entry.Value);
                }
                sb.Append('\n');
                for (var i = node.children.Count - 1; i >= 0; --i)
                    stack.Push(new Pending(node.children[i], cur.Depth + 1, false));
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// The subtree as an XML fragment: one element per node with the attributes as XML attributes,
    /// indented by two spaces per level, without an XML declaration. Characters that XML 1.0 does
    /// not allow in attribute values are replaced by U+FFFD.
    /// </summary>
    public string AsXml
    {
        get
        {
            var sb = new StringBuilder();
            Deque<Pending> stack = new();
            stack.Push(new Pending(this, 0, false));
            while (stack.Count != 0)
            {
                var cur = stack.Pop();
                var node = cur.Node;
                sb.Append(Indent.Repeat(cur.Depth));
                if (cur.Close)
                {
                    sb.Append("</").Append(node.name).Append(">\n");
                    continue;
                }
                sb.Append('<').Append(node.name);
                foreach (var entry in node.attributes)
                {
                    sb.Append(' ').Append(entry.Key).Append("=\"");
                    AppendXmlValue(sb, entry.Value);
                    sb.Append('"');
                }
                if (node.children.Count == 0)
                    sb.Append("/>\n");
                else
                {
                    sb.Append(">\n");
                    stack.Push(new Pending(node, cur.Depth, true));
                    for (var i = node.children.Count - 1; i >= 0; --i)
                        stack.Push(new Pending(node.children[i], cur.Depth + 1, false));
                }
            }
            return sb.ToString();
        }
    }

    public override string ToString()
    {
        return AsText;
    }
}
