// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Value;

namespace Xena.XPath.Eval;

/// <summary>
/// The value of a run-independent call (see <see cref="Fn.IXPathFunctionTraits.IsRunIndependent"/>) kept for all evaluations: valid
/// for an evaluation with the same implicit timezone and default language as the one it was computed in. Only a value of atomic
/// values, maps and arrays is kept, since nodes and function items belong to the run that made them.
/// </summary>
public sealed class RunIndependentValue
{
    private static long created;

    private readonly XdmSequence value;
    private readonly int implicitTimezoneMinutes;
    private readonly string defaultLanguage;

    private RunIndependentValue(XdmSequence value, int implicitTimezoneMinutes, string defaultLanguage)
    {
        this.value = value;
        this.implicitTimezoneMinutes = implicitTimezoneMinutes;
        this.defaultLanguage = defaultLanguage;
    }

    /// <summary>The number of values created so far (for tests of the optimisation).</summary>
    public static long CreatedCount => Interlocked.Read(ref created);

    /// <summary>The kept value.</summary>
    public XdmSequence Value => this.value;

    /// <summary>Whether the value may be used in an evaluation with this dynamic context.</summary>
    /// <param name="ctx">The dynamic context.</param>
    /// <returns>Whether the implicit timezone and the default language are the same.</returns>
    public bool IsValidFor(DynamicContext ctx)
    {
        return this.implicitTimezoneMinutes == ctx.ImplicitTimezoneMinutes && this.defaultLanguage.Equals(ctx.DefaultLanguage, StringComparison.Ordinal);
    }

    /// <summary>Whether a value consists of atomic values, maps and arrays only.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether it may be kept for all runs.</returns>
    public static bool IsShareable(XdmSequence value)
    {
        var stack = new Stack<XdmSequence>();
        stack.Push(value);
        while (stack.Count > 0)
        {
            var seq = stack.Pop();
            foreach (var item in seq)
            {
                switch (item)
                {
                    case XdmAtomic:
                        break;
                    case XdmMap map:
                        foreach (var entry in map.Entries())
                            stack.Push(entry.Value);
                        break;
                    case XdmArray array:
                        foreach (var member in array.Members())
                            stack.Push(member);
                        break;
                    default:
                        return false;
                }
            }
        }
        return true;
    }

    /// <summary>Keep a value for all runs if it is shareable (<see cref="IsShareable"/>).</summary>
    /// <param name="value">The value.</param>
    /// <param name="ctx">The dynamic context it was computed in.</param>
    /// <returns>The kept value, or <c>null</c> if it cannot be shared.</returns>
    public static RunIndependentValue? CreateIfShareable(XdmSequence value, DynamicContext ctx)
    {
        if (!IsShareable(value))
            return null;
        Interlocked.Increment(ref created);
        return new RunIndependentValue(value, ctx.ImplicitTimezoneMinutes, ctx.DefaultLanguage);
    }
}
