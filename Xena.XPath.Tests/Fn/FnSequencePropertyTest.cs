// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for the sequence functions of FnSequence
/// (F&amp;O 3.1 sections 14 and 15.5) against Java list operations:
/// <c>fn:sort</c> (ordered, a stable permutation),
/// <c>fn:reverse</c>, <c>fn:subsequence</c>,
/// <c>fn:insert-before</c>, <c>fn:remove</c>,
/// <c>fn:index-of</c>, <c>fn:head</c>/<c>fn:tail</c>,
/// <c>fn:distinct-values</c> and <c>fn:deep-equal</c> on mixed
/// atomic values, the aggregate functions and the round trip of
/// <c>fn:string-join</c> and <c>fn:tokenize</c>.
/// </summary>
[TestClass]
public sealed class FnSequencePropertyTest
{
    private static readonly Generator<List<int>> IntLists = Generators.Lists(Generators.Ints(-6, 6), 0, 10);
    private static readonly Generator<List<string>> StringLists = Generators.Lists(Generators.Of("a", "b", "", "ab", "A", "\u00e9", "\ufffd", "\ud83d\ude00"), 0, 8);
    private static readonly Generator<int> Positions = Generators.Ints(-3, 13);

    /// <summary>
    /// A model of a mixed atomic value: kind 0 = xs:integer, 1 = xs:double, 2 =
    /// xs:string, 3 = xs:untypedAtomic; value 99 for the double stands for NaN.
    /// </summary>
    private static readonly Generator<int[]> MixedAtomics = Generators.Lists(Generators.Ints(0, 3), 2, 2)
                                                                                                                                          .FlatMap(x => Generators.OneOf(Generators.Ints(-2, 2), Generators.Constant((99)))
                                                                                                                                                                                            .Map(v => new int[] { x[0]
                                                                                                                                                                                                                                              , x[0]
                                                                                                                                                                                                                                               == 1 ||
                                                                                                                                                                                                                                                  v != 99 ? v
                                                                                                                                                                                                                                                  : 0 }));
    private static readonly Generator<List<int[]>> MixedLists = Generators.Lists(MixedAtomics, 0, 6);

    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();

    private static XdmSequence IntsImpl(List<int> list)
    {
        var items = new List<IXdmItem>();
        foreach (var value in list)
            items.Add(XdmAtomic.Integer(value));
        return XdmSequence.Of(items);
    }

    private static XdmSequence Strings(List<string> list)
    {
        var items = new List<IXdmItem>();
        foreach (var value in list)
            items.Add(XdmAtomic.String(value));
        return XdmSequence.Of(items);
    }

    private static XdmAtomic Mixed(int[] model)
    {
        switch (model[0])
        {
            case 0:
                return XdmAtomic.Integer(model[1]);
            case 1:
                return XdmAtomic.Double(model[1] == 99 ? double.NaN : model[1]);
            case 2:
                return XdmAtomic.String(Convert.ToString(model[1], CultureInfo.InvariantCulture));
            default:
                return XdmAtomic.Untyped(Convert.ToString(model[1], CultureInfo.InvariantCulture));
        }
    }

    private static XdmSequence MixedList(List<int[]> list)
    {
        var items = new List<IXdmItem>();
        foreach (var model in list)
            items.Add(Mixed(model));
        return XdmSequence.Of(items);
    }


    private static List<int> ToInts(XdmSequence seq)
    {
        var ret = new List<int>();
        foreach (var item in seq)
            ret.Add((((XdmAtomic)item).BigIntegerValue.IntValue()));
        return ret;
    }

    private static List<string> ToStrings(XdmSequence seq)
    {
        var ret = new List<string>();
        foreach (var item in seq)
            ret.Add(((XdmAtomic)item).StringValue);
        return ret;
    }

    private static bool Bool(XdmSequence seq)
    {
        Assert.AreEqual(1, seq.Count);
        return ((XdmAtomic)seq[0]).BooleanValue;
    }

    private static string Str(XdmSequence seq)
    {
        Assert.AreEqual(1, seq.Count);
        return ((XdmAtomic)seq[0]).StringValue;
    }

    private static int CompareCodepoints(string s1, string s2)
    {
        var a1 = Arith.GetCodePoints(s1);
        var a2 = Arith.GetCodePoints(s2);
        var len = Math.Min(a1.Length, a2.Length);
        for (var i = 0; i < len; ++i)
            if (a1[i] != a2[i])
                return a1[i].CompareTo(a2[i]);
        return a1.Length.CompareTo(a2.Length);
    }

    /// <summary>
    /// <c>fn:sort</c> returns the values in ascending order, and with a
    /// key function it is stable: items with equal keys keep their order
    /// (F&amp;O 3.1 section 15.5.1), as List.sort(Comparator) does.
    /// </summary>
    [TestMethod]
    public void TestSort()
    {
        new PropertyChecker().SetTries(1500).ForAll(IntLists, StringLists, (ints, strings) => {
            var sorted = new List<int>(ints);
            sorted.Sort();
            CollectionAssert.AreEqual(sorted, ToInts(this.helper.Eval("sort($v)", null, IntsImpl(ints), XdmSequence.Empty)), JavaText.List(ints));
            var byKey = new List<int>(ints);
            Arith.StableSort(byKey, (x, y) => (x % 3).CompareTo(y % 3));
            CollectionAssert.AreEqual(byKey, ToInts(this.helper.Eval("sort($v, (), function($x) { $x mod 3 })", null, IntsImpl(ints), XdmSequence.Empty)), JavaText.List(ints));
            var descending = new List<int>(ints);
            Arith.StableSort(descending, (x, y) => (-x).CompareTo(-y));
            CollectionAssert.AreEqual(descending, ToInts(this.helper.Eval("sort($v, (), function($x) { -$x })", null, IntsImpl(ints), XdmSequence.Empty)), JavaText.List(ints));
            var sortedStrings = new List<string>(strings);
            Arith.StableSort(sortedStrings, CompareCodepoints);
            CollectionAssert.AreEqual(sortedStrings, ToStrings(this.helper.Eval("sort($v)", null, Strings(strings), XdmSequence.Empty)), JavaText.List(strings));
            // Sorting by the string length keeps the order of strings of the same length
            var byLength = new List<string>(strings);
            Arith.StableSort(byLength, (x, y) => Arith.CodePointCount(x).CompareTo(Arith.CodePointCount(y)));
            CollectionAssert.AreEqual(byLength, ToStrings(this.helper.Eval("sort($v, (), string-length#1)", null, Strings(strings), XdmSequence.Empty)), JavaText.List(strings));
        });
    }

    /// <summary>
    /// <c>fn:reverse</c>, <c>fn:subsequence</c>,
    /// <c>fn:insert-before</c>, <c>fn:remove</c>,
    /// <c>fn:index-of</c>, <c>fn:head</c> and <c>fn:tail</c>
    /// agree with the Java list operations, including positions outside the
    /// sequence (F&amp;O 3.1 sections 14.1 and 14.2).
    /// </summary>
    [TestMethod]
    public void TestListOperations()
    {
        new PropertyChecker().SetTries(2000).ForAll(IntLists, IntLists, Positions, Positions, (list, other, pos, len) => {
            var v = IntsImpl(list);
            var w = IntsImpl([pos, len]);
            var posCount = pos;
            var lenCount = len;
            var size = list.Count;
            var msg = JavaText.List(list) + " " + posCount + " " + lenCount;

            var reversed = new List<int>(list);
            reversed.Reverse();
            CollectionAssert.AreEqual(reversed, ToInts(this.helper.Eval("reverse($v)", null, v, w)), msg);

            var sub = new List<int>();
            var subOpen = new List<int>();
            for (var i = 0; i < size; ++i)
            {
                var p = i + 1;
                if (p >= posCount && p < posCount + lenCount)
                    sub.Add(list[i]);
                if (p >= posCount)
                    subOpen.Add(list[i]);
            }
            CollectionAssert.AreEqual(sub, ToInts(this.helper.Eval("subsequence($v, $w[1], $w[2])", null, v, w)), msg);
            CollectionAssert.AreEqual(subOpen, ToInts(this.helper.Eval("subsequence($v, $w[1])", null, v, w)), msg);

            var removed = new List<int>(list);
            if (posCount >= 1 && posCount <= size)
                removed.RemoveAt(posCount - 1);
            CollectionAssert.AreEqual(removed, ToInts(this.helper.Eval("remove($v, $w[1])", null, v, w)), msg);

            var inserted = new List<int>(list);
            inserted.InsertRange(Math.Min(Math.Max(posCount, 1), size + 1) - 1, other);
            var insertedResult = this.helper.Eval("insert-before($v[position() gt 1], $v[1], $w)", null, XdmSequence.Concat(XdmSequence.Of(XdmAtomic.Integer(posCount)), v), IntsImpl(other));
            CollectionAssert.AreEqual(inserted, ToInts(insertedResult), msg + " insert " + JavaText.List(other));

            var indexes = new List<int>();
            for (var i = 0; i < size; ++i)
                if (list[i] == lenCount)
                    indexes.Add((i + 1));
            CollectionAssert.AreEqual(indexes, ToInts(this.helper.Eval("index-of($v, $w[2])", null, v, w)), msg);

            CollectionAssert.AreEqual(size == 0 ? new List<int>() : new List<int> { list[0] }, ToInts(this.helper.Eval("head($v)", null, v, w)), msg);
            CollectionAssert.AreEqual(size == 0 ? new List<int>() : list.GetRange(1, size - 1), ToInts(this.helper.Eval("tail($v)", null, v, w)), msg);
        });
    }

    private static string Key(int[] model)
    {
        // Numbers compare by value (NaN equals NaN in distinct-values), strings and untyped values by their string
        if (model[0] <= 1)
            return model[1] == 99 ? "NaN" : "n" + model[1];
        return "s" + model[1];
    }

    /// <summary>
    /// <c>fn:distinct-values</c> keeps one value per class of equal values
    /// (numbers by value across types, NaN equal to itself, strings and
    /// untypedAtomic values by their string, F&amp;O 3.1 section 14.1.2); the
    /// result is idempotent and a subset of the input. <c>fn:deep-equal</c>
    /// agrees with the pairwise model, is reflexive and symmetric (F&amp;O 3.1
    /// section 14.2.1).
    /// </summary>
    [TestMethod]
    public void TestDistinctValuesAndDeepEqual()
    {
        new PropertyChecker().SetTries(2000).ForAll(MixedLists, MixedLists, (list1, list2) => {
            var v = MixedList(list1);
            var w = MixedList(list2);
            var msg = this.helper.Eval("serialize($v, map{'method':'adaptive'})", null, v, w) +
                " / " +
                this.helper.Eval("serialize($w, map{'method':'adaptive'})", null, v, w);

            var keys = new HashSet<string>();
            foreach (var model in list1)
                keys.Add(Key(model));
            var distinct = this.helper.Eval("distinct-values($v)", null, v, w);
            Assert.AreEqual(keys.Count, distinct.Count, msg);
            var resultKeys = new HashSet<string>();
            foreach (var item in distinct)
            {
                var atomic = (XdmAtomic)item;
                var numeric = atomic.Type == AtomicType.Integer || atomic.Type == AtomicType.Double;
                var d = numeric ? atomic.GetAsDouble() : 0;
                resultKeys.Add(numeric ? (double.IsNaN(d) ? "NaN" : "n" + (int)d) : "s" + atomic.StringValue);
            }
            Assert.IsTrue(keys.SetEquals(resultKeys), msg);
            Assert.IsTrue(Bool(this.helper.Eval("count(distinct-values(distinct-values($v))) eq count(distinct-values($v))", null, v, w)), msg);

            var equal = list1.Count == list2.Count;
            for (var i = 0; equal && i < list1.Count; ++i)
            {
                var a1 = list1[i];
                var a2 = list2[i];
                // A number never equals a string; untypedAtomic compares as a string
                equal = (a1[0] <= 1) == (a2[0] <= 1) && Key(a1).Equals(Key(a2));
            }
            Assert.AreEqual((equal), (Bool(this.helper.Eval("deep-equal($v, $w)", null, v, w))), msg);
            Assert.AreEqual((equal), (Bool(this.helper.Eval("deep-equal($w, $v)", null, v, w))), msg);
            Assert.IsTrue(Bool(this.helper.Eval("deep-equal($v, $v)", null, v, w)), msg);
            Assert.IsTrue(Bool(this.helper.Eval("deep-equal([$v], [$v])", null, v, w)), msg);
        });
    }

    /// <summary>
    /// <c>fn:count</c>, <c>fn:sum</c>, <c>fn:min</c> and
    /// <c>fn:max</c> of integers agree with Java (F&amp;O 3.1 section
    /// 14.4), with the documented results for the empty sequence.
    /// </summary>
    [TestMethod]
    public void TestAggregates()
    {
        new PropertyChecker().SetTries(1500).ForAll(IntLists, list => {
            var v = IntsImpl(list);
            long sum = 0;
            foreach (var value in list)
                sum += value;
            var msg = JavaText.List(list);
            Assert.AreEqual(Convert.ToString(list.Count, CultureInfo.InvariantCulture), Str(this.helper.Eval("string(count($v))", null, v, XdmSequence.Empty)), msg);
            Assert.AreEqual(Convert.ToString(sum, CultureInfo.InvariantCulture), Str(this.helper.Eval("string(sum($v))", null, v, XdmSequence.Empty)), msg);
            Assert.AreEqual(list.Count == 0 ? "" : list.Min().ToString(CultureInfo.InvariantCulture), Str(this.helper.Eval("string(min($v))", null, v, XdmSequence.Empty)), msg);
            Assert.AreEqual(list.Count == 0 ? "" : list.Max().ToString(CultureInfo.InvariantCulture), Str(this.helper.Eval("string(max($v))", null, v, XdmSequence.Empty)), msg);
            Assert.IsTrue(Bool(this.helper.Eval("empty($v) or avg($v) * count($v) eq sum($v) or abs(avg($v) * count($v) - sum($v)) lt 0.000001", null, v, XdmSequence.Empty)), msg);
        });
    }

    /// <summary>
    /// A numeric value from a code 0 to 69: the tens give the kind (small xs:integer, xs:integer near
    /// the bounds of a long and beyond, xs:decimal, xs:double with NaN, negative zero and infinity,
    /// xs:float, xs:int, xs:untypedAtomic), the units the value.
    /// </summary>
    private static XdmAtomic Numeric(int code)
    {
        var value = code % 10 - 5;
        return (code / 10) switch
        {
            0 => XdmAtomic.Integer(value),
                1 => value < -2 ? XdmAtomic.Integer(new BigInteger(2).Pow(70).Multiply(new BigInteger(value)))
                                                        : XdmAtomic.Integer(value < 1 ? long.MinValue - value : long.MaxValue - value),
                                                            2 => XdmAtomic.Decimal(BigDecimal.ValueOf(value * 25L, 2)),
                                                            3 => XdmAtomic.Double((value) switch
            {
                -5 => double.NaN, -4 => -0.0, 4 => double.PositiveInfinity, _ => value * 0.1, }),
                    4 => XdmAtomic.Of(AtomicType.Float, value * 0.5f),
                    5 => XdmAtomic.Of(AtomicType.Int, new BigInteger(value)),
                    _ => XdmAtomic.Untyped(value == -4 ? "-0" : Convert.ToString(value, CultureInfo.InvariantCulture)),
        };
    }

    /// <summary>
    /// <c>fn:sum</c> and <c>fn:avg</c> of numeric values of every kind and mixes of
    /// them give the value and type of adding them pairwise from left to right with <c>+</c>,
    /// which <c>fold-left</c> does without the one-loop additions of <c>fn:sum</c>; the
    /// same holds for the input of one kind only (doubles, integers including overflows of a long,
    /// integers and decimals).
    /// </summary>
    [TestMethod]
    public void TestSumMatchesPairwiseAddition()
    {
        var mixed = Generators.Lists(Generators.Ints(0, 69), 1, 8);
        var oneKind = Generators.Ints(0, 6)
                                                                                                                      .FlatMap(kind => Generators.Lists(Generators.Ints(kind *
                                                                                                                          10, kind *
                                                                                                                          10 +
                                                                                                                          9), 1, 8));
        foreach (var lists in new[] { mixed, oneKind })
            new PropertyChecker().SetTries(1500).ForAll(lists, codes => {
                var items = new List<IXdmItem>();
                foreach (var code in codes)
                    items.Add(Numeric(code));
                var v = XdmSequence.Of(items);
                var pairwise = "fold-left(tail($v) ! (if (. instance of xs:untypedAtomic) then xs:double(.) else .), " +
                    "head($v) ! (if (. instance of xs:untypedAtomic) then xs:double(.) else .), " +
                    "function ($a, $b) { $a + $b })";
                var msg = "[" + string.Join(", ", items) + "]";
                XPathPropertyTestHelper.AssertSameItems(msg, this.helper.Eval(pairwise, null, v, XdmSequence.Empty), this.helper.Eval("sum($v)", null, v, XdmSequence.Empty));
                XPathPropertyTestHelper.AssertSameItems(msg, this.helper.Eval("(" + pairwise + ") div count($v)", null, v, XdmSequence.Empty), this.helper.Eval("avg($v)", null, v, XdmSequence.Empty));
            });
    }

    /// <summary>
    /// <c>fn:tokenize</c> with a separator that does not occur in the
    /// parts inverts <c>fn:string-join</c>, except that the empty string
    /// tokenizes to the empty sequence (F&amp;O 3.1 sections 5.4.2 and 5.6.4).
    /// </summary>
    [TestMethod]
    public void TestStringJoinTokenize()
    {
        new PropertyChecker().SetTries(1500).ForAll(StringLists, Generators.Of(",", ";", "--", "\ud800\udc00"), (list, sep) => {
            var v = Strings(list);
            var w = XdmSequence.Of(XdmAtomic.String(sep));
            var joined = string.Join(sep, list);
            Assert.AreEqual(joined, Str(this.helper.Eval("string-join($v, $w)", null, v, w)), JavaText.List(list));
            var expected = joined.Length == 0 ? [] : list;
            CollectionAssert.AreEqual(expected, ToStrings(this.helper.Eval("tokenize(string-join($v, $w), $w)", null, v, w)), JavaText.List(list));
        });
    }
}
