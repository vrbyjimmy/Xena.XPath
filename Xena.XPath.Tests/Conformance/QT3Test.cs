// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// Runs the W3C QT3 (FOTS) suite against the engine and prints the summary (port of phoxtrot's <c>QT3IT</c>). The suite
/// is downloaded on the first run (<see cref="QT3Suite"/>; <c>QT3_DIR</c> names another copy). A failing case that is
/// not named in the accepted-failures file (<see cref="QT3Settings.DefaultAcceptedFile"/>) fails the test.
/// </summary>
[TestClass]
public sealed class QT3Test
{
    /// <summary>The whole suite passes but for the accepted failures.</summary>
    [TestMethod]
    [Timeout(60 * 60 * 1000, CooperativeCancellation = true)]
    public async Task TheQT3SuitePasses()
    {
        var settings = await QT3Settings.FromEnvironmentAsync(QT3Suite.GetDirectoryAsync);
        var result = new QT3Runner(settings).RunAndReport();
        Assert.AreEqual(0, result.LoadErrorCount, "test sets that could not be read: see the summary");
        if (settings.CheckAccepted)
        {
            var missing = QT3AcceptedFailures.GetUndocumented(settings.AcceptedFile, result.FailNames);
            Assert.IsEmpty(missing, "undocumented failures: fix them, or add them with a reason to " + settings.AcceptedFile + ": " + string.Join(", ", missing));
        }
    }
}
