// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for <c>fn:upper-case</c>,
/// <c>fn:lower-case</c> (F&amp;O 3.1 sections 5.4.7 and 5.4.8: the
/// full, language independent Unicode case mappings) and
/// <c>fn:normalize-unicode</c> (section 5.4.6) with the case mappings of
/// String under Locale.ROOT and Normalizer as the
/// reference. The JDK of the build uses the same Unicode version as the
/// engine's tables.
/// </summary>
[TestClass]
public sealed class FnCaseMappingPropertyTest
{
    private static readonly XdmQName VarA = new XdmQName("a");
    private static readonly XdmQName VarB = new XdmQName("b");

    private static readonly string[] SpecialChars = { "a",
        "Z",
        "\u00df",
        "\u0130",
        "\u0131",
        "\u01c5",
        "\u1e9e",
        "\ufb01",
        "\u0149",
        "\u1f80",
        "\u00e9",
        "e\u0301",
        "\u212b",
        "\uff21",
        "\ud801\udc00",
        "\ud801\udc28",
        "\ud83d\ude00",
        "\u0345",
        "\u2126",
        "\u00b5",
        "\u03c2",
        " " };

    private static bool IsXmlChar(int codePoint)
    {
        return codePoint == 0x9 ||
            codePoint == 0xa ||
            codePoint == 0xd ||
            (codePoint >= 0x20 && codePoint <= 0xd7ff) ||
            (codePoint >= 0xe000 && codePoint <= 0xfffd) ||
            (codePoint >= 0x10000 && codePoint <= 0x10ffff);
    }

    /// <summary>
    /// Strings of XML characters without U+03A3 (capital sigma): the JDK applies
    /// the context dependent Final_Sigma rule when lower-casing it, which is a
    /// point the specification leaves open. Also without U+037F and U+03F3
    /// (Greek capital and small letter yot), which <c>FnString</c> keeps
    /// unchanged because the expectations of the test suite predate this case
    /// pair.
    /// </summary>
    private static readonly Generator<string> Strings = Generators.OneOf(Generators.Lists(Generators.Of(SpecialChars), 0, 8)
                                                                                                                                                                  .Map(x => string.Join("", x)), Generators.UnicodeStrings(0, 12))
                                                                                                                              .Filter(s => Arith.GetCodePoints(s)
                                                                                                                                                            .All(c => IsXmlChar(c) && c != 0x3a3 && c != 0x37f && c != 0x3f3));

    private Dictionary<string, CompiledXPath> cache = new();
    private readonly StaticContext staticCtx = new StaticContext();

    public FnCaseMappingPropertyTest()
    {
        this.staticCtx.DeclareVariable(VarA);
        this.staticCtx.DeclareVariable(VarB);
    }

    private string EvalString(string expr, string a, string b)
    {
        var xPath = this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
        var ctx = xPath.CreateDynamicContext()
                                                                            .WithVariable(VarA, XdmSequence.Of(XdmAtomic.String(a)))
                                                                            .WithVariable(VarB, XdmSequence.Of(XdmAtomic.String(b)));
        var result = xPath.Evaluate(ctx);
        Assert.AreEqual(1, result.Count, expr);
        return ((XdmAtomic)result[0]).StringValue;
    }

    private static string Codepoints(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in Arith.GetCodePoints(s))
            sb.Append(c.ToString("x", CultureInfo.InvariantCulture)).Append(' ');
        return sb.ToString();
    }

    /// <summary>
    /// <c>fn:upper-case</c> and <c>fn:lower-case</c> apply the full
    /// Unicode case mappings without language specific rules, as
    /// String.toUpperCase(Locale) with Locale.ROOT does.
    /// </summary>
    [TestMethod]
    public void TestCaseMapping()
    {
        new PropertyChecker().SetTries(3000).ForAll(Strings, s => {
            var msg = Codepoints(s);
            Assert.AreEqual(Codepoints(JavaCase.ToUpperRoot(s)), Codepoints(EvalString("upper-case($a)", s, "")), msg);
            Assert.AreEqual(Codepoints(JavaCase.ToLowerRoot(s)), Codepoints(EvalString("lower-case($a)", s, "")), msg);
        });
    }

    /// <summary>
    /// <c>fn:normalize-unicode</c> gives the four normalisation forms as
    /// Normalizer does; the form name is matched case-insensitively
    /// after removing leading and trailing spaces, and the empty form returns
    /// the input unchanged (F&amp;O 3.1 section 5.4.6).
    /// </summary>
    [TestMethod]
    public void TestNormalizeUnicode()
    {
        new PropertyChecker().SetTries(2000).ForAll(Strings, Generators.Of("NFC", "NFD", "NFKC", "NFKD"), Generators.Booleans(), (s, form, decorate) => {
            var msg = Codepoints(s) + form;
            var formName = decorate ? " " + form.ToLowerInvariant() + " " : form;
            Assert.AreEqual(Codepoints(s.Normalize(form switch { "NFC" => NormalizationForm.FormC, "NFD" => NormalizationForm.FormD, "NFKC" => NormalizationForm.FormKC, _ => NormalizationForm.FormKD })), Codepoints(EvalString("normalize-unicode($a, $b)", s, formName)), msg);
            Assert.AreEqual(Codepoints(s), Codepoints(EvalString("normalize-unicode($a, $b)", s, "")), msg);
        });
    }
}
