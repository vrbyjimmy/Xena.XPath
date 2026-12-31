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

    /// <summary>Initializes a new instance of the <see cref="XdmValidationException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    /// <param name="isDocumentConstraint">
    /// Whether the node fails a constraint on the whole document (ID uniqueness, IDREF targets), which
    /// XSLT validation of a node that is not a document node ignores.
    /// </param>
    public XdmValidationException(string message, Exception innerException, bool isDocumentConstraint = false)
        : base(message, innerException)
    {
        this.IsDocumentConstraint = isDocumentConstraint;
    }

    /// <summary>Gets a value indicating whether the node fails a constraint on the whole document.</summary>
    public bool IsDocumentConstraint { get; }
}
