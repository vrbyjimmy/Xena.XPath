// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;

namespace Xena.XPath.Fn;

/// <summary>
/// The resolution cache of one static function call site, that is of one
/// function name and arity (a site must not be used for another name or arity):
/// the function definition that
/// <c>FunctionLibrary.GetFunction</c> gave for the last library
/// the call was evaluated with, together with that library and its modification
/// stamp (the sum of the change counters of the library and its parents). A call
/// with the same library and an unchanged stamp reuses the definition without
/// building the lookup key; any other call (another library, e.g. the function
/// scope of another package, or a registration in the library or a parent since
/// the last lookup) looks the function up again and replaces the entry. The
/// result is therefore always the one of a direct lookup. An entry for a library
/// that was frozen before its lookup (see FunctionLibrary.freeze()) is
/// reused for that library without reading the stamp, as a frozen library and
/// its parents can no longer change.
/// <para/>
/// The site also keeps the arguments that are literals, converted to the
/// parameter types of one resolved definition (see
/// boolean)), so that a literal is
/// not converted again on every call.
/// <para/>
/// Safe for concurrent use: the entries are immutable and published through
/// volatile fields; concurrent calls may each look up and store an entry, all
/// with correct results.
/// </summary>
public sealed class FunctionCallSite
{
    /// <summary>
    /// One cached resolution; a <c>null</c> definition is cached as well.
    /// <c>frozen</c> tells whether the library was frozen before the
    /// lookup.
    /// </summary>
    private sealed record KeyValuePair(FunctionLibrary Library, bool Frozen, long Stamp, FunctionDef? Def)
    { }

    /// <summary>
    /// The literal arguments of a call converted to the parameter types of one
    /// function definition, for one setting of the XPath 1.0 compatibility mode.
    /// Immutable.
    /// </summary>
    public sealed class ConvertedLiterals
    {
        internal readonly FunctionDef def;
        internal readonly bool xPath10Compatibility;
        private readonly XdmSequence[] values;

        /// <summary>Create the converted literals of a call for one function definition.</summary>
        public ConvertedLiterals(FunctionDef def, bool xPath10Compatibility, XdmSequence[] values)
        {
            this.def = def;
            this.xPath10Compatibility = xPath10Compatibility;
            this.values = [.. values];
        }

        /// <summary>Get the converted value of a literal argument.</summary>
        public XdmSequence? Get(int index)
        {
            return this.values[index];
        }
    }

    private volatile KeyValuePair? entry;
    // Whether the arguments of the call contain a placeholder: 0 = not known
    // yet, 1 = no, 2 = yes
    private volatile int placeholder;
    // Whether the arguments of the call contain a literal: 0 = not known
    // yet, 1 = no, 2 = yes
    private volatile int literal;
    private volatile ConvertedLiterals? convertedLiterals;
    // What the evaluator keeps about memoising the call, opaque to the site
    private readonly MemoPlanHolder memoPlan = new MemoPlanHolder();

    /// <summary>Create a call site with nothing resolved or cached yet.</summary>
    public FunctionCallSite()
    { }

    /// <summary>
    /// What the evaluator keeps about memoising the call of this site (whether
    /// its value is determined by the context item and its variables), for one
    /// library state like the resolution: kept for the same library instance
    /// with an unchanged stamp (for a frozen library without reading the stamp),
    /// otherwise created again (see MemoPlanHolder).
    /// </summary>
    public object GetMemoPlan(FunctionLibrary lib, Func<FunctionLibrary, object> creator)
    {
        return this.memoPlan.GetPlan(lib, creator);
    }

    /// <summary>
    /// Is any argument of the call of this site a literal? Computed on the first
    /// call and kept, like.hasPlaceholder(List).
    /// </summary>
    public bool HasLiteralArgument(List<IExpr> args)
    {
        var known = this.literal;
        if (known != 0)
            return known == 2;
        var found = false;
        foreach (var arg in args)
            if (arg is IExpr.LiteralExpr)
            {
                found = true;
                break;
            }
        this.literal = found ? 2 : 1;
        return found;
    }

    /// <summary>
    /// The converted literal arguments stored last, if they were converted for
    /// this function definition (by identity: a re-resolved definition after a
    /// library change needs a new conversion) and this compatibility mode.
    /// </summary>
    public ConvertedLiterals? GetConvertedLiterals(FunctionDef def, bool xPath10Compatibility)
    {
        var ret = this.convertedLiterals;
        if (ret != null && ret.def == def && ret.xPath10Compatibility == xPath10Compatibility)
            return ret;
        return null;
    }

    /// <summary>Store converted literal arguments, replacing the previous ones.</summary>
    public void SetConvertedLiterals(ConvertedLiterals converted)
    {
        this.convertedLiterals = converted;
    }

    /// <summary>
    /// Does the call of this site have an argument placeholder (a partial
    /// function application)? The answer is computed from the arguments on the
    /// first call and kept, as the arguments of a call site never change.
    /// Concurrent first calls may compute it twice, with the same result.
    /// </summary>
    public bool HasPlaceholder(List<IExpr> args)
    {
        var known = this.placeholder;
        if (known != 0)
            return known == 2;
        var found = false;
        foreach (var arg in args)
            if (arg is IExpr.PlaceholderExpr)
            {
                found = true;
                break;
            }
        this.placeholder = found ? 2 : 1;
        return found;
    }

    /// <summary>
    /// Resolve the function of this call site: the cached definition if the
    /// entry is for the same library instance and that library was frozen before
    /// the lookup or still has the same modification stamp, otherwise the result
    /// of int), which is then
    /// cached. The frozen state and the stamp are read before the lookup.
    /// </summary>
    public FunctionDef? GetFunction(FunctionLibrary lib, XdmQName name, int arity)
    {
        var entry = this.entry;
        // Fast path: a library frozen before the lookup cannot change any more, so the stamp (a walk over the parent
        // chain) need not be read
        if (entry != null && entry.Library == lib && entry.Frozen)
            return entry.Def;
        var frozen = lib.IsFrozen;
        var stamp = lib.ModificationStamp;
        if (entry != null && entry.Library == lib && entry.Stamp == stamp)
        {
            if (frozen)
            {
                // Frozen since the entry was made, without a change in between: keep the definition, skip the stamp from now on
                this.entry = new KeyValuePair(lib, true, stamp, entry.Def);
            }
            return entry.Def;
        }
        var ret = lib.GetFunction(name, arity);
        this.entry = new KeyValuePair(lib, frozen, stamp, ret);
        return ret;
    }

    /// <summary>
    /// All call sites are equal, so that the site does not take part in the
    /// equality of the expression node that holds it.
    /// </summary>
    public override bool Equals(object? o)
    {
        return o is FunctionCallSite;
    }

    public override int GetHashCode()
    {
        return 0;
    }

    public override string ToString()
    {
        return "FunctionCallSite";
    }
}
