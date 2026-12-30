// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Conformance;

/// <summary>A FOTS test-set file.</summary>
public sealed record QT3TestSet(string Name, string Dir, List<QT3Dependency> Dependencies, Dictionary<string, QT3Environment> Environments, List<QT3TestCase> TestCases)
{}
