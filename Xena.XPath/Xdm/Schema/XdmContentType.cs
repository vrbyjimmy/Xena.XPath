// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm.Schema;

/// <summary>The content type of a schema type definition. A simple type has simple content.</summary>
public enum XdmContentType
{
    /// <summary>Empty content.</summary>
    Empty,
    /// <summary>Simple content.</summary>
    Simple,
    /// <summary>Element-only content.</summary>
    ElementOnly,
    /// <summary>Mixed content.</summary>
    Mixed
}
