// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>What XPathStreamabilityAnalyzer assumes about the context item of an expression.</summary>
public enum StreamContextMode
{
    /// <summary>
    /// The context item is a streamed node (striding): the rules of XSLT 3.0 section 19 for one forward pass without
    /// buffering. The default.
    /// </summary>
    Streamed,
    /// <summary>
    /// The context node is the root of a buffered copy of its subtree that keeps its place in the document, as after
    /// <code>copy-of (.)</code> in a streamed run: the subtree can be read in any way, the ancestors and their attributes
    /// only as in streaming, nothing else of the document. Gives the verdict EStreamabilityVerdict.BURST for an
    /// expression that is not motionless but needs nothing outside the subtree.
    /// </summary>
    Burst,
    /// <summary>The context item is a buffered node with the whole tree in memory, or a value (grounded): every axis is available.</summary>
    Grounded
}
