// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>words_lang_spec_test.go</c>: German, French and
/// Italian spellout through fn:format-integer (F&amp;O 3.1 §4.6.1).
/// <c>TestWordsLangSpellNumber</c> is not ported: it tests go-xslt's
/// internal <c>SpellNumber</c> function, whose contract has no Java
/// counterpart.
/// </summary>
[TestClass]
public sealed class WordsLangSpecTest
{
    /// <summary>
    /// The w/W/Ww tokens and the "o" ordinal modifier with $lang. Expected words
    /// are the standard (CLDR) spellings.
    /// </summary>
    [TestMethod]
    public void TestWordsLangFormatInteger()
    {
        Run(// German
            Ok("format-integer(30, 'W', 'de')", "DREISSIG"), Ok("format-integer(21, 'Ww', 'de')", "Einundzwanzig"), Ok("format-integer(-21, 'w', 'de')", "-einundzwanzig"), Ok("format-integer(1100, 'w', 'de')", "eintausendeinhundert"), Ok("format-integer(3000000, 'w', 'de')", "drei Millionen"), Ok("format-integer(1000000000, 'w', 'de')", "eine Milliarde"), Ok("format-integer(2000000000, 'w', 'de')", "zwei Milliarden"), Ok("format-integer(1000000001, 'w', 'de')", "eine Milliarde eins"), Ok("format-integer(31, 'w;o', 'de-AT')", "einunddreißigste"), Ok("format-integer(2, 'w;o', 'de')", "zweite"),
                // French
                Ok("format-integer(30, 'w', 'fr')", "trente"), Ok("format-integer(32, 'w', 'fr')", "trente-deux"), Ok("format-integer(72, 'w', 'fr')", "soixante-douze"), Ok("format-integer(300, 'w', 'fr')", "trois cents"), Ok("format-integer(180, 'w', 'fr')", "cent quatre-vingts"), Ok("format-integer(2000, 'w', 'fr')", "deux mille"), Ok("format-integer(1000000, 'w', 'fr')", "un million"), Ok("format-integer(1000000000, 'w', 'fr')", "un milliard"), Ok("format-integer(2000000000, 'w', 'fr')", "deux milliards"), Ok("format-integer(21, 'W', 'fr-CA')", "VINGT ET UN"), Ok("format-integer(3, 'w;o', 'fr')", "troisième"), Ok("format-integer(11, 'w;o', 'fr')", "onzième"), Ok("format-integer(200, 'w;o', 'fr')", "deux centième"), Ok("format-integer(2000, 'w;o', 'fr')", "deux millième"), Ok("format-integer(1000000, 'w;o', 'fr')", "un millionième"),
                // Italian
                Ok("format-integer(21, 'W', 'it')", "VENTUNO"), Ok("format-integer(33, 'w', 'it')", "trentatré"), Ok("format-integer(2023, 'w', 'it')", "duemilaventitré"), Ok("format-integer(1000000000, 'w', 'it')", "un miliardo"), Ok("format-integer(3000000000, 'w', 'it')", "tre miliardi"), Ok("format-integer(1000, 'w;o', 'it')", "millesimo"), Ok("format-integer(2000, 'w;o', 'it')", "duemillesimo"), Ok("format-integer(33, 'w;o', 'it')", "trentatreesimo"), Ok("format-integer(3, 'w;o', 'it')", "terzo"));
    }
}
