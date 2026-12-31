// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using NetRegex = System.Text.RegularExpressions.Regex;

namespace Xena.XPath.Regex;

/// <summary>The backtracking form of an expression without backtracking, for long inputs (see <see cref="XPathRegex.LongInput"/>).</summary>
internal sealed class LongInputRegex
{
    private volatile bool gaveUp;

    /// <summary>Initializes a new instance of the <see cref="LongInputRegex"/> class.</summary>
    /// <param name="backtracking">The backtracking expression.</param>
    internal LongInputRegex(NetRegex backtracking) => this.Backtracking = backtracking;

    /// <summary>Gets the backtracking expression.</summary>
    internal NetRegex Backtracking { get; }

    /// <summary>Gets or sets a value indicating whether a match of the backtracking expression ran too long: it is not tried again.</summary>
    internal bool GaveUp
    {
        get => this.gaveUp;
        set => this.gaveUp = value;
    }
}
