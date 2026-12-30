// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Conformance.JUnitAssert;

namespace Xena.XPath.Tests.Conformance;

/// <summary>Test class for class QT3AcceptedFailures.</summary>
[TestClass]
public sealed class QT3AcceptedFailuresTest
{
    [TestMethod]
    public void TestDocumentedNames()
    {
        var names = QT3AcceptedFailures.GetDocumentedNames("""
                    # Title
                        ### Group
                        `fn-a-1`, `fn-a-2`, `fn-b-3`

                            **Status:** Accepted. Text with `` and a
                        multi-line `not
                            a name`.
                    """);
        AssertEquals(3, names.Count);
        AssertTrue(names.Contains("fn-a-1"));
        AssertTrue(names.Contains("fn-b-3"));
    }

    [TestMethod]
    public void TestOnlyListPositions()
    {
        var names = QT3AcceptedFailures.GetDocumentedNames("""
                    # Title with `qt3.md`
                        Prose with `QT3IT`, `-Dqt3.only=x` and the passing twin `fn-c-1`.
                            ### `fn-d-1`, `fn-d-2`
                        **Status:** As in `other.md`.
                        Two cases, `fn-c-2` and `fn-c-3`, pass.
                            `fn-e-1`, `fn-e-2`, `fn-e-3`.
                            - `fn-f-1`
                            * `fn-f-2`, `fn-f-3`
                        `fn-g-1` passes since the fix.
                    """);
        AssertEquals(new HashSet<string> { "qt3.md", "fn-d-1", "fn-d-2", "fn-e-1", "fn-e-2", "fn-e-3", "fn-f-1", "fn-f-2", "fn-f-3" }, names);
    }

    /// <summary>
    /// The accepted-failures file of the port: the skipped cases it names in its prose are not accepted failures.
    /// </summary>
    [TestMethod]
    public void TestRepositoryFile()
    {
        var qt3 = QT3AcceptedFailures.GetDocumentedNames(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, QT3Settings.DefaultAcceptedFile)));
        AssertFalse(qt3.Contains("K2-DataFunc-6"));
        AssertFalse(qt3.Contains("QT3Test"));
    }

    [TestMethod]
    public void TestUndocumented()
    {
        var documented = QT3AcceptedFailures.GetDocumentedNames("`a` `c`");
        AssertEquals(new List<string> { "b", "d" }, QT3AcceptedFailures.GetUndocumented(documented, ["d", "a", "b", "b", "c"]).ToList());
    }

    [TestMethod]
    public void TestModuleFile()
    {
        // The port's own file exists and accepts no failure
        var file = Path.Combine(AppContext.BaseDirectory, QT3Settings.DefaultAcceptedFile);
        AssertTrue(File.Exists(file));
        AssertEquals(new List<string> { "x" }, QT3AcceptedFailures.GetUndocumented(file, ["x"]).ToList());
    }
}
