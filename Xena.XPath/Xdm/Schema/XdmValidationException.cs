// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm.Schema;

/// <summary>A node is not valid against its schema type.</summary>
public sealed class XdmValidationException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="XdmValidationException"/> class.</summary>
    /// <param name="message">The message.</param>
    public XdmValidationException(string message)
        : base(message)
    {
    }
}
