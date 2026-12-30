// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Pattern;
using Xena.XPath.Xdm;
using Xena.XPath.Tests.Pattern;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// The patterns of a mode with typed="lax" or typed="strict" (XSLT 3.0 section 6.7.2): an element
/// name declared in the schema matches like schema-element(N), its substitution group included; a
/// strict mode refuses an undeclared name (XTSE3105).
/// </summary>
[TestClass]
public sealed class TypedModePatternTest
{
    private static XsltPattern Typed(string source, bool strict)
    {
        var schema = new TestSchemaSet();
        return XsltPatternParser.RewriteForTypedMode(XsltPatternParser.Parse(source, SchemaAwareTypingTest.Context(schema)), schema, strict);
    }

    /// <summary>The local names of the children of /r the pattern matches, the nth of a name by its number.</summary>
    private static string Matched(XsltPattern pattern)
    {
        var doc = SchemaTypedNodesTest.Document();
        var ctx = new DynamicContext(SchemaAwareTypingTest.Context());
        var root = doc.GetChildAtIndex(0);
        var matched = new List<string>();
        for (var i = 0; i < root.ChildCount; ++i)
            if (pattern.Matches(root.GetChildAtIndex(i), ctx))
                matched.Add(root.GetChildAtIndex(i).Name!.LocalName + (root.GetChildAtIndex(i).IsNilled ? "(nil)" : ""));
        return string.Join(" ", matched);
    }

    [TestMethod]
    public void ADeclaredNameMatchesItsSubstitutionGroup()
    {
        var context = SchemaAwareTypingTest.Context();
        Assert.AreEqual("item item(nil)", Matched(XsltPatternParser.Parse("my:item", context)));
        Assert.AreEqual("item part item(nil)", Matched(Typed("my:item", false)));
        Assert.AreEqual("item part item(nil)", Matched(Typed("my:item", true)));
        Assert.AreEqual("item part item(nil)", Matched(Typed("//my:item", false)));
        // Only the first step is typed
        Assert.AreEqual("item item(nil)", Matched(Typed("r/my:item", false)));
        Assert.AreEqual("item part item(nil) list", Matched(Typed("my:item | my:list", false)));
        Assert.AreEqual("part", Matched(Typed("my:item[. = 2]", false)));
    }

    [TestMethod]
    public void WhatIsNoDeclaredElementNameStaysAsItIs()
    {
        foreach (var source in new[] { "my:list", "*", "my:*", "@my:count", "text()", "/", "element(my:item)", "$v", "child::node()" })
        {
            var context = SchemaAwareTypingTest.Context();
            context.DeclareVariable(new XdmQName("v"));
            var schema = new TestSchemaSet();
            var pattern = XsltPatternParser.Parse(source, context);
            Assert.AreSame(pattern, XsltPatternParser.RewriteForTypedMode(pattern, schema, false), source);
        }
        XsltPattern host = new XsltPatternDefaultsTest.HostPattern();
        Assert.AreSame(host, XsltPatternParser.RewriteForTypedMode(host, new TestSchemaSet(), true));
    }

    [TestMethod]
    public void AStrictModeRefusesAnUndeclaredName()
    {
        var ex = Assert.ThrowsExactly<XPathException>(() => Typed("my:list", true));
        Assert.AreEqual("XTSE3105", ex.Code);
        Assert.AreEqual("XTSE3105", Assert.ThrowsExactly<XPathException>(() => Typed("my:item | my:list", true)).Code);
    }
}
