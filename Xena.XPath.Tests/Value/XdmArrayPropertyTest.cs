// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;

using Xena.XPath.Value;
using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Context;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Value;

/// <summary>
/// Property based tests for XdmArray, whose <c>append</c> shares
/// its backing array with the array it was appended to: random sequences of
/// operations, each applied to the latest or an earlier version (so that two
/// arrays append to the same base), are compared with a List per
/// version. Every version must stay unchanged.
/// </summary>
[TestClass]
public sealed class XdmArrayPropertyTest
{
    private const int OpAppend = 0;
    private const int OpPut = 1;
    private const int OpInsert = 2;
    private const int OpSubarray = 3;
    private const int OpReverse = 4;
    private const int OpCount = 5;

    /// <summary>One array operation on an earlier version, with two numbers for positions</summary>
    private sealed record Op(int Base, int Kind, int Pos1, int Pos2, XdmSequence Value)
    {}

    private static readonly Generator<XdmSequence> Values = Generators.OneOf(Generators.Ints(0, 1000)
                                                                                                                                                                          .Map(x => XdmSequence.Of(XdmAtomic.Integer(x))), Generators.Of(XdmSequence.Empty, XdmSequence.Of(XdmAtomic.String("s")), XdmSequence.Of(XdmAtomic.Double(1.5)), XdmSequence.Of(XdmAtomic.Integer(1), XdmAtomic.Integer(2))));

    /// <summary>Up to 60 operations; appends are the most frequent</summary>
    private static readonly Generator<List<Op>> Ops = Generators.Lists(Generators.Lists(Generators.Ints(0, 1000), 4, 4)
                                                                                                                                                                .FlatMap(x => Values.Map(value => {
                                                                                                                                                                    var kind = x[1] % 10;
                                                                                                                                                                    return new Op(x[0], kind < OpCount ? kind : OpAppend, x[2], x[3], value);
                                                                                                                                                                })), 0, 60);

    private static AtomicType? GetUniformType(List<XdmSequence> model)
    {
        if (model.Count == 0)
            return null;
        var ret = model[0].SingleAtomicType;
        foreach (var member in model)
            if (member.SingleAtomicType != ret)
                return null;
        return ret;
    }

    private static void AssertMatchesModel(string msg, List<XdmSequence> model, XdmArray array)
    {
        Assert.AreEqual(model.Count, array.Count, msg);
        for (var i = 0; i < model.Count; ++i)
            Assert.AreSame(model[i], array.Get(i), msg + " [" + i + "]");
        var members = array.Members();
        Assert.AreEqual(model.Count, members.Count, msg);
        for (var i = 0; i < model.Count; ++i)
            Assert.AreSame(model[i], members[i], msg + " [" + i + "]");
        Assert.AreEqual(model.Count, array.AllMembers.Count, msg);
        Assert.AreEqual(GetUniformType(model), array.UniformMemberType, msg);
    }

    /// <summary>
    /// <c>append</c>, <c>put</c>, <c>insertBefore</c>,
    /// <c>subArray</c> and <c>reverse</c> applied to any version give
    /// the members of the model, the uniform member type is exact, and no
    /// operation changes an earlier version, also when two arrays append to the
    /// same base.
    /// </summary>
    [TestMethod]
    public void TestPersistentOperations()
    {
        new PropertyChecker().SetTries(1000).ForAll(Ops, ops => {
            var versions = new List<XdmArray>();
            var models = new List<List<XdmSequence>>();
            versions.Add(XdmArray.Empty);
            models.Add(new());
            foreach (var op in ops)
            {
                // Mostly the latest version, every third operation an earlier one
                var @base = op.Base % 3 == 0 ? op.Base % versions.Count : versions.Count - 1;
                var array = versions[@base];
                var model = new List<XdmSequence>(models[@base]);
                var size = model.Count;
                XdmArray @new;
                switch (op.Kind)
                {
                    case OpPut:
                        if (size == 0)
                            continue;
                        @new = array.Put(op.Pos1 % size, op.Value);
                        model[op.Pos1 % size] = op.Value;
                        break;
                    case OpInsert:
                        @new = array.InsertBefore(op.Pos1 % (size + 1), op.Value);
                        model.Insert(op.Pos1 % (size + 1), op.Value);
                        break;
                    case OpSubarray:
                    {
                        var from = op.Pos1 % (size + 1);
                        var to = from + op.Pos2 % (size - from + 1);
                        @new = array.SubArray(from, to);
                        model.RemoveRange(to, size - to);
                        model.RemoveRange(0, from);
                        break;
                    }
                    case OpReverse:
                        @new = array.Reverse();
                        model.Reverse();
                        break;
                    default:
                        @new = array.Append(op.Value);
                        model.Add(op.Value);
                        break;
                }
                versions.Add(@new);
                models.Add(model);
            }
            for (var i = 0; i < versions.Count; ++i)
                AssertMatchesModel("version " + i, models[i], versions[i]);
        });
    }

    private static string? GetErrorCode(XPathPropertyTestHelper helper, string expr, XdmSequence v, XdmSequence w)
    {
        try
        {
            helper.Eval(expr, null, v, w);
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    private static void AssertMatchesValues(List<XdmSequence> expected, XdmSequence result)
    {
        var array = (XdmArray)result[0];
        Assert.AreEqual(expected.Count, array.Count);
        for (var i = 0; i < expected.Count; ++i)
            XPathPropertyTestHelper.AssertSameItems("[" + i + "]", expected[i], array.Get(i));
    }

    /// <summary>
    /// The array functions <c>array:append</c>, <c>array:insert-before</c>,
    /// <c>array:remove</c>, <c>array:subarray</c>,
    /// <c>array:reverse</c> and the lookup agree with the same operations
    /// on a list (F&amp;O 3.1 section 17.3), and leave the input array
    /// unchanged.
    /// </summary>
    [TestMethod]
    public void TestArrayFunctions()
    {
        var helper = new XPathPropertyTestHelper();
        var lists = Generators.Lists(Generators.Ints(0, 99), 0, 20);
        new PropertyChecker().SetTries(500).ForAll(lists, Generators.Ints(0, 25), Generators.Ints(0, 25), (list, pos, len) => {
            var members = new List<XdmSequence>();
            foreach (var value in list)
                members.Add(XdmSequence.Of(XdmAtomic.Integer(value)));
            var array = XdmArray.Of(members);
            var size = members.Count;
            var posCount = pos;
            var lenCount = len;
            var v = XdmSequence.Of(array);
            var w = XdmSequence.Of(XdmAtomic.Integer(posCount), XdmAtomic.Integer(lenCount));

            // The members of a result array of integers as a Java list, or the error code
            var append = "array:append($v, 1000)";
            var expected = new List<XdmSequence>(members);
            expected.Add(XdmSequence.Of(XdmAtomic.Integer(1000)));
            AssertMatchesValues(expected, helper.Eval(append, null, v, w));

            if (posCount >= 1 && posCount <= size + 1)
            {
                var inserted = new List<XdmSequence>(members);
                inserted.Insert(posCount - 1, XdmSequence.Of(XdmAtomic.Integer(1000)));
                AssertMatchesValues(inserted, helper.Eval("array:insert-before($v, $w[1], 1000)", null, v, w));
            }
            else
                Assert.AreEqual("FOAY0001", GetErrorCode(helper, "array:insert-before($v, $w[1], 1000)", v, w));

            if (posCount >= 1 && posCount <= size)
            {
                var removed = new List<XdmSequence>(members);
                removed.RemoveAt(posCount - 1);
                AssertMatchesValues(removed, helper.Eval("array:remove($v, $w[1])", null, v, w));
                AssertMatchesValues([members[posCount - 1]], helper.Eval("array { $v($w[1]) }", null, v, w));
            }
            else
                Assert.AreEqual("FOAY0001", GetErrorCode(helper, "array:remove($v, $w[1])", v, w));

            if (posCount >= 1 && posCount + lenCount <= size + 1)
                AssertMatchesValues(members.GetRange(posCount - 1, lenCount), helper.Eval("array:subarray($v, $w[1], $w[2])", null, v, w));
            else
                Assert.AreEqual("FOAY0001", GetErrorCode(helper, "array:subarray($v, $w[1], $w[2])", v, w));

            var reversed = new List<XdmSequence>(members);
            reversed.Reverse();
            AssertMatchesValues(reversed, helper.Eval("array:reverse($v)", null, v, w));
            // The input is unchanged
            AssertMatchesModel("input", members, array);
        });
    }
}
