// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath.Regex;
namespace Xena.XPath.Tests.Regex;

/// <summary>Test class for class UnicodeCategories.</summary>
[TestClass]
public sealed class UnicodeCategoriesTest
{
    private static bool MatchesImpl(string regex, int c)
    {
        return XPathRegex.Compile(regex, null).Pattern.IsMatch(char.ConvertFromUtf32(c));
    }

    [TestMethod]
    public void TestCategory()
    {
        Assert.AreEqual("Cc", UnicodeCategories.GetCategory(0));
        Assert.AreEqual("Lu", UnicodeCategories.GetCategory('A'));
        Assert.AreEqual("Ll", UnicodeCategories.GetCategory('a'));
        Assert.AreEqual("Cn", UnicodeCategories.GetCategory(0x378));
        Assert.AreEqual("Co", UnicodeCategories.GetCategory(0x10FFFD));
        Assert.AreEqual("Cn", UnicodeCategories.GetCategory(0x10FFFF));
        // Unassigned in Unicode 15.0, assigned in 16.0 (Garay, Latin letters)
        Assert.AreEqual("Cn", UnicodeCategories.GetCategory(0x10D50));
        Assert.AreEqual("Cn", UnicodeCategories.GetCategory(0xA7CB));
        Assert.IsTrue(UnicodeCategories.IsCategory("Lu"));
        Assert.IsTrue(UnicodeCategories.IsCategory("C"));
        Assert.IsFalse(UnicodeCategories.IsCategory("LC"));
    }

    /// <summary>
    /// Every escape matches exactly the Unicode 15.0 characters of its category, whatever the Unicode
    /// version of the running JDK.
    /// </summary>
    [TestMethod]
    public void TestEscapesMatchUnicode15()
    {
        foreach (var name in new string[] { "L", "Lu", "Ll", "Lo", "M", "Mn", "N", "Nd", "P", "S", "So", "Z", "C", "Cn" })
        {
            var pos = XPathRegex.Compile("\\p{" + name + "}", null).Pattern;
            var neg = XPathRegex.Compile("[\\P{" + name + "}]", null).Pattern;
            for (var c = 0; c <= 0x10FFFF; ++c)
            {
                if (c >= '\uD800' && c <= '\uDFFF')
                    continue;

                var category = UnicodeCategories.GetCategory(c);
                var expected = name.Length == 1 ? category[0] == name[0]
                    : category.Equals(name);
                var @char = new string(char.ConvertFromUtf32(c));
                Assert.IsTrue(expected == pos.IsMatch(@char), name + " " + c.ToString("x", CultureInfo.InvariantCulture));
                Assert.IsFalse(expected == neg.IsMatch(@char), name + " " + c.ToString("x", CultureInfo.InvariantCulture));
            }
        }
    }

    [TestMethod]
    public void TestMultiCharEscapes()
    {
        Assert.IsTrue(MatchesImpl("\\d", '7'));
        Assert.IsFalse(MatchesImpl("\\d", 'a'));
        Assert.IsTrue(MatchesImpl("\\w", 'a'));
        // \w excludes the unassigned code points (XSD's C includes Cn)
        Assert.IsFalse(MatchesImpl("\\w", 0x378));
        Assert.IsFalse(MatchesImpl("\\w", 0x10D50));
        Assert.IsTrue(MatchesImpl("\\W", 0x10D50));
    }

    [TestMethod]
    public void TestCaseInsensitiveUnicode15Only()
    {
        // Garay capital and small letter A are a case pair since Unicode 16.0
        var pattern = XPathRegex.Compile(new string(char.ConvertFromUtf32(0x10D50)), "i").Pattern;
        Assert.IsFalse(pattern.IsMatch(char.ConvertFromUtf32(0x10D70)));
        Assert.IsTrue(XPathRegex.Compile("a", "i").Pattern.IsMatch("A"));
    }

    [TestMethod]
    public void TestContainsDifference()
    {
        var differences = 0;
        for (var c = 0; c <= 0x10FFFF; ++c)
        {
            // A lone surrogate is a string of one char, as the Java test's String of a code point
            var @char = c is >= 0xD800 and <= 0xDFFF ? ((char)c).ToString() : char.ConvertFromUtf32(c);
            if (UnicodeCategories.ContainsDifference(@char))
            {
                differences++;
                Assert.IsTrue(UnicodeCategories.ContainsDifference("ab" + @char + "c"), c.ToString("x", CultureInfo.InvariantCulture));
            }
            else
            {
                // Without a difference the category of .NET is the Unicode 15.0 category (the built-in
                // classes of .NET regular expressions see UTF-16 units, so the category is compared)
                var category = UnicodeCategories.GetCategory(c);
                Assert.AreEqual(category, UnicodeCategories.GetRuntimeCategory(c), c.ToString("x", CultureInfo.InvariantCulture));
            }
        }
        Assert.AreEqual(UnicodeCategories.DifferenceCount, differences);
        Assert.IsFalse(UnicodeCategories.ContainsDifference(""));
        Assert.IsFalse(UnicodeCategories.ContainsDifference("abc 123"));
    }
}
