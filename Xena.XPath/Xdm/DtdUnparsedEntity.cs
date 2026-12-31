// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>An unparsed entity that a DTD declares (<c>&lt;!ENTITY name SYSTEM "uri" NDATA notation&gt;</c>).</summary>
/// <param name="Name">The name of the entity.</param>
/// <param name="SystemId">The system identifier, resolved against the base URI of the declaration where there is one.</param>
/// <param name="PublicId">The public identifier, <c>null</c> without one.</param>
public sealed record DtdUnparsedEntity(string Name, string SystemId, string? PublicId);
