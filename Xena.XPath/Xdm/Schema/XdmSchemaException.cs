// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm.Schema;

/// <summary>Thrown if a set of schema documents cannot be read or is not a valid schema.</summary>
public class XdmSchemaException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="XdmSchemaException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public XdmSchemaException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
