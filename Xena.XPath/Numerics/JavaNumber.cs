// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Numerics;

/// <summary>The conversions of <c>java.lang.Number</c> on the primitive numbers the port keeps of Java's boxed ones.</summary>
public static class JavaNumber
{
    extension(double value)
    {
        /// <summary>Gets the double (<c>Double.doubleValue()</c> of Java).</summary>
        /// <returns>The value.</returns>
        public double ToDouble() => value;

        /// <summary>Gets the nearest float (<c>Double.floatValue()</c> of Java).</summary>
        /// <returns>The value.</returns>
        public float ToSingle() => (float)value;
    }

    extension(float value)
    {
        /// <summary>Gets the double of the float (<c>Float.doubleValue()</c> of Java).</summary>
        /// <returns>The value.</returns>
        public double ToDouble() => value;

        /// <summary>Gets the float (<c>Float.floatValue()</c> of Java).</summary>
        /// <returns>The value.</returns>
        public float ToSingle() => value;
    }
}
