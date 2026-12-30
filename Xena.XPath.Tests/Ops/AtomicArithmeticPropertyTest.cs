// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Ops;

/// <summary>
/// Property based tests for the termination check of
/// java.math.BigDecimal):
/// the <c>long</c> form for unscaled values below 2&lt;sup>62&lt;/sup> must
/// decide as the BigInteger form, for dividends and divisors built from
/// the primes 2, 3, 5 and 7 (terminating and not, shared factors, a zero
/// dividend) and for arbitrary values.
/// </summary>
[TestClass]
public sealed class AtomicArithmeticPropertyTest
{
    private static readonly long Max = (1L << 62) - 1;

    /// <summary>A product of powers of 2, 3, 5 and 7 below 2^62, or 0 for the exponents all -1</summary>
    private static readonly Generator<long> Products = Generators.Lists(Generators.Ints(-1, 20), 4, 4).Map(exp => {
        if (exp.All(x => x < 0))
            return (0);
        long[] primes = { 2, 3, 5, 7 };
        long ret = 1;
        for (var i = 0; i < 4; ++i)
            for (var n = 0; n < exp[i]; ++n)
                if (ret <= Max / primes[i])
                    ret *= primes[i];
        return (ret);
    });

    private static void CheckSame(long a, long b)
    {
        Assert.AreEqual((global::Xena.XPath.Ops.AtomicArithmetic.IsTerminatingWide(new BigInteger(a), new BigInteger(b))), (global::Xena.XPath.Ops.AtomicArithmetic.IsTerminatingLong(a, b)), a + " / " + b);
    }

    [TestMethod]

    public void TestLongTerminationMatchesWide()
    {
        new PropertyChecker().SetTries(5000).ForAll(Products, Products, (a, b) => {
            if (b != 0)
                CheckSame(a, b);
        });
        new PropertyChecker().SetTries(5000).ForAll(Generators.Longs(), Generators.Longs(), (a, b) => {
            var bCount = b & Max;
            if (bCount != 0)
                CheckSame(a & Max, bCount);
        });
        foreach (var bCount in new long[] { 1, Max, 1L << 61, 3 })
            CheckSame(Max, bCount);
    }
}
