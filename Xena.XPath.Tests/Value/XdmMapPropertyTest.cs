// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Numerics;

using Xena.XPath.Value;
using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Context;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Value;

/// <summary>
/// Property based tests for the persistent hash trie XdmMap: random
/// sequences of <c>put</c> and <c>remove</c>, each applied to any
/// earlier version, are compared with a LinkedHashMap per version.
/// Keys are compared as with <c>op:same-key</c> (XPath 3.1 section
/// 17.1.1): strings by code points, numbers by their exact value. The string
/// keys include ones with equal Java hash codes, so that the collision lists
/// of the trie are used.
/// </summary>
[TestClass]
public sealed class XdmMapPropertyTest
{
    /// <summary>Keys of several types; "Aa" and "BB" have the same Java hash code</summary>
    private static readonly XdmAtomic[] Keys = { XdmAtomic.String(""),
        XdmAtomic.String("a"),
        XdmAtomic.String("Aa"),
        XdmAtomic.String("BB"),
        XdmAtomic.String("AaAa"),
        XdmAtomic.String("AaBB"),
        XdmAtomic.String("BBAa"),
        XdmAtomic.String("BBBB"),
        XdmAtomic.String("1"),
        XdmAtomic.Untyped("a"),
        XdmAtomic.AnyUri("Aa"),
        XdmAtomic.Integer(0),
        XdmAtomic.Integer(1),
        XdmAtomic.Integer(-1),
        XdmAtomic.Integer(31),
        XdmAtomic.Integer(32),
        XdmAtomic.Integer(1024),
        XdmAtomic.Integer(BigInteger.One.ShiftLeft(64).Add(BigInteger.One)),
        XdmAtomic.Integer(BigInteger.One.ShiftLeft(64)),
        XdmAtomic.Decimal(BigDecimal.Parse("1.0")),
        XdmAtomic.Decimal(BigDecimal.Parse("2.50")),
        XdmAtomic.Decimal(BigDecimal.Parse("0.1")),
        XdmAtomic.Decimal(BigDecimal.Parse("0.5")),
        XdmAtomic.Double(1.0),
        XdmAtomic.Double(0.1),
        XdmAtomic.Double(2.5),
        XdmAtomic.Double(-0.0),
        XdmAtomic.Double(double.NaN),
        XdmAtomic.Double(double.PositiveInfinity),
        XdmAtomic.Float(0.5f),
        XdmAtomic.Float(float.NaN),
        XdmAtomic.Float(0.1f) };

    /// <summary>One map operation: put (with value) or remove, on an earlier version</summary>
    private sealed record Op(int Base, bool Put, XdmAtomic Key, XdmSequence Value)
    {}

    private static readonly Generator<XdmSequence> Values = Generators.OneOf(Generators.Ints(0, 1000)
                                                                                                                                                                          .Map(x => XdmSequence.Of(XdmAtomic.Integer(x))), Generators.Of(XdmSequence.Empty, XdmSequence.Of(XdmAtomic.String("s")), XdmSequence.Of(XdmAtomic.Integer(1), XdmAtomic.Integer(2))));

    /// <summary>Up to 80 operations, mostly on the latest version</summary>
    private static readonly Generator<List<Op>> Ops = Generators.Lists(Generators.Lists(Generators.Ints(0, 1000), 3, 3)
                                                                                                                                                                .FlatMap(x => Values.Map(value => new Op(x[0]
                                                                                                                                                                                                                                                            , x[1]
                                                                                                                                                                                                                                                             %
                                                                                                                                                                                                                                                                4 != 0, Keys[x[2]
                                                                                                                                                                                                                                                                       %
                                                                                                                                                                                                                                                                          Keys.Length], value))), 0, 80);

    /// <summary>Maps from a chain of operations on the empty map</summary>
    private static readonly Generator<XdmMap> Maps = Ops.Map(ops => {
        var ret = XdmMap.Empty;
        foreach (var op in ops)
            ret = op.Put ? ret.Put(op.Key, op.Value) : ret.Remove(op.Key);
        return ret;
    });


    private static string GetModelKey(XdmAtomic key)
    {
        var payload = key.Value;
        if (payload is string value)
            return "s:" + value;
        BigDecimal exact;
        if (payload is BigInteger bi)
            exact = new BigDecimal(bi);
        else
            if (payload is BigDecimal bd)
                exact = bd;
            else
            {
                var d = Convert.ToDouble(payload, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d))
                    return "n:" + d;
                exact = BigDecimal.FromDouble(d);
            }
        return exact.Signum == 0 ? "n:0" : "n:" + exact.StripTrailingZeros().ToPlainString();
    }

    private static int GetBase(Op op, int versions)
    {
        return op.Base % 3 == 0 ? op.Base % versions : versions - 1;
    }

    private static void AssertMatchesModel(string msg, OrderedDictionary<string, XdmMap.KeyValuePair> model, XdmMap map)
    {
        Assert.AreEqual(model.Count, map.Count, msg);
        Assert.AreEqual((model.Count == 0), (map.IsEmpty), msg);
        foreach (var key in Keys)
        {
            var expected = model.GetValueOrDefault(GetModelKey(key));
            if (expected == null)
            {
                Assert.IsFalse(map.ContainsKey(key), msg);
                Assert.IsNull(map.Get(key), msg);
            }
            else
            {
                Assert.IsTrue(map.ContainsKey(key), msg);
                Assert.AreSame(expected.Value, map.Get(key), msg);
                Assert.AreSame(expected.Key, map.GetEntry(key)!.Key, msg);
            }
        }
        // Iteration in insertion order; a replaced entry keeps its position
        using var it = map.Entries().GetEnumerator();
        foreach (var expected in model.Values)
        {
            Assert.IsTrue(it.MoveNext(), msg);
            var actual = it.Current;
            Assert.AreSame(expected.Key, actual.Key, msg);
            Assert.AreSame(expected.Value, actual.Value, msg);
        }
        Assert.IsFalse(it.MoveNext(), msg);
        Assert.AreEqual(model.Count, map.AllKeys.Count, msg);
        // The uniform types are only a hint, but must be sound
        var keyType = map.UniformKeyType;
        if (keyType != null)
            foreach (var entry in model.Values)
                Assert.AreEqual(keyType, entry.Key.Type, msg);
        var valueType = map.UniformValueType;
        if (valueType != null)
            foreach (var entry in model.Values)
                Assert.AreEqual(valueType, entry.Value.SingleAtomicType, msg);
    }

    /// <summary>
    /// Every version created by <c>put</c> and <c>remove</c>
    /// (applied to the latest or to any earlier version) has the entries of its
    /// model, in insertion order, and stays unchanged by later operations.
    /// </summary>
    [TestMethod]
    public void TestPersistentPutRemove()
    {
        new PropertyChecker().SetTries(500).ForAll(Ops, ops => {
            var versions = new List<XdmMap>();
            var models = new List<OrderedDictionary<string, XdmMap.KeyValuePair>>();
            versions.Add(XdmMap.Empty);
            models.Add(new());
            foreach (var op in ops)
            {
                var @base = GetBase(op, versions.Count);
                var model = new OrderedDictionary<string, XdmMap.KeyValuePair>(models[@base]);
                var modelKey = GetModelKey(op.Key);
                XdmMap @new;
                if (op.Put)
                {
                    @new = versions[@base].Put(op.Key, op.Value);
                    model[modelKey] = new XdmMap.KeyValuePair(op.Key, op.Value);
                }
                else
                {
                    @new = versions[@base].Remove(op.Key);
                    model.Remove(modelKey);
                }
                versions.Add(@new);
                models.Add(model);
            }
            for (var i = 0; i < versions.Count; ++i)
                AssertMatchesModel("version " + i, models[i], versions[i]);
        });
    }

    /// <summary>
    /// A XdmMap.Builder started from a map and given the same operations
    /// builds a map with the same entries in the same order as the persistent
    /// operations.
    /// </summary>
    [TestMethod]
    public void TestBuilderMatchesPersistent()
    {
        new PropertyChecker().SetTries(500).ForAll(Ops, Ops, (initOps, ops) => {
            var @base = XdmMap.Empty;
            foreach (var op in initOps)
                @base = op.Put ? @base.Put(op.Key, op.Value) : @base.Remove(op.Key);
            var builder = new XdmMap.Builder(@base);
            var persistent = @base;
            var model = new OrderedDictionary<string, XdmMap.KeyValuePair>();
            foreach (var entry in @base.Entries())
                model[GetModelKey(entry.Key)] = entry;
            foreach (var op in ops)
                if (op.Put)
                {
                    builder.Put(op.Key, op.Value);
                    persistent = persistent.Put(op.Key, op.Value);
                    model[GetModelKey(op.Key)] = new XdmMap.KeyValuePair(op.Key, op.Value);
                }
                else
                {
                    builder.Remove(op.Key);
                    persistent = persistent.Remove(op.Key);
                    model.Remove(GetModelKey(op.Key));
                }
            AssertMatchesModel("persistent", model, persistent);
            AssertMatchesModel("builder", model, builder.Build());
        });
    }

    /// <summary>
    /// Keys for large maps: integers, decimals and doubles of the same values
    /// (the same keys by op:same-key), NaN as xs:double and xs:float (the same
    /// key), zero and negative zero, strings, xs:untypedAtomic and xs:anyURI of
    /// the same text (the same keys), and strings made of "Aa" and "BB", which
    /// all of one length have the same Java hash code.
    /// </summary>
    private static readonly Generator<XdmAtomic> LargeKeys = Generators.OneOf(Generators.Ints(-3000, 3000)
                                                                                                                                                                                .Map(x => XdmAtomic.Integer(x)), Generators.Ints(-3000, 3000)
                                                                                                                                                                                .Map(x => XdmAtomic.Decimal(BigDecimal.ValueOf(x)
                                                                                                                                                                                                                                                                .SetScale(1))), Generators.Ints(-3000, 3000)
                                                                                                                                                                                .Map(x => XdmAtomic.Double(x / 2.0)), Generators.Of(XdmAtomic.Double(double.NaN), XdmAtomic.Float(float.NaN), XdmAtomic.Double(-0.0), XdmAtomic.Integer(0)), Generators.Ints(0, 3000)
                                                                                                                                                                                .FlatMap(x => Generators.Of(XdmAtomic.String("k" + x), XdmAtomic.Untyped("k" + x), XdmAtomic.AnyUri("k" + x))), Generators.Lists(Generators.Of("Aa", "BB"), 1, 6)
                                                                                                                                                                                .FlatMap(x => Generators.Of(XdmAtomic.String(string.Join("", x)), XdmAtomic.Untyped(string.Join("", x)))));

    /// <summary>A put (mostly) or a remove of one of the large keys</summary>
    private static readonly Generator<Op> LargeOps = LargeKeys.FlatMap(key => Generators.Ints(0, 9)
                                                                                                                                                                                  .Map(x => new Op(0, x != 0, key, x == 1 ? XdmSequence.Of(XdmAtomic.String("v"))
                                                                                                                                                                                                                                                              : XdmSequence.Of(XdmAtomic.Integer(x)))));

    /// <summary>Apply an operation to a persistent map.</summary>
    private static XdmMap Apply(XdmMap map, Op op)
    {
        return op.Put ? map.Put(op.Key, op.Value) : map.Remove(op.Key);
    }

    /// <summary>
    /// Both maps have the same entries (identical keys and values) in the same
    /// order, and give the same entry for every probe key.
    /// </summary>
    private static void AssertSameMaps(string msg, XdmMap expected, XdmMap actual, List<XdmAtomic> probes)
    {
        Assert.AreEqual(expected.Count, actual.Count, msg);
        using var it = actual.Entries().GetEnumerator();
        foreach (var entry in expected.Entries())
        {
            Assert.IsTrue(it.MoveNext(), msg);
            var other = it.Current;
            Assert.AreSame(entry.Key, other.Key, msg);
            Assert.AreSame(entry.Value, other.Value, msg);
        }
        Assert.IsFalse(it.MoveNext(), msg);
        foreach (var key in probes)
        {
            var entry = expected.GetEntry(key);
            var other = actual.GetEntry(key);
            if (entry == null)
                Assert.IsNull(other, msg + " " + key);
            else
            {
                Assert.AreSame(entry.Key, other!.Key, msg + " " + key);
                Assert.AreSame(entry.Value, other.Value, msg + " " + key);
            }
        }
    }

    /// <summary>
    /// A XdmMap.Builder with up to 2,000 operations builds its trie in one
    /// pass (suggestion S77); the map must be the one that the same operations
    /// give one <c>put</c>/<c>remove</c> at a time: the same
    /// entries in the same order, the same lookups (also of keys that are equal
    /// across types and of keys with equal hash codes), uniform types exactly
    /// those of its entries, and the same maps after further persistent
    /// operations on both.
    /// </summary>
    [TestMethod]
    public void TestBuilderMatchesPutForLargeMaps()
    {
        new PropertyChecker().SetTries(200)
                                                    .ForAll(Generators.Lists(LargeOps, 0, 2000), Generators.Lists(LargeOps, 0, 40), (ops, moreOps) => {
                                                        var builder = new XdmMap.Builder();
                                                        var persistent = XdmMap.Empty;
                                                        var probes = new List<XdmAtomic>();
                                                        probes.Add(XdmAtomic.Integer(100_000));
                                                        probes.Add(XdmAtomic.String("absent"));
                                                        foreach (var op in ops)
                                                        {
                                                            if (op.Put)
                                                                builder.Put(op.Key, op.Value);
                                                            else
                                                                builder.Remove(op.Key);
                                                            persistent = Apply(persistent, op);
                                                            probes.Add(op.Key);
                                                        }
                                                        var built = builder.Build();
                                                        AssertSameMaps("built", persistent, built, probes);
                                                        // The uniform types of a built map are exactly those of all its entries
                                                        AtomicType? keyType = null;
                                                        AtomicType? valueType = null;
                                                        var first = true;
                                                        foreach (var entry in built.Entries())
                                                        {
                                                            keyType = first || keyType == entry.Key.Type ? entry.Key.Type : null;
                                                            valueType = first || valueType == entry.Value.SingleAtomicType ? entry.Value.SingleAtomicType
                                                                : null;
                                                            first = false;
                                                        }
                                                        Assert.AreEqual(keyType, built.UniformKeyType);
                                                        Assert.AreEqual(valueType, built.UniformValueType);
                                                        // The trie built in one pass supports the persistent operations
                                                        foreach (var op in moreOps)
                                                        {
                                                            built = Apply(built, op);
                                                            persistent = Apply(persistent, op);
                                                            probes.Add(op.Key);
                                                            AssertSameMaps("after " + op, persistent, built, probes);
                                                        }
                                                    });
    }

    /// <summary>
    /// <c>map:merge</c> of two maps contains every key of both, with the
    /// value chosen by the <c>duplicates</c> option (F&amp;O 3.1 section
    /// 17.1.2), and raises FOJS0003 for a duplicate with <c>reject</c>;
    /// <c>map:remove</c> with the keys of the other map leaves the keys
    /// that are not in it.
    /// </summary>
    [TestMethod]
    public void TestMerge()
    {
        var helper = new XPathPropertyTestHelper();
        new PropertyChecker().SetTries(300)
                                                    .ForAll(Maps, Maps, Generators.Of("use-first", "use-last", "combine", "use-any", "reject"), (v, w, duplicates) => {
                                                                          var vModel = new OrderedDictionary<string, XdmMap.KeyValuePair>();
                                                                          foreach (var entry in v.Entries())
                                                                              vModel[GetModelKey(entry.Key)] = entry;
                                                                          var wModel = new OrderedDictionary<string, XdmMap.KeyValuePair>();
                                                                          foreach (var entry in w.Entries())
                                                                              wModel[GetModelKey(entry.Key)] = entry;
                                                                          var duplicate = false;
                                                                          foreach (var key in wModel.Keys)
                                                                              if (vModel.ContainsKey(key))
                                                                                  duplicate = true;

                                                                          var expr = "map:merge(($v, $w), map { 'duplicates' : '" + duplicates + "' })";
                                                                          XdmMap? merged = null;
                                                                          string? error = null;
                                                                          try
                                                                          {
                                                                              merged = (XdmMap)helper.Eval(expr, null, XdmSequence.Of(v), XdmSequence.Of(w))
                                                                                                                                  [0];
                                                                          }
                                                                          catch (XPathException ex)
                                                                          {
                                                                              error = ex.Code;
                                                                          }
                                                                          if (duplicates.Equals("reject") && duplicate)
                                                                          {
                                                                              Assert.AreEqual("FOJS0003", error);
                                                                              return;
                                                                          }
                                                                          Assert.IsNull(error);
                                                                          var all = new OrderedDictionary<string, XdmMap.KeyValuePair>(vModel);
                                                                          foreach (var entry in wModel)
                                                                              all.TryAdd(entry.Key, entry.Value);
                                                                          Assert.AreEqual(all.Count, merged!.Count);
                                                                          foreach (var entry in all)
                                                                          {
                                                                              var inV = vModel.GetValueOrDefault(entry.Key);
                                                                              var inW = wModel.GetValueOrDefault(entry.Key);
                                                                              var actual = merged.Get(entry.Value.Key);
                                                                              if (inV == null || inW == null)
                                                                                  Assert.AreSame(entry.Value.Value, actual);
                                                                              else
                                                                                  switch (duplicates)
                                                                                  {
                                                                                      case "use-first":
                                                                                      case "reject":
                                                                                          Assert.AreSame(inV.Value, actual);
                                                                                          break;
                                                                                      case "use-last":
                                                                                          Assert.AreSame(inW.Value, actual);
                                                                                          break;
                                                                                      case "combine":
                                                                                          Assert.AreEqual(inV.Value.Count + inW.Value.Count, actual!.Count);
                                                                                          break;
                                                                                      default:
                                                                                          Assert.IsTrue(actual == inV.Value || actual == inW.Value);
                                                                                          break;
                                                                                  }
                                                                          }

                                                                          var removed = (XdmMap)helper.Eval("map:remove($v, map:keys($w))", null, XdmSequence.Of(v), XdmSequence.Of(w))
                                                                                                                                                            [0];
                                                                          var rest = new OrderedDictionary<string, XdmMap.KeyValuePair>(vModel);
                                                                          foreach (var key in wModel.Keys)
                                                                              rest.Remove(key);
                                                                          AssertMatchesModel("map:remove", rest, removed);
                                                                      });
    }
}
