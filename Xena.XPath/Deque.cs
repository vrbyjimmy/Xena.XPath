// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>
/// A double-ended queue as <c>java.util.ArrayDeque</c>, which phoxtrot uses as a stack that it also fills at the tail: <see cref="Push"/>,
/// <see cref="Pop"/> and <see cref="Peek"/> work at the head, <see cref="Add"/> and <see cref="AddAll"/> at the tail. It enumerates from the
/// head to the tail.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed class Deque<T> : IEnumerable<T>
{
    private readonly LinkedList<T> items = new();

    /// <summary>Gets the number of items.</summary>
    public int Count => this.items.Count;

    /// <summary>Adds an item at the head.</summary>
    /// <param name="item">The item.</param>
    public void Push(T item) => this.items.AddFirst(item);

    /// <summary>Removes the item at the head.</summary>
    /// <returns>The item.</returns>
    public T Pop()
    {
        var first = this.items.First ?? throw new InvalidOperationException("The deque is empty");
        this.items.RemoveFirst();
        return first.Value;
    }

    /// <summary>Gets the item at the head, the default (null) if the deque is empty, as Java's <c>ArrayDeque.peek()</c>.</summary>
    /// <returns>The item.</returns>
    public T? Peek() => this.items.First is { } first ? first.Value : default;

    /// <summary>Adds an item at the tail.</summary>
    /// <param name="item">The item.</param>
    public void Add(T item) => this.items.AddLast(item);

    /// <summary>Adds items at the tail, in their order.</summary>
    /// <param name="items">The items.</param>
    public void AddAll(IEnumerable<T> items)
    {
        foreach (var item in items)
        {
            this.items.AddLast(item);
        }
    }

    /// <summary>Removes the item at the tail.</summary>
    /// <returns>The item.</returns>
    public T PollLast()
    {
        var last = this.items.Last ?? throw new InvalidOperationException("The deque is empty");
        this.items.RemoveLast();
        return last.Value;
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => this.items.GetEnumerator();

    /// <inheritdoc/>
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.GetEnumerator();
}
