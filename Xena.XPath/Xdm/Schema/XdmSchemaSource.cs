// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm.Schema;

/// <summary>One schema document to compile.</summary>
/// <param name="SystemId">
/// The absolute URI of the document: where it is read from if <paramref name="Text"/> is <c>null</c>, and the base URI
/// of its <c>xs:include</c>/<c>xs:import</c> locations. May be <c>null</c> for inline text.
/// </param>
/// <param name="Text">The document text, or <c>null</c> to read it from the system ID.</param>
public sealed record XdmSchemaSource(string? SystemId, string? Text);
