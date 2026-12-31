// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Streaming;

/// <summary>
/// One operand of a construct, already classified, as input to the general
/// streamability rules (XSLT 3.0 section 19.8.1, see
/// StreamContext)).
/// </summary>
public sealed record StreamOperand(Posture Posture, Sweep Sweep, StreamUsage Usage, bool Childless, bool HigherOrder, int Choice, bool RecUsage)
{
    /// <summary>
    /// An operand that is not childless, not higher-order, in no choice group and
    /// with a fall-back usage.
    /// </summary>
    public StreamOperand(Posture posture, Sweep sweep, StreamUsage usage)
        : this(posture, sweep, usage, false, false, 0, false)
    {
    }

    /// <summary>Create an operand from its posture, sweep and usage.</summary>
    public static StreamOperand Of(PostureSweep ps, StreamUsage usage)
    {
        return new StreamOperand(ps.Posture, ps.Sweep, usage);
    }

    /// <summary>Create a copy with another childless flag.</summary>
    public StreamOperand WithChildless(bool childless)
    {
        return new StreamOperand(Posture, Sweep, Usage, childless, HigherOrder, Choice, RecUsage);
    }

    /// <summary>Create a copy with another higher-order flag.</summary>
    public StreamOperand WithHigherOrder(bool higherOrder)
    {
        return new StreamOperand(Posture, Sweep, Usage, Childless, higherOrder, Choice, RecUsage);
    }

    /// <summary>Create a copy in another choice group.</summary>
    public StreamOperand WithChoice(int choice)
    {
        return new StreamOperand(Posture, Sweep, Usage, Childless, HigherOrder, choice, RecUsage);
    }

    /// <summary>Create a copy with another "usage stated by the Recommendation" flag.</summary>
    public StreamOperand WithRecUsage(bool recUsage)
    {
        return new StreamOperand(Posture, Sweep, Usage, Childless, HigherOrder, Choice, recUsage);
    }
}
