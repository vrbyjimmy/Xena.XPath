// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Streaming;

/// <summary>
/// The sweep of a construct (XSLT 3.0 section 19.7): how far the position in
/// the input stream moves while it is evaluated. The constants are declared in
/// ascending order: motionless &lt; consuming &lt; free-ranging.
/// </summary>
public enum Sweep
{
    /// <summary>Evaluable without moving the stream position.</summary>
    Motionless,
    /// <summary>Moves the stream position over the subtree of the current node.</summary>
    Consuming,
    /// <summary>Needs data outside the current subtree; never streamable.</summary>
    FreeRanging
}

/// <summary>The names of <see cref="Sweep"/>.</summary>
public static class SweepExtensions
{
    extension(Sweep value)
    {
        /// <summary>Get the name of the value.</summary>
        public string Name => value switch
        {
            Sweep.Motionless => "motionless",
            Sweep.Consuming => "consuming",
            Sweep.FreeRanging => "free-ranging",
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };

        /// <summary>Get the wider of this sweep and another one.</summary>
        public Sweep GetWider(Sweep other) => (int)other > (int)value ? other : value;
    }
}
