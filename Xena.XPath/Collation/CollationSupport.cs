// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;

namespace Xena.XPath.Collation;

/// <summary>Helpers shared by the collation implementations.</summary>
sealed class CollationSupport
{
    /// <summary>A collation key as an int array with value semantics.</summary>
    internal sealed class IntKey : IComparable<IntKey>
    {
        private readonly int[] key;

        internal IntKey(int[] key)
        {
            this.key = key;
        }

        public override bool Equals(object? o)
        {
            return o is IntKey other && this.key.AsSpan().SequenceEqual(other.key);
        }

        public override int GetHashCode()
        {
            return Arith.GetArrayHashCode(this.key);
        }

        public int CompareTo(IntKey? other)
        {
            return this.key.AsSpan().SequenceCompareTo(other!.key);
        }
    }

    private static readonly CollationSupport Instance = new CollationSupport();

    private CollationSupport()
    { }


    internal static byte[] ToBytes(int[] key)
    {
        var ret = new byte[key.Length * 3];
        var n = 0;
        foreach (var v in key)
        {
            ret[n++] = (byte)(v >>> 16);
            ret[n++] = (byte)(v >>> 8);
            ret[n++] = (byte)v;
        }
        return ret;
    }


    internal static byte[] GetCodepointBytes(string value)
    {
        return ToBytes(Arith.GetCodePoints(value));
    }

    private static bool IsDigitImpl(string s, int index)
    {
        return index >= 0 && index < s.Length && char.IsDigit(s[index]);
    }

    /// <summary>
    /// A numeric collation compares digit runs by value: a match may then not
    /// cut a run of digits in two.
    /// </summary>
    private static bool SplitsNumber(string s, int start, int end)
    {
        if (end > start && IsDigitImpl(s, end - 1) && IsDigitImpl(s, end))
            return true;
        return end > start && IsDigitImpl(s, start) && IsDigitImpl(s, start - 1);
    }


    private static int[] GetBoundaries(string s)
    {
        var ret = new int[s.Length + 1];
        var n = 0;
        var i = 0;
        while (i < s.Length)
        {
            ret[n++] = i;
            i += Arith.CharCount(s.CodePointAt(i));
        }
        ret[n++] = s.Length;
        return Arith.CopyOf(ret, n);
    }

    /// <summary>
    /// The collation-aware substring search of F&amp;O 3.1 section 5.3.1 by brute
    /// force: for every code point boundary from left to right, the candidate
    /// substrings starting there are compared with the search string by
    /// String), shortest first, and the first
    /// equal one is the match. A start position whose first code point alone
    /// compares equal to the empty string (an ignorable character) is skipped.
    /// A search string that compares equal to the empty string matches the empty
    /// substring at offset 0. With <c>bNumeric</c> a candidate that would
    /// cut a run of digits in two (see int))
    /// is rejected. The cost is quadratic in the length of the value in
    /// collation comparisons.
    /// </summary>
    internal static int[]? FindSubstring(ICollation coll, string value, string search, bool numeric)
    {
        if (coll.Compare("", search) == 0)
            return new int[] { 0, 0 };
        var bounds = GetBoundaries(value);
        for (var startIdx = 0; startIdx + 1 < bounds.Length; ++startIdx)
        {
            var start = bounds[startIdx];
            // A match never starts with an ignorable character
            if (coll.Compare(value[start..bounds[startIdx + 1]], "") == 0)
                continue;
            for (var endIdx = startIdx + 1; endIdx < bounds.Length; ++endIdx)
                if (coll.Compare(value[start..bounds[endIdx]], search) == 0 &&
                    !(numeric && SplitsNumber(value, start, bounds[endIdx])))
                    return new int[] { start, bounds[endIdx] };
        }
        return null;
    }

    /// <summary>
    /// Collation-aware <c>fn:starts-with</c> (F&amp;O 3.1 section 5.3.1):
    /// <c>true</c> if the prefix compares equal to the empty string, or if
    /// some prefix of the value that ends on a code point boundary compares
    /// equal to it under the collation. With <c>bNumeric</c> a prefix that
    /// ends inside a run of digits does not count.
    /// </summary>
    internal static bool StartsWith(ICollation coll, string value, string prefix, bool numeric)
    {
        if (coll.Compare("", prefix) == 0)
            return true;
        var bounds = GetBoundaries(value);
        for (var i = 1; i < bounds.Length; ++i)
            if (coll.Compare(value[0..bounds[i]], prefix) == 0 &&
                !(numeric && SplitsNumber(value, 0, bounds[i])))
                return true;
        return false;
    }

    /// <summary>
    /// Collation-aware <c>fn:ends-with</c> (F&amp;O 3.1 section 5.3.1), the
    /// mirror image of boolean):
    /// the suffixes of the value starting on a code point boundary are tried
    /// from the shortest to the longest. With <c>bNumeric</c> a suffix that
    /// starts inside a run of digits does not count.
    /// </summary>
    internal static bool EndsWith(ICollation coll, string value, string suffix, bool numeric)
    {
        if (coll.Compare("", suffix) == 0)
            return true;
        var bounds = GetBoundaries(value);
        for (var i = bounds.Length - 2; i >= 0; --i)
            if (coll.Compare(value[bounds[i]..], suffix) == 0 &&
                !(numeric && SplitsNumber(value, bounds[i], value.Length)))
                return true;
        return false;
    }
}
