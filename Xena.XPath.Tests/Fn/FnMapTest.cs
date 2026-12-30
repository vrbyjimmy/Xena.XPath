// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnMap.</summary>
[TestClass]
public sealed class FnMapTest
{
    [TestMethod]
    public void TestBasics()
    {
        Assert.AreEqual("3", EvalString("map:size(map{1:'a', 2:'b', 3:'c'})"));
        Assert.AreEqual("1 2 3", EvalString("map:keys(map{1:'a', 2:'b', 3:'c'})"));
        Assert.AreEqual("true false", EvalString("map:contains(map{1:'a'}, 1.0), map:contains(map{1:'a'}, '1')"));
        Assert.AreEqual("b", EvalString("map:get(map{1:'a', 2:'b'}, 2)"));
        Assert.AreEqual("", EvalString("map:get(map{1:'a'}, 5)"));
        Assert.AreEqual("map{1:\"z\",2:\"b\"}", Adaptive("map:put(map{1:'a', 2:'b'}, 1, 'z')"));
        Assert.AreEqual("map{\"k\":(1,2)}", Adaptive("map:entry('k', (1, 2))"));
        Assert.AreEqual("map{2:\"b\"}", Adaptive("map:remove(map{1:'a', 2:'b', 3:'c'}, (1, 3, 7))"));
        Assert.AreEqual("1a 2b", EvalString("map:for-each(map{1:'a', 2:'b'}, function($k, $v) { $k || $v })"));
    }

    [TestMethod]

    public void TestMerge()
    {
        Assert.AreEqual("map{}", Adaptive("map:merge(())"));
        Assert.AreEqual("map{1:\"a\",2:\"c\"}", Adaptive("map:merge((map{1:'a'}, map{1:'b', 2:'c'}))"));
        Assert.AreEqual("map{1:\"b\",2:\"c\"}", Adaptive("map:merge((map{1:'a'}, map{1:'b', 2:'c'}), map{'duplicates':'use-last'})"));
        Assert.AreEqual("map{1:(\"a\",\"b\"),2:\"c\"}", Adaptive("map:merge((map{1:'a'}, map{1:'b', 2:'c'}), map{'duplicates':'combine'})"));
        AssertError("FOJS0003", "map:merge((map{1:'a'}, map{1:'b'}), map{'duplicates':'reject'})");
        AssertError("FOJS0005", "map:merge((map{1:'a'}), map{'duplicates':'unknown'})");
        AssertError("XPTY0004", "map:merge((map{1:'a'}), map{'duplicates':12})");
        // Large merges are linear
        Assert.AreEqual("20000", EvalString("map:size(map:merge((1 to 20000) ! map:entry(., .)))"));
    }

    [TestMethod]

    public void TestFind()
    {
        Assert.AreEqual("[]", Adaptive("map:find((), 1)"));
        Assert.AreEqual("[\"x\",\"y\",(\"z1\",\"z2\")]", Adaptive("map:find([map{'k':'x', 'n':map{'k':'y'}}, [map{'k':('z1','z2')}]], 'k')"));
    }

    [TestMethod]

    public void TestSameKey()
    {
        Assert.AreEqual("1", EvalString("map:size(map:merge((map{1:'a'}, map{1.0:'b'}, map{1e0:'c'})))"));
        Assert.AreEqual("2", EvalString("map:size(map{'1':'a', 1:'b'})"));
    }
}
