// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Streaming;

/// <summary>
/// The posture of a construct (XSLT 3.0 section 19.5): how the nodes it returns
/// relate to the streamed input document.
/// </summary>
public enum Posture
{
    /// <summary>The value contains no nodes from the streamed input.</summary>
    Grounded,
    /// <summary>
    /// Nodes reached via parent, ancestor[-or-self], attribute or namespace from
    /// the current streaming position.
    /// </summary>
    Climbing,
    /// <summary>
    /// Nodes reached via descendant[-or-self], so potentially nested; no further
    /// downward navigation is permitted.
    /// </summary>
    Crawling,
    /// <summary>Peer nodes in document order, none an ancestor of another.</summary>
    Striding,
    /// <summary>The nodes could be anywhere; never streamable.</summary>
    Roaming
}

/// <summary>The names of <see cref="Posture"/>.</summary>
public static class PostureExtensions
{
    extension(Posture value)
    {
        /// <summary>Get the name of the value.</summary>
        public string Name => value switch
        {
            Posture.Grounded => "grounded",
            Posture.Climbing => "climbing",
            Posture.Crawling => "crawling",
            Posture.Striding => "striding",
            Posture.Roaming => "roaming",
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };
    }
}
