// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Value;

/// <summary>Test class for class XdmAtomic.</summary>
[TestClass]
public sealed class XdmAtomicTest
{
    [TestMethod]
    public void TestSmallIntegersShared()
    {
        for (long n = -130; n <= 130; n++)
        {
            var value = XdmAtomic.Integer(n);
            Assert.AreEqual(AtomicType.Integer, value.Type);
            Assert.AreEqual(new BigInteger(n), value.Value);
            Assert.AreEqual(Convert.ToString(n, CultureInfo.InvariantCulture), value.Lexical);
            if (n >= -128 && n <= 127)
            {
                Assert.AreSame(value, XdmAtomic.Integer(n));
                Assert.AreSame(value, XdmAtomic.Integer(new BigInteger(n)));
                Assert.AreSame(value, XdmAtomic.Of(AtomicType.Integer, new BigInteger(n)));
            }
            else
                Assert.AreNotSame(value, XdmAtomic.Integer(n));
        }
        // A cast to xs:integer takes the shared value, a derived type keeps its own
        Assert.AreSame(XdmAtomic.Integer(42), AtomicCaster.CastFromString("42", AtomicType.Integer, null));
        var @int = AtomicCaster.CastFromString("42", AtomicType.Int, null);
        Assert.AreEqual(AtomicType.Int, @int.Type);
        Assert.AreEqual(new BigInteger(42), @int.Value);
    }
}
