// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: fn:empty, exists, head, tail, insert-before, remove,
/// reverse, subsequence, unordered, distinct-values, index-of, deep-equal,
/// zero-or-one, one-or-more, exactly-one, id, idref, element-with-id, lang,
/// innermost, outermost.
/// </summary>
public sealed class FnSequence
{
    /// <summary>
    /// The implementation of <c>fn:exists</c>. The evaluator recognises it
    /// in a static call and stops evaluating the argument at its first item.
    /// </summary>
    public static readonly XPathFunction Exists = (ctx, args) => BoolImpl(!args[0].IsEmpty);

    /// <summary>
    /// The implementation of <c>fn:empty</c>. The evaluator recognises it
    /// in a static call and stops evaluating the argument at its first item.
    /// </summary>
    public static readonly XPathFunction Empty = (ctx, args) => BoolImpl(args[0].IsEmpty);

    private static readonly FnSequence Instance = new FnSequence();

    private FnSequence()
    { }

    /// <summary>
    /// Resolve a collation URI with resolveCollation(String) of the
    /// static context of the call.
    /// </summary>
    private static ICollation? ResolveCollationImpl(DynamicContext ctx, string uri)
    {
        var ret = ctx.StaticContext.ResolveCollation(uri);
        // The comparison helpers use null for the codepoint collation
        return ret == CollationRegistry.Codepoint ? null : ret;
    }


    internal static ICollation? GetCollation(DynamicContext ctx, XdmSequence arg)
    {
        return ResolveCollationImpl(ctx, ((XdmAtomic)arg[0]).StringValue);
    }


    internal static ICollation? GetDefaultCollation(DynamicContext ctx)
    {
        var ret = ctx.StaticContext.ResolvedDefaultCollation;
        return ret == CollationRegistry.Codepoint ? null : ret;
    }

    private static XdmSequence BoolImpl(bool b)
    {
        return XdmSequence.Of(XdmAtomic.Bool(b));
    }

    private static long GetPosition(XdmSequence arg)
    {
        var bi = ((XdmAtomic)arg[0]).BigIntegerValue;
        if (bi.GetBitLength() > 40)
            return bi.Signum < 0 ? long.MinValue / 2 : long.MaxValue / 2;
        return bi.LongValue();
    }

    /// <summary>
    /// <c>fn:insert-before($target as item()*, $position as xs:integer,
    /// $inserts as item()*) as item()*</c> (F&amp;O 3.1 section 14.1.5): a
    /// position below 1 inserts at the start, one beyond the end appends.
    /// </summary>
    private static XdmSequence InsertBefore(List<XdmSequence> args)
    {
        var target = args[0];
        var inserts = args[2];
        var pos = Math.Min(Math.Max(GetPosition(args[1]), 1), target.Count + 1L);
        var index = (int)pos - 1;
        return XdmSequence.Concat(target.SubSequence(0, index), inserts, target.SubSequence(index, target.Count));
    }

    /// <summary>
    /// <c>fn:remove($target as item()*, $position as xs:integer) as
    /// item()*</c> (F&amp;O 3.1 section 14.1.6).
    /// </summary>
    private static XdmSequence Remove(List<XdmSequence> args)
    {
        var target = args[0];
        var pos = GetPosition(args[1]);
        if (pos < 1 || pos > target.Count)
            return target;
        var index = (int)pos - 1;
        return XdmSequence.Concat(target.SubSequence(0, index), target.SubSequence(index + 1, target.Count));
    }


    private static XdmSequence Reverse(XdmSequence seq)
    {
        var size = seq.Count;
        if (size <= 1)
            return seq;
        var items = new IXdmItem[size];
        for (var i = 0; i < size; ++i)
            items[size - 1 - i] = seq[i];
        return XdmSequence.Of(items);
    }

    /// <summary>
    /// fn:round on a double, as needed by fn:subsequence: halves round towards
    /// positive infinity. The fraction is compared with 0.5 instead of computing
    /// <c>floor(d + 0.5)</c>, whose addition can round up a value just
    /// below a half (such as 0.49999999999999994).
    /// </summary>
    private static double RoundHalfUp(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d))
            return d;
        // floor(d) and the fraction d - floor(d) are both exact
        var floor = Math.Floor(d);
        return d - floor >= 0.5 ? floor + 1 : floor;
    }

    /// <summary>
    /// <c>fn:subsequence($sourceSeq as item()*, $startingLoc as xs:double[,
    /// $length as xs:double]) as item()*</c> (F&amp;O 3.1 section 14.1.8): the
    /// items at the 1-based positions <c>p</c> with <c>round($start)
    /// &lt;= p &lt; round($start) + round($length)</c>, with the rounding of
    /// <c>RoundHalfUp</c> and no upper limit without
    /// <c>$length</c>. A NaN bound, also from <c>-INF + INF</c>,
    /// gives the empty sequence.
    /// </summary>
    private static XdmSequence Subsequence(List<XdmSequence> args)
    {
        var seq = args[0];
        var start = RoundHalfUp(((XdmAtomic)args[1][0]).GetAsDouble());
        var end = double.PositiveInfinity;
        if (args.Count > 2)
            end = start + RoundHalfUp(((XdmAtomic)args[2][0]).GetAsDouble());
        // Items at positions p with start <= p < end
        if (double.IsNaN(start) || double.IsNaN(end))
            return XdmSequence.Empty;
        var first = Math.Max(start, 1);
        var last = Math.Min(end - 1, seq.Count);
        if (first > last)
            return XdmSequence.Empty;
        return seq.SubSequence((int)first - 1, (int)last);
    }


    private static XdmAtomic GetComparisonForm(XdmAtomic value)
    {
        return value.Type == AtomicType.UntypedAtomic ? XdmAtomic.String(value.StringValue) : value;
    }

    private static bool IsNaNImpl(XdmAtomic value)
    {
        var payload = value.Value;
        return (payload is double d && double.IsNaN(d)) || (payload is float f && double.IsNaN(f));
    }

    /// <summary>
    /// <c>fn:distinct-values($arg as xs:anyAtomicType*[, $collation as
    /// xs:string]) as xs:anyAtomicType*</c> (F&amp;O 3.1 section 14.2.1): keep
    /// the first of every group of values that are equal by
    /// AtomicComparator.isEqualForDistinct (xs:untypedAtomic compared as
    /// xs:string, NaN equal to NaN), in input order. To stay linear the values
    /// are put into buckets by AtomicComparator.getDistinctBucketKey and
    /// only compared within a bucket; values without a bucket key are compared
    /// with all other such values. If any value is an xs:float, the keys are
    /// computed for float precision. Checks for interruption every 1024 values.
    /// </summary>
    private static XdmSequence DistinctValues(DynamicContext ctx, List<XdmSequence> args)
    {
        var input = args[0];
        var collation = args.Count > 1 ? GetCollation(ctx, args[1]) : GetDefaultCollation(ctx);
        var narrow = false;
        foreach (var item in input)
            if (((XdmAtomic)item).Type == AtomicType.Float)
            {
                narrow = true;
                break;
            }
        // Candidates are bucketed so that the eq scan stays linear for the usual
        // types; the other types are compared against all kept values
        Dictionary<object, List<XdmAtomic>> buckets = new();
        List<XdmAtomic> other = new();
        var builder = new XdmSequence.Builder();
        var count = 0;
        foreach (var item in input)
        {
            if ((++count & 0x3ff) == 0)
                ctx.CheckInterrupt();
            var value = (XdmAtomic)item;
            var cmp = GetComparisonForm(value);
            var key = AtomicComparator.GetDistinctBucketKey(cmp, collation, narrow);
            var candidates = key == null ? other : buckets.GetValueOrDefault(key);
            var duplicate = false;
            if (candidates != null)
                foreach (var kept in candidates)
                    if (AtomicComparator.IsEqualForDistinct(cmp, kept, collation, ctx))
                    {
                        duplicate = true;
                        break;
                    }
            if (duplicate)
                continue;
            if (candidates == null)
            {
                candidates = new(1);
                buckets[key!] = candidates;
            }
            candidates.Add(cmp);
            builder.Add(value);
        }
        return builder.Build();
    }

    /// <summary>
    /// <c>fn:index-of($seq as xs:anyAtomicType*, $search as xs:anyAtomicType[,
    /// $collation as xs:string]) as xs:integer*</c> (F&amp;O 3.1 section
    /// 14.2.2): the 1-based positions of the values equal to the search value by
    /// AtomicComparator.isEqualForDistinct, with xs:untypedAtomic
    /// compared as xs:string. A NaN search value matches nothing.
    /// </summary>
    private static XdmSequence IndexOf(DynamicContext ctx, List<XdmSequence> args)
    {
        var seq = args[0];
        var search = GetComparisonForm((XdmAtomic)args[1][0]);
        var collation = args.Count > 2 ? GetCollation(ctx, args[2]) : GetDefaultCollation(ctx);
        var builder = new XdmSequence.Builder();
        if (IsNaNImpl(search))
            return XdmSequence.Empty;
        for (var i = 0; i < seq.Count; ++i)
        {
            if ((i & 0x3ff) == 0x3ff)
                ctx.CheckInterrupt();
            var value = GetComparisonForm((XdmAtomic)seq[i]);
            if (AtomicComparator.IsEqualForDistinct(value, search, collation, ctx))
                builder.Add(XdmAtomic.Integer(i + 1L));
        }
        return builder.Build();
    }

    /// <summary>
    /// <c>fn:deep-equal($parameter1 as item()*, $parameter2 as item()*[,
    /// $collation as xs:string]) as xs:boolean</c> (F&amp;O 3.1 section
    /// 14.2.3), delegated to AtomicComparator.deepEqual.
    /// </summary>
    private static XdmSequence DeepEqualImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var collation = args.Count > 2 ? GetCollation(ctx, args[2]) : GetDefaultCollation(ctx);
        return BoolImpl(AtomicComparator.DeepEqual(args[0], args[1], collation, ctx));
    }


    private static IXdmNode GetNodeArg(DynamicContext ctx, List<XdmSequence> args, int index, string func)
    {
        if (args.Count > index)
            return (IXdmNode)args[index][0];
        var item = ctx.ContextItem;
        if (item == null)
            throw XPathException.NoContext("fn:" + func + " has no context item");
        if (!(item is IXdmNode node))
            throw XPathException.Type("The context item of fn:" + func + " is not a node");
        return node;
    }


    private static IXdmNode GetDocumentRoot(IXdmNode node, string func)
    {
        var root = node.Root;
        if (!root.IsDocument)
            throw XPathException.Of("FODC0001", "The tree searched by fn:" + func + " is not rooted at a document node");
        return root;
    }

    /// <summary>Split at XML whitespace, dropping empty tokens.</summary>
    private static List<string> Tokenize(string s)
    {
        List<string> ret = new();
        var start = -1;
        for (var i = 0; i <= s.Length; ++i)
        {
            var ws = i == s.Length || XsdLexical.IsXmlWhitespace(s[i]);
            if (ws)
            {
                if (start >= 0)
                {
                    ret.Add(s[start..i]);
                    start = -1;
                }
            }
            else
                if (start < 0)
                    start = i;
        }
        return ret;
    }

    /// <summary>
    /// <c>fn:id($arg as xs:string*[, $node as node()]) as element()*</c>
    /// and <c>fn:element-with-id</c> with the same signature (F&amp;O 3.1
    /// sections 14.5.1 and 14.5.2). The strings are split at whitespace into the
    /// wanted ID values; the document of the node (the context node without
    /// <c>$node</c>) is searched iteratively for elements with an ID
    /// attribute (DTD type ID or <c>xml:id</c>) whose trimmed value is
    /// wanted, and for elements whose own typed value is an ID: those are
    /// returned themselves by <c>fn:id</c> and as their parent element by
    /// <c>fn:element-with-id</c>. Checks for interruption every 1024
    /// elements.
    /// </summary>
    private static XdmSequence IdImpl(DynamicContext ctx, List<XdmSequence> args, bool elementWithID)
    {
        var func = elementWithID ? "element-with-id" : "id";
        var root = GetDocumentRoot(GetNodeArg(ctx, args, 1, func), func);
        HashSet<string> wanted = new();
        foreach (var item in args[0])
            wanted.UnionWith(Tokenize(((XdmAtomic)item).StringValue));
        if (wanted.Count == 0)
            return XdmSequence.Empty;

        var builder = new XdmSequence.Builder();
        Deque<IXdmNode> stack = new();
        stack.Push(root);
        var count = 0;
        while (stack.Count != 0)
        {
            if ((++count & 0x3ff) == 0)
                ctx.CheckInterrupt();
            var node = stack.Pop();
            if (node.IsElement)
            {
                for (var i = 0; i < node.AttributeCount; ++i)
                {
                    var attr = node.GetAttributeAtIndex(i);
                    if (attr.IdKind == XdmIdKind.Id && wanted.Contains(JavaText.TrimControl(attr.Value!)))
                    {
                        builder.Add(node);
                        break;
                    }
                }
                // An element whose typed value is an ID identifies its parent
                if (node.IdKind == XdmIdKind.Id && wanted.Contains(JavaText.TrimControl(node.StringValue)))
                {
                    if (!elementWithID)
                        builder.Add(node);
                    else
                    {
                        var parent = node.Parent;
                        if (parent != null && parent.IsElement)
                            builder.Add(parent);
                    }
                }
            }
            for (var i = node.ChildCount - 1; i >= 0; --i)
            {
                var child = node.GetChildAtIndex(i);
                if (child.IsElement)
                    stack.Push(child);
            }
        }
        return NodeSorter.SortAndDeduplicate(builder.Build());
    }

    private static bool IsIDRef(IXdmNode node)
    {
        var kind = node.IdKind;
        return kind == XdmIdKind.IdRef || kind == XdmIdKind.IdRefs;
    }

    private static bool MatchesIDRef(string value, HashSet<string> wanted)
    {
        foreach (var token in Tokenize(value))
            if (wanted.Contains(token))
                return true;
        return false;
    }

    /// <summary>
    /// <c>fn:idref($arg as xs:string*[, $node as node()]) as node()*</c>
    /// (F&amp;O 3.1 section 14.5.3): every string that is a single token after
    /// whitespace collapsing is a wanted ID value; the document of the node (the
    /// context node without <c>$node</c>) is searched iteratively for
    /// elements and attributes of kind IDREF or IDREFS that reference one of
    /// them. The traversal visits nodes in document order, so the result needs no
    /// sorting. Checks for interruption every 1024 elements.
    /// </summary>
    private static XdmSequence Idref(DynamicContext ctx, List<XdmSequence> args)
    {
        var root = GetDocumentRoot(GetNodeArg(ctx, args, 1, "idref"), "idref");
        // Each string is one candidate ID value (after whitespace collapsing);
        // a string that is not a single token can never match
        HashSet<string> wanted = new();
        foreach (var item in args[0])
        {
            var tokens = Tokenize(((XdmAtomic)item).StringValue);
            if (tokens.Count == 1)
                wanted.Add(tokens[0]);
        }
        if (wanted.Count == 0)
            return XdmSequence.Empty;

        var builder = new XdmSequence.Builder();
        Deque<IXdmNode> stack = new();
        stack.Push(root);
        var count = 0;
        while (stack.Count != 0)
        {
            if ((++count & 0x3ff) == 0)
                ctx.CheckInterrupt();
            var node = stack.Pop();
            if (node.IsElement)
            {
                if (IsIDRef(node) && MatchesIDRef(node.StringValue, wanted))
                    builder.Add(node);
                for (var i = 0; i < node.AttributeCount; ++i)
                {
                    var attr = node.GetAttributeAtIndex(i);
                    if (IsIDRef(attr) && MatchesIDRef(attr.Value!, wanted))
                        builder.Add(attr);
                }
            }
            for (var i = node.ChildCount - 1; i >= 0; --i)
            {
                var child = node.GetChildAtIndex(i);
                if (child.IsElement)
                    stack.Push(child);
            }
        }
        return builder.Build();
    }

    /// <summary>
    /// <c>fn:lang($testlang as xs:string?[, $node as node()]) as
    /// xs:boolean</c> (F&amp;O 3.1 section 13.4): find the nearest
    /// <c>xml:lang</c> attribute on the node or its ancestors; it matches
    /// if, both lower-cased with the root locale, it equals the test language
    /// or starts with it followed by <c>-</c>. An empty test language
    /// counts as the empty string.
    /// </summary>
    private static XdmSequence Lang(DynamicContext ctx, List<XdmSequence> args)
    {
        var testArg = args[0];
        var test = testArg.IsEmpty ? "" : ((XdmAtomic)testArg[0]).StringValue
            .ToLowerInvariant();
        for (var node = GetNodeArg(ctx, args, 1, "lang"); node != null; node = node.Parent)
        {
            var langAttr = node.Kind == XdmNodeKind.Element ? node.GetAttribute(XdmConstants.NsXml, "lang")
                                                                                                                                    : null;
            if (langAttr != null)
            {
                var lang = langAttr.Value!.ToLowerInvariant();
                return BoolImpl(lang.Equals(test) || lang.StartsWith(test + "-", StringComparison.Ordinal));
            }
        }
        return BoolImpl(false);
    }

    /// <summary>
    /// <c>fn:innermost($nodes as node()*) as node()*</c> and
    /// <c>fn:outermost</c> with the same signature (F&amp;O 3.1 sections
    /// 13.8 and 13.9). The nodes are first sorted into document order without
    /// duplicates. Innermost keeps the nodes that are not an ancestor of another
    /// node in the set (the ancestors of every node are marked once, stopping at
    /// the first already marked one); outermost keeps the nodes that have no
    /// ancestor in the set. Checks for interruption once per node.
    /// </summary>
    private static XdmSequence InnermostOutermost(DynamicContext ctx, XdmSequence input, bool innermost)
    {
        var nodes = NodeSorter.SortAndDeduplicate(input);
        if (nodes.Count <= 1)
            return nodes;
        HashSet<IXdmNode> inSet = new(ReferenceEqualityComparer.Instance);
        foreach (var item in nodes)
            inSet.Add((IXdmNode)item);
        var builder = new XdmSequence.Builder();
        if (innermost)
        {
            // Mark every ancestor of a node in the set
            HashSet<IXdmNode> hasDescendant = new(ReferenceEqualityComparer.Instance);
            foreach (var item in nodes)
            {
                ctx.CheckInterrupt();
                for (var anc = ((IXdmNode)item).Parent; anc != null; anc = anc.Parent)
                    if (!hasDescendant.Add(anc))
                        break;
            }
            foreach (var item in nodes)
                if (!hasDescendant.Contains(item))
                    builder.Add(item);
        }
        else
        {
            foreach (var item in nodes)
            {
                ctx.CheckInterrupt();
                var hasAncestor = false;
                for (var anc = ((IXdmNode)item).Parent; anc != null; anc = anc.Parent)
                    if (inSet.Contains(anc))
                    {
                        hasAncestor = true;
                        break;
                    }
                if (!hasAncestor)
                    builder.Add(item);
            }
        }
        return builder.Build();
    }

    /// <summary>
    /// Register the sequence functions <c>fn:empty</c> (<c>Empty</c>),
    /// <c>fn:exists</c> (<c>Exists</c>), <c>fn:head</c>,
    /// <c>fn:tail</c>, <c>fn:insert-before</c>,
    /// <c>fn:remove</c>, <c>fn:reverse</c>,
    /// <c>fn:subsequence</c>, <c>fn:unordered</c> (returns its
    /// argument unchanged), <c>fn:distinct-values</c>,
    /// <c>fn:index-of</c>, <c>fn:deep-equal</c>, the cardinality
    /// checks <c>fn:zero-or-one</c> (FORG0003), <c>fn:one-or-more</c>
    /// (FORG0004) and <c>fn:exactly-one</c> (FORG0005), the ID functions
    /// <c>fn:id</c>, <c>fn:element-with-id</c> and
    /// <c>fn:idref</c> and <c>fn:lang</c> (with a focus-dependent
    /// form without node argument), and <c>fn:innermost</c> and
    /// <c>fn:outermost</c>.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "empty", "(item()*) as xs:boolean", Empty);
        lib.Register(ns, "exists", "(item()*) as xs:boolean", Exists);
        lib.Register(ns, "head", "(item()*) as item()?", (ctx, args) =>
        {
            var seq = args[0];
            return seq.IsEmpty ? XdmSequence.Empty : XdmSequence.Of(seq[0]);
        });
        lib.Register(ns, "tail", "(item()*) as item()*", (ctx, args) =>
        {
            var seq = args[0];
            return seq.Count <= 1 ? XdmSequence.Empty : seq.SubSequence(1, seq.Count);
        });
        lib.Register(ns, "insert-before", "(item()*, xs:integer, item()*) as item()*", (ctx, args) => InsertBefore(args));
        lib.Register(ns, "remove", "(item()*, xs:integer) as item()*", (ctx, args) => Remove(args));
        lib.Register(ns, "reverse", "(item()*) as item()*", (ctx, args) => Reverse(args[0]));
        lib.Register(ns, "subsequence", "(item()*, xs:double) as item()*", (ctx, args) => Subsequence(args));
        lib.Register(ns, "subsequence", "(item()*, xs:double, xs:double) as item()*", (ctx, args) => Subsequence(args));
        lib.Register(ns, "unordered", "(item()*) as item()*", (ctx, args) => args[0]);
        lib.Register(ns, "distinct-values", "(xs:anyAtomicType*) as xs:anyAtomicType*", FnSequence.DistinctValues);
        lib.Register(ns, "distinct-values", "(xs:anyAtomicType*, xs:string) as xs:anyAtomicType*", FnSequence.DistinctValues);
        lib.Register(ns, "index-of", "(xs:anyAtomicType*, xs:anyAtomicType) as xs:integer*", FnSequence.IndexOf);
        lib.Register(ns, "index-of", "(xs:anyAtomicType*, xs:anyAtomicType, xs:string) as xs:integer*", FnSequence.IndexOf);
        lib.Register(ns, "deep-equal", "(item()*, item()*) as xs:boolean", FnSequence.DeepEqualImpl);
        lib.Register(ns, "deep-equal", "(item()*, item()*, xs:string) as xs:boolean", FnSequence.DeepEqualImpl);
        lib.Register(ns, "zero-or-one", "(item()*) as item()?", (ctx, args) =>
        {
            if (args[0].Count > 1)
                throw XPathException.Of("FORG0003", "fn:zero-or-one called with a sequence of more than one item");
            return args[0];
        });
        lib.Register(ns, "one-or-more", "(item()*) as item()+", (ctx, args) =>
        {
            if (args[0].IsEmpty)
                throw XPathException.Of("FORG0004", "fn:one-or-more called with an empty sequence");
            return args[0];
        });
        lib.Register(ns, "exactly-one", "(item()*) as item()", (ctx, args) =>
        {
            if (!args[0].IsSingleton)
                throw XPathException.Of("FORG0005", "fn:exactly-one called with a sequence of " + args[0].Count + " items");
            return args[0];
        });
        lib.Register(ns, "id", "(xs:string*) as element()*", (ctx, args) => IdImpl(ctx, args, false), true);
        lib.Register(ns, "id", "(xs:string*, node()) as element()*", (ctx, args) => IdImpl(ctx, args, false));
        lib.Register(ns, "element-with-id", "(xs:string*) as element()*", (ctx, args) => IdImpl(ctx, args, true), true);
        lib.Register(ns, "element-with-id", "(xs:string*, node()) as element()*", (ctx, args) => IdImpl(ctx, args, true));
        lib.Register(ns, "idref", "(xs:string*) as node()*", FnSequence.Idref, true);
        lib.Register(ns, "idref", "(xs:string*, node()) as node()*", FnSequence.Idref);
        lib.Register(ns, "lang", "(xs:string?) as xs:boolean", FnSequence.Lang, true);
        lib.Register(ns, "lang", "(xs:string?, node()) as xs:boolean", FnSequence.Lang);
        lib.Register(ns, "innermost", "(node()*) as node()*", (ctx, args) => InnermostOutermost(ctx, args[0], true));
        lib.Register(ns, "outermost", "(node()*) as node()*", (ctx, args) => InnermostOutermost(ctx, args[0], false));
    }
}
