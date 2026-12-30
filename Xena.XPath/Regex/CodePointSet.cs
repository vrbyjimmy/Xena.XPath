// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath.Numerics;

namespace Xena.XPath.Regex;

/// <summary>
/// An immutable set of Unicode code points as sorted, disjoint ranges. The port computes every character class of an XPath regular
/// expression as such a set (phoxtrot leaves the union, negation and subtraction to the nested classes of Java, which.NET does not
/// have) and writes it as one class of .NET by <see cref="ToPattern"/>, the characters outside the BMP as their surrogate pairs.
/// </summary>
internal sealed class CodePointSet
{
    /// <summary>The highest code point.</summary>
    internal const int MaxCodePoint = 0x10FFFF;

    /// <summary>The empty set.</summary>
    internal static readonly CodePointSet Empty = new([]);

    /// <summary>The set of all code points.</summary>
    internal static readonly CodePointSet All = new([0, MaxCodePoint]);

    private static readonly Lazy<Dictionary<string, CodePointSet>> Categories = new(ComputeCategories);

    // Flat (low, high) pairs, sorted, disjoint and not adjacent
    private readonly int[] ranges;

    private CodePointSet(int[] ranges)
    {
        this.ranges = ranges;
    }

    /// <summary>Gets whether the set is empty.</summary>
    internal bool IsEmpty => this.ranges.Length == 0;

    /// <summary>Makes a set of flat (low, high) pairs in any order, overlapping or not.</summary>
    /// <param name="pairs">The pairs.</param>
    /// <returns>The set.</returns>
    internal static CodePointSet Of(params int[] pairs)
    {
        var list = new List<(int Low, int High)>(pairs.Length / 2);

        for (var i = 0; i + 1 < pairs.Length; i += 2)
        {
            list.Add((pairs[i], pairs[i + 1]));
        }

        return Of(list);
    }

    /// <summary>Makes a set of the ranges of a list.</summary>
    /// <param name="ranges">The ranges.</param>
    /// <returns>The set.</returns>
    internal static CodePointSet Of(List<int[]> ranges)
    {
        var list = new List<(int Low, int High)>(ranges.Count);

        foreach (var range in ranges)
        {
            list.Add((range[0], range[1]));
        }

        return Of(list);
    }

    /// <summary>Gets the set of a Unicode general category (two letters) or of a major one (one letter).</summary>
    /// <param name="name">The name of the category.</param>
    /// <returns>The set, <c>null</c> for an unknown name.</returns>
    internal static CodePointSet? GetCategory(string name) => Categories.Value.GetValueOrDefault(name);

    /// <summary>Gets whether the set contains a code point.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it does.</returns>
    internal bool Contains(int c)
    {
        var low = 0;
        var high = (this.ranges.Length / 2) - 1;

        while (low <= high)
        {
            var mid = (low + high) >>> 1;

            if (c < this.ranges[mid * 2])
            {
                high = mid - 1;
            }
            else if (c > this.ranges[(mid * 2) + 1])
            {
                low = mid + 1;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the union with another set.</summary>
    /// <param name="other">The other set.</param>
    /// <returns>The union.</returns>
    internal CodePointSet Union(CodePointSet other)
    {
        if (other.IsEmpty)
        {
            return this;
        }

        if (this.IsEmpty)
        {
            return other;
        }

        var list = new List<(int Low, int High)>((this.ranges.Length + other.ranges.Length) / 2);
        AddPairs(list, this.ranges);
        AddPairs(list, other.ranges);
        return Of(list);
    }

    /// <summary>Gets the complement: all code points not in the set.</summary>
    /// <returns>The complement.</returns>
    internal CodePointSet Complement()
    {
        var ret = new List<int>(this.ranges.Length + 2);
        var next = 0;

        for (var i = 0; i < this.ranges.Length; i += 2)
        {
            if (this.ranges[i] > next)
            {
                ret.Add(next);
                ret.Add(this.ranges[i] - 1);
            }

            next = this.ranges[i + 1] + 1;
        }

        if (next <= MaxCodePoint)
        {
            ret.Add(next);
            ret.Add(MaxCodePoint);
        }

        return new CodePointSet([.. ret]);
    }

    /// <summary>Gets the code points of the set that are not in another one.</summary>
    /// <param name="other">The other set.</param>
    /// <returns>The difference.</returns>
    internal CodePointSet Subtract(CodePointSet other) => other.IsEmpty ? this : this.Complement().Union(other).Complement();

    /// <summary>
    /// Writes the set as a pattern of .NET that matches one code point of it: a class of the characters of the BMP, the characters above it
    /// as their surrogate pairs. The surrogates themselves never match alone, so a pair is never split. An empty set matches nothing.
    /// </summary>
    /// <returns>The pattern.</returns>
    internal string ToPattern()
    {
        var bmp = new StringBuilder();
        var astral = new List<(int Low, int High)>();

        for (var i = 0; i < this.ranges.Length; i += 2)
        {
            var low = this.ranges[i];
            var high = this.ranges[i + 1];

            // The surrogates are left out of the BMP class
            AddBmp(bmp, low, Math.Min(high, 0xD7FF));
            AddBmp(bmp, Math.Max(low, 0xE000), Math.Min(high, 0xFFFF));

            if (high >= 0x10000)
            {
                astral.Add((Math.Max(low, 0x10000), high));
            }
        }

        var alternatives = new List<string>();

        if (bmp.Length > 0)
        {
            alternatives.Add("[" + bmp + "]");
        }

        foreach (var (low, high) in astral)
        {
            AddAstral(alternatives, low, high);
        }

        // One class of the BMP is one atom; a code point beyond it is two (a lead and a trail surrogate), which a quantifier
        // after the set must take together (QT3 re00288a: \p{IsSupplementaryPrivateUseArea-A}+)
        return alternatives.Count switch
        {
            0 => "(?!)",
            1 when astral.Count == 0 => alternatives[0],
            _ => "(?:" + string.Join('|', alternatives) + ")",
        };
    }

    /// <summary>Writes a code point as an escape of .NET that needs no other quoting: one or two <c>\uXXXX</c>.</summary>
    /// <param name="sb">The text to append to.</param>
    /// <param name="c">The code point.</param>
    internal static void AppendLiteral(StringBuilder sb, int c)
    {
        if (c < 0x10000)
        {
            AppendUnit(sb, c);
            return;
        }

        var text = JavaCharacter.ToString(c);
        sb.Append("(?:");
        AppendUnit(sb, text[0]);
        AppendUnit(sb, text[1]);
        sb.Append(')');
    }

    /// <inheritdoc/>
    public override string ToString() => this.ToPattern();

    private static void AppendUnit(StringBuilder sb, int unit) => sb.Append("\\u").Append(unit.ToString("X4", CultureInfo.InvariantCulture));

    private static void AddBmp(StringBuilder sb, int low, int high)
    {
        if (low > high)
        {
            return;
        }

        AppendUnit(sb, low);

        if (high != low)
        {
            sb.Append('-');
            AppendUnit(sb, high);
        }
    }

    private static void AddAstral(List<string> alternatives, int low, int high)
    {
        while (low <= high)
        {
            // The last code point of the lead surrogate of low
            var blockEnd = ((low - 0x10000) | 0x3FF) + 0x10000;

            if (((low - 0x10000) & 0x3FF) == 0 && high >= blockEnd)
            {
                // Whole lead surrogates: one alternative for all of them
                var wholeEnd = ((high - 0x10000) & 0x3FF) == 0x3FF ? high : ((high - 0x10000) & ~0x3FF) + 0x10000 - 1;
                var sb = new StringBuilder("[");
                AddBmpUnits(sb, Lead(low), Lead(wholeEnd));
                sb.Append("][\\uDC00-\\uDFFF]");
                alternatives.Add(sb.ToString());
                low = wholeEnd + 1;
                continue;
            }

            var end = Math.Min(high, blockEnd);
            var part = new StringBuilder();
            AppendUnit(part, Lead(low));
            part.Append('[');
            AddBmpUnits(part, Trail(low), Trail(end));
            part.Append(']');
            alternatives.Add(part.ToString());
            low = end + 1;
        }
    }

    private static int Lead(int c) => 0xD800 + ((c - 0x10000) >> 10);

    private static int Trail(int c) => 0xDC00 + ((c - 0x10000) & 0x3FF);

    private static void AddBmpUnits(StringBuilder sb, int low, int high)
    {
        AppendUnit(sb, low);

        if (high != low)
        {
            sb.Append('-');
            AppendUnit(sb, high);
        }
    }

    private static void AddPairs(List<(int Low, int High)> list, int[] pairs)
    {
        for (var i = 0; i < pairs.Length; i += 2)
        {
            list.Add((pairs[i], pairs[i + 1]));
        }
    }

    private static CodePointSet Of(List<(int Low, int High)> list)
    {
        list.Sort((a, b) => a.Low.CompareTo(b.Low));
        var ret = new List<int>(list.Count * 2);

        foreach (var (low, high) in list)
        {
            if (low > high)
            {
                continue;
            }

            if (ret.Count > 0 && low <= ret[^1] + 1)
            {
                ret[^1] = Math.Max(ret[^1], high);
            }
            else
            {
                ret.Add(low);
                ret.Add(high);
            }
        }

        return new CodePointSet([.. ret]);
    }

    private static Dictionary<string, CodePointSet> ComputeCategories()
    {
        var byCategory = new Dictionary<string, List<(int Low, int High)>>(StringComparer.Ordinal);
        var current = string.Empty;
        var start = 0;

        for (var c = 0; c <= MaxCodePoint + 1; c++)
        {
            var name = c > MaxCodePoint ? string.Empty : UnicodeCategories.GetCategory(c);

            if (name == current)
            {
                continue;
            }

            if (current.Length > 0)
            {
                Add(current, start, c - 1);
                Add(current[..1], start, c - 1);
            }

            current = name;
            start = c;
        }

        var ret = new Dictionary<string, CodePointSet>(StringComparer.Ordinal);

        foreach (var (name, list) in byCategory)
        {
            ret[name] = Of(list);
        }

        return ret;

        void Add(string name, int low, int high)
        {
            if (!byCategory.TryGetValue(name, out var list))
            {
                list = [];
                byCategory[name] = list;
            }

            list.Add((low, high));
        }
    }
}
