// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Runtime.CompilerServices;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:data, fn:string, fn:node-name, fn:nilled, fn:base-uri,
/// fn:document-uri, fn:name, fn:local-name, fn:namespace-uri, fn:root,
/// fn:has-children, fn:path, fn:generate-id.
/// </summary>
public sealed class FnAccessor
{
    private const string RunCacheGenerateId = "fn:generate-id";
    private const string RunCachePath = "fn:path";
    /// <summary>Parents with fewer children are walked on every fn:path call instead of cached</summary>
    private const int MinCachedChildren = 16;
    private static readonly string RootCall = "Q{" + XdmConstants.NsFn + "}root()";

    /// <summary>
    /// The implementation of <c>fn:generate-id</c> with both arities: one identifier per node
    /// for the whole run, the empty string for an empty argument. It is here so that the evaluator can recognise
    /// it by identity: two calls give the same identifier exactly for the same node (or two empty
    /// arguments), so a comparison of two calls can compare the nodes.
    /// </summary>
    public static readonly XPathFunction GenerateId = (ctx, args) => StringImpl(GenerateIdImpl(ctx, GetNode(ctx, args)));

    private static readonly FnAccessor Instance = new FnAccessor();

    private FnAccessor()
    { }


    private static IXdmItem GetContextItem(DynamicContext ctx)
    {
        var ret = ctx.ContextItem;
        if (ret == null)
            throw XPathException.NoContext("The context item is absent");
        return ret;
    }

    /// <summary>
    /// The node argument of a <c>node()?</c> function, or the context node
    /// for the zero-argument form.
    /// </summary>
    private static IXdmNode? GetNode(DynamicContext ctx, List<XdmSequence> args)
    {
        if (args.Count == 0)
        {
            if (GetContextItem(ctx) is IXdmNode node)
                return node;
            throw XPathException.Type("The context item is not a node");
        }
        var arg = args[0];
        return arg.IsEmpty ? null : (IXdmNode)arg[0];
    }

    /// <summary>Get the string value of an item.</summary>
    public static string GetStringValue(IXdmItem item)
    {
        if (item is IXdmNode node)
            return node.StringValue;
        if (item is XdmAtomic atomic)
            return atomic.IsStringLike ? atomic.StringValue : atomic.Lexical;
        throw XPathException.Of("FOTY0014", "A function item, map or array has no string value");
    }

    /// <summary>
    /// Compute the base URI of a node (XDM 3.1 section 5.2, XML Base): the
    /// <c>xml:base</c> attributes of the ancestor-or-self elements,
    /// innermost resolved against outermost, all resolved against the explicit
    /// base URI of the nearest node that has one, or the document URI.
    /// </summary>
    public static string? GetBaseUri(IXdmNode node)
    {
        switch (node.Kind)
        {
            case XdmNodeKind.Namespace:
                return null;
            case XdmNodeKind.Attribute:
            case XdmNodeKind.Text:
            case XdmNodeKind.Comment:
            case XdmNodeKind.ProcessingInstruction:
                // Their base URI is that of their parent; with no parent there is none
                if (node.Parent == null && node.BaseUri == null)
                    return null;
                break;
            default:
                break;
        }
        List<string> chain = new();
        string? @base = null;
        for (var cur = node; cur != null; cur = cur.Parent)
        {
            if (cur.IsElement)
            {
                var xmlBase = cur.GetAttribute(XdmConstants.NsXml, "base");
                if (xmlBase != null)
                    chain.Add(xmlBase.Value!);
            }
            if (cur.BaseUri != null)
            {
                @base = cur.BaseUri;
                break;
            }
            if (cur.IsDocument)
            {
                @base = cur.DocumentUri!;
                break;
            }
        }
        for (var i = chain.Count - 1; i >= 0; --i)
        {
            var @ref = chain[i];
            if (@base == null || !FnUri.IsAbsoluteUri(@base))
                @base = @ref;
            else
                try
                {
                    @base = FnUri.ResolveUri(@ref, @base);
                }
                catch (XPathException)
                {
                    // Keep the base of the parent
                }
        }
        return @base;
    }

    /// <summary>Get the name of a node.</summary>
    public static XdmQName? GetNodeName(IXdmNode node)
    {
        return (node.Kind) switch
        {
            XdmNodeKind.Element or XdmNodeKind.Attribute or XdmNodeKind.ProcessingInstruction or XdmNodeKind.Namespace => node.Name,
            _ => null,
        };
    }

    /// <summary>Get the lexical name of a node for <c>fn:name</c>.</summary>
    public static string GetName(IXdmNode? node)
    {
        if (node == null)
            return "";
        var name = GetNodeName(node);
        return name == null ? "" : name.LexicalName;
    }

    /// <summary>Get the local name of a node for <c>fn:local-name</c>.</summary>
    public static string GetLocalName(IXdmNode? node)
    {
        if (node == null)
            return "";
        var name = GetNodeName(node);
        return name == null ? "" : name.LocalName;
    }

    /// <summary>Get the namespace URI of a node for <c>fn:namespace-uri</c>.</summary>
    public static string GetNamespaceUri(IXdmNode? node)
    {
        if (node == null)
            return "";
        return (node.Kind) switch
        {
            XdmNodeKind.Element or XdmNodeKind.Attribute => node.Name!.NamespaceUri,
            _ => "",
        };
    }

    /// <summary>The document number of one tree and the last node number given out in it.</summary>
    private sealed class GeneratedTreeIDs
    {
        internal readonly int document;
        internal int lastNode;

        internal GeneratedTreeIDs(int document)
        {
            this.document = document;
        }
    }

    /// <summary>
    /// The identifiers fn:generate-id gave out in one run. Nodes and the roots of
    /// their trees are compared by identity, and a node or root no longer
    /// referenced anywhere is forgotten, so that a streamed document does not
    /// make the run keep every node it saw. The counters never go back: an
    /// identifier is not given out twice, even after its node was forgotten.
    /// </summary>
    private sealed class GeneratedIDs
    {
        // By node identity and weakly, as a WeakHashMap of nodes: a node streamed (or otherwise dropped) during the run is
        // not kept alive by its identifier
        internal readonly ConditionalWeakTable<IXdmNode, string> iDs = new();
        internal readonly ConditionalWeakTable<IXdmNode, GeneratedTreeIDs> trees = new();
        internal int lastDocument;
    }

    /// <summary>
    /// <c>fn:generate-id</c> (F&amp;O 3.1 section 14.5.4): give every node
    /// a stable identifier of the form <c>d</c>, the number of its tree
    /// (root) in the run, <c>n</c> and the number of the node in that tree
    /// (e.g. <c>d1n5</c>), both counted in the order of the first request
    /// and kept in the run cache in a GeneratedIDs; the same node gets
    /// the same identifier for the whole run. The form keeps the values apart
    /// from IDs like <c>id1</c> that authors write themselves.
    /// </summary>
    private static string GenerateIdImpl(DynamicContext ctx, IXdmNode? node)
    {
        if (node == null)
            return "";
        var iDs = (GeneratedIDs)ctx.RunCache.ComputeIfAbsent(RunCacheGenerateId, k => new GeneratedIDs());
        if (iDs.iDs.TryGetValue(node, out var ret))
            return ret;
        var root = node.Root;
        if (!iDs.trees.TryGetValue(root, out var tree))
        {
            tree = new GeneratedTreeIDs(++iDs.lastDocument);
            iDs.trees.Add(root, tree);
        }
        ret = "d" + Convert.ToString(tree.document, CultureInfo.InvariantCulture) + "n" + Convert.ToString(++tree.lastNode, CultureInfo.InvariantCulture);
        iDs.iDs.Add(node, ret);
        return ret;
    }

    private static bool IsSameStep(IXdmNode left, IXdmNode right)
    {
        if (left.Kind != right.Kind)
            return false;
        return (left.Kind) switch
        {
            XdmNodeKind.Element or XdmNodeKind.ProcessingInstruction => left.Name!.Equals(right.Name),
            _ => true,
        };
    }

    /// <summary>
    /// The position of a child among the children of its parent that match the
    /// same <c>fn:path</c> step, with the number of children the parent had
    /// when it was counted.
    /// </summary>
    private sealed record SiblingPosition(int Position, int ParentChildCount)
    { }

    /// <summary>
    /// What makes two children count for the same <c>fn:path</c> step (see
    /// IXdmNode)): the kind, and the name of an
    /// element or processing instruction.
    /// </summary>
    private sealed record StepKey(XdmNodeKind Kind, XdmQName? Name)
    { }

    /// <summary>
    /// The sibling positions fn:path counted in one run. On the first request for
    /// a child of a parent, all children of that parent are counted in one walk;
    /// an entry is only used while the parent has the same number of children.
    /// The keys are the child nodes by identity (weakly, as in
    /// GeneratedIDs), and the values reference no node.
    /// </summary>
    private sealed class SiblingPositions
    {
        internal readonly ConditionalWeakTable<IXdmNode, SiblingPosition> positions = new();
    }

    /// <summary>
    /// Count the positions of all children of a parent per step (see
    /// StepKey) in one walk and remember them.
    /// </summary>
    private static void FillSiblingPositions(SiblingPositions positions, IXdmNode parent)
    {
        var count = parent.ChildCount;
        Dictionary<StepKey, int[]> counters = new();
        for (var i = 0; i < count; ++i)
        {
            var child = parent.GetChildAtIndex(i);
            var kind = child.Kind;
            var name = kind == XdmNodeKind.Element || kind == XdmNodeKind.ProcessingInstruction ? child.Name
                : null;
            var counter = counters.ComputeIfAbsent(new StepKey(kind, name), k => new int[1]);
            positions.positions.AddOrUpdate(child, new SiblingPosition(++counter[0], count));
        }
    }

    private static int GetSiblingPosition(IXdmNode node, SiblingPositions? positions)
    {
        var parent = node.Parent;
        if (parent == null)
            return 1;
        // Optimisation: the paths of many children of one parent count the children once
        if (positions != null && parent.ChildCount >= MinCachedChildren)
        {
            positions.positions.TryGetValue(node, out var pos);
            if (pos == null || pos.ParentChildCount != parent.ChildCount)
            {
                FillSiblingPositions(positions, parent);
                positions.positions.TryGetValue(node, out pos);
            }
            return pos!.Position;
        }
        var posCount = 0;
        for (var i = 0; i < parent.ChildCount; ++i)
        {
            var sibling = parent.GetChildAtIndex(i);
            if (IsSameStep(sibling, node))
                posCount++;
            if (sibling == node)
                break;
        }
        return posCount;
    }

    /// <summary>
    /// The step of <c>fn:path</c> (F&amp;O 3.1 section 13.6) for one node:
    /// <c>Q{uri}local[n]</c> for an element, <c>@local</c> or
    /// <c>@Q{uri}local</c> for an attribute, <c>text()[n]</c>,
    /// <c>comment()[n]</c>, <c>processing-instruction(name)[n]</c>,
    /// <c>namespace::prefix</c>, or for the default namespace
    /// <c>namespace::*[Q{http://www.w3.org/2005/xpath-functions}local-name()=""]</c>.
    /// </summary>
    private static string GetStepLabel(IXdmNode node, SiblingPositions? positions)
    {
        var name = node.Name;
        return (node.Kind) switch
        {
            XdmNodeKind.Element => "Q{" + name!.NamespaceUri + "}" + name.LocalName + "[" + GetSiblingPosition(node, positions) + "]",
            XdmNodeKind.Attribute => name!.HasNamespace ? "@Q{" + name.NamespaceUri + "}" + name.LocalName
            : "@" + name.LocalName,
            XdmNodeKind.Text => "text()[" + GetSiblingPosition(node, positions) + "]",
            XdmNodeKind.Comment => "comment()[" + GetSiblingPosition(node, positions) + "]",
            XdmNodeKind.ProcessingInstruction => "processing-instruction(" +
            name!.LocalName +
            ")[" +
            GetSiblingPosition(node, positions) +
            "]",
            XdmNodeKind.Namespace => name == null ? "namespace::*[Q{" + XdmConstants.NsFn + "}local-name()=\"\"]"
            : "namespace::" + name.LocalName,
            _ => "",
        };
    }


    private static string GetPath(IXdmNode node, SiblingPositions? positions)
    {
        if (node.IsDocument)
            return "/";
        var root = node.Root;
        var rooted = root.IsDocument;
        List<string> steps = new();
        for (var cur = node; cur != null && !cur.IsDocument; cur = cur.Parent)
        {
            if (!rooted && cur == root)
                break;
            steps.Add(GetStepLabel(cur, positions));
        }
        steps.Reverse();
        var stepsText = string.Join("/", steps);
        if (rooted)
            return "/" + stepsText;
        return steps.Count == 0 ? RootCall : RootCall + "/" + stepsText;
    }

    /// <summary>Get the path of a node for <c>fn:path</c>.</summary>
    public static string GetPath(IXdmNode node)
    {
        return GetPath(node, null);
    }

    private static XdmSequence StringImpl(string s)
    {
        return XdmSequence.Of(XdmAtomic.String(s));
    }


    private static XdmSequence AnyUriOrEmpty(string? s)
    {
        return s == null ? XdmSequence.Empty : XdmSequence.Of(XdmAtomic.AnyUri(s));
    }

    /// <summary>
    /// Register a function with an optional node or item argument twice: with
    /// arity 0 as focus-dependent (the implementation then reads the context
    /// item) and with arity 1.
    /// </summary>
    private static void Register01(FunctionLibrary lib, string localName, string paramType, string returnType, XPathFunction impl)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, localName, "() as " + returnType, impl, true);
        lib.Register(ns, localName, "(" + paramType + ") as " + returnType, impl);
    }

    /// <summary>
    /// Register the accessor and node functions <c>fn:data</c>,
    /// <c>fn:string</c>, <c>fn:node-name</c>, <c>fn:nilled</c>
    /// (empty for anything but an element), <c>fn:base-uri</c>,
    /// <c>fn:document-uri</c> (empty for anything but a document node),
    /// <c>fn:name</c>, <c>fn:local-name</c>,
    /// <c>fn:namespace-uri</c>, <c>fn:root</c>,
    /// <c>fn:has-children</c>, <c>fn:path</c> and
    /// <c>fn:generate-id</c> (F&amp;O 3.1 sections 2, 13 and 14.5.4), each
    /// with arity 0 (the context item, XPDY0002 if absent and XPTY0004 if a node
    /// is needed and it is none) and 1.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        Register01(lib, "data", "item()*", "xs:anyAtomicType*", (ctx, args) =>
        {
            var arg = args.Count == 0 ? XdmSequence.Of(GetContextItem(ctx)) : args[0];
            return Atomizer.Atomize(arg);
        });
        Register01(lib, "string", "item()?", "xs:string", (ctx, args) =>
        {
            if (args.Count == 0)
                return StringImpl(GetStringValue(GetContextItem(ctx)));
            var arg = args[0];
            return StringImpl(arg.IsEmpty ? "" : GetStringValue(arg[0]));
        });
        Register01(lib, "node-name", "node()?", "xs:QName?", (ctx, args) =>
        {
            var node = GetNode(ctx, args);
            var name = node == null ? null : GetNodeName(node);
            return name == null ? XdmSequence.Empty : XdmSequence.Of(XdmAtomic.QName(name));
        });
        Register01(lib, "nilled", "node()?", "xs:boolean?", (ctx, args) =>
        {
            var node = GetNode(ctx, args);
            // Only elements of a schema-validated tree can be nilled
            if (node == null || !node.IsElement)
                return XdmSequence.Empty;
            return XdmSequence.Of(node.IsNilled ? XdmAtomic.True : XdmAtomic.False);
        });
        Register01(lib, "base-uri", "node()?", "xs:anyURI?", (ctx, args) =>
        {
            var node = GetNode(ctx, args);
            return node == null ? XdmSequence.Empty : AnyUriOrEmpty(GetBaseUri(node));
        });
        Register01(lib, "document-uri", "node()?", "xs:anyURI?", (ctx, args) =>
        {
            var node = GetNode(ctx, args);
            return node == null || !node.IsDocument ? XdmSequence.Empty : AnyUriOrEmpty(node.DocumentUri);
        });
        Register01(lib, "name", "node()?", "xs:string", (ctx, args) => StringImpl(GetName(GetNode(ctx, args))));
        Register01(lib, "local-name", "node()?", "xs:string", (ctx, args) => StringImpl(GetLocalName(GetNode(ctx, args))));
        Register01(lib, "namespace-uri", "node()?", "xs:anyURI", (ctx, args) => XdmSequence.Of(XdmAtomic.AnyUri(GetNamespaceUri(GetNode(ctx, args)))));
        XPathFunction root = (ctx, args) =>
        {
            var node = GetNode(ctx, args);
            return node == null ? XdmSequence.Empty : XdmSequence.Of(node.Root);
        };
        // The zero-argument form never returns the empty sequence
        lib.Register(XdmConstants.NsFn, "root", "() as node()", root, true);
        lib.Register(XdmConstants.NsFn, "root", "(node()?) as node()?", root);
        Register01(lib, "has-children", "node()?", "xs:boolean", (ctx, args) =>
        {
            var node = GetNode(ctx, args);
            return XdmSequence.Of(XdmAtomic.Bool(node != null && node.ChildCount > 0));
        });
        Register01(lib, "path", "node()?", "xs:string?", (ctx, args) =>
        {
            var node = GetNode(ctx, args);
            if (node == null)
                return XdmSequence.Empty;
            var positions = (SiblingPositions)ctx.RunCache
                .ComputeIfAbsent(RunCachePath, k => new SiblingPositions());
            return StringImpl(GetPath(node, positions));
        });
        Register01(lib, "generate-id", "node()?", "xs:string", GenerateId);
    }
}
