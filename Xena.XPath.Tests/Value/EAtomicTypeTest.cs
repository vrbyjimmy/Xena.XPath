// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
namespace Xena.XPath.Tests.Value;

/// <summary>Test class for class EAtomicType.</summary>
[TestClass]
public sealed class EAtomicTypeTest
{
    /// <summary>The walk up the parent chain that isDerivedFrom used before its bits.</summary>
    private static bool IsDerivedFromByWalk(AtomicType type, AtomicType other)
    {
        if (other == AtomicType.Numeric)
            return IsNumericByWalk(type);
        for (AtomicType? e = type; e != null; e = e.Value.Parent)
            if (e == other)
                return true;
        return false;
    }

    private static bool IsNumericByWalk(AtomicType type)
    {
        return type == AtomicType.Double ||
            type == AtomicType.Float ||
            (IsDerivedFromByWalk(type, AtomicType.Decimal) && type != AtomicType.Numeric);
    }

    [TestMethod]
    public void TestIsDerivedFromAllPairs()
    {
        foreach (var type in Enum.GetValues<AtomicType>())
        {
            Assert.AreEqual((IsNumericByWalk(type)), (type.IsNumeric), type.ToString());
            foreach (var other in Enum.GetValues<AtomicType>())
                Assert.AreEqual((IsDerivedFromByWalk(type, other)), (type.IsDerivedFrom(other)), type + " / " + other);
        }
    }

    [TestMethod]
    public void TestSamples()
    {
        Assert.IsTrue(AtomicType.Byte.IsDerivedFrom(AtomicType.Decimal));
        Assert.IsTrue(AtomicType.Byte.IsDerivedFrom(AtomicType.Numeric));
        Assert.IsTrue(AtomicType.Float.IsDerivedFrom(AtomicType.Numeric));
        Assert.IsTrue(AtomicType.Id.IsDerivedFrom(AtomicType.AnyAtomicType));
        Assert.IsFalse(AtomicType.Numeric.IsDerivedFrom(AtomicType.Numeric));
        Assert.IsFalse(AtomicType.Numeric.IsNumeric);
        Assert.IsFalse(AtomicType.Float.IsDerivedFrom(AtomicType.Double));
        Assert.IsFalse(AtomicType.UntypedAtomic.IsDerivedFrom(AtomicType.String));
        Assert.IsTrue(AtomicType.DateTimeStamp.IsDateTimeFamily);
    }
}
