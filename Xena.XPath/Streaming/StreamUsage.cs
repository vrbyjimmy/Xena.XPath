// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Streaming;

/// <summary>
/// The usage of an operand role (XSLT 3.0 section 19.4): how the containing
/// construct uses a node supplied in that role.
/// </summary>
public enum StreamUsage
{
    /// <summary>
    /// The construct reads the subtree rooted at the node (atomization, string
    /// value, copying).
    /// </summary>
    Absorption,
    /// <summary>
    /// Only properties available without reading the subtree (name, existence,
    /// type).
    /// </summary>
    Inspection,
    /// <summary>The node may be passed through to the result, in document order.</summary>
    Transmission,
    /// <summary>
    /// The construct may navigate freely from the node, or the analysis cannot
    /// tell what it does with it.
    /// </summary>
    Navigation
}
