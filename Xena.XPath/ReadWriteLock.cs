// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>A lock of many readers or one writer that runs a callback under it (what phoxtrot takes of SimpleReadWriteLock).</summary>
public sealed class ReadWriteLock
{
    private readonly ReaderWriterLockSlim rwLock = new(LockRecursionPolicy.SupportsRecursion);

    /// <summary>Runs an action under the read lock.</summary>
    /// <param name="action">The action.</param>
    public void ReadLocked(Action action)
    {
        this.rwLock.EnterReadLock();

        try
        {
            action();
        }
        finally
        {
            this.rwLock.ExitReadLock();
        }
    }

    /// <summary>Gets a value under the read lock.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="func">What gets it.</param>
    /// <returns>The value.</returns>
    public T ReadLockedGet<T>(Func<T> func)
    {
        this.rwLock.EnterReadLock();

        try
        {
            return func();
        }
        finally
        {
            this.rwLock.ExitReadLock();
        }
    }

    /// <summary>Gets a boolean under the read lock.</summary>
    /// <param name="func">What gets it.</param>
    /// <returns>The value.</returns>
    public bool ReadLockedBoolean(Func<bool> func) => this.ReadLockedGet(func);

    /// <summary>Runs an action under the write lock.</summary>
    /// <param name="action">The action.</param>
    public void WriteLocked(Action action)
    {
        this.rwLock.EnterWriteLock();

        try
        {
            action();
        }
        finally
        {
            this.rwLock.ExitWriteLock();
        }
    }

    /// <summary>Gets a value under the write lock.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="func">What gets it.</param>
    /// <returns>The value.</returns>
    public T WriteLockedGet<T>(Func<T> func)
    {
        this.rwLock.EnterWriteLock();

        try
        {
            return func();
        }
        finally
        {
            this.rwLock.ExitWriteLock();
        }
    }
}
