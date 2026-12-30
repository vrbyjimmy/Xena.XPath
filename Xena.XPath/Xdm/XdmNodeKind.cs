// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>The kinds of the nodes of the XDM (phoxtrot ENodeKind).</summary>
public enum XdmNodeKind
{
    /// <summary>A document node.</summary>
    Document,

    /// <summary>An element node.</summary>
    Element,

    /// <summary>An attribute node.</summary>
    Attribute,

    /// <summary>A text node.</summary>
    Text,

    /// <summary>A comment node.</summary>
    Comment,

    /// <summary>A processing instruction node.</summary>
    ProcessingInstruction,

    /// <summary>A namespace node.</summary>
    Namespace,
}
