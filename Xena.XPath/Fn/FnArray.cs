// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>Function family: the array: namespace functions (F&amp;O 3.1 section 17.3).</summary>
public sealed class FnArray
{
    private static readonly FnArray Instance = new FnArray();

    private FnArray()
    { }

    /// <summary>A member of the <c>array:sort</c> input with its prepared sort key.</summary>
    private sealed record SortEntry(XdmSequence Member, XdmSequence Key)
    { }


    private static XdmArray Array(List<XdmSequence> args, int index)
    {
        return (XdmArray)args[index][0];
    }


    private static BigInteger IntegerImpl(List<XdmSequence> args, int index)
    {
        return ((XdmAtomic)args[index][0]).BigIntegerValue;
    }

    private static int CheckPosition(BigInteger pos, int max)
    {
        if (pos.Signum <= 0 || pos.CompareTo(new BigInteger(max)) > 0)
            throw XPathException.Of("FOAY0001", "Array position " + pos + " is out of bounds (1.." + max + ")");
        return pos.IntValue() - 1;
    }

    private static XdmSequence One(IXdmItem item)
    {
        return XdmSequence.Of(item);
    }

    /// <summary>
    /// <c>array:subarray($array as array(*), $start as xs:integer[, $length as
    /// xs:integer]) as array(*)</c> (F&amp;O 3.1 section 17.3.5): the members
    /// from position <c>$start</c> (1 to size + 1), <c>$length</c> of
    /// them or all up to the end.
    /// </summary>
    private static XdmSequence Subarray(List<XdmSequence> args)
    {
        var array = Array(args, 0);
        var start = IntegerImpl(args, 1);
        var size = array.Count;
        var startCount = CheckPosition(start, size + 1);
        int lengthCount;
        if (args.Count > 2)
        {
            var length = IntegerImpl(args, 2);
            if (length.Signum < 0)
                throw XPathException.Of("FOAY0002", "The length " + length + " of array:subarray is negative");
            if (length.CompareTo(new BigInteger(size - startCount)) > 0)
                throw XPathException.Of("FOAY0001", "array:subarray exceeds the array bounds");
            lengthCount = length.IntValue();
        }
        else
            lengthCount = size - startCount;
        return One(array.SubArray(startCount, startCount + lengthCount));
    }

    /// <summary>
    /// <c>array:remove($array as array(*), $positions as xs:integer*) as
    /// array(*)</c> (F&amp;O 3.1 section 17.3.6): drop the members at the
    /// given 1-based positions; duplicates and order of the positions do not
    /// matter. No position returns the array as it is.
    /// </summary>
    private static XdmSequence Remove(List<XdmSequence> args)
    {
        var array = Array(args, 0);
        var drop = new BitSet(array.Count);
        foreach (var pos in args[1])
            drop.Set(CheckPosition(((XdmAtomic)pos).BigIntegerValue, array.Count));
        if (drop.IsEmpty())
            return One(array);
        var builder = new XdmArray.Builder(array.Count);
        for (var i = 0; i < array.Count; ++i)
            if (!drop.Get(i))
                builder.Add(array.Get(i));
        return One(builder.Build());
    }

    /// <summary>
    /// <c>array:join($arrays as array(*)*) as array(*)</c> (F&amp;O 3.1
    /// section 17.3.11): concatenate the members of all arrays in order. A single
    /// array is returned as it is, no array gives the empty array.
    /// </summary>
    private static XdmSequence Join(List<XdmSequence> args)
    {
        var arrays = args[0];
        if (arrays.IsSingleton)
            return arrays;
        var builder = new XdmArray.Builder();
        foreach (var item in arrays)
            builder.AddAll((XdmArray)item);
        return One(builder.Build());
    }

    /// <summary>
    /// <c>array:for-each($array as array(*), $action as function(item()*) as
    /// item()*) as array(*)</c> (F&amp;O 3.1 section 17.3.12): an array with
    /// the result of the function for each member, in order. Checks for
    /// interruption before every call.
    /// </summary>
    private static XdmSequence ForEach(DynamicContext ctx, List<XdmSequence> args)
    {
        var array = Array(args, 0);
        var func = args[1][0];
        var builder = new XdmArray.Builder(array.Count);
        foreach (var member in array.Members())
        {
            ctx.CheckInterrupt();
            builder.Add(XPathEvaluator.CallFunction(ctx, func, [member]));
        }
        return One(builder.Build());
    }

    /// <summary>
    /// <c>array:filter($array as array(*), $function as function(item()*) as
    /// xs:boolean) as array(*)</c> (F&amp;O 3.1 section 17.3.13): keep the
    /// members for which the function returns <c>true</c>, in order.
    /// </summary>
    private static XdmSequence Filter(DynamicContext ctx, List<XdmSequence> args)
    {
        var array = Array(args, 0);
        var func = args[1][0];
        var builder = new XdmArray.Builder(array.Count);
        foreach (var member in array.Members())
        {
            ctx.CheckInterrupt();
            var result = XPathEvaluator.CallFunction(ctx, func, [member]);
            if (!result.IsSingleton ||
                !(result[0] is XdmAtomic @bool) ||
                @bool.Type != AtomicType.Boolean)
                throw XPathException.Type("The predicate of array:filter must return a single xs:boolean");
            if (@bool.BooleanValue)
                builder.Add(member);
        }
        return One(builder.Build());
    }

    /// <summary>
    /// <c>array:fold-left($array as array(*), $zero as item()*, $function as
    /// function(item()*, item()*) as item()*) as item()*</c> (F&amp;O 3.1
    /// section 17.3.14): starting with the zero value, call the function with the
    /// accumulator and each member from first to last.
    /// </summary>
    private static XdmSequence FoldLeft(DynamicContext ctx, List<XdmSequence> args)
    {
        var array = Array(args, 0);
        var func = args[2][0];
        var acc = args[1];
        foreach (var member in array.Members())
        {
            ctx.CheckInterrupt();
            acc = XPathEvaluator.CallFunction(ctx, func, [acc, member]);
        }
        return acc;
    }

    /// <summary>
    /// <c>array:fold-right($array as array(*), $zero as item()*, $function as
    /// function(item()*, item()*) as item()*) as item()*</c> (F&amp;O 3.1
    /// section 17.3.15): starting with the zero value, call the function with
    /// each member from last to first and the accumulator; iterative.
    /// </summary>
    private static XdmSequence FoldRight(DynamicContext ctx, List<XdmSequence> args)
    {
        var array = Array(args, 0);
        var func = args[2][0];
        var acc = args[1];
        for (var i = array.Count - 1; i >= 0; --i)
        {
            ctx.CheckInterrupt();
            acc = XPathEvaluator.CallFunction(ctx, func, [array.Get(i), acc]);
        }
        return acc;
    }

    /// <summary>
    /// <c>array:for-each-pair($array1 as array(*), $array2 as array(*),
    /// $function as function(item()*, item()*) as item()*) as array(*)</c>
    /// (F&amp;O 3.1 section 17.3.16): an array with the result of the function
    /// for the members at the same position, up to the size of the smaller array.
    /// </summary>
    private static XdmSequence ForEachPair(DynamicContext ctx, List<XdmSequence> args)
    {
        var array1 = Array(args, 0);
        var array2 = Array(args, 1);
        var func = args[2][0];
        var count = Math.Min(array1.Count, array2.Count);
        var builder = new XdmArray.Builder(count);
        for (var i = 0; i < count; ++i)
        {
            ctx.CheckInterrupt();
            builder.Add(XPathEvaluator.CallFunction(ctx, func, [array1.Get(i), array2.Get(i)]));
        }
        return One(builder.Build());
    }

    /// <summary>
    /// Prepare a sort key of <c>array:sort</c>: atomise the value and
    /// replace every xs:untypedAtomic value by an xs:string with the same string
    /// value, so untyped keys compare as strings.
    /// </summary>
    private static XdmSequence GetSortKey(XdmSequence value)
    {
        var atoms = Atomizer.Atomize(value);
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
    /// Compare two sort keys of <c>array:sort</c> item by item with
    /// AtomicComparator.compareForOrder; the first difference decides. If
    /// one key is a prefix of the other, the shorter one comes first.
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

    /// <summary>
    /// <c>array:sort($array as array(*)[, $collation as xs:string?[, $key as
    /// function(item()*) as xs:anyAtomicType*]]) as array(*)</c> (F&amp;O 3.1
    /// section 17.3.17). The key of every member is the member itself or the
    /// result of the key function, prepared by <c>GetSortKey</c>.
    /// Without a collation argument, or with an empty one, the default collation
    /// of the static context is used; an explicit collation URI is resolved
    /// against the static base URI. The sort is stable.
    /// </summary>
    private static XdmSequence SortImpl(DynamicContext ctx, List<XdmSequence> args)
    {
        var array = Array(args, 0);
        ICollation? collation;
        if (args.Count >= 2 && !args[1].IsEmpty)
            collation = FnSequence.GetCollation(ctx, args[1]);
        else
            collation = FnSequence.GetDefaultCollation(ctx)!;
        var keyFunc = args.Count >= 3 ? args[2][0] : null;
        List<SortEntry> entries = new(array.Count);
        foreach (var member in array.Members())
        {
            ctx.CheckInterrupt();
            var key = keyFunc != null ? XPathEvaluator.CallFunction(ctx, keyFunc, [member])
                                                                                                : member;
            entries.Add(new SortEntry(member, GetSortKey(key)));
        }
        // List.sort is a stable merge sort
        Arith.StableSort(entries, (a, b) => CompareKeys(a.Key, b.Key, collation, ctx));
        var builder = new XdmArray.Builder(entries.Count);
        foreach (var entry in entries)
            builder.Add(entry.Member);
        return One(builder.Build());
    }


    private static XdmSequence Head(XdmArray array)
    {
        if (array.IsEmpty)
            throw XPathException.Of("FOAY0001", "array:head of an empty array");
        return array.Get(0);
    }


    private static XdmSequence Tail(XdmArray array)
    {
        if (array.IsEmpty)
            throw XPathException.Of("FOAY0001", "array:tail of an empty array");
        return One(array.SubArray(1, array.Count));
    }

    /// <summary>Flatten arrays recursively (array:flatten), also used by serialisation.</summary>
    public static XdmSequence Flatten(XdmSequence input)
    {
        var anyArray = false;
        foreach (var item in input)
            if (item is XdmArray)
            {
                anyArray = true;
                break;
            }
        if (!anyArray)
            return input;
        var builder = new XdmSequence.Builder();
        Deque<IXdmItem> stack = new();
        for (var i = input.Count - 1; i >= 0; --i)
            stack.Push(input[i]);
        while (stack.Count != 0)
        {
            var item = stack.Pop();
            if (item is XdmArray array)
            {
                for (var i = array.Count - 1; i >= 0; --i)
                {
                    var member = array.Get(i);
                    for (var j = member.Count - 1; j >= 0; --j)
                        stack.Push(member[j]);
                }
            }
            else
                builder.Add(item);
        }
        return builder.Build();
    }

    /// <summary>
    /// Register the functions of F&amp;O 3.1 section 17.3:
    /// <c>array:size</c>, <c>array:get</c> and <c>array:put</c>
    /// (FOAY0001 for a position outside 1 to size), <c>array:append</c>,
    /// <c>array:subarray</c> (arity 2 and 3), <c>array:remove</c>,
    /// <c>array:insert-before</c> (FOAY0001 for a position outside 1 to
    /// size + 1), <c>array:head</c>, <c>array:tail</c>,
    /// <c>array:reverse</c>, <c>array:join</c>,
    /// <c>array:flatten</c>, <c>array:for-each</c>,
    /// <c>array:filter</c>, <c>array:fold-left</c>,
    /// <c>array:fold-right</c>, <c>array:for-each-pair</c> and
    /// <c>array:sort</c> (arity 1 to 3). The arrays are immutable; every
    /// modifying function returns a new array.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = FunctionLibrary.NsArray;
        lib.Register(ns, "size", "(array(*)) as xs:integer", (ctx, args) => One(XdmAtomic.Integer(Array(args, 0).Count)));
        lib.Register(ns, "get", "(array(*), xs:integer) as item()*", (ctx, args) =>
        {
            var array = Array(args, 0);
            return array.Get(CheckPosition(IntegerImpl(args, 1), array.Count));
        });
        lib.Register(ns, "put", "(array(*), xs:integer, item()*) as array(*)", (ctx, args) =>
        {
            var array = Array(args, 0);
            return One(array.Put(CheckPosition(IntegerImpl(args, 1), array.Count), args[2]));
        });
        lib.Register(ns, "append", "(array(*), item()*) as array(*)", (ctx, args) => One(Array(args, 0).Append(args[1])));
        lib.Register(ns, "subarray", "(array(*), xs:integer) as array(*)", (ctx, args) => Subarray(args));
        lib.Register(ns, "subarray", "(array(*), xs:integer, xs:integer) as array(*)", (ctx, args) => Subarray(args));
        lib.Register(ns, "remove", "(array(*), xs:integer*) as array(*)", (ctx, args) => Remove(args));
        lib.Register(ns, "insert-before", "(array(*), xs:integer, item()*) as array(*)", (ctx, args) =>
        {
            var array = Array(args, 0);
            return One(array.InsertBefore(CheckPosition(IntegerImpl(args, 1), array.Count + 1), args[2]));
        });
        lib.Register(ns, "head", "(array(*)) as item()*", (ctx, args) => Head(Array(args, 0)));
        lib.Register(ns, "tail", "(array(*)) as array(*)", (ctx, args) => Tail(Array(args, 0)));
        lib.Register(ns, "reverse", "(array(*)) as array(*)", (ctx, args) => One(Array(args, 0).Reverse()));
        lib.Register(ns, "join", "(array(*)*) as array(*)", (ctx, args) => Join(args));
        lib.Register(ns, "flatten", "(item()*) as item()*", (ctx, args) => Flatten(args[0]));
        lib.Register(ns, "for-each", "(array(*), function(item()*) as item()*) as array(*)", FnArray.ForEach);
        lib.Register(ns, "filter", "(array(*), function(item()*) as xs:boolean) as array(*)", FnArray.Filter);
        lib.Register(ns, "fold-left", "(array(*), item()*, function(item()*, item()*) as item()*) as item()*", FnArray.FoldLeft);
        lib.Register(ns, "fold-right", "(array(*), item()*, function(item()*, item()*) as item()*) as item()*", FnArray.FoldRight);
        lib.Register(ns, "for-each-pair", "(array(*), array(*), function(item()*, item()*) as item()*) as array(*)", FnArray.ForEachPair);
        lib.Register(ns, "sort", "(array(*)) as array(*)", FnArray.SortImpl);
        lib.Register(ns, "sort", "(array(*), xs:string?) as array(*)", FnArray.SortImpl);
        lib.Register(ns, "sort", "(array(*), xs:string?, function(item()*) as xs:anyAtomicType*) as array(*)", FnArray.SortImpl);
    }
}
