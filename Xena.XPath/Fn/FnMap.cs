// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>Function family: the map: namespace functions (F&amp;O 3.1 section 17.1).</summary>
public sealed class FnMap
{
    private static readonly FnMap Instance = new FnMap();

    private FnMap()
    { }


    private static XdmMap Map(List<XdmSequence> args, int index)
    {
        return (XdmMap)args[index][0];
    }


    private static XdmAtomic Atomic(List<XdmSequence> args, int index)
    {
        return (XdmAtomic)args[index][0];
    }

    /// <summary>
    /// <c>map:merge($maps as map(*)*[, $options as map(*)]) as map(*)</c>
    /// (F&amp;O 3.1 section 17.1.2). The <c>duplicates</c> option (default
    /// <c>use-first</c>) is validated first, even if there is nothing to
    /// merge. No map gives the empty map, a single map is returned as it is.
    /// Otherwise the entries are added map by map, in order; for a key that is
    /// already present, <c>reject</c> raises FOJS0003,
    /// <c>use-last</c> replaces the value, <c>combine</c> appends the
    /// new value to the old one, and <c>use-first</c> and
    /// <c>use-any</c> keep the first value. Checks for interruption once
    /// per input map.
    /// </summary>
    private static XdmSequence Merge(DynamicContext ctx, List<XdmSequence> args)
    {
        var duplicates = "use-first";
        if (args.Count > 1)
        {
            var value = FnOptionMap.GetOption(Map(args, 1), "duplicates", FnOptionMap.String, ctx);
            if (value != null)
                duplicates = ((XdmAtomic)value[0]).StringValue;
        }
        switch (duplicates)
        {
            case "reject":
            case "use-first":
            case "use-last":
            case "use-any":
            case "combine":
                break;
            default:
                throw XPathException.Of("FOJS0005", "Invalid value '" + duplicates + "' for option 'duplicates'");
        }
        var maps = args[0];
        if (maps.IsEmpty)
            return XdmSequence.Of(XdmMap.Empty);
        if (maps.IsSingleton)
            return maps;
        var builder = new XdmMap.Builder();
        foreach (var item in maps)
        {
            ctx.CheckInterrupt();
            foreach (var entry in ((XdmMap)item).Entries())
            {
                var old = builder.Get(entry.Key);
                if (old == null)
                    builder.Put(entry.Key, entry.Value);
                else
                    switch (duplicates)
                    {
                        case "reject":
                            throw XPathException.Of("FOJS0003", "Duplicate key '" + entry.Key.Lexical + "' in map:merge");
                        case "use-last":
                            builder.Put(entry.Key, entry.Value);
                            break;
                        case "combine":
                            builder.Put(entry.Key, XdmSequence.Concat(old, entry.Value));
                            break;
                        default:
                            // use-first, use-any: keep the first
                            break;
                    }
            }
        }
        return XdmSequence.Of(builder.Build());
    }

    /// <summary>
    /// <c>map:find($input as item()*, $key as xs:anyAtomicType) as
    /// array(*)</c> (F&amp;O 3.1 section 17.1.7): collect the values of every
    /// map with that key found anywhere in the input, searching recursively
    /// through the values of map entries and the members of arrays. The walk is
    /// pre-order depth-first in input order with an explicit stack, so deep
    /// nesting cannot overflow the Java stack; items that are neither maps nor
    /// arrays are skipped. Checks for interruption every 1024 items.
    /// </summary>
    private static XdmSequence Find(DynamicContext ctx, List<XdmSequence> args)
    {
        var key = Atomic(args, 1);
        var result = new XdmArray.Builder();
        // Pre-order depth-first walk with an explicit stack of pending items
        Deque<IXdmItem> stack = new();
        var input = args[0];
        for (var i = input.Count - 1; i >= 0; --i)
            stack.Push(input[i]);
        var steps = 0;
        while (stack.Count != 0)
        {
            if ((++steps & 0x3ff) == 0)
                ctx.CheckInterrupt();
            var item = stack.Pop();
            if (item is XdmMap map)
            {
                var value = map.Get(key);
                if (value != null)
                    result.Add(value);
                var entries = map.AllEntries;
                for (var i = entries.Count - 1; i >= 0; --i)
                {
                    var entryValue = entries[i].Value;
                    for (var j = entryValue.Count - 1; j >= 0; --j)
                        stack.Push(entryValue[j]);
                }
            }
            else
                if (item is XdmArray array)
                {
                    for (var i = array.Count - 1; i >= 0; --i)
                    {
                        var member = array.Get(i);
                        for (var j = member.Count - 1; j >= 0; --j)
                            stack.Push(member[j]);
                    }
                }
        }
        return XdmSequence.Of(result.Build());
    }

    /// <summary>
    /// <c>map:for-each($map as map(*), $action as function(xs:anyAtomicType,
    /// item()*) as item()*) as item()*</c> (F&amp;O 3.1 section 17.1.11): call
    /// the function with every key and value, in the iteration order of the map,
    /// and concatenate the results. Checks for interruption before every call.
    /// </summary>
    private static XdmSequence ForEach(DynamicContext ctx, List<XdmSequence> args)
    {
        var map = Map(args, 0);
        var func = args[1][0];
        var builder = new XdmSequence.Builder();
        foreach (var entry in map.Entries())
        {
            ctx.CheckInterrupt();
            builder.AddAll(XPathEvaluator.CallFunction(ctx, func, [XdmSequence.Of(entry.Key), entry.Value]));
        }
        return builder.Build();
    }


    private static XdmSequence Keys(XdmMap map)
    {
        var builder = new XdmSequence.Builder();
        foreach (var entry in map.Entries())
            builder.Add(entry.Key);
        return builder.Build();
    }


    private static XdmSequence GetImpl(XdmMap map, XdmAtomic key)
    {
        var ret = map.Get(key);
        return ret == null ? XdmSequence.Empty : ret;
    }

    private static XdmSequence One(IXdmItem item)
    {
        return XdmSequence.Of(item);
    }

    /// <summary>
    /// Register the functions of F&amp;O 3.1 section 17.1: <c>map:merge</c>
    /// (arity 1 and 2), <c>map:size</c>, <c>map:keys</c>,
    /// <c>map:contains</c>, <c>map:get</c>, <c>map:find</c>,
    /// <c>map:put</c> (a new map, the input stays unchanged),
    /// <c>map:entry</c>, <c>map:remove</c> (any number of keys, keys
    /// that are absent are ignored) and <c>map:for-each</c>.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = FunctionLibrary.NsMap;
        lib.Register(ns, "merge", "(map(*)*) as map(*)", FnMap.Merge);
        lib.Register(ns, "merge", "(map(*)*, map(*)) as map(*)", FnMap.Merge);
        lib.Register(ns, "size", "(map(*)) as xs:integer", (ctx, args) => One(XdmAtomic.Integer(Map(args, 0).Count)));
        lib.Register(ns, "keys", "(map(*)) as xs:anyAtomicType*", (ctx, args) => Keys(Map(args, 0)));
        lib.Register(ns, "contains", "(map(*), xs:anyAtomicType) as xs:boolean", (ctx, args) => One(XdmAtomic.Bool(Map(args, 0).ContainsKey(Atomic(args, 1)))));
        lib.Register(ns, "get", "(map(*), xs:anyAtomicType) as item()*", (ctx, args) => GetImpl(Map(args, 0), Atomic(args, 1)));
        lib.Register(ns, "find", "(item()*, xs:anyAtomicType) as array(*)", FnMap.Find);
        lib.Register(ns, "put", "(map(*), xs:anyAtomicType, item()*) as map(*)", (ctx, args) => One(Map(args, 0).Put(Atomic(args, 1), args[2])));
        lib.Register(ns, "entry", "(xs:anyAtomicType, item()*) as map(*)", (ctx, args) => One(XdmMap.Of(Atomic(args, 0), args[1])));
        lib.Register(ns, "remove", "(map(*), xs:anyAtomicType*) as map(*)", (ctx, args) => One(Map(args, 0).RemoveAll(args[1])));
        lib.Register(ns, "for-each", "(map(*), function(xs:anyAtomicType, item()*) as item()*) as item()*", FnMap.ForEach);
    }
}
