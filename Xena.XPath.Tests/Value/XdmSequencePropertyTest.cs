// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Xdm;

using Xena.XPath.Value;
using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Value;

/// <summary>
/// Property based tests for int), whose suffixes share the
/// item array of the sequence they are taken from: random chains of ranges, item type marks,
/// builder additions and concatenations, each applied to the latest or an earlier version, are
/// compared with a copied List per version (the copying form). Every version must stay
/// unchanged.
/// </summary>
[TestClass]
public sealed class XdmSequencePropertyTest
{
    private const int OpRange = 0;
    private const int OpSuffix = 1;
    private const int OpMark = 2;
    private const int OpBuilder = 3;
    private const int OpConcat = 4;
    private const int OpCount = 5;

    /// <summary>An item type mark; only its identity matters here</summary>
    private static readonly object Mark = "mark";

    /// <summary>One operation on an earlier version, with two numbers for positions</summary>
    private sealed record Op(int Base, int Kind, int Pos1, int Pos2)
    {}

    /// <summary>Up to 30 operations; suffixes (tail) are the most frequent</summary>
    private static readonly Generator<List<Op>> Ops = Generators.Lists(Generators.Lists(Generators.Ints(0, 1000), 4, 4)
                                                                                                                                                                .Map(x => {
                                                                                                                                                                    var kind = x[1] % 8;
                                                                                                                                                                    return new Op(x[0], kind < OpCount ? kind : OpSuffix, x[2], x[3]);
                                                                                                                                                                }), 0, 30);

    /// <summary>Check every accessor of the sequence against the model.</summary>
    private static void AssertMatchesModel(string msg, List<IXdmItem> model, XdmSequence seq)
    {
        var size = model.Count;
        Assert.AreEqual(size, seq.Count, msg);
        Assert.AreEqual(size == 0, seq.IsEmpty, msg);
        Assert.AreEqual(size == 1, seq.IsSingleton, msg);
        for (var i = 0; i < size; ++i)
            Assert.AreSame(model[i], seq[i], msg + " [" + i + "]");
        foreach (var outside in new[] { -1, size })
        {
            try
            {
                _ = seq[outside];
                Assert.Fail(msg + ": get (" + outside + ")");
            }
            catch (ArgumentOutOfRangeException)
            {
                // expected
            }
        }
        if (size > 0)
            Assert.AreSame(model[0], seq.First, msg);
        var list = seq.GetAsList();
        CollectionAssert.AreEqual(model, list, msg);
        var index = 0;
        foreach (var item in seq)
            Assert.AreSame(model[index++], item, msg);
        Assert.AreEqual(size, index, msg);
        // The copying form of the whole sequence and of the builder
        AssertSameItems(msg, model, XdmSequence.Of(list));
        AssertSameItems(msg, model, new XdmSequence.Builder().AddAll(seq).Build());
        AssertSameItems(msg, model, XdmSequence.Concat(XdmSequence.Empty, seq));
        if (size < 2)
            Assert.IsNull(seq.ItemTypeMark, msg);
    }

    private static void AssertSameItems(string msg, List<IXdmItem> model, XdmSequence seq)
    {
        Assert.AreEqual(model.Count, seq.Count, msg);
        for (var i = 0; i < model.Count; ++i)
            Assert.AreSame(model[i], seq[i], msg + " [" + i + "]");
    }

    /// <summary>
    /// Ranges (also suffixes of suffixes), item type marks, builder additions and concatenations
    /// applied to any version give the items of the model (a copied list per version), and no
    /// operation changes an earlier version. The mark of a range is the mark of its source.
    /// </summary>
    [TestMethod]
    public void TestRangesMatchCopies()
    {
        new PropertyChecker().SetTries(1000).ForAll(Generators.Ints(0, 40), Ops, (initialSize, ops) => {
            var versions = new List<XdmSequence>();
            var models = new List<List<IXdmItem>>();
            var initial = new List<IXdmItem>();
            for (var i = 0; i < initialSize; ++i)
                initial.Add(XdmAtomic.Integer(1000 + i));
            versions.Add(XdmSequence.Of(initial));
            models.Add(initial);
            foreach (var op in ops)
            {
                var @base = op.Base % versions.Count;
                var seq = versions[@base];
                var model = models[@base];
                var size = model.Count;
                XdmSequence @new;
                List<IXdmItem> newModel;
                switch (op.Kind)
                {
                    case OpRange:
                    {
                        var from = size == 0 ? 0 : op.Pos1 % (size + 1);
                        var to = from + (size == 0 ? 0 : op.Pos2 % (size - from + 1));
                        @new = seq.SubSequence(from, to);
                        newModel = model.GetRange(from, to - from);
                        break;
                    }
                    case OpSuffix:
                    {
                        // tail($s), subsequence($s, 2) and $s[position() > n]
                        var from = Math.Min(size, 1 + op.Pos1 % 3);
                        @new = seq.SubSequence(from, size);
                        newModel = model.GetRange(from, size - from);
                        break;
                    }
                    case OpMark:
                        @new = seq.GetWithItemTypeMark(Mark);
                        newModel = model;
                        Assert.AreSame(size >= 2 ? Mark : null, @new.ItemTypeMark);
                        break;
                    case OpBuilder:
                    {
                        var builder = new XdmSequence.Builder();
                        builder.AddAll(seq);
                        newModel = new(model);
                        for (var i = op.Pos1 % 3; i > 0; --i)
                        {
                            IXdmItem item = XdmAtomic.Integer(2000 + i);
                            builder.Add(item);
                            newModel.Add(item);
                        }
                        if (op.Pos2 % 2 == 0)
                        {
                            builder.AddAll(seq);
                            newModel.AddRange(model);
                        }
                        @new = builder.Build();
                        break;
                    }
                    default:
                    {
                        var other = versions[op.Pos1 % versions.Count];
                        @new = XdmSequence.Concat(seq, other);
                        newModel = new(model);
                        newModel.AddRange(models[op.Pos1 % versions.Count]);
                        break;
                    }
                }
                if ((op.Kind == OpRange || op.Kind == OpSuffix) && newModel.Count >= 2)
                    Assert.AreSame(seq.ItemTypeMark, @new.ItemTypeMark);
                versions.Add(@new);
                models.Add(newModel);
            }
            for (var i = 0; i < versions.Count; ++i)
                AssertMatchesModel("version " + i + " of " + ops, models[i], versions[i]);
        });
    }

    /// <summary>
    /// A recursion that drops the first item per step (<c>tail($s)</c>) copies each item at
    /// most about twice in all: a suffix shares the array until half of it is dropped. The copying
    /// form copied n * (n - 1) / 2 items.
    /// </summary>
    [TestMethod]
    public void TestTailRecursionIsLinear()
    {
        var count = 100_000;
        var items = new IXdmItem[count];
        for (var i = 0; i < count; ++i)
            items[i] = XdmAtomic.Integer(i);
        var seq = XdmSequence.Of(items);
        long copied = 0;
        var expected = 0;
        while (!seq.IsEmpty)
        {
            Assert.AreSame(items[expected], seq.First);
            var tail = seq.SubSequence(1, seq.Count);
            if (tail.Count >= 2 && !tail.IsSharingItemsWith(seq))
                copied += tail.Count;
            seq = tail;
            expected++;
        }
        Assert.AreEqual(expected, count);
        Assert.IsTrue(copied <= count, "copied " + copied);
        // The same through the remainder from position 3 on: n / 2 recursion steps
        seq = XdmSequence.Of(items);
        copied = 0;
        while (seq.Count > 2)
        {
            var rest = seq.SubSequence(2, seq.Count);
            if (rest.Count >= 2 && !rest.IsSharingItemsWith(seq))
                copied += rest.Count;
            seq = rest;
        }
        Assert.IsTrue(copied <= count, "copied " + copied);
    }

    /// <summary>
    /// A short range of a long sequence is copied, so that it does not keep the long array alive;
    /// a suffix that keeps at least half of it shares it.
    /// </summary>
    [TestMethod]
    public void TestShortRangeIsCopied()
    {
        var items = new IXdmItem[10];
        for (var i = 0; i < items.Length; ++i)
            items[i] = XdmAtomic.Integer(i);
        var seq = XdmSequence.Of(items);
        Assert.IsTrue(seq.SubSequence(5, 10).IsSharingItemsWith(seq));
        Assert.IsTrue(seq.SubSequence(1, 10).SubSequence(4, 9).IsSharingItemsWith(seq));
        Assert.IsTrue(!seq.SubSequence(6, 10).IsSharingItemsWith(seq));
        Assert.IsTrue(!seq.SubSequence(1, 10).SubSequence(5, 9).IsSharingItemsWith(seq));
        // A range that does not end at the end is copied
        Assert.IsTrue(!seq.SubSequence(0, 9).IsSharingItemsWith(seq));
        Assert.IsTrue(!seq.SubSequence(1, 9).IsSharingItemsWith(seq));
    }

    /// <summary>
    /// The XPath forms of a suffix share the array of their argument: <c>tail</c>,
    /// <c>subsequence</c> without length, <c>remove</c> of the first item and a
    /// position predicate.
    /// </summary>
    [TestMethod]
    public void TestXPathSuffixesShare()
    {
        var varName = new XdmQName("s");
        var staticCtx = new StaticContext();
        staticCtx.DeclareVariable(varName);
        var items = new IXdmItem[100];
        for (var i = 0; i < items.Length; ++i)
            items[i] = XdmAtomic.Integer(i);
        var seq = XdmSequence.Of(items);
        foreach (var expr in new string[] { "tail($s)", "subsequence($s, 2)", "remove($s, 1)", "$s[position() > 1]", "tail(tail($s))" })
        {
            var xPath = XPathCompiler.Compile(expr, staticCtx);
            var result = xPath.Evaluate(xPath.CreateDynamicContext().WithVariable(varName, seq));
            Assert.IsTrue(result.IsSharingItemsWith(seq), expr);
            Assert.AreSame(items[items.Length - 1], result[result.Count - 1], expr);
        }
    }
}
