// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Streaming;

/// <summary>
/// The result of a streamability classification: a posture and a sweep (XSLT
/// 3.0 section 19.7).
/// </summary>
public sealed record PostureSweep(Posture Posture, Sweep Sweep)
{
    /// <summary>Grounded and motionless: the result for an absent operand.</summary>
    public static readonly PostureSweep GroundedMotionless = new PostureSweep(Posture.Grounded, Sweep.Motionless);
    /// <summary>Roaming and free-ranging: not streamable.</summary>
    public static readonly PostureSweep RoamingFreeRanging = new PostureSweep(Posture.Roaming, Sweep.FreeRanging);

    /// <summary>Check whether a combination of posture and sweep is streamable.</summary>
    public static bool IsStreamablePair(Posture posture, Sweep sweep)
    {
        return posture != Posture.Roaming && sweep != Sweep.FreeRanging;
    }

    /// <summary>Check whether this posture and sweep is streamable.</summary>
    public bool IsStreamable => IsStreamablePair(Posture, Sweep);


    public override string ToString()
    {
        return Posture.Name + "/" + Sweep.Name;
    }
}
