// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests;

/// <summary>A counter that threads may increment (java.util.concurrent.atomic.AtomicInteger of the tests).</summary>
internal sealed class AtomicInteger
{
    private int value;

    internal int Get() => Volatile.Read(ref this.value);

    internal int IncrementAndGet() => Interlocked.Increment(ref this.value);
}
