// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Fn;

/// <summary>
/// What the evaluator keeps about memoising one expression (a static call, a filter expression),
/// for one function library state like the resolution of FunctionCallSite: kept for the
/// same library instance with an unchanged modification stamp (for a library that was frozen
/// before the creation without reading the stamp), otherwise created again.
/// <para/>
/// Safe for concurrent use: the entry is immutable and published through a volatile field;
/// concurrent callers may each create and store a plan, all equal.
/// </summary>
public sealed class MemoPlanHolder
{
    /// <summary>The plan for one library state.</summary>
    private sealed record KeyValuePair(FunctionLibrary Library, bool Frozen, long Stamp, object Plan)
    { }

    private volatile KeyValuePair? entry;

    /// <summary>Create a holder without a plan.</summary>
    public MemoPlanHolder()
    { }

    /// <summary>
    /// Get the plan for a function library, created if there is none for its current state. The
    /// frozen state and the stamp are read before the creation.
    /// </summary>
    public object GetPlan(FunctionLibrary lib, Func<FunctionLibrary, object> creator)
    {
        var entry = this.entry;
        // As for the resolution: a library frozen before the creation cannot change any more
        if (entry != null && entry.Library == lib && entry.Frozen)
            return entry.Plan;
        var frozen = lib.IsFrozen;
        var stamp = lib.ModificationStamp;
        if (entry != null && entry.Library == lib && entry.Stamp == stamp)
        {
            if (frozen)
                this.entry = new KeyValuePair(lib, true, stamp, entry.Plan);
            return entry.Plan;
        }
        var ret = creator(lib);
        this.entry = new KeyValuePair(lib, frozen, stamp, ret);
        return ret;
    }
}
