// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnArray.</summary>
[TestClass]
public sealed class FnArrayTest
{
    [TestMethod]
    public void TestAccess()
    {
        Assert.AreEqual("3", EvalString("array:size([1, (2, 3), ()])"));
        Assert.AreEqual("2 3", EvalString("array:get([1, (2, 3)], 2)"));
        AssertError("FOAY0001", "array:get([1], 2)");
        AssertError("FOAY0001", "array:get([1], 0)");
        Assert.AreEqual("[1,\"x\"]", Adaptive("array:put([1, 2], 2, 'x')"));
        AssertError("FOAY0001", "array:put([], 1, 'x')");
        Assert.AreEqual("[1,2,(3,4)]", Adaptive("array:append([1, 2], (3, 4))"));
        Assert.AreEqual("1", EvalString("array:head([1, 2])"));
        AssertError("FOAY0001", "array:head([])");
        Assert.AreEqual("[2]", Adaptive("array:tail([1, 2])"));
        AssertError("FOAY0001", "array:tail([])");
    }

    [TestMethod]

    public void TestSubarrayRemoveInsert()
    {
        Assert.AreEqual("[2,3]", Adaptive("array:subarray([1, 2, 3], 2)"));
        Assert.AreEqual("[2]", Adaptive("array:subarray([1, 2, 3], 2, 1)"));
        Assert.AreEqual("[]", Adaptive("array:subarray([1, 2, 3], 4)"));
        AssertError("FOAY0001", "array:subarray([1, 2, 3], 5)");
        AssertError("FOAY0001", "array:subarray([1, 2, 3], 0)");
        AssertError("FOAY0002", "array:subarray([1, 2, 3], 1, -1)");
        AssertError("FOAY0001", "array:subarray([1, 2, 3], 2, 3)");
        Assert.AreEqual("[2]", Adaptive("array:remove([1, 2, 3], (1, 3, 3))"));
        AssertError("FOAY0001", "array:remove([1, 2, 3], 4)");
        Assert.AreEqual("[0,1,2]", Adaptive("array:insert-before([1, 2], 1, 0)"));
        Assert.AreEqual("[1,2,3]", Adaptive("array:insert-before([1, 2], 3, 3)"));
        AssertError("FOAY0001", "array:insert-before([1, 2], 4, 3)");
    }

    [TestMethod]

    public void TestStructure()
    {
        Assert.AreEqual("[3,2,1]", Adaptive("array:reverse([1, 2, 3])"));
        Assert.AreEqual("[1,2,3]", Adaptive("array:join(([1], [], [2, 3]))"));
        Assert.AreEqual("[]", Adaptive("array:join(())"));
        Assert.AreEqual("1 2 3 4 5", EvalString("array:flatten((1, [2, [3, [4]]], 5))"));
    }

    [TestMethod]

    public void TestHigherOrder()
    {
        Assert.AreEqual("[2,4]", Adaptive("array:for-each([1, 2], function($x) { $x * 2 })"));
        Assert.AreEqual("[2,4]", Adaptive("array:filter([1, 2, 3, 4], function($x) { $x mod 2 = 0 })"));
        AssertError("XPTY0004", "array:filter([1, 2], function($x) { $x })");
        Assert.AreEqual("10", EvalString("array:fold-left([1, 2, 3, 4], 0, function($a, $b) { $a + $b })"));
        Assert.AreEqual("(1, (2, (3, ())))", EvalString("array:fold-right([1, 2, 3], '()', function($m, $a) { '(' || $m || ', ' || $a || ')' })"));
        Assert.AreEqual("[11,22]", Adaptive("array:for-each-pair([1, 2, 3], [10, 20], function($a, $b) { $a + $b })"));
    }

    [TestMethod]

    public void TestSort()
    {
        Assert.AreEqual("[1,2,3]", Adaptive("array:sort([3, 1, 2])"));
        Assert.AreEqual("[\"a\",\"b\",\"c\"]", Adaptive("array:sort(['c', 'a', 'b'], ())"));
        Assert.AreEqual("[3,2,1]", Adaptive("array:sort([1, 2, 3], (), function($x) { -$x })"));
        // members are sequences and compared lexicographically
        Assert.AreEqual("[(1,1),(1,2),2]", Adaptive("array:sort([(1, 2), 2, (1, 1)])"));
        AssertError("XPTY0004", "array:sort([1, 'a'])");
    }
}
