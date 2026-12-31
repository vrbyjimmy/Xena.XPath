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

    /// <summary>
    /// A long input is matched by the backtracking engine: the engine of .NET without backtracking found no match of
    /// <c>\P{IsBasicLatin}+</c> in all code points and split a run of one class of supplementary code points in two.
    /// </summary>
    [TestMethod]
    public void LongInputsKeepTheirMatches()
    {
        var all = new System.Text.StringBuilder();
        foreach (var (from, to) in new[] { (9, 10), (13, 13), (32, 0xD7FF), (0xE000, 0xFFFD), (0x10000, 0x10FFFF) })
        {
            for (var cp = from; cp <= to; cp++)
            {
                all.Append(char.ConvertFromUtf32(cp));
            }
        }

        var input = all.ToString();
        var matcher = Create("\\P{IsBasicLatin}+", input);
        Assert.IsTrue(matcher.Find());
        Assert.AreEqual(0x80 - 0x20 + 3, matcher.Start());
        Assert.AreEqual(input.Length, matcher.End());
        Assert.IsFalse(matcher.Find());

        var privateUse = new System.Text.StringBuilder();
        for (var cp = 0xF0000; cp <= 0xFFFFD; cp++)
        {
            privateUse.Append(char.ConvertFromUtf32(cp));
        }

        matcher = Create("\\p{Co}+", privateUse.ToString());
        Assert.IsTrue(matcher.Find());
        Assert.AreEqual(privateUse.Length, matcher.End());
        Assert.IsFalse(matcher.Find());
        Assert.IsTrue(XPathRegex.Compile("^\\p{Co}+$", null).Matches(new DynamicContext(new StaticContext()), privateUse.ToString()));
    }

    /// <summary>An expression too complex for the backtracking engine on a long input is matched without backtracking.</summary>
    [TestMethod]
    [DoNotParallelize]
    public void LongInputsFallBackWithoutBacktracking()
    {
        var saved = XPathRegex.MatchTimeout;
        try
        {
            XPathRegex.MatchTimeout = TimeSpan.FromMilliseconds(200);
            var input = new string('a', XPathRegex.LongInput + 40);
            var matcher = Create("(a|aa)*c", input);
            Assert.IsFalse(matcher.Find());
            Assert.IsFalse(XPathRegex.Compile("(a|aa)*c", null).Matches(new DynamicContext(new StaticContext()), input));

            // the backtracking engine is not tried again for the expression
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (var i = 0; i < 5; i++)
            {
                Assert.IsFalse(Create("(a|aa)*c", input).Find());
            }

            Assert.IsLessThan(500L, watch.ElapsedMilliseconds);
        }
        finally
        {
            XPathRegex.MatchTimeout = saved;
        }
    }
}
