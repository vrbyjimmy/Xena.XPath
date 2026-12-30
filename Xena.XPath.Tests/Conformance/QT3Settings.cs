// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// The knobs of a QT3 run, read from environment variables (system properties <c>qt3.*</c> of phoxtrot):
/// <list type="bullet">
/// <item><c>QT3_DIR</c> - suite directory (default: the suite of <see cref="QT3Suite"/>, downloaded once)</item>
/// <item><c>QT3_ONLY</c> - run only test sets whose name contains this</item>
/// <item><c>QT3_PROGRESS=true</c> - print every test set as it starts</item>
/// <item><c>QT3_FAILDUMP=true</c> - print a line per failing case (implied by <c>QT3_ONLY</c>)</item>
/// <item><c>QT3_SEQ=true</c> - run the test sets sequentially</item>
/// <item><c>QT3_STRICT_CODE=true</c> - an expected error raised with another error code fails (by default it passes, as FOTS
/// specifies; the mismatches are listed in <c>qt3-code-mismatches.txt</c> either way)</item>
/// <item><c>QT3_CHECK_ACCEPTED=false</c> - do not fail on failing cases not named in the accepted-failures file (the check is on by
/// default)</item>
/// <item><c>QT3_OUT</c> - output directory (default <c>xena-qt3</c> of the temporary folder: the test output can be
/// read-only)</item>
/// <item><c>QT3_ACCEPTED</c> - accepted-failures file (default <see cref="DefaultAcceptedFile"/> of the test output)</item>
/// </list>
/// </summary>
public sealed record QT3Settings(string SuiteDir, string Only, bool Progress, bool FailDump, bool Sequential, bool StrictCode, bool CheckAccepted, string OutDir, string AcceptedFile)
{
    /// <summary>The accepted-failures file, beside the test assembly.</summary>
    public const string DefaultAcceptedFile = "Conformance/qt3-accepted-failures.md";

    /// <summary>Get the catalog file.</summary>
    public string CatalogFile => Path.Combine(this.SuiteDir, "catalog.xml");

    /// <summary>Check whether fail lines are collected.</summary>
    public bool IsCollectFailLines => this.FailDump || this.Only.Length != 0;

    /// <summary>Read the settings from the environment variables.</summary>
    /// <param name="defaultSuiteDir">Gets the suite directory when <c>QT3_DIR</c> is not set.</param>
    public static async Task<QT3Settings> FromEnvironmentAsync(Func<Task<string>> defaultSuiteDir)
    {
        static string? Get(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
        static bool Flag(string name) => "true".Equals(Get(name), StringComparison.OrdinalIgnoreCase);
        var output = AppContext.BaseDirectory;
        return new QT3Settings(
            Get("QT3_DIR") ?? await defaultSuiteDir(),
            Get("QT3_ONLY") ?? string.Empty,
            Flag("QT3_PROGRESS"),
            Flag("QT3_FAILDUMP"),
            Flag("QT3_SEQ"),
            Flag("QT3_STRICT_CODE"),
            !"false".Equals(Get("QT3_CHECK_ACCEPTED"), StringComparison.OrdinalIgnoreCase),
            Get("QT3_OUT") ?? Path.Combine(Path.GetTempPath(), "xena-qt3"),
            Get("QT3_ACCEPTED") ?? Path.Combine(output, DefaultAcceptedFile));
    }
}
