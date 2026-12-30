// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Context;

namespace Xena.XPath.Tests.Context;

/// <summary>Test class for the default language of class DynamicContext.</summary>
[TestClass]
public sealed class DynamicContextTest
{
    private static string EvalExpr(string expr, string? defaultLanguage)
    {
        var @static = new StaticContext();
        var ctx = new DynamicContext(@static);
        if (defaultLanguage != null)
            ctx.SetDefaultLanguage(defaultLanguage);
        return ((XdmAtomic)XPathCompiler.Compile(expr, @static).Evaluate(ctx).First).Lexical;
    }

    [TestMethod]
    public void TestDefaultLanguage()
    {
        Assert.AreEqual("en", new DynamicContext(new StaticContext()).DefaultLanguage);
        Assert.AreEqual("en", EvalExpr("default-language()", null));
        Assert.AreEqual("fr-CA", EvalExpr("default-language()", "fr-CA"));
        Assert.AreEqual("true", EvalExpr("default-language() instance of xs:language", "fr-CA"));
    }

    [TestMethod]
    public void TestFormattingUsesDefaultLanguage()
    {
        Assert.AreEqual("three", EvalExpr("format-integer(3, 'w')", null));
        Assert.AreEqual("drei", EvalExpr("format-integer(3, 'w')", "de"));
        // An explicit language wins
        Assert.AreEqual("three", EvalExpr("format-integer(3, 'w', 'en')", "de"));
        Assert.AreEqual("drei", EvalExpr("format-integer(3, 'w', ())", "de"));
        Assert.AreEqual("Montag", EvalExpr("format-date(xs:date('2024-01-01'), '[FNn]')", "de"));
        Assert.AreEqual("Monday", EvalExpr("format-date(xs:date('2024-01-01'), '[FNn]')", null));
    }
}
