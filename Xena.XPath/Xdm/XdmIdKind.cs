// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>Whether a node is an ID or a reference to one (phoxtrot EIDKind).</summary>
public enum XdmIdKind
{
    /// <summary>Neither an ID nor a reference to one.</summary>
    None,

    /// <summary>An ID.</summary>
    Id,

    /// <summary>A reference to an ID (IDREF).</summary>
    IdRef,

    /// <summary>A list of references to IDs (IDREFS).</summary>
    IdRefs,
}
