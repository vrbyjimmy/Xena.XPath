// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;
using System.Runtime.CompilerServices;
using Xena.XPath.Xdm;

namespace Xena.XPath.Value;

/// <summary>
/// An immutable XPath 3.1 array: an ordered list of members, each a sequence.
/// Members are 0-based in this API (XPath positions are 1-based). Modifying
/// methods return a new array.
/// <para/>
/// Arrays made by <c>Append</c> share one backing array: an array
/// never reads past its own size, so the newest array can append by writing the
/// next free slot, which makes building an array one <c>array:append</c>
/// at a time linear. A slot is only ever written once.
/// </summary>
public sealed class XdmArray : IXdmItem
{
    /// <summary>The shared empty array.</summary>
    public static readonly XdmArray Empty = new XdmArray(new XdmSequence[0]);

    // May be longer than the array, see m_nSize
    private readonly XdmSequence[] members;
    private readonly int size;
    // How far the shared backing array is handed out; null if it is not shared
    private readonly StrongBox<int>? claimed;
    // The type of all members if each is a single atomic value, otherwise null
    private readonly AtomicType? memberType;

    /// <summary>
    /// Wrap a member array that nobody else references, without copying. The array
    /// is not shared for appending, and the uniform member type is computed with a
    /// pass over all members.
    /// </summary>
    private XdmArray(XdmSequence[] members)
        : this(members, members.Length, null, GetUniformMemberType(members))
    {
    }

    private XdmArray(XdmSequence[] members, int size, StrongBox<int>? claimed, AtomicType? memberType)
    {
        this.members = members;
        this.size = size;
        this.claimed = claimed;
        this.memberType = memberType;
    }


    private static AtomicType? GetUniformMemberType(XdmSequence[] members)
    {
        if (members.Length == 0)
            return null;
        var ret = members[0].SingleAtomicType;
        if (ret != null)
            for (var i = 1; i < members.Length; ++i)
                if (members[i].SingleAtomicType != ret)
                    return null;
        return ret;
    }

    /// <summary>Create an array from a list of members.</summary>
    public static XdmArray Of(List<XdmSequence> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        return members.Count == 0 ? Empty : new XdmArray(members.ToArray());
    }

    /// <summary>Create an array from members.</summary>
    public static XdmArray Of(params XdmSequence[] members)
    {
        ArgumentNullException.ThrowIfNull(members);
        return members.Length == 0 ? Empty : new XdmArray([.. members]);
    }

    /// <summary>Create an array with each item of a sequence as a single-item member.</summary>
    public static XdmArray OfItems(XdmSequence items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var members = new XdmSequence[items.Count];
        for (var i = 0; i < members.Length; ++i)
            members[i] = XdmSequence.Of(items[i]);
        return members.Length == 0 ? Empty : new XdmArray(members);
    }

    /// <summary>Get the number of members.</summary>
    public int Count => this.size;

    /// <summary>Check if this array has no members.</summary>
    public bool IsEmpty => this.size == 0;

    /// <summary>Get a member by index.</summary>
    public XdmSequence Get(int index)
    {
        if (index >= this.size)
            throw new ArgumentOutOfRangeException(nameof(index));
        return this.members[index];
    }

    /// <summary>Get the atomic type shared by all members.</summary>
    public AtomicType? UniformMemberType => this.memberType;

    /// <summary>Get a copy of all members.</summary>
    public List<XdmSequence> AllMembers => new(Members());

    /// <summary>Get the members as a view.</summary>
    public List<XdmSequence> Members()
    {
        return [.. this.members[..this.size]];
    }

    /// <summary>Replace one member.</summary>
    public XdmArray Put(int index, XdmSequence value)
    {
        var @new = Arith.CopyOf(members, this.size);
        @new[index] = value;
        return new XdmArray(@new);
    }

    /// <summary>
    /// Append one member. The new array shares the backing array of this one if it has room and no other array has
    /// appended to it yet.
    /// </summary>
    public XdmArray Append(XdmSequence value)
    {
        var size = this.size;
        var valueType = value.SingleAtomicType;
        // Kept up to date in O(1), so that an array(T) test needs no loop
        var memberType = size == 0 || valueType == this.memberType ? valueType : null;
        if (size < this.members.Length && this.claimed != null && Interlocked.CompareExchange(ref this.claimed.Value, size + 1, size) == size)
        {
            // The slot is ours: no other array has appended here
            this.members[size] = value;
            return new XdmArray(this.members, size + 1, this.claimed, memberType);
        }
        var @new = Arith.CopyOf(members, size + size / 2 + 4);
        @new[size] = value;
        return new XdmArray(@new, size + 1, new StrongBox<int>(size + 1), memberType);
    }

    /// <summary>Insert one member.</summary>
    public XdmArray InsertBefore(int index, XdmSequence value)
    {
        var @new = new XdmSequence[this.size + 1];
        Array.Copy(members, 0, @new, 0, index);
        @new[index] = value;
        Array.Copy(members, index, @new, index + 1, this.size - index);
        return new XdmArray(@new);
    }

    /// <summary>Get a range of members.</summary>
    public XdmArray SubArray(int from, int to)
    {
        if (from >= to)
            return Empty;
        if (from == 0 && to == this.size)
            return this;
        return new XdmArray(Arith.CopyOfRange(this.members, from, to));
    }

    /// <summary>Get the members in reverse order.</summary>
    public XdmArray Reverse()
    {
        var n = this.size;
        if (n < 2)
            return this;
        var @new = new XdmSequence[n];
        for (var i = 0; i < n; ++i)
            @new[i] = this.members[n - 1 - i];
        return new XdmArray(@new);
    }

    public override string ToString()
    {
        return "array(" + this.size + ")";
    }

    /// <summary>
    /// Collects members without copying per added member. A builder must not be
    /// used after.build().
    /// </summary>
    public sealed class Builder
    {
        private XdmSequence[] buf;
        private int size = 0;

        /// <summary>Create a builder with an initial capacity of 8.</summary>
        public Builder()
            : this(8)
        {
        }

        /// <summary>Create a builder with the given initial capacity.</summary>
        public Builder(int expectedSize)
        {
            this.buf = new XdmSequence[Math.Max(expectedSize, 1)];
        }

        /// <summary>Append one member, doubling the buffer when it is full.</summary>
        public Builder Add(XdmSequence member)
        {
            ArgumentNullException.ThrowIfNull(member);
            if (this.size == this.buf.Length)
                this.buf = Arith.CopyOf(buf, this.size * 2);
            this.buf[this.size++] = member;
            return this;
        }

        /// <summary>Append all members of an array, in order.</summary>
        public Builder AddAll(XdmArray array)
        {
            for (var i = 0; i < array.size; ++i)
                Add(array.members[i]);
            return this;
        }

        /// <summary>Get the number of members added so far.</summary>
        public int Count => this.size;

        /// <summary>Build the array from the members added so far.</summary>
        public XdmArray Build()
        {
            return this.size == 0 ? Empty : new XdmArray(Arith.CopyOf(buf, this.size));
        }
    }
}
