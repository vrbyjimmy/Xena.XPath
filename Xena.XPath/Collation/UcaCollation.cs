// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;

namespace Xena.XPath.Collation;

/// <summary>
/// The UCA collation family <c>http://www.w3.org/2013/collation/UCA</c>
/// (F&amp;O 3.1 section 5.3.4), built on the collation of .NET (ICU).
/// What the JDK collators cannot express is layered on top, as in go-xslt:
/// caseFirst=upper, caseLevel=yes and backwards=yes compare level by level
/// with collators of different strength; numeric=yes rewrites digit runs so
/// that they sort by value; alternate=shifted/blanked removes the variable
/// characters (maxVariable) below the quaternary level. A parameter that cannot
/// be honoured (reorder, an unknown keyword or value) is ignored with
/// fallback=yes and is FOCH0002 with fallback=no.
/// <para/>
/// Every comparison is the comparison of collation keys (int arrays), so
/// <c>Compare</c> and the keys always agree.
/// </summary>
sealed class UcaCollation : ICollation
{
    internal const string UcaUri = "http://www.w3.org/2013/collation/UCA";

    /// <summary>Offset of the JDK primary weights above the weights of variable characters</summary>
    private const int PrimaryOffset = 0xA00000;

    private static Dictionary<string, HashSet<string>> Values = new();
    static UcaCollation()
    {
        Values["fallback"] = ["yes", "no"];
        Values["strength"] = ["primary", "secondary", "tertiary", "quaternary", "identical", "1", "2", "3", "4", "5"];
        Values["maxVariable"] = ["space", "punct", "symbol", "currency"];
        Values["alternate"] = ["non-ignorable", "shifted", "shift-trimmed", "blanked"];
        Values["backwards"] = ["yes", "no"];
        Values["normalization"] = ["yes", "no"];
        Values["caseLevel"] = ["yes", "no"];
        Values["caseFirst"] = ["upper", "lower"];
        Values["numeric"] = ["yes", "no"];
    }

    private readonly string uri;
    private readonly Collator primary;
    private readonly Collator secondary;
    private readonly Collator tertiary;
    private readonly int level;
    private readonly bool upperFirst;
    private readonly bool caseLevel;
    private readonly bool backwards;
    private readonly bool numeric;
    // 0: no alternate handling, otherwise the highest variable group
    private readonly int maxVariable;
    private readonly bool quaternary;
    private readonly bool identical;

    /// <summary>
    /// Create the collation from the parameters <c>Create</c> parsed.
    /// The quaternary level is only built for alternate=shifted (or
    /// shift-trimmed) with strength 4 or 5, the identical level for strength 5.
    /// For any French locale the JDK root collator is used, because the only
    /// French tailoring of the JDK is the backwards secondary ordering, which
    /// is controlled by <c>bBackwards</c> instead.
    /// </summary>
    private UcaCollation(string uri, CultureInfo locale, int level, bool upperFirst, bool caseLevel, bool backwards, bool numeric, int maxVariable, bool blanked)
    {
        this.uri = uri;
        this.level = level;
        this.upperFirst = upperFirst;
        this.caseLevel = caseLevel;
        this.backwards = backwards;
        this.numeric = numeric;
        this.maxVariable = maxVariable;
        this.quaternary = maxVariable > 0 && level >= 4 && !blanked;
        this.identical = level >= 5;
        // The only French tailoring of the JDK is the backwards secondary
        // ordering, which CLDR applies to Canadian French only; ICU applies it
        // to fr-CA itself, so French uses the root collator and backwards
        var collatorLocale = locale.TwoLetterISOLanguageName == "fr" ? CultureInfo.InvariantCulture : locale;
        this.primary = Collator.GetInstance(collatorLocale, Collator.Primary);
        this.secondary = Collator.GetInstance(collatorLocale, Collator.Secondary);
        this.tertiary = Collator.GetInstance(collatorLocale, Collator.Tertiary);
    }

    private static int GetVariableGroup(int c)
    {
        switch (JavaCharacter.GetType(c))
        {
            case UnicodeCategory.SpaceSeparator:
            case UnicodeCategory.LineSeparator:
            case UnicodeCategory.ParagraphSeparator:
                return 1;
            case UnicodeCategory.ConnectorPunctuation:
            case UnicodeCategory.DashPunctuation:
            case UnicodeCategory.OpenPunctuation:
            case UnicodeCategory.ClosePunctuation:
            case UnicodeCategory.InitialQuotePunctuation:
            case UnicodeCategory.FinalQuotePunctuation:
            case UnicodeCategory.OtherPunctuation:
                return 2;
            case UnicodeCategory.CurrencySymbol:
                return 4;
            case UnicodeCategory.MathSymbol:
            case UnicodeCategory.ModifierSymbol:
            case UnicodeCategory.OtherSymbol:
                return 3;
            default:
                return JavaCharacter.IsWhitespace(c) ? 1 : 0;
        }
    }

    private bool IsVariable(int c)
    {
        var group = GetVariableGroup(c);
        return group > 0 && group <= this.maxVariable;
    }

    /// <summary>
    /// The length prefix of a digit run for <c>NumericTransform</c>:
    /// a length up to 8 is its single decimal digit; a longer length is
    /// <c>9</c>, then (recursively) the prefix of the number of its
    /// digits, then the length itself, so longer runs always sort after shorter
    /// ones (9 gives <c>919</c>, 10 gives <c>9210</c>).
    /// </summary>
    private static string LengthPrefix(int length)
    {
        if (length <= 8)
            return Convert.ToString(length, CultureInfo.InvariantCulture);
        var len = Convert.ToString(length, CultureInfo.InvariantCulture);
        return "9" + LengthPrefix(len.Length) + len;
    }

    /// <summary>
    /// Rewrite every run of decimal digits so that plain collation sorts it by
    /// numeric value: leading zeros are dropped and the run is prefixed by its
    /// length (lengths of 9 and more get a recursive length prefix after '9').
    /// </summary>
    private static string NumericTransform(string s)
    {
        var sb = new StringBuilder(s.Length + 8);
        var i = 0;
        while (i < s.Length)
        {
            var c = s.CodePointAt(i);
            if (!JavaCharacter.IsDigit(c))
            {
                sb.AppendCodePoint(c);
                i += Arith.CharCount(c);
                continue;
            }
            var digits = new StringBuilder();
            while (i < s.Length)
            {
                var d = s.CodePointAt(i);
                if (!JavaCharacter.IsDigit(d))
                    break;
                digits.Append((char)('0' + JavaCharacter.Digit(d, 10)));
                i += Arith.CharCount(d);
            }
            var start = 0;
            while (start < digits.Length - 1 && digits[start] == '0')
                start++;
            var digitsText = digits.ToString(start, digits.Length - start);
            sb.Append(LengthPrefix(digitsText.Length)).Append(digitsText);
        }
        return sb.ToString();
    }


    private string Strip(string s)
    {
        var sb = new StringBuilder(s.Length);
        Arith.IterateCodePoints(s, c =>
        {
            if (!this.IsVariable(c))
            {
                sb.AppendCodePoint(c);
            }
        });
        return sb.ToString();
    }


    private static string Reverse(string s)
    {
        var cp = Arith.GetCodePoints(s);
        var sb = new StringBuilder(s.Length);
        for (var i = cp.Length - 1; i >= 0; --i)
            sb.AppendCodePoint(cp[i]);
        return sb.ToString();
    }

    /// <summary>A growing int array.</summary>
    private sealed class IntList
    {
        private int[] data = new int[32];
        private int size;

        internal void Add(int n)
        {
            if (this.size == this.data.Length)
                this.data = Arith.CopyOf(data, this.size * 2);
            this.data[this.size++] = n;
        }

        internal int[] ToArray()
        {
            return Arith.CopyOf(data, this.size);
        }
    }

    /// <summary>Append a JDK collation key; every unit is shifted by one above 0.</summary>
    private static void AppendJavaKey(IntList list, Collator collator, string s)
    {
        var bytes = collator.GetKeyBytes(s);
        for (var i = 0; i + 1 < bytes.Length; i += 2)
            list.Add((((bytes[i] & 0xFF) << 8) | (bytes[i + 1] & 0xFF)) + 1);
    }

    /// <summary>Append the primary weights the JDK gives a run of characters.</summary>
    private void AppendJavaPrimary(IntList list, string s)
    {
        if (s.Length == 0)
            return;
        var bytes = this.primary.GetKeyBytes(s);
        for (var i = 0; i + 1 < bytes.Length; i += 2)
        {
            var unit = ((bytes[i] & 0xFF) << 8) | (bytes[i + 1] & 0xFF);
            if (unit == 0)
                break;
            list.Add(unit + PrimaryOffset);
        }
    }

    /// <summary>
    /// The primary level. The JDK collators treat spaces and punctuation as
    /// ignorable, whereas UCA gives them primary weights below the digits and
    /// letters (alternate=non-ignorable, the default). So white space,
    /// punctuation and symbols get their own low weights (by group, then code
    /// point) and the runs between them are weighted by the JDK collator. With
    /// alternate=shifted/blanked the variable characters are ignored here.
    /// </summary>
    private void AppendPrimary(IntList list, string s)
    {
        var segmentStart = 0;
        var i = 0;
        while (i < s.Length)
        {
            var c = s.CodePointAt(i);
            var group = GetVariableGroup(c);
            if (group > 0)
            {
                AppendJavaPrimary(list, s[segmentStart..i]);
                if (group > maxVariable)
                    list.Add((group << 21 | c) + 1);
                segmentStart = i + Arith.CharCount(c);
            }
            i += Arith.CharCount(c);
        }
        AppendJavaPrimary(list, s[segmentStart..]);
    }

    /// <summary>
    /// Build the collation key every comparison of this collation is based on.
    /// Units are 24-bit values and 0 is the level separator, so a string that
    /// is a prefix of another at some level sorts first. With numeric=yes the
    /// digit runs are rewritten first (<c>NumericTransform</c>). The
    /// levels, in order:
    /// <ul>
    /// <li>primary (String)), always;</li>
    /// <li>if strength &gt;= 2 or caseLevel=yes: the JDK secondary key (empty
    /// below strength 2; of the reversed string with backwards=yes), then the
    /// case level with one unit per upper- or lower-case letter (upper before
    /// lower with caseFirst=upper, the other way round otherwise), present with
    /// caseLevel=yes or with caseFirst=upper at strength &gt;= 3, then the JDK
    /// tertiary key at strength &gt;= 3; with alternate=shifted/blanked these
    /// levels see the string without variable characters;</li>
    /// <li>the quaternary level of alternate=shifted at strength &gt;= 4: one
    /// unit per code point, the group and code point for a variable character
    /// and <c>0xFFFFFF</c> for every other one;</li>
    /// <li>the identical level at strength 5: the code points of the original
    /// string, each plus one.</li>
    /// </ul>
    /// </summary>
    private int[] GetKey(string value)
    {
        var s1 = this.numeric ? NumericTransform(value) : value;
        var @base = this.maxVariable > 0 ? Strip(s1) : s1;
        var list = new IntList();
        AppendPrimary(list, s1);
        if (this.level >= 2 || this.caseLevel)
        {
            list.Add(0);
            if (this.level >= 2)
                AppendJavaKey(list, this.secondary, this.backwards ? Reverse(@base) : @base);
            list.Add(0);
            // Without caseLevel, case is a tertiary difference: caseFirst does not
            // count below tertiary strength
            if (this.caseLevel || (this.upperFirst && this.level >= 3))
                Arith.IterateCodePoints(@base, c =>
                {
                    if (JavaCharacter.IsUpperCase(c))
                        list.Add(this.upperFirst ? 1 : 2);
                    else
                        if (JavaCharacter.IsLowerCase(c))
                            list.Add(this.upperFirst ? 2 : 1);
                });
            list.Add(0);
            if (this.level >= 3)
                AppendJavaKey(list, this.tertiary, @base);
        }
        if (this.quaternary)
        {
            // Quaternary level of alternate=shifted: a variable character weighs by
            // its group and code point, every other one the maximum
            list.Add(0);
            Arith.IterateCodePoints(s1, c => list.Add(IsVariable(c) ? (GetVariableGroup(c) << 21 | c) + 1 : 0xFFFFFF));
        }
        if (this.identical)
        {
            list.Add(0);
            Arith.IterateCodePoints(value, c => list.Add(c + 1));
        }
        return list.ToArray();
    }

    /// <summary>
    /// A UCA "version" parameter is plausible if its major number is one the
    /// Unicode Collation Algorithm has been published for.
    /// </summary>
    private static CultureInfo? FindCulture(string tag)
    {
        try
        {
            var ret = CultureInfo.GetCultureInfo(tag);

            // .NET makes a culture of any well-formed tag; one ICU does not know has no language name
            return ret.ThreeLetterISOLanguageName.Length == 0 || ret.EnglishName.StartsWith("Unknown", StringComparison.Ordinal) ? null : ret;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private static bool IsVersionPlausible(string version)
    {
        var dot = version.IndexOf('.');
        var major = dot < 0 ? version : version[0..dot];
        if (major.Length == 0 || major.Length > 2)
            return false;
        for (var i = 0; i < major.Length; ++i)
            if (major[i] < '0' || major[i] > '9')
                return false;
        var n = int.Parse(major, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        return n >= 1 && n <= 20;
    }

    private static XPathException Unsupported(string uri, string what)
    {
        return XPathException.Of("FOCH0002", "Unsupported collation '" + uri + "': " + what);
    }

    public string Uri => this.uri;

    public int Compare(string left, string right)
    {
        return this.GetKey(left).AsSpan().SequenceCompareTo(this.GetKey(right));
    }

    public object GetCollationKey(string value)
    {
        return new CollationSupport.IntKey(GetKey(value));
    }

    public byte[] GetCollationKeyBytes(string value)
    {
        return CollationSupport.ToBytes(GetKey(value));
    }

    public int[]? FindSubstring(string value, string search)
    {
        return CollationSupport.FindSubstring(this, value, search, this.numeric);
    }

    public bool StartsWith(string value, string prefix)
    {
        return CollationSupport.StartsWith(this, value, prefix, this.numeric);
    }

    public bool EndsWith(string value, string suffix)
    {
        return CollationSupport.EndsWith(this, value, suffix, this.numeric);
    }

    /// <summary>
    /// Create a UCA collation from its URI (F&amp;O 3.1 section 5.3.4). The query
    /// part is split at <c>;</c> into <c>keyword=value</c>
    /// parameters (a later duplicate keyword wins; a part without
    /// <c>=</c> has the empty value). The defaults are the root locale,
    /// strength tertiary, alternate=non-ignorable and fallback=yes.
    /// <c>lang</c> is read as a BCP 47 language tag; <c>version</c>
    /// is accepted but not applied; <c>reorder</c> and
    /// <c>normalization</c> are not applied (the JDK collators always
    /// decompose canonically). An unknown keyword or value, an unusable
    /// language, an implausible version and <c>reorder</c> are ignored
    /// with fallback=yes. Without an explicit <c>backwards</c> it is set
    /// for Canadian French. With alternate other than non-ignorable,
    /// maxVariable defaults to punct.
    /// </summary>
    internal static UcaCollation Create(string uri)
    {
        var queryCount = uri.IndexOf('?');
        var queryText = queryCount < 0 ? "" : uri[(queryCount + 1)..];
        Dictionary<string, string> @params = new();
        foreach (var part in queryText.Split(";"))
        {
            if (part.Length == 0)
                continue;
            var eq = part.IndexOf('=');
            if (eq < 0)
                @params[part] = "";
            else
                @params[part[0..eq]] = part[(eq + 1)..];
        }
        var fallbackFlag = true;
        var fallbackText = @params.GetValueOrDefault("fallback");
        if (fallbackText != null)
        {
            if (!"yes".Equals(fallbackText) && !"no".Equals(fallbackText))
                throw Unsupported(uri, "invalid fallback value '" + fallbackText + "'");
            fallbackFlag = "yes".Equals(fallbackText);
        }

        var locale = CultureInfo.InvariantCulture;
        var level = 3;
        var upperFirst = false;
        var caseLevel = false;
        var backwards = false;
        var backwardsSet = false;
        var numeric = false;
        var alternate = "non-ignorable";
        foreach (var entry in @params)
        {
            var key = entry.Key;
            var value = entry.Value;
            switch (key)
            {
                case "fallback":
                    break;
                case "lang":
                    {
                        var lang = value.Length == 0 ? null : FindCulture(value);
                        if (lang != null && lang.TwoLetterISOLanguageName.Length != 0)
                            locale = lang;
                        else
                            if (!fallbackFlag)
                                throw Unsupported(uri, "invalid language '" + value + "'");
                        break;
                    }
                case "version":
                    // Accepted, not applied; an impossible version is an error with
                    // fallback=no
                    if (!fallbackFlag && !IsVersionPlausible(value))
                        throw Unsupported(uri, "UCA version '" + value + "'");
                    break;
                case "reorder":
                    if (!fallbackFlag)
                        throw Unsupported(uri, "reorder is not supported");
                    break;
                default:
                    {
                        var allowed = Values.GetValueOrDefault(key);
                        if (allowed == null || !allowed.Contains(value))
                        {
                            if (!fallbackFlag)
                                throw Unsupported(uri, "parameter " + key + "=" + value);
                            break;
                        }
                        switch (key)
                        {
                            case "strength":
                                switch (value)
                                {
                                    case "primary":
                                    case "1":
                                        level = 1;
                                        break;
                                    case "secondary":
                                    case "2":
                                        level = 2;
                                        break;
                                    case "tertiary":
                                    case "3":
                                        level = 3;
                                        break;
                                    case "quaternary":
                                    case "4":
                                        level = 4;
                                        break;
                                    default:
                                        level = 5;
                                        break;
                                }
                                break;
                            case "caseLevel":
                                caseLevel = "yes".Equals(value);
                                break;
                            case "backwards":
                                backwards = "yes".Equals(value);
                                backwardsSet = true;
                                break;
                            case "alternate":
                                alternate = value;
                                break;
                            case "numeric":
                                numeric = "yes".Equals(value);
                                break;
                            case "caseFirst":
                                upperFirst = "upper".Equals(value);
                                break;
                            default:
                                // normalization: the JDK collators always decompose canonically
                                break;
                        }
                        break;
                    }
            }
        }
        // French as written in Canada orders accents from the end of the word
        if (!backwardsSet && "fr-CA".Equals(locale.Name, StringComparison.OrdinalIgnoreCase))
            backwards = true;

        var maxVariableCount = 0;
        if (!"non-ignorable".Equals(alternate))
        {
            var maxVariableText = @params.GetValueOrDefault("maxVariable");
            maxVariableCount = 2;
            if ("space".Equals(maxVariableText))
                maxVariableCount = 1;
            else
                if ("symbol".Equals(maxVariableText))
                    maxVariableCount = 3;
                else
                    if ("currency".Equals(maxVariableText))
                        maxVariableCount = 4;
        }
        return new UcaCollation(uri, locale, level, upperFirst, caseLevel, backwards, numeric, maxVariableCount, "blanked".Equals(alternate));
    }
}
