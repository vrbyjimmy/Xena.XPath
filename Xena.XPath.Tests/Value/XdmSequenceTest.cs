// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Xdm;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Value;

/// <summary>Test class for class XdmSequence, its single-item form and its builders.</summary>
[TestClass]
public sealed class XdmSequenceTest
{
    private static XdmAtomic IntImpl(int n)
    {
        return XdmAtomic.Integer(n);
    }

    /// <summary>Check every accessor against the expected items.</summary>
    private static void AssertItems(XdmSequence seq, params IXdmItem[] expected)
    {
        Assert.AreEqual(expected.Length, seq.Count);
        Assert.IsTrue((expected.Length == 0) == seq.IsEmpty);
        Assert.IsTrue((expected.Length == 1) == seq.IsSingleton);
        for (var i = 0; i < expected.Length; ++i)
            Assert.AreSame(expected[i], seq[i]);
        Assert.Throws<ArgumentOutOfRangeException>(() => seq[expected.Length]);
        if (expected.Length == 0)
            Assert.Throws<InvalidOperationException>(() => seq.First);
        else
            Assert.AreSame(expected[0], seq.First);
        var list = seq.GetAsList();
        Assert.AreEqual(expected.Length, list.Count);
        // The list is a copy
        list.Add(IntImpl(99));
        Assert.AreEqual(expected.Length, seq.Count);
        var index = 0;
        foreach (var item in seq)
            Assert.AreSame(expected[index++], item);
        Assert.AreEqual(expected.Length, index);
    }

    [TestMethod]
    public void TestFactories()
    {
        var a = IntImpl(1);
        var b = IntImpl(2);
        var c = IntImpl(3);
        AssertItems(XdmSequence.Empty);
        AssertItems(XdmSequence.Of(a), a);
        Assert.AreSame(XdmSequence.Empty, XdmSequence.Of(new IXdmItem[0]));
        AssertItems(XdmSequence.Of(new IXdmItem[] { a }), a);
        AssertItems(XdmSequence.Of(a, b, c), a, b, c);
        Assert.AreSame(XdmSequence.Empty, XdmSequence.Of([]));
        AssertItems(XdmSequence.Of([b]), b);
        AssertItems(XdmSequence.Of([a, b]), a, b);
        Assert.AreEqual(AtomicType.Integer, XdmSequence.Of(a).SingleAtomicType);
        Assert.IsNull(XdmSequence.Of(a, b).SingleAtomicType);
        Assert.IsNull(XdmSequence.Empty.SingleAtomicType);

        // The array is copied
        IXdmItem[] array = { a, b };
        var seq = XdmSequence.Of(array);
        array[0] = c;
        AssertItems(seq, a, b);
    }

    [TestMethod]
    public void TestConcatAndSubSequence()
    {
        var a = IntImpl(1);
        var b = IntImpl(2);
        var c = IntImpl(3);
        var single = XdmSequence.Of(a);
        var pair = XdmSequence.Of(b, c);
        Assert.AreSame(XdmSequence.Empty, XdmSequence.Concat());
        Assert.AreSame(single, XdmSequence.Concat(XdmSequence.Empty, single));
        AssertItems(XdmSequence.Concat(single, pair), a, b, c);
        AssertItems(XdmSequence.Concat(pair, XdmSequence.Empty, single), b, c, a);
        AssertItems(XdmSequence.Concat(single, single), a, a);

        var triple = XdmSequence.Of(a, b, c);
        Assert.AreSame(XdmSequence.Empty, triple.SubSequence(2, 2));
        Assert.AreSame(triple, triple.SubSequence(0, 3));
        AssertItems(triple.SubSequence(1, 2), b);
        AssertItems(triple.SubSequence(1, 3), b, c);
        Assert.AreSame(single, single.SubSequence(0, 1));
        Assert.AreSame(XdmSequence.Empty, single.SubSequence(1, 1));
        // A range beyond the end is padded with null as Arrays.copyOfRange does
        var padded = triple.SubSequence(2, 4);
        Assert.AreEqual(2, padded.Count);
        Assert.AreSame(c, padded[0]);
        Assert.IsNull(padded[1]);
        var singlePadded = single.SubSequence(0, 2);
        Assert.AreEqual(2, singlePadded.Count);
        Assert.AreSame(a, singlePadded[0]);
        Assert.IsNull(singlePadded[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => single.SubSequence(2, 3));
    }

    [TestMethod]
    public void TestBuilder()
    {
        var a = IntImpl(1);
        var b = IntImpl(2);
        var c = IntImpl(3);
        var builder = new XdmSequence.Builder(2);
        Assert.AreSame(XdmSequence.Empty, builder.Build());
        builder.Add(a);
        var one = builder.Build();
        AssertItems(one, a);
        // Exactly full: the buffer is handed over
        builder.Add(b);
        var two = builder.Build();
        AssertItems(two, a, b);
        // Further additions copy the buffer first and change no built sequence
        builder.Add(c);
        var three = builder.Build();
        AssertItems(one, a);
        AssertItems(two, a, b);
        AssertItems(three, a, b, c);
        Assert.AreEqual(3, builder.Count);

        // Hand over, then add within the capacity
        var builder2 = new XdmSequence.Builder(4);
        builder2.Add(a).Add(b).Add(c).Add(a);
        var full = builder2.Build();
        builder2.Add(b);
        AssertItems(full, a, b, c, a);
        AssertItems(builder2.Build(), a, b, c, a, b);

        // addAll of single-item and multi-item sequences, also into a shared
        // buffer
        var builder3 = new XdmSequence.Builder(2);
        builder3.AddAll(XdmSequence.Empty).AddAll(XdmSequence.Of(a)).AddAll(XdmSequence.Of(b));
        var shared = builder3.Build();
        builder3.AddAll(XdmSequence.Of(c, a, b));
        AssertItems(shared, a, b);
        AssertItems(builder3.Build(), a, b, c, a, b);
        // addAll into an empty builder shares the array until the next change
        var source = XdmSequence.Of(a, b, c);
        var builder5 = new XdmSequence.Builder();
        builder5.AddAll(source);
        var copy = builder5.Build();
        builder5.Add(a);
        AssertItems(source, a, b, c);
        AssertItems(copy, a, b, c);
        AssertItems(builder5.Build(), a, b, c, a);
        var builder6 = new XdmSequence.Builder();
        builder6.AddAll(source).AddAll(source);
        AssertItems(source, a, b, c);
        AssertItems(builder6.Build(), a, b, c, a, b, c);
        // Many multi-item sequences after a single item
        var builder7 = new XdmSequence.Builder();
        builder7.Add(c);
        for (var i = 0; i < 1000; ++i)
            builder7.AddAll(source);
        var many = builder7.Build();
        Assert.AreEqual(3001, many.Count);
        Assert.AreSame(c, many[0]);
        Assert.AreSame(a, many[2998]);
        Assert.AreSame(c, many[3000]);
        // Many items
        var builder4 = new XdmSequence.Builder();
        List<IXdmItem> expected = new();
        for (var i = 0; i < 100; ++i)
        {
            var x = IntImpl(i);
            builder4.Add(x);
            expected.Add(x);
        }
        AssertItems(builder4.Build(), expected.ToArray());
    }

    [TestMethod]
    public void TestListBuilder()
    {
        var a = IntImpl(1);
        var b = IntImpl(2);
        var c = IntImpl(3);
        var list = new ListBuilder<XdmAtomic>();
        Assert.AreEqual(0, list.Count);
        Assert.AreSame(XdmSequence.Empty, list.Build());
        list.Add(a);
        Assert.AreEqual(1, list.Count);
        Assert.AreSame(a, list[0]);
        AssertItems(list.Build(), a);
        Assert.IsFalse(list.AddRange([]));
        Assert.IsTrue(list.AddRange([b, c]));
        Assert.AreEqual(3, list.Count);
        Assert.AreSame(a, list[0]);
        Assert.AreSame(c, list[2]);
        Assert.Throws<ArgumentOutOfRangeException>(() => list[3]);
        AssertItems(list.Build(), a, b, c);
        CollectionAssert.AreEqual(new[] { a, b, c }, list.ToList());
        // AddRange into an empty list takes the array of the collection, later
        // additions do not change a built sequence
        var list2 = new ListBuilder<XdmAtomic>();
        Assert.IsTrue(list2.AddRange([a, b]));
        var built = list2.Build();
        list2.Add(c);
        list2.AddRange([a]);
        AssertItems(built, a, b);
        AssertItems(list2.Build(), a, b, c, a);
        var list3 = new ListBuilder<XdmAtomic>();
        list3.AddRange([c]);
        AssertItems(list3.Build(), c);
        Assert.Throws<NotSupportedException>(() => ((ICollection<XdmAtomic>)list).Remove(a));
    }

    [TestMethod]
    public void TestLiteralExpr()
    {
        // Outside of the shared small integers, so that _int creates another instance of an equal value below
        var a = IntImpl(1000);
        var lit = new IExpr.LiteralExpr(a);
        AssertItems(lit.Sequence, a);
        // The sequence does not take part in equality
        Assert.AreEqual(lit, new IExpr.LiteralExpr(a, XdmSequence.Of(a)));
        Assert.AreEqual(lit.GetHashCode(), new IExpr.LiteralExpr(a).GetHashCode());
        Assert.AreEqual("LiteralExpr[value=" + a + "]", lit.ToString());
        Assert.Throws<ArgumentException>(() => new IExpr.LiteralExpr(a, XdmSequence.Of(IntImpl(1000))));
        Assert.Throws<ArgumentException>(() => new IExpr.LiteralExpr(a, XdmSequence.Of(a, a)));
    }
}
