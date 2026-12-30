// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Conformance;

/// <summary>The FOTS <c>catalog.xml</c>.</summary>
public sealed record QT3Catalog(string RootDir, Dictionary<string, QT3Environment> Environments, List<QT3Catalog.TestSetRef> TestSets)
{
    /// <summary>A <c>&lt;test-set name="..." file="..."/&gt;</c>.</summary>
    public sealed record TestSetRef(string Name, string File)
    {}
}
