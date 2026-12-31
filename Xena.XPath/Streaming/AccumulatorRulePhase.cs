// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Streaming;

/// <summary>
/// Which phase of an <code>xsl:accumulator-rule</code> a construct belongs to,
/// or that it belongs to none (XSLT 3.0 section 19.8.9.1).
/// </summary>
public enum AccumulatorRulePhase
{
    /// <summary>The construct is not inside an <code>xsl:accumulator-rule</code>.</summary>
    None,
    /// <summary>
    /// A pre-descent rule (<code>phase="start"</code>), where no post-descent
    /// accumulator value for the node can be available yet.
    /// </summary>
    Start,
    /// <summary>A post-descent rule (<code>phase="end"</code>), where they all are.</summary>
    End
}
