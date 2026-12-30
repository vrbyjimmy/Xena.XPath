// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Fn;

/// <summary>The values phoxtrot trims by Java's <c>String.trim</c> lose only the characters up to U+0020, not a no-break space.</summary>
[TestClass]
public sealed class JavaTrimTest
{
    [TestMethod]
    public void TrimControlKeepsOtherWhitespace()
    {
        Assert.AreEqual("a b", global::Xena.XPath.Numerics.JavaText.TrimControl(" \t\r\n\u0001a b\u0000 "));
        Assert.AreEqual("\u00A0a\u00A0", global::Xena.XPath.Numerics.JavaText.TrimControl("\u00A0a\u00A0"));
        Assert.AreEqual(string.Empty, global::Xena.XPath.Numerics.JavaText.TrimControl("  "));
    }

    [TestMethod]
    public void StripKeepsTheNoBreakSpaces()
    {
        Assert.AreEqual("a", global::Xena.XPath.Numerics.JavaText.Strip("\u2003\u2028\t\u001Fa\u3000 "));
        Assert.AreEqual("\u00A0a\u202F", global::Xena.XPath.Numerics.JavaText.Strip("\u00A0a\u202F"));
        Assert.AreEqual("\u0085a", global::Xena.XPath.Numerics.JavaText.Strip("\u0085a"), "NEL is no Java white space.");
    }

    [TestMethod]
    public void ANormalizationFormPaddedByANoBreakSpaceIsFOCH0003()
    {
        XPathTestEval.AssertError("FOCH0003", "normalize-unicode('a', '\u00A0NFC')");
        Assert.AreEqual("a", XPathTestEval.EvalString("normalize-unicode('a', ' NFC ')"));
    }

    [TestMethod]
    public void AnIdPaddedByANoBreakSpaceIsNotFound()
    {
        var doc = XdmParser.Parse("<!DOCTYPE r [<!ATTLIST e id ID #IMPLIED>]><r><e id='a'/><e id='\u00A0b'/></r>");
        var xpath = XPathCompiler.Compile("count(id('a')), count(id('b'))", new StaticContext());
        var ctx = xpath.CreateDynamicContext().WithFocus(doc, 1, 1);

        Assert.AreEqual("1 0", string.Join(" ", xpath.Evaluate(ctx).Select(x => ((global::Xena.XPath.Value.XdmAtomic)x).Lexical)));
    }
}
