// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Pattern;

/// <summary>
/// The names the nodes matched by a pattern must have (see XsltPattern.getFinalNames()):
/// every matching node is an element with one of the element names or an attribute with one of the
/// attribute names. Both lists are distinct and unmodifiable; either may be empty.
/// </summary>
public sealed record PatternFinalNames(List<XdmQName> ElementNames, List<XdmQName> AttributeNames)
{ }
