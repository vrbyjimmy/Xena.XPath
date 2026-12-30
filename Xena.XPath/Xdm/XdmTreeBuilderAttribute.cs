// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>An attribute of an element given to <see cref="XdmTreeBuilder.StartElement"/> (SAX Attributes of phoxtrot).</summary>
/// <param name="Uri">The namespace URI, empty for none.</param>
/// <param name="LocalName">The local name.</param>
/// <param name="QualifiedName">The name as written.</param>
/// <param name="Value">The value.</param>
/// <param name="IdKind">Whether the DTD declares it an ID or a reference.</param>
public readonly record struct XdmTreeBuilderAttribute(string Uri, string LocalName, string QualifiedName, string Value, XdmIdKind IdKind = XdmIdKind.None);
