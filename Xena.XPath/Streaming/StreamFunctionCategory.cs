// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Streaming;

/// <summary>
/// The streamability category of a stylesheet function (XSLT 3.0 section
/// 19.8.5): the promise its declaration (<code>xsl:function/@streamability</code>)
/// makes about what it does with the nodes supplied in its first argument.
/// </summary>
public enum StreamFunctionCategory
{
    /// <summary>
    /// The default. The function promises nothing, so a streamed node reaches it
    /// only where the declared type of the parameter atomizes it.
    /// </summary>
    Unclassified,
    /// <summary>Reads the subtrees of the nodes of the first argument.</summary>
    Absorbing,
    /// <summary>Reads only properties available without advancing the stream.</summary>
    Inspection,
    /// <summary>Returns a motionless-selected subset of the first argument.</summary>
    Filter,
    /// <summary>Returns nodes below those of the first argument, none an ancestor of another.</summary>
    ShallowDescent,
    /// <summary>Returns descendants, which may nest.</summary>
    DeepDescent,
    /// <summary>Returns ancestors.</summary>
    Ascent
}
