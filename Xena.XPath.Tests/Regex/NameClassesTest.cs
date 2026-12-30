// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath.Xdm;
using Xena.XPath.Regex;

namespace Xena.XPath.Tests.Regex;

/// <summary>
/// The regular expression escapes <c>\i</c>, <c>\c</c>,
/// <c>\I</c>, <c>\C</c> and the cast to xs:NCName agree with
/// XmlNames, the one definition of an XML name (go-xslt
/// <c>name_tables_test.go</c>).
/// </summary>
[TestClass]
public sealed class NameClassesTest
{
    [TestMethod]
    public void TestEscapesMatchPredicates()
    {
        var i = XPathRegex.Compile("^\\i$", null).Pattern;
        var nameChar = XPathRegex.Compile("^\\c$", null).Pattern;
        var notI = XPathRegex.Compile("^\\I$", null).Pattern;
        var notC = XPathRegex.Compile("^\\C$", null).Pattern;
        for (var c = 0; c <= 0x10FFFF; ++c)
        {
            if (c >= 0xD800 && c <= 0xDFFF)
                continue;
            var s = char.ConvertFromUtf32(c);
            var start = XmlNames.IsNameStartChar(c);
            var @char = XmlNames.IsNameChar(c);
            if (i.IsMatch(s) != start ||
                nameChar.IsMatch(s) != @char ||
                notI.IsMatch(s) == start ||
                notC.IsMatch(s) == @char)
                Assert.Fail("Regex class differs from the predicate at U+" + c.ToString("x", CultureInfo.InvariantCulture));
        }
    }

    [TestMethod]
    public void TestNCNameCastMatchesPredicate()
    {
        foreach (var s in new string[] { "😀", "৪", "a😀", "𐀀x", "a", "1a", "a￾", "̀a", "à", "a:b", "", "-a", "a-", "×", "x·" })
            Assert.AreEqual((XmlNames.IsNCName(s)) ? "true" : "false", XPathTestEval.EvalString("'" + s + "' castable as xs:NCName"), s);
    }
}
