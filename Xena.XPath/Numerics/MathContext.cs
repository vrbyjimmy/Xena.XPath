// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Numerics;

/// <summary>A precision and a rounding of the results of <see cref="BigDecimal"/> (java.math.MathContext).</summary>
/// <param name="Precision">The number of significant digits, 0 for unlimited.</param>
/// <param name="Rounding">The rounding.</param>
public readonly record struct MathContext(int Precision, RoundingMode Rounding = RoundingMode.HalfUp)
{
    /// <summary>The precision of IEEE 754 decimal128: 34 digits, half even.</summary>
    public static readonly MathContext Decimal128 = new(34, RoundingMode.HalfEven);

    /// <summary>No limit: the exact result.</summary>
    public static readonly MathContext Unlimited = new(0, RoundingMode.HalfUp);
}
