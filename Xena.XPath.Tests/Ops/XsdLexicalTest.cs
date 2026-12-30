// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ops;
namespace Xena.XPath.Tests.Ops;

/// <summary>Test class for class XsdLexical.</summary>
[TestClass]
public sealed class XsdLexicalTest
{
    [TestMethod]
    public void TestWhitespace()
    {
        var s = "abc";
        Assert.AreSame(s, XsdLexical.CollapseWhitespace(s));
        Assert.AreSame(s, XsdLexical.ReplaceWhitespace(s));
        Assert.AreSame(s, XsdLexical.TrimWhitespace(s));
        Assert.AreEqual("a b c", XsdLexical.CollapseWhitespace("  a \t\n b\r\r c  "));
        Assert.AreEqual("", XsdLexical.CollapseWhitespace(" \t\n "));
        Assert.AreEqual("a b", XsdLexical.CollapseWhitespace("a  b"));
        Assert.AreEqual(" a  b ", XsdLexical.ReplaceWhitespace("\ta \nb\r"));
        Assert.AreEqual("a \t b", XsdLexical.TrimWhitespace("\n a \t b \r"));
        // A no-break space is content, not whitespace
        Assert.AreEqual(" a ", XsdLexical.CollapseWhitespace("  a  "));
        // Form feed is no XML whitespace either
        Assert.AreEqual("\fa", XsdLexical.TrimWhitespace("\fa "));
    }

    [TestMethod]
    public void TestNumericLexical()
    {
        Assert.IsTrue(XsdLexical.IsIntegerLexical("0"));
        Assert.IsTrue(XsdLexical.IsIntegerLexical("+5"));
        Assert.IsTrue(XsdLexical.IsIntegerLexical("-0012"));
        Assert.IsFalse(XsdLexical.IsIntegerLexical(""));
        Assert.IsFalse(XsdLexical.IsIntegerLexical("+"));
        Assert.IsFalse(XsdLexical.IsIntegerLexical("1.0"));
        Assert.IsFalse(XsdLexical.IsIntegerLexical("1e2"));
        Assert.IsFalse(XsdLexical.IsIntegerLexical("1_000"));
        Assert.IsFalse(XsdLexical.IsIntegerLexical("١"));

        Assert.IsTrue(XsdLexical.IsDecimalLexical("1"));
        Assert.IsTrue(XsdLexical.IsDecimalLexical("1."));
        Assert.IsTrue(XsdLexical.IsDecimalLexical(".5"));
        Assert.IsTrue(XsdLexical.IsDecimalLexical("-1.5"));
        Assert.IsFalse(XsdLexical.IsDecimalLexical("."));
        Assert.IsFalse(XsdLexical.IsDecimalLexical("1e5"));
        Assert.IsFalse(XsdLexical.IsDecimalLexical("INF"));
        Assert.IsFalse(XsdLexical.IsDecimalLexical("1.2.3"));

        Assert.IsTrue(XsdLexical.IsDoubleLexical("1"));
        Assert.IsTrue(XsdLexical.IsDoubleLexical("-1.5E-3"));
        Assert.IsTrue(XsdLexical.IsDoubleLexical(".5e+7"));
        Assert.IsTrue(XsdLexical.IsDoubleLexical("5.E1"));
        Assert.IsTrue(XsdLexical.IsDoubleLexical("INF"));
        Assert.IsTrue(XsdLexical.IsDoubleLexical("+INF"));
        Assert.IsTrue(XsdLexical.IsDoubleLexical("-INF"));
        Assert.IsTrue(XsdLexical.IsDoubleLexical("NaN"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("-NaN"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("Infinity"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("inf"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("1e"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("e5"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("1d"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("0x10"));
        Assert.IsFalse(XsdLexical.IsDoubleLexical("1.5f"));
    }

    [TestMethod]
    public void TestNames()
    {
        Assert.IsTrue(XsdLexical.IsNCName("abc"));
        Assert.IsTrue(XsdLexical.IsNCName("_a-b.c1"));
        Assert.IsTrue(XsdLexical.IsNCName("été"));
        Assert.IsFalse(XsdLexical.IsNCName("a:b"));
        Assert.IsFalse(XsdLexical.IsNCName("1a"));
        Assert.IsFalse(XsdLexical.IsNCName("-a"));
        Assert.IsFalse(XsdLexical.IsNCName(""));
        Assert.IsFalse(XsdLexical.IsNCName(null));
        Assert.IsTrue(XsdLexical.IsName("a:b"));
        Assert.IsTrue(XsdLexical.IsName(":a"));
        Assert.IsFalse(XsdLexical.IsName("1a"));
        Assert.IsTrue(XsdLexical.IsNmtoken("123"));
        Assert.IsTrue(XsdLexical.IsNmtoken("a:b-1"));
        Assert.IsFalse(XsdLexical.IsNmtoken("a b"));
        Assert.IsFalse(XsdLexical.IsNmtoken(""));
        // Supplementary character in the name start range
        Assert.IsTrue(XsdLexical.IsNCName("𐀀x"));
        Assert.IsTrue(XsdLexical.IsQNameLexical("p:l"));
        Assert.IsTrue(XsdLexical.IsQNameLexical("l"));
        Assert.IsFalse(XsdLexical.IsQNameLexical("p:"));
        Assert.IsFalse(XsdLexical.IsQNameLexical(":l"));
        Assert.IsFalse(XsdLexical.IsQNameLexical("a:b:c"));
    }

    [TestMethod]
    public void TestLanguage()
    {
        Assert.IsTrue(XsdLexical.IsLanguage("en"));
        Assert.IsTrue(XsdLexical.IsLanguage("en-US"));
        Assert.IsTrue(XsdLexical.IsLanguage("zh-Hant-TW"));
        Assert.IsTrue(XsdLexical.IsLanguage("x-12345678"));
        Assert.IsTrue(XsdLexical.IsLanguage("abcdefgh"));
        Assert.IsFalse(XsdLexical.IsLanguage("abcdefghi"));
        Assert.IsFalse(XsdLexical.IsLanguage("1en"));
        Assert.IsFalse(XsdLexical.IsLanguage("en_US"));
        Assert.IsFalse(XsdLexical.IsLanguage("en-"));
        Assert.IsFalse(XsdLexical.IsLanguage("-en"));
        Assert.IsFalse(XsdLexical.IsLanguage(""));
        Assert.IsFalse(XsdLexical.IsLanguage("en-123456789"));
    }

    [TestMethod]
    public void TestAnyUri()
    {
        Assert.IsTrue(XsdLexical.IsAnyUriLexical("http://example.org/a%20b"));
        Assert.IsTrue(XsdLexical.IsAnyUriLexical(""));
        Assert.IsTrue(XsdLexical.IsAnyUriLexical("a b"));
        Assert.IsFalse(XsdLexical.IsAnyUriLexical("%zz"));
        Assert.IsFalse(XsdLexical.IsAnyUriLexical("%2"));
        Assert.IsFalse(XsdLexical.IsAnyUriLexical(":a"));
    }

    [TestMethod]
    public void TestHex()
    {
        CollectionAssert.AreEqual(new byte[] { 0x0f, (byte)0xa0 }, XsdLexical.DecodeHex("0fA0"));
        CollectionAssert.AreEqual(new byte[0], XsdLexical.DecodeHex(""));
        Assert.IsNull(XsdLexical.DecodeHex("0fa"));
        Assert.IsNull(XsdLexical.DecodeHex("zz"));
        Assert.AreEqual("0FA0", XsdLexical.EncodeHex(new byte[] { 0x0f, (byte)0xa0 }));
    }

    [TestMethod]
    public void TestBase64()
    {
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, XsdLexical.DecodeBase64("AQID"));
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, XsdLexical.DecodeBase64("AQI="));
        CollectionAssert.AreEqual(new byte[] { 1 }, XsdLexical.DecodeBase64("AQ=="));
        CollectionAssert.AreEqual(new byte[] { 1 }, XsdLexical.DecodeBase64("AQ= ="));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, XsdLexical.DecodeBase64("A Q I D"));
        CollectionAssert.AreEqual(new byte[0], XsdLexical.DecodeBase64(""));
        // unused bits must be zero
        Assert.IsNull(XsdLexical.DecodeBase64("AQJ="));
        Assert.IsNull(XsdLexical.DecodeBase64("AR=="));
        // wrong length / padding
        Assert.IsNull(XsdLexical.DecodeBase64("AQI"));
        Assert.IsNull(XsdLexical.DecodeBase64("AQID="));
        Assert.IsNull(XsdLexical.DecodeBase64("A=ID"));
        Assert.IsNull(XsdLexical.DecodeBase64("AQ=I"));
        Assert.IsNull(XsdLexical.DecodeBase64("AQ!D"));
        Assert.IsNull(XsdLexical.DecodeBase64("A  QID"));
    }
}
