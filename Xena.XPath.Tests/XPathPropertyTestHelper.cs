// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests;

/// <summary>
/// Shared parts of the property based tests that evaluate expressions against
/// random documents: a generator of small XML documents, a static context with
/// the namespaces and variables the expressions use, and the comparison of two
/// evaluation outcomes. Compiled expressions are cached, as the same few
/// expressions are evaluated against many documents.
/// </summary>
[TestClass]
public sealed class XPathPropertyTestHelper
{
    public const string NsP = "urn:p";
    public const string NsD = "urn:d";
    /// <summary>The names of the variables every expression may reference</summary>
    public static readonly XdmQName VarV = new XdmQName("v");
    public static readonly XdmQName VarW = new XdmQName("w");

    private static readonly string[] ElementNames = { "a", "b", "c", "p:a", "p:b" };
    private static readonly string[] AttributeNames = { "x", "y", "p:x" };
    private static readonly string[] AttributeValues = { "1", "2", "a", "" };
    private static readonly string[] Texts = { "a", "1", " ", "x y", "2" };
    private const int MaxDepth = 4;
    private const int MaxChildren = 3;

    /// <summary>
    /// Small documents with elements in no namespace, in <c>urn:p</c> and in
    /// the default namespace <c>urn:d</c>, attributes, text, comments and
    /// processing instructions. Now and then an element below the root has 16 to
    /// 40 children.
    /// </summary>
    public static readonly Generator<string> Documents = choices => {
        var sb = new StringBuilder();
        AppendElement(choices, sb, 0);
        return sb.ToString();
    };

    private Dictionary<string, CompiledXPath> cache = new();
    private readonly StaticContext staticCtx;

    public XPathPropertyTestHelper()
    {
        this.staticCtx = new StaticContext();
        this.staticCtx.DeclareNamespace("p", NsP);
        this.staticCtx.DeclareNamespace("d", NsD);
        this.staticCtx.DeclareVariable(VarV);
        this.staticCtx.DeclareVariable(VarW);
    }

    private static void AppendChild(ChoiceSequence choices, StringBuilder sb, int depth, bool mostlyElements)
    {
        var kind = (int)choices.Draw(mostlyElements ? 9 : 5);
        switch (kind)
        {
            case 1:
                sb.Append(Texts[(int)choices.Draw(Texts.Length - 1)]);
                break;
            case 2:
                sb.Append("<!--c-->");
                break;
            case 3:
                sb.Append("<?pi d?>");
                break;
            default:
                // Elements are the most frequent kind; the recursion is bounded by MAX_DEPTH
                AppendElement(choices, sb, depth + 1);
                break;
        }
    }

    private static void AppendElement(ChoiceSequence choices, StringBuilder sb, int depth)
    {
        var name = ElementNames[(int)choices.Draw(ElementNames.Length - 1)];
        sb.Append('<').Append(name);
        if (depth == 0)
            sb.Append(" xmlns:p=\"" + NsP + "\"");
        else
            if (choices.Draw(9) == 0)
            {
                // A default namespace: the unprefixed names below are in it
                sb.Append(" xmlns=\"" + NsD + "\"");
            }
        var used = new HashSet<string>();
        var attrs = (int)choices.Draw(2);
        for (var i = 0; i < attrs; ++i)
        {
            var attr = AttributeNames[(int)choices.Draw(AttributeNames.Length - 1)];
            var value = AttributeValues[(int)choices.Draw(AttributeValues.Length - 1)];
            if (used.Add(attr))
                sb.Append(' ').Append(attr).Append("=\"").Append(value).Append('"');
        }
        sb.Append('>');
        if (depth < MaxDepth)
        {
            // Now and then a wide element below the root, for the code paths of parents with many children
            var wide = depth == 1 && choices.Draw(5) == 0;
            var children = wide ? 16 + (int)choices.Draw(24) : (int)choices.Draw(MaxChildren);
            for (var i = 0; i < children; ++i)
                AppendChild(choices, sb, wide ? MaxDepth - 1 : depth, wide);
        }
        sb.Append("</").Append(name).Append('>');
    }

    public static IXdmNode Parse(string xml)
    {
        try
        {
            return XdmParser.Parse(xml);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new ArgumentException("Generated XML is invalid: " + xml, ex);
        }
    }

    public CompiledXPath Compile(string expr)
    {
        return this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
    }

    /// <summary>
    /// Evaluate an expression with a fresh dynamic context (so nothing is shared
    /// between two evaluations through the run memo).
    /// </summary>
    public XdmSequence Eval(string expr, IXdmItem? contextItem, XdmSequence v, XdmSequence w)
    {
        var xPath = Compile(expr);
        var ctx = xPath.CreateDynamicContext().WithVariable(VarV, v).WithVariable(VarW, w);
        if (contextItem != null)
            ctx = ctx.WithFocus(contextItem, 1, 1);
        return xPath.Evaluate(ctx);
    }

    public XdmSequence Eval(string expr, IXdmItem? contextItem)
    {
        return Eval(expr, contextItem, XdmSequence.Empty, XdmSequence.Empty);
    }


    private string? TryEval(string expr, IXdmItem? contextItem, XdmSequence v, XdmSequence w, Wrapper<XdmSequence> result)
    {
        try
        {
            result.Set(Eval(expr, contextItem, v, w));
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    /// <summary>
    /// Assert that two sequences are the same: the same nodes (by identity) and
    /// atomic values of the same type and lexical form, in the same order.
    /// </summary>
    public static void AssertSameItems(string msg, XdmSequence expected, XdmSequence actual)
    {
        Assert.AreEqual(expected.Count, actual.Count, msg + ": size");
        for (var i = 0; i < expected.Count; ++i)
        {
            var e = expected[i];
            var a = actual[i];
            if (e is XdmAtomic eAtomic)
            {
                if (!(a is XdmAtomic aAtomic))
                {
                    Assert.Fail(msg + ": item " + i + " is no atomic value");
                    return;
                }
                Assert.AreEqual(eAtomic.Type, aAtomic.Type, msg + ": type of item " + i);
                Assert.AreEqual(eAtomic.Lexical, aAtomic.Lexical, msg + ": item " + i);
            }
            else
                Assert.AreSame(e, a, msg + ": item " + i);
        }
    }

    /// <summary>
    /// Evaluate two expressions that must be equivalent and assert that they
    /// either raise the same error or return the same items.
    /// </summary>
    public void AssertEquivalent(string expr, string reference, IXdmItem? contextItem, XdmSequence v, XdmSequence w)
    {
        var exprResult = new Wrapper<XdmSequence>();
        var refResult = new Wrapper<XdmSequence>();
        var exprError = TryEval(expr, contextItem, v, w, exprResult);
        var refError = TryEval(reference, contextItem, v, w, refResult);
        var msg = "'" + expr + "' vs. '" + reference + "'";
        Assert.AreEqual(refError, exprError, msg + ": error code");
        if (refError == null)
            AssertSameItems(msg, refResult.Get()!, exprResult.Get()!);
    }

    public void AssertEquivalent(string expr, string reference, IXdmItem? contextItem)
    {
        AssertEquivalent(expr, reference, contextItem, XdmSequence.Empty, XdmSequence.Empty);
    }
}
