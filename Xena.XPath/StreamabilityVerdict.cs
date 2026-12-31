// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Streaming;

namespace Xena.XPath;

/// <summary>
/// The simplified streamability verdict of XPathStreamabilityResult, from the posture and sweep of XSLT 3.0
/// section 19.
/// </summary>
public enum StreamabilityVerdict
{
    /// <summary>
    /// Streamable and motionless: needs nothing beyond the context node, its attributes and ancestors (one pass,
    /// constant memory).
    /// </summary>
    Motionless,
    /// <summary>
    /// Streamable and consuming: reads the subtree below the context node once, downwards (one pass; buffering the
    /// subtree also works).
    /// </summary>
    Consuming,
    /// <summary>
    /// Not streamable in one pass, but needs only the subtree of the context node, buffered, and its ancestors and their
    /// attributes. Only given in EStreamContextMode.BURST.
    /// </summary>
    Burst,
    /// <summary>Not streamable (roaming or free-ranging): needs more than one pass or the whole tree.</summary>
    FreeRanging
}

/// <summary>Helpers of <see cref="StreamabilityVerdict"/>.</summary>
public static class StreamabilityVerdictExtensions
{
    extension(StreamabilityVerdict)
    {

        /// <summary>Get the verdict for a posture and sweep.</summary>
        public static StreamabilityVerdict GetFromPostureSweep(PostureSweep postureSweep)
        {
            if (!postureSweep.IsStreamable)
                return StreamabilityVerdict.FreeRanging;
            return postureSweep.Sweep == Sweep.Motionless ? StreamabilityVerdict.Motionless : StreamabilityVerdict.Consuming;
        }
    }
}
