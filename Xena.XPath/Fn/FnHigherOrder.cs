// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;

namespace Xena.XPath.Fn;

/// <summary>Function family: fn:function-lookup, fn:function-name, fn:function-arity, fn:for-each, fn:filter, fn:fold-left, fn:fold-right, fn:for-each-pair, fn:sort, fn:apply.</summary>
public sealed class FnHigherOrder
{
    private static readonly FnHigherOrder Instance = new FnHigherOrder();

    private FnHigherOrder()
    { }

    /// <summary>
    /// Call a function item (or map or array) with one argument through
    /// XPathEvaluator.callFunction, which applies the function conversion
    /// rules of its signature.
    /// </summary>
    private static XdmSequence Call1(DynamicContext ctx, IXdmItem func, XdmSequence arg)
    {
        return XPathEvaluator.CallFunction(ctx, func, [arg]);
    }

    /// <summary>
    /// Call a function item with two arguments, like
    /// XdmSequence).
    /// </summary>
    private static XdmSequence Call2(DynamicContext ctx, IXdmItem func, XdmSequence arg1, XdmSequence arg2)
    {
        return XPathEvaluator.CallFunction(ctx, func, [arg1, arg2]);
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
    /// <c>fn:function-lookup($name as xs:QName, $arity as xs:integer) as
    /// function(*)?</c> (F&amp;O 3.1 section 16.1.1): find the function
    /// through int) of the
    /// static context and return it as a function item that keeps the dynamic
    /// context of this call (so a focus-dependent function such as
    /// <c>position#0</c> sees the focus of the lookup). A negative arity or
    /// one that does not fit in 31 bits gives the empty sequence, as does an
    /// unknown function.
    /// </summary>
    private static XdmSequence FunctionLookup(DynamicContext ctx, List<XdmSequence> args)
    {
        var name = (XdmQName)((XdmAtomic)args[0][0]).Value;
        var arity = ((XdmAtomic)args[1][0]).BigIntegerValue;
        if (arity.Signum < 0 || arity.GetBitLength() >= 31)
            return XdmSequence.Empty;
        var def = ctx.StaticContext.FunctionLibrary.GetFunctionForLookup(name, arity.IntValue());
        if (def == null)
            return XdmSequence.Empty;
        // The dynamic context of the function-lookup call is part of the closure
        return XdmSequence.Of(new BuiltInFunctionItem(def, ctx));
    }

    /// <summary>
    /// <c>fn:function-name($func as function(*)) as xs:QName?</c> (F&amp;O
    /// 3.1 section 16.1.2). Maps, arrays and anonymous functions give the empty
    /// sequence. A name without prefix in one of the standard namespaces (fn, xs,
    /// math, map, array) gets its conventional prefix; other names are returned
    /// as they are.
    /// </summary>
    private static XdmSequence FunctionName(List<XdmSequence> args)
    {
        var func = args[0][0];
        if (!(func is IXdmFunction function))
            return XdmSequence.Empty;
        var name = function.Name;
        if (name == null)
            return XdmSequence.Empty;
        if (!name.HasPrefix)
        {
            var prefix = GetConventionalPrefix(name.NamespaceUri);
            if (prefix.Length != 0)
                return XdmSequence.Of(XdmAtomic.QName(new XdmQName(name.NamespaceUri, name.LocalName, prefix)));
        }
        return XdmSequence.Of(XdmAtomic.QName(name));
    }

    /// <summary>
    /// <c>fn:for-each($seq as item()*, $action as function(item()) as item()*)
    /// as item()*</c> (F&amp;O 3.1 section 16.2.1): call the function for
    /// every item in order and concatenate the results. Checks for interruption
    /// before every call.
    /// </summary>
    private static XdmSequence ForEach(DynamicContext ctx, List<XdmSequence> args)
    {
        var func = args[1][0];
        var builder = new XdmSequence.Builder();
        foreach (var item in args[0])
        {
            ctx.CheckInterrupt();
            builder.AddAll(Call1(ctx, func, XdmSequence.Of(item)));
        }
        return builder.Build();
    }

    /// <summary>
    /// <c>fn:filter($seq as item()*, $f as function(item()) as xs:boolean) as
    /// item()*</c> (F&amp;O 3.1 section 16.2.2): keep the items for which the
    /// function returns <c>true</c>, in order. Checks for interruption
    /// before every call.
    /// </summary>
    private static XdmSequence Filter(DynamicContext ctx, List<XdmSequence> args)
    {
        var func = args[1][0];
        var builder = new XdmSequence.Builder();
        foreach (var item in args[0])
        {
            ctx.CheckInterrupt();
            var result = Call1(ctx, func, XdmSequence.Of(item));
            if (!result.IsSingleton ||
                !(result[0] is XdmAtomic @bool) ||
                @bool.Type != AtomicType.Boolean)
                throw XPathException.Type("The predicate of fn:filter must return a single xs:boolean");
            if (@bool.BooleanValue)
                builder.Add(item);
        }
        return builder.Build();
    }

    /// <summary>
    /// <c>fn:fold-left($seq as item()*, $zero as item()*, $f as
    /// function(item()*, item()) as item()*) as item()*</c> (F&amp;O 3.1
    /// section 16.2.3): starting with the zero value, call the function with the
    /// accumulator and each item from first to last.
    /// </summary>
    private static XdmSequence FoldLeft(DynamicContext ctx, List<XdmSequence> args)
    {
        var func = args[2][0];
        var acc = args[1];
        foreach (var item in args[0])
        {
            ctx.CheckInterrupt();
            acc = Call2(ctx, func, acc, XdmSequence.Of(item));
        }
        return acc;
    }

    /// <summary>
    /// <c>fn:fold-right($seq as item()*, $zero as item()*, $f as
    /// function(item(), item()*) as item()*) as item()*</c> (F&amp;O 3.1
    /// section 16.2.4): starting with the zero value, call the function with each
    /// item from last to first and the accumulator. Iterative, so a long sequence
    /// cannot overflow the Java stack.
    /// </summary>
    private static XdmSequence FoldRight(DynamicContext ctx, List<XdmSequence> args)
    {
        var func = args[2][0];
        var seq = args[0];
        var acc = args[1];
        for (var i = seq.Count - 1; i >= 0; --i)
        {
            ctx.CheckInterrupt();
            acc = Call2(ctx, func, XdmSequence.Of(seq[i]), acc);
        }
        return acc;
    }

    /// <summary>
    /// <c>fn:for-each-pair($seq1 as item()*, $seq2 as item()*, $action as
    /// function(item(), item()) as item()*) as item()*</c> (F&amp;O 3.1
    /// section 16.2.5): call the function with the items at the same position of
    /// both sequences, up to the length of the shorter one, and concatenate the
    /// results.
    /// </summary>
    private static XdmSequence ForEachPair(DynamicContext ctx, List<XdmSequence> args)
    {
        var seq1 = args[0];
        var seq2 = args[1];
        var func = args[2][0];
        var count = Math.Min(seq1.Count, seq2.Count);
        var builder = new XdmSequence.Builder();
        for (var i = 0; i < count; ++i)
        {
            ctx.CheckInterrupt();
            builder.AddAll(Call2(ctx, func, XdmSequence.Of(seq1[i]), XdmSequence.Of(seq2[i])));
        }
        return builder.Build();
    }

    /// <summary>
    /// Prepare a sort key of <c>fn:sort</c>: atomise the value unless it
    /// consists of atomic values only, then replace every xs:untypedAtomic value
    /// by an xs:string with the same string value, so untyped keys compare as
    /// strings.
    /// </summary>
    private static XdmSequence GetSortKey(XdmSequence value)
    {
        var atomicFlag = true;
        foreach (var item in value)
            if (!(item is XdmAtomic))
                atomicFlag = false;
        var atoms = atomicFlag ? value : Atomizer.Atomize(value);
        var untyped = false;
        foreach (var item in atoms)
            if (((XdmAtomic)item).Type == AtomicType.UntypedAtomic)
                untyped = true;
        if (!untyped)
            return atoms;
        // Untyped key values compare as strings
        var builder = new XdmSequence.Builder();
        foreach (var item in atoms)
        {
            var atomic = (XdmAtomic)item;
            builder.Add(atomic.Type == AtomicType.UntypedAtomic ? XdmAtomic.String(atomic.StringValue)
                                                                                                                                        : atomic);
        }
        return builder.Build();
    }

    /// <summary>
    /// Compare two sort keys of <c>fn:sort</c> item by item with
    /// AtomicComparator.compareForOrder; the first difference decides. If
    /// one key is a prefix of the other, the shorter one comes first (so an empty
    /// key sorts before every other key).
    /// </summary>
    private static int CompareKeys(XdmSequence left, XdmSequence right, ICollation? collation, DynamicContext ctx)
    {
        var count = Math.Min(left.Count, right.Count);
        for (var i = 0; i < count; ++i)
        {
            var cmp = AtomicComparator.CompareForOrder((XdmAtomic)left[i], (XdmAtomic)right[i], collation, ctx);
            if (cmp != 0)
                return cmp;
        }
        return left.Count.CompareTo(right.Count);
    }

    /// <summary>An item of the <c>fn:sort</c> input with its prepared sort key.</summary>
    private sealed record SortEntry(IXdmItem Item, XdmSequence Key)
    { }

    /// <summary>
    /// <c>fn:sort($input as item()*[, $collation as xs:string?[, $key as
    /// function(item()) as xs:anyAtomicType*]]) as item()*</c> (F&amp;O 3.1
    /// section 16.2.6). The key of every item is the item itself or the result of
    /// the key function, prepared by <c>GetSortKey</c>. Without a
    /// collation argument, or with an empty one, the default collation of the
    /// static context is used; an explicit collation URI is resolved against the
    /// static base URI. The sort is stable, so items with equal keys keep their
    /// input order. All keys are computed before sorting, checking for
    /// interruption before each.
    /// </summary>
    private static XdmSequence SortImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var input = args[0];
        ICollation? collation;
        if (args.Count >= 2 && !args[1].IsEmpty)
            collation = FnSequence.GetCollation(ctx, args[1]);
        else
            collation = FnSequence.GetDefaultCollation(ctx)!;
        var keyFunc = args.Count >= 3 ? args[2][0] : null;
        List<SortEntry> entries = new(input.Count);
        foreach (var item in input)
        {
            ctx.CheckInterrupt();
            var itemSeq = XdmSequence.Of(item);
            var key = keyFunc != null ? Call1(ctx, keyFunc, itemSeq) : itemSeq;
            entries.Add(new SortEntry(item, GetSortKey(key)));
        }
        // List.sort is a stable merge sort
        Arith.StableSort(entries, (a, b) => CompareKeys(a.Key, b.Key, collation, ctx));
        var builder = new XdmSequence.Builder();
        foreach (var entry in entries)
            builder.Add(entry.Item);
        return builder.Build();
    }

    /// <summary>
    /// <c>fn:apply($function as function(*), $array as array(*)) as
    /// item()*</c> (F&amp;O 3.1 section 16.2.7): call the function with the
    /// members of the array as arguments.
    /// </summary>
    private static XdmSequence Apply(DynamicContext ctx, List<XdmSequence> args)
    {
        var func = args[0][0];
        var array = (XdmArray)args[1][0];
        var arity = XPathEvaluator.GetFunctionArity(func);
        if (arity != array.Count)
            throw XPathException.Of("FOAP0001", "The function has arity " + arity + " but the array has " + array.Count + " members");
        return XPathEvaluator.CallFunction(ctx, func, array.AllMembers);
    }

    /// <summary>
    /// fn:load-xquery-module (F&amp;O 3.1 section 16.3.1): this processor has no
    /// XQuery implementation, which the function reports as FOQM0006.
    /// </summary>
    private static XdmSequence LoadXQueryModule()
    {
        throw XPathException.Of("FOQM0006", "No XQuery processor is available to load a library module");
    }

    /// <summary>
    /// Register the higher-order functions of F&amp;O 3.1 section 16:
    /// <c>fn:function-lookup</c> (focus-dependent, since the function items
    /// it returns keep the focus of the call), <c>fn:function-name</c>,
    /// <c>fn:function-arity</c>, <c>fn:for-each</c>,
    /// <c>fn:filter</c>, <c>fn:fold-left</c>,
    /// <c>fn:fold-right</c>, <c>fn:for-each-pair</c>,
    /// <c>fn:sort</c> (arity 1 to 3), <c>fn:apply</c> and
    /// <c>fn:load-xquery-module</c> (arity 1 and 2, always FOQM0006).
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = XdmConstants.NsFn;
        lib.Register(ns, "function-lookup", "(xs:QName, xs:integer) as function(*)?", FnHigherOrder.FunctionLookup, true);
        lib.Register(ns, "function-name", "(function(*)) as xs:QName?", (ctx, args) => FunctionName(args));
        lib.Register(ns, "function-arity", "(function(*)) as xs:integer", (ctx, args) => XdmSequence.Of(XdmAtomic.Integer(XPathEvaluator.GetFunctionArity(args[0]
                                                                                                                                                                                                                  [0]))));
        lib.Register(ns, "for-each", "(item()*, function(item()) as item()*) as item()*", FnHigherOrder.ForEach);
        lib.Register(ns, "filter", "(item()*, function(item()) as xs:boolean) as item()*", FnHigherOrder.Filter);
        lib.Register(ns, "fold-left", "(item()*, item()*, function(item()*, item()) as item()*) as item()*", FnHigherOrder.FoldLeft);
        lib.Register(ns, "fold-right", "(item()*, item()*, function(item(), item()*) as item()*) as item()*", FnHigherOrder.FoldRight);
        lib.Register(ns, "for-each-pair", "(item()*, item()*, function(item(), item()) as item()*) as item()*", FnHigherOrder.ForEachPair);
        lib.Register(ns, "sort", "(item()*) as item()*", FnHigherOrder.SortImpl);
        lib.Register(ns, "sort", "(item()*, xs:string?) as item()*", FnHigherOrder.SortImpl);
        lib.Register(ns, "sort", "(item()*, xs:string?, function(item()) as xs:anyAtomicType*) as item()*", FnHigherOrder.SortImpl);
        lib.Register(ns, "apply", "(function(*), array(*)) as item()*", FnHigherOrder.Apply);
        lib.Register(ns, "load-xquery-module", "(xs:string) as map(*)", (ctx, args) => LoadXQueryModule());
        lib.Register(ns, "load-xquery-module", "(xs:string, map(*)) as map(*)", (ctx, args) => LoadXQueryModule());
    }
}
