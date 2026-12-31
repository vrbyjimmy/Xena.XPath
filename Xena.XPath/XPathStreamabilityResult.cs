// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Streaming;

namespace Xena.XPath;

/// <summary>
/// The result of XPathStreamabilityAnalyzer: posture and sweep (XSLT 3.0 section 19), the simplified verdict
/// and, if the verdict is not motionless, the reason. In EStreamContextMode.BURST the posture and sweep are
/// those with a streamed context item, and the verdict may be EStreamabilityVerdict.BURST.
/// </summary>
public sealed class XPathStreamabilityResult
{
    private readonly PostureSweep postureSweep;
    private readonly StreamabilityVerdict verdict;
    private readonly XPathStreamabilityReason? reason;

    internal XPathStreamabilityResult(PostureSweep postureSweep, XPathStreamabilityReason? reason)
        : this(postureSweep, StreamabilityVerdict.GetFromPostureSweep(postureSweep), reason)
    {
    }

    internal XPathStreamabilityResult(PostureSweep postureSweep, StreamabilityVerdict verdict, XPathStreamabilityReason? reason)
    {
        this.postureSweep = postureSweep;
        this.verdict = verdict;
        this.reason = reason;
    }

    /// <summary>Get the posture and sweep of the analysed expression.</summary>
    public PostureSweep PostureSweep => this.postureSweep;

    /// <summary>Get the posture of the analysed expression.</summary>
    public Posture Posture => this.postureSweep.Posture;

    /// <summary>Get the sweep of the analysed expression.</summary>
    public Sweep Sweep => this.postureSweep.Sweep;

    /// <summary>Get the simplified verdict of the analysis.</summary>
    public StreamabilityVerdict Verdict => this.verdict;

    /// <summary>Check whether the expression is streamable without buffering.</summary>
    public bool IsStreamable => this.verdict == StreamabilityVerdict.Motionless || this.verdict == StreamabilityVerdict.Consuming;

    /// <summary>
    /// Check whether the expression is streamable, possibly with the subtree of
    /// the context node buffered.
    /// </summary>
    public bool IsBurstStreamable => this.verdict != StreamabilityVerdict.FreeRanging;

    /// <summary>Check whether the expression is motionless.</summary>
    public bool IsMotionless => this.verdict == StreamabilityVerdict.Motionless;

    /// <summary>Get the reason for the verdict.</summary>
    public XPathStreamabilityReason? Reason => this.reason;

    public override string ToString()
    {
        return this.verdict + " (" + this.postureSweep + ")" + (this.reason == null ? "" : ": " + this.reason);
    }
}
