// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FormatWords.</summary>
[TestClass]
public sealed class FormatWordsTest
{
    private static void Check(string? lang, long n, bool ordinal, string variant, string expected)
    {
        Assert.AreEqual(expected, FormatWords.Spell(n, "w", ordinal, lang, variant), lang + " " + n + " " + ordinal + " " + variant);
    }

    [TestMethod]
    public void TestNativeLanguages()
    {
        Check("de", 0L, false, "", "null");
        Check("de", 1L, false, "", "eins");
        Check("de", 21L, false, "", "einundzwanzig");
        Check("de", 100L, false, "", "einhundert");
        Check("de", 101L, false, "", "einhunderteins");
        Check("de", 1234L, false, "", "eintausendzweihundertvierunddreißig");
        Check("de", 1_000_000L, false, "", "eine Million");
        Check("de", 2_000_000L, false, "", "zwei Millionen");
        Check("de", 1_234_567L, false, "", "eine Million zweihundertvierunddreißigtausendfünfhundertsiebenundsechzig");
        Check("de", 1L, true, "", "erste");
        Check("de", 1L, true, "-er", "erster");
        Check("de", 3L, true, "", "dritte");
        Check("de", 7L, true, "", "siebte");
        Check("de", 8L, true, "", "achte");
        Check("de", 19L, true, "", "neunzehnte");
        Check("de", 20L, true, "%spellout-ordinal", "zwanzigste");
        Check("de", 21L, true, "", "einundzwanzigste");
        Check("de", 101L, true, "", "einhunderterste");
        Check("de", 1000L, true, "", "eintausendste");
        Check("fr", 0L, false, "", "zéro");
        Check("fr", 21L, false, "", "vingt et un");
        Check("fr", 71L, false, "", "soixante et onze");
        Check("fr", 80L, false, "", "quatre-vingts");
        Check("fr", 81L, false, "", "quatre-vingt-un");
        Check("fr", 97L, false, "", "quatre-vingt-dix-sept");
        Check("fr", 200L, false, "", "deux cents");
        Check("fr", 201L, false, "", "deux cent un");
        Check("fr", 1000L, false, "", "mille");
        Check("fr", 80000L, false, "", "quatre-vingt mille");
        Check("fr", 200000L, false, "", "deux cent mille");
        Check("fr", 2_000_000L, false, "", "deux millions");
        Check("fr", 1L, true, "", "premier");
        Check("fr", 1L, true, "-e", "première");
        Check("fr", 2L, true, "", "deuxième");
        Check("fr", 4L, true, "", "quatrième");
        Check("fr", 5L, true, "", "cinquième");
        Check("fr", 9L, true, "", "neuvième");
        Check("fr", 21L, true, "", "vingt et unième");
        Check("fr", 80L, true, "", "quatre-vingtième");
        Check("fr", 1000L, true, "", "millième");
        Check("it", 0L, false, "", "zero");
        Check("it", 21L, false, "", "ventuno");
        Check("it", 23L, false, "", "ventitré");
        Check("it", 28L, false, "", "ventotto");
        Check("it", 180L, false, "", "centottanta");
        Check("it", 200L, false, "", "duecento");
        Check("it", 1000L, false, "", "mille");
        Check("it", 2000L, false, "", "duemila");
        Check("it", 23000L, false, "", "ventitremila");
        Check("it", 2300L, false, "", "duemilatrecento");
        Check("it", 1_000_000L, false, "", "un milione");
        Check("it", 2_000_000L, false, "", "due milioni");
        Check("it", 5L, true, "-o", "quinto");
        Check("it", 5L, true, "-a", "quinta");
        Check("it", 5L, true, "%spellout-ordinal-feminine", "quinta");
        Check("it", 10L, true, "", "decimo");
        Check("it", 11L, true, "", "undicesimo");
        Check("it", 20L, true, "", "ventesimo");
        Check("it", 21L, true, "", "ventunesimo");
        Check("it", 23L, true, "", "ventitreesimo");
        Check("it", 26L, true, "", "ventiseiesimo");
        Check("it", 100L, true, "", "centesimo");
        Check("it", 1000L, true, "", "millesimo");
        Check("it", 2000L, true, "", "duemillesimo");
        Check("it", 1_000_000L, true, "", "un milionesimo");
    }

    [TestMethod]
    public void TestEnglish()
    {
        Check("en", 0, false, "", "zero");
        Check("en", 21, false, "", "twenty-one");
        Check("en", 101, false, "", "one hundred and one");
        Check("en", 1990, false, "", "one thousand nine hundred and ninety");
        Check("en", 2200, false, "", "two thousand two hundred");
        Check("en", 1_000_000, false, "", "one million");
        Check("en", 1_000_000_000_000L, false, "", "one trillion");
        Check("en", 1990, true, "", "one thousand nine hundred and ninetieth");
        Check("en", 2001, true, "", "two thousand and first");
        Check("en", 12, true, "", "twelfth");
        Check("en", 40, true, "", "fortieth");
        Check("en", 43, true, "", "forty-third");
        Check("en", 100, true, "", "one hundredth");
        Check(null, 7, false, "", "seven");
        // Beyond the native range everything is English
        Check("de", 1_000_000_000_000L, false, "", "one trillion");
        Assert.AreEqual("-five", FormatWords.Spell(-5, "w", false, null, ""));
        Assert.AreEqual("FIVE", FormatWords.Spell(5, "W", false, null, ""));
        Assert.AreEqual("Twenty-One", FormatWords.Spell(21, "Ww", false, null, ""));
        Assert.AreEqual("DREISSIG", FormatWords.Spell(30, "W", false, "de", ""));
        Assert.AreEqual("Vingt Et Un", FormatWords.Spell(21, "Ww", false, "fr-CA", ""));
    }

    [TestMethod]
    public void TestHelpers()
    {
        Assert.AreEqual("de", FormatWords.GetNativeLanguage("DE-at"));
        Assert.AreEqual("fr", FormatWords.GetNativeLanguage("fr_CA"));
        Assert.IsNull(FormatWords.GetNativeLanguage("en"));
        Assert.IsNull(FormatWords.GetNativeLanguage(null));
        Assert.AreEqual("st", FormatWords.GetOrdinalSuffix(1));
        Assert.AreEqual("nd", FormatWords.GetOrdinalSuffix(22));
        Assert.AreEqual("rd", FormatWords.GetOrdinalSuffix(103));
        Assert.AreEqual("th", FormatWords.GetOrdinalSuffix(111));
        Assert.AreEqual("th", FormatWords.GetOrdinalSuffix(-12));
        Assert.AreEqual("Hello-World Foo", FormatWords.TitleCase("hELLO-wORLD foo"));
    }

    /// <summary>The title case as it was built without the unchanged-string shortcut.</summary>
    private static string TitleCaseBuilt(string s)
    {
        var sb = new StringBuilder();
        var upNext = true;
        foreach (var c in Arith.GetCodePoints(s))
        {
            if (c == ' ' || c == '-')
            {
                upNext = true;
                sb.AppendCodePoint(c);
            }
            else
                if (upNext)
                {
                    sb.AppendCodePoint(JavaCharacter.ToUpperCase(c));
                    upNext = false;
                }
                else
                    sb.AppendCodePoint(JavaCharacter.ToLowerCase(c));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Title case returns a name that is in title case already as it is, and builds every other one
    /// as before.
    /// </summary>
    [TestMethod]
    public void TestTitleCaseMatchesBuilt()
    {
        foreach (var s in new string[] { "", "April", "april", "APRIL", "Ap-ril", "ap ril", "Ap Ril", "a-B c", "-a", " ", "\u00e9", "\u00c9", "\u00c9t\u00e9", "\u00e9t\u00e9", "stra\u00dfe", "Stra\u00dfe", "D\u00e9cembre", "\u01c5", "\u01c6", "123", "1st", "Wednesday", "\ud801\udc00\ud801\udc28", "\ud801\udc28", "\ud800", "A\udc00b" })
        {
            var built = TitleCaseBuilt(s);
            Assert.AreEqual(built, FormatWords.TitleCase(s), s);
            if (built.Equals(s))
                Assert.AreSame(s, FormatWords.TitleCase(s), s);
        }
    }
}
