// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Collections;
using Xena.XPath.Xdm;

namespace Xena.XPath.Value;

/// <summary>A list of items that builds a <see cref="XdmSequence"/> without copying (phoxtrot XdmSequence.ListBuilder).</summary>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed class ListBuilder<T> : IReadOnlyList<T>, ICollection<T>
    where T : IXdmItem
{
    private readonly XdmSequence.Builder builder = new();

    /// <inheritdoc/>
    public int Count => this.builder.Count;

    /// <inheritdoc/>
    public T this[int index] => (T)this.builder[index];

    /// <summary>Adds an item.</summary>
    /// <param name="item">The item.</param>
    public void Add(T item)
    {
        this.builder.Add(item);
    }

    /// <summary>Adds items; those of an empty builder are taken as an array.</summary>
    /// <param name="items">The items.</param>
    /// <returns>Whether any was added.</returns>
    public bool AddRange(IReadOnlyCollection<T> items)
    {
        var count = items.Count;

        if (count == 0)
        {
            return false;
        }

        if (this.builder.Count == 0 && count > 1)
        {
            var array = new IXdmItem[count];
            var i = 0;

            foreach (var item in items)
            {
                array[i++] = item;
            }

            this.builder.TakeArray(array);
            return true;
        }

        this.builder.Reserve(count);

        foreach (var item in items)
        {
            this.builder.Add(item);
        }

        return true;
    }

    /// <inheritdoc/>
    bool ICollection<T>.IsReadOnly => false;

    /// <inheritdoc/>
    void ICollection<T>.Clear() => throw new NotSupportedException();

    /// <inheritdoc/>
    bool ICollection<T>.Contains(T item) => this.Any(x => EqualityComparer<T>.Default.Equals(x, item));

    /// <inheritdoc/>
    void ICollection<T>.CopyTo(T[] array, int arrayIndex)
    {
        for (var i = 0; i < this.Count; i++)
        {
            array[arrayIndex + i] = this[i];
        }
    }

    /// <inheritdoc/>
    bool ICollection<T>.Remove(T item) => throw new NotSupportedException();

    /// <summary>Builds the sequence.</summary>
    /// <returns>The sequence.</returns>
    public XdmSequence Build() => this.builder.Build();

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        for (var i = 0; i < this.Count; i++)
        {
            yield return this[i];
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
