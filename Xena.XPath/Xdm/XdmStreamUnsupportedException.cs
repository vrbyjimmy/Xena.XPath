// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Xml;

namespace Xena.XPath.Xdm;

/// <summary>
/// Thrown by XdmStreamReader for a document it does not read incrementally. It is no parse
/// error: XdmParser reads such a document in full. The reader raises it before it returns
/// its first event, so a caller can fall back to the full parse before it has acted on anything.
/// </summary>
public class XdmStreamUnsupportedException : XmlException
{
    /// <summary>Create an exception with a message.</summary>
    public XdmStreamUnsupportedException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with its cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public XdmStreamUnsupportedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
