// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Value;

/// <summary>Test class for classes XdmMap and XdmArray.</summary>
[TestClass]
public sealed class XdmMapTest
{
    private static XdmSequence Seq(string s)
    {
        return XdmSequence.Of(XdmAtomic.String(s));
    }

    [TestMethod]
    public void TestMapBuilder()
    {
        var builder = new XdmMap.Builder();
        Assert.IsTrue(builder.PutIfAbsent(XdmAtomic.Integer(1), Seq("a")));
        // 1.0 is the same key as 1
        Assert.IsFalse(builder.PutIfAbsent(XdmAtomic.Decimal(BigDecimal.One), Seq("b")));
        builder.Put(XdmAtomic.String("k"), Seq("c"));
        var map = builder.Build();
        Assert.AreEqual(2, map.Count);
        Assert.AreEqual("a", ((XdmAtomic)map.Get(XdmAtomic.Double(1))![0]).StringValue);
        Assert.IsNull(map.Get(XdmAtomic.String("1")));
        Assert.AreSame(XdmMap.Empty, new XdmMap.Builder().Build());
    }

    private static int KeyHash(string key) => AtomicComparator.GetMapKey(XdmAtomic.String(key)).GetHashCode();

    /// <summary>Searches pairs of keys of the same map key hash code (birthday search).</summary>
    private static List<string> CollidingKeys(int pairs)
    {
        var ret = new List<string>();
        var seen = new Dictionary<int, string>();
        for (var i = 0; ret.Count < pairs * 2; ++i)
        {
            var key = "c" + i;
            var hash = KeyHash(key);
            if (seen.Remove(hash, out var other))
            {
                ret.Add(other);
                ret.Add(key);
            }
            else
            {
                seen[hash] = key;
            }
        }
        return ret;
    }

    [TestMethod]
    public void TestCollisionListAndHashPrefix()
    {
        // Two keys of the same hash code (the string hashes of .NET differ per process, so they are
        // searched; Java's are "Aa" and "BB") end up in a collision list
        var keys = CollidingKeys(1);
        var hash = KeyHash(keys[0]);
        Assert.AreEqual(hash, KeyHash(keys[1]));
        // Keys that only share the lowest ten bits of the hash with them
        for (var i = 0; keys.Count < 100; ++i)
        {
            var key = "k" + i;
            var keyHash = KeyHash(key);
            if (keyHash != hash && (keyHash & 0x3ff) == (hash & 0x3ff))
                keys.Add(key);
        }
        var map = XdmMap.Empty;
        foreach (var key in keys)
            map = map.Put(XdmAtomic.String(key), Seq(key));
        Assert.AreEqual(keys.Count, map.Count);
        foreach (var key in keys)
            Assert.AreEqual(key, ((XdmAtomic)map.Get(XdmAtomic.String(key))![0]).StringValue);
        // Remove them again, the collision pair first
        for (var i = 0; i < keys.Count; ++i)
        {
            map = map.Remove(XdmAtomic.String(keys[i]));
            Assert.AreEqual(keys.Count - i - 1, map.Count);
            Assert.IsNull(map.Get(XdmAtomic.String(keys[i])));
            for (var j = i + 1; j < keys.Count; ++j)
                Assert.IsTrue(map.ContainsKey(XdmAtomic.String(keys[j])));
        }
    }

    [TestMethod]
    public void TestMapCopyOnWrite()
    {
        var map = XdmMap.Of(XdmAtomic.Integer(1), Seq("a"));
        var map2 = map.Put(XdmAtomic.Integer(2), Seq("b"))
                                                          .Put(XdmAtomic.Decimal(BigDecimal.One), Seq("z"));
        Assert.AreEqual(1, map.Count);
        Assert.AreEqual(2, map2.Count);
        // The replaced entry keeps its position but takes the new key
        Assert.AreEqual(AtomicType.Decimal, map2.AllKeys[0].Type);
        Assert.AreEqual(1, map2.RemoveAll(XdmSequence.Of(XdmAtomic.Integer(2), XdmAtomic.Integer(3))).Count);
        Assert.AreSame(map, map.Remove(XdmAtomic.Integer(5)));
    }

    [TestMethod]
    public void TestArray()
    {
        var array = XdmArray.OfItems(XdmSequence.Of(XdmAtomic.Integer(1), XdmAtomic.Integer(2)));
        Assert.AreEqual(2, array.Count);
        Assert.AreEqual(3, array.InsertBefore(1, Seq("x")).Count);
        Assert.AreEqual("x", ((XdmAtomic)array.InsertBefore(1, Seq("x")).Get(1)[0]).StringValue);
        Assert.AreEqual(1, array.SubArray(1, 2).Count);
        Assert.AreSame(XdmArray.Empty, array.SubArray(1, 1));
        Assert.AreEqual(2, ((XdmAtomic)array.Reverse().Get(0)[0]).BigIntegerValue.IntValue());
        Assert.AreEqual(4, new XdmArray.Builder().AddAll(array).AddAll(array).Build().Count);
    }

    private static void AssertSameContent(OrderedDictionary<string, string> expected, XdmMap map)
    {
        Assert.AreEqual(expected.Count, map.Count);
        List<string> keys = new();
        foreach (var entry in map.Entries())
        {
            keys.Add(entry.Key.StringValue);
            Assert.AreEqual(expected.GetValueOrDefault(entry.Key.StringValue), ((XdmAtomic)entry.Value[0]).StringValue);
        }
        Assert.AreSequenceEqual(expected.Keys.ToList(), keys);
        foreach (var entry in expected)
            Assert.AreEqual(entry.Value, ((XdmAtomic)map.Get(XdmAtomic.String(entry.Key))![0]).StringValue);
    }

    [TestMethod]
    public void TestMapAgainstModel()
    {
        // The first keys have the same hash code in pairs, the others are spread
        var pool = CollidingKeys(3);
        for (var i = 0; i < 300; ++i)
            pool.Add("key" + i);
        var random = new Random(42);
        OrderedDictionary<string, string> model = new();
        var map = XdmMap.Empty;
        List<OrderedDictionary<string, string>> oldModels = new();
        List<XdmMap> oldMaps = new();
        for (var i = 0; i < 20_000; ++i)
        {
            var key = pool[random.Next(pool.Count)];
            if (random.Next(3) == 0)
            {
                model.Remove(key);
                map = map.Remove(XdmAtomic.String(key));
            }
            else
            {
                model[key] = "v" + i;
                map = map.Put(XdmAtomic.String(key), Seq("v" + i));
            }
            if (i % 1_000 == 0)
            {
                oldModels.Add(new(model));
                oldMaps.Add(map);
                AssertSameContent(model, map);
            }
        }
        AssertSameContent(model, map);
        // Every earlier version is unchanged, also the ones with their ordered
        // view built before the later changes
        for (var i = 0; i < oldMaps.Count; ++i)
            AssertSameContent(oldModels[i], oldMaps[i]);
        var builder = new XdmMap.Builder(map);
        builder.Put(XdmAtomic.String("new"), Seq("n"));
        model["new"] = "n";
        AssertSameContent(model, builder.Build());
    }

    [TestMethod]
    public void TestMapRemoveKeepsOrder()
    {
        var map = XdmMap.Empty.Put(XdmAtomic.String("a"), Seq("1"))
                                                                        .Put(XdmAtomic.String("b"), Seq("2"))
                                                                        .Put(XdmAtomic.String("c"), Seq("3"))
                                                                        .Remove(XdmAtomic.String("a"))
                                                                        .Put(XdmAtomic.String("a"), Seq("4"));
        Assert.AreEqual("b", map.AllKeys[0].StringValue);
        Assert.AreEqual("c", map.AllKeys[1].StringValue);
        Assert.AreEqual("a", map.AllKeys[2].StringValue);
        Assert.AreSame(XdmMap.Empty, XdmMap.Of(XdmAtomic.String("a"), Seq("1")).Remove(XdmAtomic.String("a")));
    }

    [TestMethod]
    public void TestMapUniformTypes()
    {
        var map = XdmMap.Of(XdmAtomic.String("a"), XdmSequence.Of(XdmAtomic.Integer(1)))
                                                            .Put(XdmAtomic.String("b"), XdmSequence.Of(XdmAtomic.Integer(2)));
        Assert.IsNull(XdmMap.Empty.UniformKeyType);
        Assert.AreEqual(AtomicType.String, map.UniformKeyType);
        Assert.AreEqual(AtomicType.Integer, map.UniformValueType);
        // Replacing an entry changes the type just as adding one does
        var otherKey = map.Put(XdmAtomic.Untyped("a"), XdmSequence.Of(XdmAtomic.Integer(1)));
        Assert.IsNull(otherKey.UniformKeyType);
        Assert.AreEqual(AtomicType.Integer, otherKey.UniformValueType);
        Assert.IsNull(map.Put(XdmAtomic.String("c"), Seq("x")).UniformValueType);
        // More than one item, or no atomic value
        Assert.IsNull(map.Put(XdmAtomic.String("c"), XdmSequence.Empty).UniformValueType);
        Assert.IsNull(map.Put(XdmAtomic.String("c"), XdmSequence.Of(XdmAtomic.Integer(1), XdmAtomic.Integer(2))).UniformValueType);
        Assert.IsNull(XdmMap.Of(XdmAtomic.String("a"), XdmSequence.Of(XdmMap.Empty)).UniformValueType);
        // The builder gives the same summary
        Assert.AreEqual(AtomicType.Integer, new XdmMap.Builder(map).Build().UniformValueType);
        Assert.IsNull(new XdmMap.Builder(map).Put(XdmAtomic.Integer(1), XdmSequence.Of(XdmAtomic.Integer(1)))
                                                                                  .Build()
                                                                                  .UniformKeyType);
        // A type is never restored after the entry was removed
        Assert.IsNull(map.Put(XdmAtomic.Integer(1), XdmSequence.Empty)
                                        .Remove(XdmAtomic.Integer(1))
                                        .UniformKeyType);
        // An empty map starts over
        Assert.AreEqual(AtomicType.Decimal, XdmMap.Of(XdmAtomic.String("a"), XdmSequence.Empty)
                                                .Remove(XdmAtomic.String("a"))
                                                .Put(XdmAtomic.Decimal(BigDecimal.One), XdmSequence.Empty)
                                                .UniformKeyType);
    }

    [TestMethod]
    public void TestArrayAppendSharesBackingArray()
    {
        var array = XdmArray.Empty;
        List<XdmArray> versions = new();
        for (var i = 0; i < 100; ++i)
        {
            array = array.Append(Seq("m" + i));
            versions.Add(array);
        }
        for (var i = 0; i < 100; ++i)
        {
            var version = versions[i];
            Assert.AreEqual(i + 1, version.Count);
            Assert.AreEqual(i + 1, version.Members().Count);
            Assert.AreEqual(i + 1, version.AllMembers.Count);
            Assert.AreEqual("m" + i, ((XdmAtomic)version.Get(i)[0]).StringValue);
        }
        // Appending to an older version must not touch the slot of a newer one
        var branch = versions[49].Append(Seq("branch"));
        Assert.AreEqual("branch", ((XdmAtomic)branch.Get(50)[0]).StringValue);
        Assert.AreEqual("m50", ((XdmAtomic)versions[50].Get(50)[0]).StringValue);
        Assert.AreEqual("m50", ((XdmAtomic)array.Get(50)[0]).StringValue);
        // No member beyond the size, although the backing array has more slots
        var @short = XdmArray.Empty.Append(Seq("a"));
        try
        {
            @short.Get(1);
            Assert.Fail();
        }
        catch (ArgumentOutOfRangeException)
        {
            // Expected
        }
        Assert.AreEqual(1, @short.Reverse().Count);
        Assert.AreEqual(2, @short.InsertBefore(1, Seq("b")).Count);
        Assert.AreEqual(1, @short.Put(0, Seq("c")).Count);
        Assert.AreEqual(1, @short.SubArray(0, 1).Count);
    }

    [TestMethod]
    public void TestArrayAppendConcurrently()
    {
        var @base = XdmArray.Empty.Append(Seq("base"));
        var threads = 8;
        var results = new XdmArray?[threads];
        using var start = new CountdownEvent(threads);
        var workers = new List<Thread>();
        for (var i = 0; i < threads; ++i)
        {
            var index = i;
            var value = "t" + i;
            var worker = new Thread(() =>
            {
                start.Signal();
                start.Wait();
                results[index] = @base.Append(Seq(value));
            });
            worker.Start();
            workers.Add(worker);
        }
        foreach (var worker in workers)
            worker.Join();
        for (var i = 0; i < threads; ++i)
            Assert.AreEqual("t" + i, ((XdmAtomic)results[i]!.Get(1)[0]).StringValue);
    }

    [TestMethod]
    public void TestArrayUniformMemberType()
    {
        var one = XdmSequence.Of(XdmAtomic.Integer(1));
        Assert.IsNull(XdmArray.Empty.UniformMemberType);
        var array = XdmArray.Empty;
        for (var i = 0; i < 10; ++i)
            array = array.Append(one);
        Assert.AreEqual(AtomicType.Integer, array.UniformMemberType);
        // Another type, more than one item, no atomic value
        Assert.IsNull(array.Append(Seq("x")).UniformMemberType);
        Assert.IsNull(array.Append(XdmSequence.Empty).UniformMemberType);
        Assert.IsNull(array.Append(XdmSequence.Of(XdmAtomic.Integer(1), XdmAtomic.Integer(2))).UniformMemberType);
        // The older version keeps its type
        Assert.AreEqual(AtomicType.Integer, array.UniformMemberType);
        // Every other way to make an array computes it
        Assert.AreEqual(AtomicType.Integer, XdmArray.Of(one, one).UniformMemberType);
        Assert.IsNull(XdmArray.Of(one, Seq("x")).UniformMemberType);
        Assert.AreEqual(AtomicType.Integer, array.SubArray(2, 5).UniformMemberType);
        Assert.AreEqual(AtomicType.Integer, array.Reverse().UniformMemberType);
        Assert.IsNull(array.Put(3, Seq("x")).UniformMemberType);
        Assert.IsNull(array.InsertBefore(3, Seq("x")).UniformMemberType);
        Assert.AreEqual(AtomicType.String, array.Put(3, Seq("x")).SubArray(3, 4).UniformMemberType);
        Assert.AreEqual(AtomicType.Integer, new XdmArray.Builder().AddAll(array).Build().UniformMemberType);
        Assert.AreEqual(AtomicType.String, XdmArray.OfItems(XdmSequence.Of(XdmAtomic.String("a"), XdmAtomic.String("b"))).UniformMemberType);
    }
}
