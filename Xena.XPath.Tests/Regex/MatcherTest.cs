// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Regex;

namespace Xena.XPath.Tests.Regex;

/// <summary>Test class for class Matcher.</summary>
[TestClass]
public sealed class MatcherTest
{
    private static Matcher Create(string pattern, string input) =>
        XPathRegex.Compile(pattern, null).Matcher(new DynamicContext(new StaticContext()), input);

    [TestMethod]
    public void FindFromAnIndexSkipsEarlierMatches()
    {
        var matcher = Create("a+", "aa-aaa-a");

        Assert.IsTrue(matcher.Find(1));
        Assert.AreEqual(1, matcher.Start());
        Assert.AreEqual(2, matcher.End());
        Assert.IsTrue(matcher.Find(2));
        Assert.AreEqual("aaa", matcher.Group());
        Assert.IsTrue(matcher.Find());
        Assert.AreEqual(7, matcher.Start());
        Assert.IsFalse(matcher.Find());
    }

    [TestMethod]
    public void FindFromAnIndexResetsTheMatcher()
    {
        var matcher = Create("a", "a-a");

        Assert.IsTrue(matcher.Find(2));
        Assert.IsTrue(matcher.Find(0));
        Assert.AreEqual(0, matcher.Start());
    }

    [TestMethod]
    public void FindFromTheEndFindsAnEmptyMatch()
    {
        var matcher = Create("x*", "ab");

        Assert.IsTrue(matcher.Find(2));
        Assert.AreEqual(2, matcher.Start());
        Assert.AreEqual(2, matcher.End());
    }

    [TestMethod]
    public void FindRefusesAnIndexOutsideTheInput()
    {
        var matcher = Create("a", "ab");

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => matcher.Find(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => matcher.Find(3));
    }
}
