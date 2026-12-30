// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Collections;
using Xena.XPath.Xdm;

namespace Xena.XPath.Value;

/// <summary>
/// An immutable sequence of items (phoxtrot XdmSequence): one item without an array, or a part of an array shared with other sequences, with a
/// mark of the type of its items that a type check may leave on it.
/// </summary>
public sealed class XdmSequence : IReadOnlyList<IXdmItem>
{
    /// <summary>The empty sequence.</summary>
    public static readonly XdmSequence Empty = new([]);

    private readonly IXdmItem[]? items;
    private readonly int offset;

    // the single item when there is no array, else the mark of the type of the items
    private readonly object? singleOrMark;

    private XdmSequence(IXdmItem[] items)
        : this(items, 0, null)
    {
    }

    private XdmSequence(IXdmItem[] items, int offset, object? itemTypeMark)
    {
        this.items = items;
        this.offset = offset;
        this.singleOrMark = itemTypeMark;
    }

    private XdmSequence(IXdmItem single)
    {
        this.items = null;
        this.offset = 0;
        this.singleOrMark = single;
    }

    /// <summary>Gets the number of the items.</summary>
    public int Count => this.items == null ? 1 : this.items.Length - this.offset;

    /// <summary>Gets a value indicating whether the sequence is empty.</summary>
    public bool IsEmpty => this.items != null && this.items.Length == this.offset;

    /// <summary>Gets a value indicating whether the sequence is of one item.</summary>
    public bool IsSingleton => this.items == null;

    /// <summary>Gets the type of the one atomic item, <c>null</c> if the sequence is no single atomic value.</summary>
    public AtomicType? SingleAtomicType => this.items == null && this.singleOrMark is XdmAtomic atomic ? atomic.Type : null;

    /// <summary>Gets the mark of the type of the items a type check left, <c>null</c> if none.</summary>
    public object? ItemTypeMark => this.items == null ? null : this.singleOrMark;

    /// <summary>Gets the first item.</summary>
    public IXdmItem First
    {
        get
        {
            if (this.items == null)
            {
                return (IXdmItem)this.singleOrMark!;
            }

            if (this.items.Length == this.offset)
            {
                throw new InvalidOperationException("The sequence is empty");
            }

            return this.items[this.offset];
        }
    }

    /// <summary>Gets an item.</summary>
    /// <param name="index">The index.</param>
    /// <returns>The item.</returns>
    public IXdmItem this[int index]
    {
        get
        {
            if (this.items != null)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);
                return this.items[this.offset + index];
            }

            if (index != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return (IXdmItem)this.singleOrMark!;
        }
    }

    /// <summary>Makes a sequence of one item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The sequence.</returns>
    public static XdmSequence Of(IXdmItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new XdmSequence(item);
    }

    /// <summary>Makes a sequence of items (copied).</summary>
    /// <param name="items">The items.</param>
    /// <returns>The sequence.</returns>
    public static XdmSequence Of(params IXdmItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return items.Length switch
        {
            0 => Empty,
            1 => new XdmSequence(items[0]),
            _ => new XdmSequence((IXdmItem[])items.Clone()),
        };
    }

    /// <summary>Makes a sequence of a list of items (copied).</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="items">The items.</param>
    /// <returns>The sequence.</returns>
    public static XdmSequence Of<T>(IReadOnlyList<T> items)
        where T : IXdmItem
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items is ListBuilder<T> builder)
        {
            return builder.Build();
        }

        switch (items.Count)
        {
            case 0:
                return Empty;
            case 1:
                return new XdmSequence(items[0]);
            default:
                var array = new IXdmItem[items.Count];

                for (var i = 0; i < array.Length; i++)
                {
                    array[i] = items[i];
                }

                return new XdmSequence(array);
        }
    }

    /// <summary>Joins sequences; one that is the only non-empty one is returned as it is.</summary>
    /// <param name="parts">The sequences.</param>
    /// <returns>The sequence.</returns>
    public static XdmSequence Concat(params XdmSequence[] parts)
    {
        var total = 0;
        XdmSequence? onlyNonEmpty = null;
        var nonEmpty = 0;

        foreach (var part in parts)
        {
            if (!part.IsEmpty)
            {
                total += part.Count;
                onlyNonEmpty = part;
                nonEmpty++;
            }
        }

        if (nonEmpty == 0)
        {
            return Empty;
        }

        if (nonEmpty == 1)
        {
            return onlyNonEmpty!;
        }

        var result = new IXdmItem[total];
        var position = 0;

        foreach (var part in parts)
        {
            position = part.CopyTo(result, position);
        }

        return new XdmSequence(result);
    }

    /// <summary>Gets the items from one index to another (exclusive); a tail shares the array.</summary>
    /// <param name="from">The first index.</param>
    /// <param name="to">The index after the last.</param>
    /// <returns>The sequence.</returns>
    public XdmSequence SubSequence(int from, int to)
    {
        if (from >= to)
        {
            return Empty;
        }

        var size = this.Count;

        if (from == 0 && to == size)
        {
            return this;
        }

        IXdmItem[] source;
        int sourceOffset;
        object? mark;

        if (this.items == null)
        {
            source = [(IXdmItem)this.singleOrMark!];
            sourceOffset = 0;
            mark = null;
        }
        else
        {
            source = this.items;
            sourceOffset = this.offset;
            mark = this.singleOrMark;
        }

        if (to - from == 1 && sourceOffset + from < source.Length)
        {
            return new XdmSequence(source[sourceOffset + from]);
        }

        // a tail of at least half the array shares it
        if (to == size && 2L * (to - from) >= source.Length)
        {
            return new XdmSequence(source, sourceOffset + from, mark);
        }

        // As Arrays.copyOfRange of Java: a range beyond the end is padded with null, a start beyond
        // the end is refused
        var start = sourceOffset + from;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, source.Length, nameof(from));
        var range = new IXdmItem[to - from];
        Array.Copy(source, start, range, 0, Math.Min(range.Length, source.Length - start));

        if (range.Length == 1)
        {
            return new XdmSequence(range[0]);
        }

        return new XdmSequence(range, 0, to <= size ? mark : null);
    }

    /// <summary>Gets the sequence with a mark of the type of its items (of two items or more).</summary>
    /// <param name="itemType">The mark.</param>
    /// <returns>The sequence.</returns>
    public XdmSequence GetWithItemTypeMark(object itemType)
    {
        if (this.items == null || this.items.Length - this.offset < 2 || itemType.Equals(this.singleOrMark))
        {
            return this;
        }

        return new XdmSequence(this.items, this.offset, itemType);
    }

    /// <summary>Gets the items as a new list.</summary>
    /// <returns>The list.</returns>
    public List<IXdmItem> GetAsList()
    {
        if (this.items == null)
        {
            return [(IXdmItem)this.singleOrMark!];
        }

        var result = new List<IXdmItem>(this.items.Length - this.offset);

        for (var i = this.offset; i < this.items.Length; i++)
        {
            result.Add(this.items[i]);
        }

        return result;
    }

    /// <inheritdoc/>
    public IEnumerator<IXdmItem> GetEnumerator()
    {
        if (this.items == null)
        {
            yield return (IXdmItem)this.singleOrMark!;
            yield break;
        }

        for (var i = this.offset; i < this.items.Length; i++)
        {
            yield return this.items[i];
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

    /// <summary>Gets whether two sequences are parts of the same array.</summary>
    /// <param name="other">The other sequence.</param>
    /// <returns>Whether they are.</returns>
    internal bool IsSharingItemsWith(XdmSequence other)
    {
        return this.items != null && ReferenceEquals(this.items, other.items);
    }

    private int CopyTo(IXdmItem[] target, int position)
    {
        if (this.items == null)
        {
            target[position] = (IXdmItem)this.singleOrMark!;
            return position + 1;
        }

        var size = this.items.Length - this.offset;

        Array.Copy(this.items, this.offset, target, position, size);
        return position + size;
    }

    /// <summary>Builds a sequence item by item; a sequence added whole to an empty builder is taken as it is.</summary>
    public sealed class Builder
    {
        private readonly int initialCapacity;
        private IXdmItem? first;
        private IXdmItem[]? buffer;
        private bool shared;
        private XdmSequence? sharedSequence;

        /// <summary>Initializes a new instance of the <see cref="Builder"/> class.</summary>
        public Builder()
            : this(8)
        {
        }

        /// <summary>Initializes a new instance of the <see cref="Builder"/> class.</summary>
        /// <param name="initialCapacity">The room of the array, when one is needed.</param>
        public Builder(int initialCapacity)
        {
            this.initialCapacity = Math.Max(2, initialCapacity);
        }

        /// <summary>Gets the number of the items added.</summary>
        public int Count { get; private set; }

        /// <summary>Gets an item added.</summary>
        /// <param name="index">The index.</param>
        /// <returns>The item.</returns>
        public IXdmItem this[int index]
        {
            get
            {
                if (index < 0 || index >= this.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                if (this.sharedSequence != null)
                {
                    return this.sharedSequence[index];
                }

                return this.buffer == null ? this.first! : this.buffer[index];
            }
        }

        /// <summary>Adds an item.</summary>
        /// <param name="item">The item.</param>
        /// <returns>This builder.</returns>
        public Builder Add(IXdmItem item)
        {
            if (this.sharedSequence != null)
            {
                this.CopySharedSequence(this.Count * 2);
                this.buffer![this.Count++] = item;
                return this;
            }

            if (this.buffer == null)
            {
                if (this.Count == 0)
                {
                    this.first = item;
                    this.Count = 1;
                    return this;
                }

                this.buffer = new IXdmItem[this.initialCapacity];
                this.buffer[0] = this.first!;
                this.first = null;
            }
            else if (this.Count == this.buffer.Length || this.shared)
            {
                // a built sequence shares the array: copied before it changes
                Array.Resize(ref this.buffer, this.Count == this.buffer.Length ? this.Count * 2 : this.buffer.Length);
                this.shared = false;
            }

            this.buffer[this.Count++] = item;
            return this;
        }

        /// <summary>Adds the items of a sequence.</summary>
        /// <param name="sequence">The sequence.</param>
        /// <returns>This builder.</returns>
        public Builder AddAll(XdmSequence sequence)
        {
            if (sequence.items == null)
            {
                return this.Add((IXdmItem)sequence.singleOrMark!);
            }

            var count = sequence.Count;

            if (count > 1 && this.Count == 0)
            {
                this.first = null;
                this.buffer = null;
                this.shared = false;
                this.sharedSequence = sequence;
                this.Count = count;
            }
            else if (count > 1)
            {
                this.Reserve(count);
                sequence.CopyTo(this.buffer!, this.Count);
                this.Count += count;
            }
            else if (count == 1)
            {
                this.Add(sequence.First);
            }

            return this;
        }

        /// <summary>Builds the sequence; the builder may go on afterwards.</summary>
        /// <returns>The sequence.</returns>
        public XdmSequence Build()
        {
            if (this.sharedSequence != null)
            {
                return this.sharedSequence;
            }

            if (this.Count == 0)
            {
                return Empty;
            }

            if (this.Count == 1)
            {
                return new XdmSequence(this.buffer == null ? this.first! : this.buffer[0]);
            }

            if (this.Count == this.buffer!.Length)
            {
                this.shared = true;
                return new XdmSequence(this.buffer);
            }

            return new XdmSequence(this.buffer[..this.Count]);
        }

        /// <summary>Takes an array of items as the buffer of an empty builder.</summary>
        /// <param name="array">The array, not used elsewhere.</param>
        internal void TakeArray(IXdmItem[] array)
        {
            this.first = null;
            this.buffer = array;
            this.Count = array.Length;
            this.shared = false;
        }

        /// <summary>Makes room for more items.</summary>
        /// <param name="additional">The number of items to come.</param>
        internal void Reserve(int additional)
        {
            var total = this.Count + additional;

            if (total <= 1)
            {
                return;
            }

            if (this.sharedSequence != null)
            {
                this.CopySharedSequence(Math.Max(this.Count * 2, total));
                return;
            }

            if (this.buffer == null)
            {
                this.buffer = new IXdmItem[Math.Max(this.initialCapacity, total)];

                if (this.Count == 1)
                {
                    this.buffer[0] = this.first!;
                }

                this.first = null;
            }
            else if (this.shared || total > this.buffer.Length)
            {
                Array.Resize(ref this.buffer, total > this.buffer.Length ? Math.Max(this.buffer.Length * 2, total) : this.buffer.Length);
                this.shared = false;
            }
        }

        private void CopySharedSequence(int capacity)
        {
            var copy = new IXdmItem[capacity];

            this.sharedSequence!.CopyTo(copy, 0);
            this.buffer = copy;
            this.shared = false;
            this.sharedSequence = null;
        }
    }
}
