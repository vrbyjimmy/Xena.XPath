// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Numerics;

/// <summary>Integer helpers of the semantics the engine needs (floored division and modulo, code points).</summary>
public static class Arith
{
    /// <summary>Gets the floored modulo: the sign of the divisor.</summary>
    /// <param name="x">The dividend.</param>
    /// <param name="y">The divisor.</param>
    /// <returns>The modulo.</returns>
    public static long FloorMod(long x, long y)
    {
        var mod = x % y;

        return mod != 0 && (mod ^ y) < 0 ? mod + y : mod;
    }

    /// <summary>Gets the floored modulo: the sign of the divisor.</summary>
    /// <param name="x">The dividend.</param>
    /// <param name="y">The divisor.</param>
    /// <returns>The modulo.</returns>
    public static int FloorMod(int x, int y)
    {
        var mod = x % y;

        return mod != 0 && (mod ^ y) < 0 ? mod + y : mod;
    }

    /// <summary>Gets the floored quotient (rounded towards negative infinity).</summary>
    /// <param name="x">The dividend.</param>
    /// <param name="y">The divisor.</param>
    /// <returns>The quotient.</returns>
    public static long FloorDiv(long x, long y)
    {
        var quotient = x / y;

        return (x % y != 0) && ((x ^ y) < 0) ? quotient - 1 : quotient;
    }

    /// <summary>Gets the floored quotient (rounded towards negative infinity).</summary>
    /// <param name="x">The dividend.</param>
    /// <param name="y">The divisor.</param>
    /// <returns>The quotient.</returns>
    public static int FloorDiv(int x, int y)
    {
        var quotient = x / y;

        return (x % y != 0) && ((x ^ y) < 0) ? quotient - 1 : quotient;
    }

    /// <summary>Gets the number of UTF-16 chars of a code point.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>1 or 2.</returns>
    public static int CharCount(int codePoint) => codePoint >= 0x10000 ? 2 : 1;

    /// <summary>Gets the code point at an index of a text; a lone surrogate is a code point of its own.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index.</param>
    /// <returns>The code point.</returns>
    public static int CodePointAt(string text, int index)
    {
        var c = text[index];

        if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            return char.ConvertToUtf32(c, text[index + 1]);
        }

        return c;
    }

    /// <summary>Gets the code points of a string (a surrogate pair is one code point, a lone surrogate one too).</summary>
    /// <param name="text">The string.</param>
    /// <returns>The code points.</returns>
    public static int[] GetCodePoints(string text)
    {
        var ret = new List<int>(text.Length);

        for (var i = 0; i < text.Length;)
        {
            var c = CodePointAt(text, i);
            ret.Add(c);
            i += CharCount(c);
        }

        return [.. ret];
    }

    /// <summary>Makes a string of a part of an array of code points.</summary>
    /// <param name="codePoints">The code points.</param>
    /// <param name="start">The first.</param>
    /// <param name="count">How many.</param>
    /// <returns>The string.</returns>
    public static string FromCodePoints(int[] codePoints, int start, int count)
    {
        var sb = new System.Text.StringBuilder(count);

        for (var i = start; i < start + count; i++)
        {
            sb.AppendCodePoint(codePoints[i]);
        }

        return sb.ToString();
    }

    /// <summary>Calls an action for every code point of a string.</summary>
    /// <param name="text">The string.</param>
    /// <param name="action">The action.</param>
    public static void IterateCodePoints(string text, Action<int> action)
    {
        for (var i = 0; i < text.Length;)
        {
            var c = CodePointAt(text, i);
            action(c);
            i += CharCount(c);
        }
    }

    /// <summary>Gets the number of code points of a string.</summary>
    /// <param name="text">The string.</param>
    /// <returns>The number.</returns>
    public static int CodePointCount(string text)
    {
        var ret = 0;

        for (var i = 0; i < text.Length; i += CharCount(CodePointAt(text, i)))
        {
            ret++;
        }

        return ret;
    }

    /// <summary>Copies an array to a new length, cut or padded with defaults (Java's <c>Arrays.copyOf</c>).</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="array">The array.</param>
    /// <param name="length">The new length.</param>
    /// <returns>The copy.</returns>
    public static T[] CopyOf<T>(T[] array, int length)
    {
        var ret = new T[length];
        Array.Copy(array, ret, Math.Min(array.Length, length));
        return ret;
    }

    /// <summary>
    /// Sorts a list stably, as Java's <c>List.sort</c> does: items that compare equal keep their order, and an exception of the
    /// comparison is not wrapped (<c>List.Sort</c> is neither).
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="list">The list.</param>
    /// <param name="comparison">The comparison.</param>
    public static void StableSort<T>(List<T> list, Comparison<T> comparison)
    {
        var items = list.ToArray();
        var buffer = new T[items.Length];
        MergeSort(items, buffer, 0, items.Length, comparison);
        list.Clear();
        list.AddRange(items);
    }

    private static void MergeSort<T>(T[] items, T[] buffer, int from, int to, Comparison<T> comparison)
    {
        if (to - from < 2)
        {
            return;
        }

        var middle = (from + to) >>> 1;
        MergeSort(items, buffer, from, middle, comparison);
        MergeSort(items, buffer, middle, to, comparison);
        if (comparison(items[middle - 1], items[middle]) <= 0)
        {
            return;
        }

        Array.Copy(items, from, buffer, from, to - from);
        int left = from, right = middle, target = from;
        while (left < middle && right < to)
        {
            items[target++] = comparison(buffer[right], buffer[left]) < 0 ? buffer[right++] : buffer[left++];
        }

        while (left < middle)
        {
            items[target++] = buffer[left++];
        }

        while (right < to)
        {
            items[target++] = buffer[right++];
        }
    }

    /// <summary>
    /// Compares two strings by Unicode code point (ph-commons CompareHelper.compareByCodePoint): the
    /// first differing code point decides, otherwise the shorter string. UTF-16 order differs for a
    /// supplementary character (a surrogate pair) against U+E000..U+FFFF.
    /// </summary>
    public static int CompareByCodePoint(string left, string right)
    {
        var length = Math.Min(left.Length, right.Length);
        for (var i = 0; i < length; ++i)
        {
            var a = left[i];
            var b = right[i];
            if (a != b)
            {
                // Above U+D7FF move the surrogates after U+E000..U+FFFF
                if (a >= 0xD800 && b >= 0xD800)
                    return FixUp(a).CompareTo(FixUp(b));
                return a.CompareTo(b);
            }
        }
        return left.Length.CompareTo(right.Length);

        static int FixUp(char c) => c >= 0xE000 ? c - 0x800 : c + 0x2000;
    }

    /// <summary>Compares two byte arrays as unsigned bytes, item by item, a shorter prefix first (Java's <c>Arrays.compareUnsigned</c>).</summary>
    /// <param name="left">The left array.</param>
    /// <param name="right">The right array.</param>
    /// <returns>Negative, zero or positive.</returns>
    public static int CompareUnsigned(byte[] left, byte[] right) => left.AsSpan().SequenceCompareTo(right);

    /// <summary>Gets a hash code of the items of an array (Java's <c>Arrays.hashCode</c>).</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="array">The array.</param>
    /// <returns>The hash code.</returns>
    public static int GetArrayHashCode<T>(T[] array)
    {
        var ret = default(HashCode);

        foreach (var item in array)
        {
            ret.Add(item);
        }

        return ret.ToHashCode();
    }

    /// <summary>Adds, throwing <see cref="OverflowException"/> on an overflow.</summary>
    /// <param name="a">A number.</param>
    /// <param name="b">A number.</param>
    /// <returns>The sum.</returns>
    public static long AddExact(long a, long b) => checked(a + b);

    /// <summary>Subtracts, throwing <see cref="OverflowException"/> on an overflow.</summary>
    /// <param name="a">A number.</param>
    /// <param name="b">A number.</param>
    /// <returns>The difference.</returns>
    public static long SubtractExact(long a, long b) => checked(a - b);

    /// <summary>Multiplies, throwing <see cref="OverflowException"/> on an overflow.</summary>
    /// <param name="a">A number.</param>
    /// <param name="b">A number.</param>
    /// <returns>The product.</returns>
    public static long MultiplyExact(long a, long b) => checked(a * b);

    /// <summary>Negates, throwing <see cref="OverflowException"/> on an overflow.</summary>
    /// <param name="a">A number.</param>
    /// <returns>The negation.</returns>
    public static long NegateExact(long a) => checked(-a);

    /// <summary>Gets whether a code point is above the BMP.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsSupplementary(int c) => c >= 0x10000;

    /// <summary>Copies a range of an array (Java's <c>Arrays.copyOfRange</c>, padded with defaults past the end).</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="array">The array.</param>
    /// <param name="from">The first index.</param>
    /// <param name="to">The index after the last.</param>
    /// <returns>The copy.</returns>
    public static T[] CopyOfRange<T>(T[] array, int from, int to)
    {
        var ret = new T[to - from];
        Array.Copy(array, from, ret, 0, Math.Min(array.Length - from, to - from));
        return ret;
    }
}
