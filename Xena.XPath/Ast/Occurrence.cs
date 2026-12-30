// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>Occurrence indicator of a sequence type.</summary>
public enum Occurrence
{
    /// <summary>Exactly one (no indicator).</summary>
    One,
    /// <summary><c>?</c></summary>
    ZeroOrOne,
    /// <summary><c>*</c></summary>
    ZeroOrMore,
    /// <summary><c>+</c></summary>
    OneOrMore,
}
