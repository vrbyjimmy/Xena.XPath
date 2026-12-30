// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Numerics;

/// <summary>How a <see cref="BigDecimal"/> is rounded (java.math.RoundingMode, which phoxtrot uses).</summary>
public enum RoundingMode
{
    /// <summary>Away from zero.</summary>
    Up,

    /// <summary>Towards zero.</summary>
    Down,

    /// <summary>Towards positive infinity.</summary>
    Ceiling,

    /// <summary>Towards negative infinity.</summary>
    Floor,

    /// <summary>To the nearest, a tie away from zero.</summary>
    HalfUp,

    /// <summary>To the nearest, a tie towards zero.</summary>
    HalfDown,

    /// <summary>To the nearest, a tie to the even neighbour.</summary>
    HalfEven,

    /// <summary>No rounding: an inexact result is an error.</summary>
    Unnecessary,
}
