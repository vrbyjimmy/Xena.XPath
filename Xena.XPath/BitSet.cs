// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>A set of non-negative integers as bits that grows as needed (what phoxtrot takes of java.util.BitSet).</summary>
public sealed class BitSet
{
    private ulong[] words;

    /// <summary>Initializes a new instance of the <see cref="BitSet"/> class.</summary>
    public BitSet()
        : this(64)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="BitSet"/> class.</summary>
    /// <param name="bits">The number of bits to make room for.</param>
    public BitSet(int bits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bits);
        this.words = new ulong[Math.Max(1, (bits + 63) >> 6)];
    }

    /// <summary>Gets whether a bit is set.</summary>
    /// <param name="index">The bit.</param>
    /// <returns>Whether it is set.</returns>
    public bool Get(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var word = index >> 6;

        return word < this.words.Length && (this.words[word] & (1UL << (index & 63))) != 0;
    }

    /// <summary>Sets a bit.</summary>
    /// <param name="index">The bit.</param>
    public void Set(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var word = index >> 6;

        if (word >= this.words.Length)
        {
            Array.Resize(ref this.words, Math.Max(word + 1, this.words.Length * 2));
        }

        this.words[word] |= 1UL << (index & 63);
    }

    /// <summary>Clears a bit.</summary>
    /// <param name="index">The bit.</param>
    public void Clear(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var word = index >> 6;

        if (word < this.words.Length)
        {
            this.words[word] &= ~(1UL << (index & 63));
        }
    }

    /// <summary>Gets whether no bit is set.</summary>
    /// <returns>Whether none is.</returns>
    public bool IsEmpty() => Array.TrueForAll(this.words, w => w == 0);
}
