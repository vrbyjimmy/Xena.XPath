// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Collation;

namespace Xena.XPath.Tests.Collation;

/// <summary>Test class for class CollationRegistry.</summary>
[TestClass]
public sealed class CollationRegistryTest
{
    private static readonly string Uca = CollationRegistry.UcaUri;

    private static void AssertFOCH0002(string uri)
    {
        try
        {
            CollationRegistry.GetCollationOrThrow(uri);
            Assert.Fail("Expected FOCH0002 for " + uri);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FOCH0002", ex.Code);
        }
        Assert.IsNull(CollationRegistry.GetCollation(uri));
    }

    private static int Cmp(string uri, string a, string b)
    {
        var coll = CollationRegistry.GetCollationOrThrow(uri);
        var ret = Math.Sign(coll.Compare(a, b));
        // Keys must agree with the comparison
        if (ret == 0)
            Assert.IsTrue(coll.GetCollationKey(a).Equals(coll.GetCollationKey(b)));
        else
            Assert.IsFalse(coll.GetCollationKey(a).Equals(coll.GetCollationKey(b)));
        var keyCmp = Math.Sign(Arith.CompareUnsigned(coll.GetCollationKeyBytes(a), coll.GetCollationKeyBytes(b)));
        Assert.AreEqual(ret, keyCmp);
        return ret;
    }

    [TestMethod]
    public void TestBasics()
    {
        Assert.AreSame(CollationRegistry.Codepoint, CollationRegistry.GetCollation(CollationRegistry.CodepointUri));
        Assert.IsNotNull(CollationRegistry.GetCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri));
        Assert.IsNotNull(CollationRegistry.GetCollation(Uca));
        AssertFOCH0002("http://example.org/collation");
        AssertFOCH0002(Uca + "?reorder=Grek;fallback=no");
        AssertFOCH0002(Uca + "?strength=superstrong;fallback=no");
        AssertFOCH0002(Uca + "?version=96.5;fallback=no");
        AssertFOCH0002(Uca + "?fallback=maybe");
        // fallback=yes ignores what cannot be honoured
        Assert.IsNotNull(CollationRegistry.GetCollation(Uca + "?reorder=Grek;strength=superstrong"));
    }

    [TestMethod]
    public void TestResolveUri()
    {
        Assert.AreEqual(CollationRegistry.CodepointUri, CollationRegistry.ResolveUri("collation/codepoint", "http://www.w3.org/2005/xpath-functions/"));
        Assert.AreEqual("http://a/b", CollationRegistry.ResolveUri("http://a/b", "http://c/"));
        Assert.AreEqual("rel", CollationRegistry.ResolveUri("rel", null));
    }

    [TestMethod]
    public void TestCodepoint()
    {
        var uri = CollationRegistry.CodepointUri;
        Assert.AreEqual(-1, Cmp(uri, "a", "b"));
        Assert.AreEqual(0, Cmp(uri, "a", "a"));
        // Code point order, not UTF-16 order
        Assert.AreEqual(1, Cmp(uri, "𐀀", "�"));
    }

    [TestMethod]
    public void TestHtmlAscii()
    {
        var uri = CollationRegistry.HtmlAsciiCaseInsensitiveUri;
        Assert.AreEqual(0, Cmp(uri, "ABC", "abc"));
        Assert.AreNotEqual(0, Cmp(uri, "Á", "á"));
        var coll = CollationRegistry.HtmlAsciiCaseInsensitive;
        Assert.IsTrue(coll.StartsWith("ABCdef", "abc"));
        Assert.IsTrue(coll.EndsWith("abcDEF", "def"));
    }

    [TestMethod]
    public void TestUca()
    {
        Assert.AreEqual(-1, Cmp(Uca, "a", "A"));
        Assert.AreEqual(-1, Cmp(Uca, "a", "b"));
        Assert.AreEqual(-1, Cmp(Uca, "A", "b"));
        Assert.AreEqual(0, Cmp(Uca + "?strength=primary", "a", "Á"));
        Assert.AreEqual(-1, Cmp(Uca + "?strength=secondary", "a", "á"));
        Assert.AreEqual(0, Cmp(Uca + "?strength=secondary", "a", "A"));
        // Non-ignorable (the default): spaces and punctuation count
        Assert.AreEqual(1, Cmp(Uca, "database", "data base"));
        Assert.AreEqual(1, Cmp(Uca + "?strength=primary", "abc123", "ABC 123"));
        // Shifted: they are ignored below the quaternary level
        Assert.AreEqual(0, Cmp(Uca + "?alternate=shifted", "data-base", "database"));
        Assert.AreEqual(-1, Cmp(Uca + "?alternate=shifted;strength=quaternary", "data-base", "database"));
        // caseFirst
        Assert.AreEqual(1, Cmp(Uca + "?caseFirst=upper", "a", "A"));
        // numeric
        Assert.AreEqual(-1, Cmp(Uca + "?numeric=yes", "a9", "a10"));
        Assert.AreEqual(1, Cmp(Uca, "a9", "a10"));
        // Swedish: a-diaeresis after z
        Assert.AreEqual(1, Cmp(Uca + "?lang=sv", "ä", "z"));
        Assert.AreEqual(-1, Cmp(Uca, "ä", "z"));
        // French accents: backwards only in Canada
        Assert.AreEqual(1, Cmp(Uca + "?lang=fr;strength=secondary", "pêche", "péché"));
        Assert.AreEqual(-1, Cmp(Uca + "?lang=fr-CA;strength=secondary", "pêche", "péché"));
    }

    [TestMethod]
    public void TestUcaSubstring()
    {
        var coll = CollationRegistry.GetCollationOrThrow(Uca + "?strength=primary");
        var match = coll.FindSubstring("Café au lait", "CAFE");
        Assert.IsNotNull(match);
        Assert.AreEqual(0, match[0]);
        Assert.AreEqual(4, match[1]);
        Assert.IsNull(coll.FindSubstring("abc", "d"));
        // A numeric collation does not split a number
        var num = CollationRegistry.GetCollationOrThrow(Uca + "?numeric=yes");
        Assert.IsNull(num.FindSubstring("Chapter-100", "Chapter-10"));
    }
}
