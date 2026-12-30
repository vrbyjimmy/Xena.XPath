// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Xdm.Schema;

/// <summary>
/// One atomic value of a validated simple value: a whole atomic value, one item of a list value, or
/// the value of the union member that accepted it.
/// </summary>
public sealed record XdmTypedToken(string Lexical, XdmQName BuiltinType, IXdmTypeDefinition Type)
{ }
