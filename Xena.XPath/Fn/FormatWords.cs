// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath.Numerics;

namespace Xena.XPath.Fn;

/// <summary>
/// Integer spellout for the <c>w</c>, <c>W</c> and <c>Ww</c>
/// presentation tokens of format-integer, format-date and xsl:number: English,
/// plus native German, French and Italian (CLDR spellout-cardinal /
/// spellout-ordinal rules). German writes numbers below a million as one word
/// and larger groups with spaces; French hyphenates 17-99 and uses "et" before 1
/// in 21..61 and 71; Italian joins everything up to the millions into one word
/// with the usual elisions.
/// </summary>
public sealed class FormatWords
{
    /// <summary>Numbers at or beyond this are spelled in English.</summary>
    public const long LangMax = 1_000_000_000_000L;

    private static readonly string[] EnOnes = { "zero",
        "one",
        "two",
        "three",
        "four",
        "five",
        "six",
        "seven",
        "eight",
        "nine",
        "ten",
        "eleven",
        "twelve",
        "thirteen",
        "fourteen",
        "fifteen",
        "sixteen",
        "seventeen",
        "eighteen",
        "nineteen" };
    private static readonly string[] EnTens = { "",
        "",
        "twenty",
        "thirty",
        "forty",
        "fifty",
        "sixty",
        "seventy",
        "eighty",
        "ninety" };
    private static readonly string[] EnOrdOnes = { "zeroth",
        "first",
        "second",
        "third",
        "fourth",
        "fifth",
        "sixth",
        "seventh",
        "eighth",
        "ninth",
        "tenth",
        "eleventh",
        "twelfth",
        "thirteenth",
        "fourteenth",
        "fifteenth",
        "sixteenth",
        "seventeenth",
        "eighteenth",
        "nineteenth" };
    private static readonly string[] EnOrdTens = { "",
        "",
        "twentieth",
        "thirtieth",
        "fortieth",
        "fiftieth",
        "sixtieth",
        "seventieth",
        "eightieth",
        "ninetieth" };
    private static readonly long[] EnScales = { 1_000_000_000_000_000_000L, 1_000_000_000_000_000L, 1_000_000_000_000L, 1_000_000_000L, 1_000_000L, 1000L };
    private static readonly string[] EnScaleNames = { "quintillion",
        "quadrillion",
        "trillion",
        "billion",
        "million",
        "thousand" };

    private static readonly string[] DeOnes = { "null",
        "eins",
        "zwei",
        "drei",
        "vier",
        "fünf",
        "sechs",
        "sieben",
        "acht",
        "neun",
        "zehn",
        "elf",
        "zwölf",
        "dreizehn",
        "vierzehn",
        "fünfzehn",
        "sechzehn",
        "siebzehn",
        "achtzehn",
        "neunzehn" };
    private static readonly string[] DeTens = { "",
        "",
        "zwanzig",
        "dreißig",
        "vierzig",
        "fünfzig",
        "sechzig",
        "siebzig",
        "achtzig",
        "neunzig" };
    private static readonly string[] DeOrdSmall = { "nullt",
        "erst",
        "zweit",
        "dritt",
        "viert",
        "fünft",
        "sechst",
        "siebt",
        "acht",
        "neunt",
        "zehnt",
        "elft",
        "zwölft",
        "dreizehnt",
        "vierzehnt",
        "fünfzehnt",
        "sechzehnt",
        "siebzehnt",
        "achtzehnt",
        "neunzehnt" };

    private static readonly string[] FrOnes = { "zéro",
        "un",
        "deux",
        "trois",
        "quatre",
        "cinq",
        "six",
        "sept",
        "huit",
        "neuf",
        "dix",
        "onze",
        "douze",
        "treize",
        "quatorze",
        "quinze",
        "seize",
        "dix-sept",
        "dix-huit",
        "dix-neuf" };
    private static readonly string[] FrTens = { "", "", "vingt", "trente", "quarante", "cinquante", "soixante" };

    private static readonly string[] ItOnes = { "zero",
        "uno",
        "due",
        "tre",
        "quattro",
        "cinque",
        "sei",
        "sette",
        "otto",
        "nove",
        "dieci",
        "undici",
        "dodici",
        "tredici",
        "quattordici",
        "quindici",
        "sedici",
        "diciassette",
        "diciotto",
        "diciannove" };
    private static readonly string[] ItTens = { "",
        "",
        "venti",
        "trenta",
        "quaranta",
        "cinquanta",
        "sessanta",
        "settanta",
        "ottanta",
        "novanta" };
    private static readonly string[] ItOrdSmall = { "",
        "prim",
        "second",
        "terz",
        "quart",
        "quint",
        "sest",
        "settim",
        "ottav",
        "non",
        "decim" };

    private static readonly FormatWords Instance = new FormatWords();

    private FormatWords()
    { }

    /// <summary>
    /// Spell a number as an English cardinal in lower case: hyphenated tens and
    /// units below 100, "hundred" with "and" before the rest, and the short scale
    /// up to quintillion, where a remainder below 100 is joined with "and" (e.g.
    /// "one thousand and five", "one million two hundred and three").
    /// </summary>
    private static string EnCardinal(long n)
    {
        if (n < 20)
            return EnOnes[(int)n];
        if (n < 100)
        {
            var s = EnTens[(int)(n / 10)];
            return n % 10 != 0 ? s + "-" + EnOnes[(int)(n % 10)] : s;
        }
        if (n < 1000)
        {
            var s = EnOnes[(int)(n / 100)] + " hundred";
            return n % 100 != 0 ? s + " and " + EnCardinal(n % 100) : s;
        }
        for (var i = 0; i < EnScales.Length; ++i)
        {
            var scale = EnScales[i];
            if (n >= scale)
            {
                var s = EnCardinal(n / scale) + " " + EnScaleNames[i];
                var rem = n % scale;
                if (rem != 0)
                    s += (rem < 100 ? " and " : " ") + EnCardinal(rem);
                return s;
            }
        }
        return EnOnes[0];
    }

    /// <summary>
    /// Spell a number as an English ordinal in lower case: the cardinal of
    /// <c>EnCardinal</c> with only the last word made ordinal, e.g.
    /// "twenty-first", "one hundred and second", "one thousandth".
    /// </summary>
    private static string EnOrdinal(long n)
    {
        if (n < 20)
            return EnOrdOnes[(int)n];
        if (n < 100)
        {
            if (n % 10 == 0)
                return EnOrdTens[(int)(n / 10)];
            return EnTens[(int)(n / 10)] + "-" + EnOrdOnes[(int)(n % 10)];
        }
        for (var i = 0; i <= EnScales.Length; ++i)
        {
            var scale = i < EnScales.Length ? EnScales[i] : 100;
            var name = i < EnScales.Length ? EnScaleNames[i] : "hundred";
            if (n >= scale)
            {
                var head = EnCardinal(n / scale) + " " + name;
                var rem = n % scale;
                if (rem == 0)
                    return head + "th";
                return head + (rem < 100 ? " and " : " ") + EnOrdinal(rem);
            }
        }
        return EnOrdOnes[0];
    }


    private static string DeUnit(long n)
    {
        return n == 1 ? "ein" : DeOnes[(int)n];
    }


    private static string DeBelow100(long n, bool attach)
    {
        if (n < 20)
            return n == 1 && attach ? "ein" : DeOnes[(int)n];
        var t = n / 10;
        var o = n % 10;
        if (o == 0)
            return DeTens[(int)t];
        return DeUnit(o) + "und" + DeTens[(int)t];
    }


    private static string DeBelow1000(long n, bool attach)
    {
        var h = n / 100;
        var r = n % 100;
        var s = "";
        if (h > 0)
            s = DeUnit(h) + "hundert";
        if (r > 0)
            s += DeBelow100(r, attach);
        return s;
    }

    /// <summary>
    /// Spell a number below 10&lt;sup>12&lt;/sup> as a German cardinal: "null" for
    /// zero; billions ("Milliarde") and millions ("Million") are separate,
    /// capitalised words, the part below a million is one word
    /// ("eintausendzweihunderteins").
    /// </summary>
    private static string DeCardinal(long n)
    {
        if (n == 0)
            return "null";
        List<string> parts = new();
        var b = n / 1_000_000_000;
        if (b > 0)
            parts.Add(b == 1 ? "eine Milliarde" : DeBelow1000(b, true) + " Milliarden");
        var m = n % 1_000_000_000 / 1_000_000;
        if (m > 0)
            parts.Add(m == 1 ? "eine Million" : DeBelow1000(m, true) + " Millionen");
        var t = n % 1_000_000 / 1000;
        var r = n % 1000;
        var tail = "";
        if (t > 0)
            tail = t == 1 ? "eintausend" : DeBelow1000(t, true) + "tausend";
        if (r > 0)
            tail += DeBelow1000(r, false);
        if (tail.Length != 0)
            parts.Add(tail);
        return string.Join(" ", parts);
    }

    /// <summary>
    /// The German ordinal without its inflection ending: irregular forms below 20
    /// ("erst", "dritt"), "st" after higher cardinals, and the scale words
    /// "millionst" and "milliardst"; a remainder after a million or billion is
    /// made ordinal on its own.
    /// </summary>
    private static string DeOrdinalStem(long n)
    {
        long[] scales = { 1_000_000_000L, 1_000_000L };
        string[] words = { "milliardst", "millionst" };
        for (var i = 0; i < scales.Length; ++i)
        {
            var v = scales[i];
            if (n < v)
                continue;
            var rem = n % v;
            if (rem != 0)
                return DeCardinal(n - rem) + " " + DeOrdinalStem(rem);
            var q = n / v;
            if (q != 1)
                return DeBelow1000(q, true) + words[i];
            return words[i];
        }
        if (n < 20)
            return DeOrdSmall[(int)n];
        var r = n % 100;
        if (r >= 1 && r < 20)
            return DeCardinal(n - r) + DeOrdSmall[(int)r];
        return DeCardinal(n) + "st";
    }


    private static string? OrdinalEnding(string variant)
    {
        if (variant.StartsWith("-", StringComparison.Ordinal) && variant.Length > 1)
            return variant[1..];
        return null;
    }


    private static string DeOrdinal(long n, string variant)
    {
        var ending = OrdinalEnding(variant);
        return DeOrdinalStem(n) + (ending != null ? ending : "e");
    }


    private static string FrBelow100(long n, bool final)
    {
        if (n < 20)
            return FrOnes[(int)n];
        if (n < 70)
        {
            var t = n / 10;
            var o = n % 10;
            if (o == 0)
                return FrTens[(int)t];
            if (o == 1)
                return FrTens[(int)t] + " et un";
            return FrTens[(int)t] + "-" + FrOnes[(int)o];
        }
        if (n < 80)
        {
            if (n == 71)
                return "soixante et onze";
            return "soixante-" + FrOnes[(int)(n - 60)];
        }
        if (n == 80)
            return final ? "quatre-vingts" : "quatre-vingt";
        return "quatre-vingt-" + FrOnes[(int)(n - 80)];
    }


    private static string FrBelow1000(long n, bool final)
    {
        var h = n / 100;
        var r = n % 100;
        if (h == 0)
            return FrBelow100(r, final);
        var head = "cent";
        if (h > 1)
        {
            head = FrOnes[(int)h] + " cent";
            if (r == 0 && final)
                head += "s";
        }
        if (r == 0)
            return head;
        return head + " " + FrBelow100(r, final);
    }

    /// <summary>
    /// Spell a number below 10&lt;sup>12&lt;/sup> as a French cardinal: "zéro" for
    /// zero, the groups "milliard(s)", "million(s)" and "mille" (invariable,
    /// "mille" alone for 1000) separated by spaces.
    /// </summary>
    private static string FrCardinal(long n)
    {
        if (n == 0)
            return "zéro";
        List<string> parts = new();
        var b = n / 1_000_000_000;
        if (b > 0)
            parts.Add(FrBelow1000(b, true) + " milliard" + (b > 1 ? "s" : ""));
        var m = n % 1_000_000_000 / 1_000_000;
        if (m > 0)
            parts.Add(FrBelow1000(m, true) + " million" + (m > 1 ? "s" : ""));
        var t = n % 1_000_000 / 1000;
        if (t > 0)
            parts.Add(t == 1 ? "mille" : FrBelow1000(t, false) + " mille");
        var r = n % 1000;
        if (r > 0)
            parts.Add(FrBelow1000(r, true));
        return string.Join(" ", parts);
    }

    /// <summary>
    /// Spell a French ordinal: "premier", or "première" if the variant asks for a
    /// feminine form (ending <c>-e</c>, <c>-re</c>,
    /// <c>-ère</c>, <c>-ere</c>, or a variant ending in "feminine");
    /// otherwise the cardinal with its last word turned into an ordinal with
    /// "ième" (dropping a plural "s" and a final "e", "cinq" to "cinqu", "neuf"
    /// to "neuv", "mille" to "mill").
    /// </summary>
    private static string FrOrdinal(long n, string variant)
    {
        if (n == 1)
        {
            var ending = OrdinalEnding(variant);
            if ((ending != null &&
                (ending.Equals("e") || ending.Equals("re") || ending.Equals("ère") || ending.Equals("ere"))) ||
                variant.EndsWith("feminine", StringComparison.Ordinal))
                return "première";
            return "premier";
        }
        var card = FrCardinal(n);
        var cut = Math.Max(card.LastIndexOf(' '), card.LastIndexOf('-')) + 1;
        var head = card[0..cut];
        var last = card[cut..];
        switch (last)
        {
            case "vingts":
            case "cents":
            case "millions":
            case "milliards":
                last = last[0..(last.Length - 1)];
                break;
            default:
                break;
        }
        if (last.Equals("mille"))
            last = "mill";
        else
            if (last.Equals("cinq"))
                last = "cinqu";
            else
                if (last.Equals("neuf"))
                    last = "neuv";
                else
                    if (last.EndsWith("e", StringComparison.Ordinal))
                        last = last[0..(last.Length - 1)];
        return head + last + "ième";
    }


    private static string ItBelow100(long n, bool final)
    {
        if (n < 20)
            return ItOnes[(int)n];
        var t = n / 10;
        var o = n % 10;
        var @base = ItTens[(int)t];
        if (o == 0)
            return @base;
        if (o == 1 || o == 8)
            @base = @base[0..(@base.Length - 1)];
        else
            if (o == 3 && final)
                return @base + "tré";
        return @base + ItOnes[(int)o];
    }


    private static string ItBelow1000(long n, bool final)
    {
        var h = n / 100;
        var r = n % 100;
        if (h == 0)
            return ItBelow100(r, final);
        var head = h > 1 ? ItOnes[(int)h] + "cento" : "cento";
        if (r == 0)
            return head;
        var rest = ItBelow100(r, final);
        if (rest.StartsWith("o", StringComparison.Ordinal))
            head = head[0..(head.Length - 1)];
        return head + rest;
    }

    /// <summary>
    /// Spell a number below 10&lt;sup>12&lt;/sup> as an Italian cardinal: "zero" for
    /// zero, "un miliardo"/"miliardi" and "un milione"/"milioni" as separate
    /// words, the part below a million as one word ("duemilatrecento").
    /// </summary>
    private static string ItCardinal(long n)
    {
        if (n == 0)
            return "zero";
        List<string> parts = new();
        var b = n / 1_000_000_000;
        if (b > 0)
            parts.Add(b == 1 ? "un miliardo" : ItBelow1000(b, true) + " miliardi");
        var m = n % 1_000_000_000 / 1_000_000;
        if (m > 0)
            parts.Add(m == 1 ? "un milione" : ItBelow1000(m, true) + " milioni");
        var t = n % 1_000_000 / 1000;
        var r = n % 1000;
        var tail = "";
        if (t > 0)
            tail = t == 1 ? "mille" : ItBelow1000(t, false) + "mila";
        if (r > 0)
            tail += ItBelow1000(r, true);
        if (tail.Length != 0)
            parts.Add(tail);
        return string.Join(" ", parts);
    }

    /// <summary>
    /// Spell an Italian ordinal: irregular forms for 1 to 10 ("primo", "decimo"),
    /// otherwise the cardinal with its last word turned into an ordinal with
    /// "esim" ("undicesimo", "ventitreesimo", "millesimo"), followed by the
    /// ending: from a <c>-</c> variant, "a" for a variant ending in
    /// "feminine", "o" otherwise. Zero gives the cardinal "zero".
    /// </summary>
    private static string ItOrdinal(long n, string variant)
    {
        var ending = OrdinalEnding(variant);
        if (ending == null)
            ending = variant.EndsWith("feminine", StringComparison.Ordinal) ? "a" : "o";
        if (n >= 1 && n <= 10)
            return ItOrdSmall[(int)n] + ending;
        var card = ItCardinal(n);
        if (n == 0)
            return card;
        var cut = card.LastIndexOf(' ') + 1;
        var head = card[0..cut];
        var last = card[cut..];
        if (last.EndsWith("mila", StringComparison.Ordinal))
            last = last[0..(last.Length - 4)] + "mill";
        else
            if (last.EndsWith("mille", StringComparison.Ordinal))
                last = last[0..(last.Length - 5)] + "mill";
            else
                if (last.EndsWith("milione", StringComparison.Ordinal) ||
                last.EndsWith("milioni", StringComparison.Ordinal) ||
                last.EndsWith("miliardo", StringComparison.Ordinal) ||
                last.EndsWith("miliardi", StringComparison.Ordinal))
                    last = last[0..(last.Length - 1)];
                else
                    if (last.EndsWith("tré", StringComparison.Ordinal))
                        last = last[0..(last.Length - 1)] + "e";
                    else
                        if (!last.EndsWith("tre", StringComparison.Ordinal) && !last.EndsWith("sei", StringComparison.Ordinal))
                            last = last[0..(last.Length - 1)];
        return head + last + "esim" + ending;
    }

    /// <summary>Get the base language of a language tag if its words are spelled natively.</summary>
    public static string? GetNativeLanguage(string? tag)
    {
        if (tag == null)
            return null;
        var @base = JavaText.Strip(tag).ToLowerInvariant();
        var dash = @base.IndexOf('-');
        if (dash >= 0)
            @base = @base[0..dash];
        var underscore = @base.IndexOf('_');
        if (underscore >= 0)
            @base = @base[0..underscore];
        switch (@base)
        {
            case "de":
            case "fr":
            case "it":
                return @base;
            default:
                return null;
        }
    }

    private static bool IsTitleCase(string s)
    {
        var len = s.Length;
        var upNext = true;
        var i = 0;
        while (i < len)
        {
            var c = s.CodePointAt(i);
            i += Arith.CharCount(c);
            if (c == ' ' || c == '-')
                upNext = true;
            else
            {
                if ((upNext ? JavaCharacter.ToUpperCase(c) : JavaCharacter.ToLowerCase(c)) != c)
                    return false;
                upNext = false;
            }
        }
        return true;
    }

    /// <summary>
    /// Title case: the first letter of every space- or hyphen-separated word upper
    /// case, the rest lower case.
    /// </summary>
    public static string TitleCase(string s)
    {
        // Optimisation: the month and day names of the tables are in title case already
        if (IsTitleCase(s))
            return s;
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

    /// <summary>Spell a number in words.</summary>
    public static string Spell(long n, string token, bool ordinal, string? language, string variant)
    {
        // Long.MIN_VALUE cannot be negated; spell its magnitude via the next value
        var abs = n == long.MinValue ? long.MaxValue : Math.Abs(n);
        var lang = abs < LangMax ? GetNativeLanguage(language) : null;
        string words;
        if (lang == null)
            words = ordinal ? EnOrdinal(abs) : EnCardinal(abs);
        else
            switch (lang)
            {
                case "de":
                    words = ordinal ? DeOrdinal(abs, variant) : DeCardinal(abs);
                    break;
                case "fr":
                    words = ordinal ? FrOrdinal(abs, variant) : FrCardinal(abs);
                    break;
                default:
                    words = ordinal ? ItOrdinal(abs, variant) : ItCardinal(abs);
                    break;
            }
        if (token.Equals("W"))
            words = JavaCase.ToUpperRoot(words);
        else
            if (token.Equals("Ww"))
                words = TitleCase(words);
        return n < 0 ? "-" + words : words;
    }

    /// <summary>Get the English ordinal suffix of a number.</summary>
    public static string GetOrdinalSuffix(long n)
    {
        var a = Math.Abs(n % 100);
        if (a >= 11 && a <= 13)
            return "th";
        switch ((int)(a % 10))
        {
            case 1:
                return "st";
            case 2:
                return "nd";
            case 3:
                return "rd";
            default:
                return "th";
        }
    }
}
