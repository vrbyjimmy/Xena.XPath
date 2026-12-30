// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Spec;

/// <summary>One case of a specification test: an expression and its expected string value, or the expected error code.</summary>
/// <param name="Expr">The expression.</param>
/// <param name="Want">The expected string value of the first item, or null if an error is expected.</param>
/// <param name="Code">The expected error code, or null.</param>
public sealed record SpecCase(string Expr, string? Want, string? Code);
