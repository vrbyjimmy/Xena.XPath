// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Conformance.JUnitAssert;

namespace Xena.XPath.Tests.Conformance;

/// <summary>Test class for class QT3Dependencies.</summary>
[TestClass]
public sealed class QT3DependenciesTest
{
    [TestMethod]
    public void TestParseSpecToken()
    {
        AssertEquals(new QT3Dependencies.SpecToken("XP", 31, true), QT3Dependencies.ParseSpecToken("XP31+"));
        AssertEquals(new QT3Dependencies.SpecToken("XQ", 10, false), QT3Dependencies.ParseSpecToken("XQ10"));
        AssertEquals(new QT3Dependencies.SpecToken("XT", 30, true), QT3Dependencies.ParseSpecToken("XT30+"));
        AssertEquals(new QT3Dependencies.SpecToken("XP", 0, false), QT3Dependencies.ParseSpecToken("XP3x"));
    }

    [TestMethod]
    public void TestSpecApplicable()
    {
        // Open-ended tokens up to 3.1 admit the engine
        AssertTrue(QT3Dependencies.IsSpecApplicable("XP31+"));
        AssertTrue(QT3Dependencies.IsSpecApplicable("XP30+"));
        AssertTrue(QT3Dependencies.IsSpecApplicable("XP20+"));
        AssertTrue(QT3Dependencies.IsSpecApplicable("XP10+"));
        // Exact versions only when equal
        AssertTrue(QT3Dependencies.IsSpecApplicable("XP31"));
        AssertFalse(QT3Dependencies.IsSpecApplicable("XP30"));
        AssertFalse(QT3Dependencies.IsSpecApplicable("XP20"));
        // Later versions do not apply
        AssertFalse(QT3Dependencies.IsSpecApplicable("XP40+"));
        // XQuery never applies
        AssertFalse(QT3Dependencies.IsSpecApplicable("XQ10+"));
        AssertFalse(QT3Dependencies.IsSpecApplicable("XQ31"));
        // OR of tokens
        AssertTrue(QT3Dependencies.IsSpecApplicable("XQ10+ XP30+"));
        AssertTrue(QT3Dependencies.IsSpecApplicable("  XQ30+\tXP31+ "));
        // XSLT 3.0 like Go
        AssertTrue(QT3Dependencies.IsSpecApplicable("XT30+"));
        AssertFalse(QT3Dependencies.IsSpecApplicable(""));
    }

    [TestMethod]
    public void TestSkipReason()
    {
        AssertNull(QT3Dependencies.GetSkipReason([]));
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("spec", "XP31+ XQ31+", "")]));
        AssertEquals(QT3Dependencies.SkipSpecInapplicable, QT3Dependencies.GetSkipReason([new QT3Dependency("spec", "XQ10+", "")]));
        // An unsatisfied spec dependency is not a reason to skip
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("spec", "XQ10+", "false")]));
        // Other dependency types are attempted
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "staticTyping", ""), new QT3Dependency("xml-version", "1.1", ""), new QT3Dependency("xsd-version", "1.0", ""), new QT3Dependency("limits", "big_integer", ""), new QT3Dependency("unicode-version", "6.0", "")]));
        AssertEquals("norm-form-not:FULLY-NORMALIZED", QT3Dependencies.GetSkipReason([new QT3Dependency("unicode-normalization-form", "FULLY-NORMALIZED", "false")]));
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("unicode-normalization-form", "NFD", "false")]));
        // XQuery library modules are not claimed; their absence is tested
        AssertEquals("feature-not-claimed:fn-load-xquery-module", QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "fn-load-xquery-module", "true")]));
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "fn-load-xquery-module", "false")]));
        // The harness runs offline
        AssertEquals("feature-not-claimed:remote_http", QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "remote_http", "")]));
        // The port has no XSLT processor: fn:transform is not claimed, its absence is tested
        AssertEquals("feature-not-claimed:fn-transform-XSLT30", QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "fn-transform-XSLT30", "")]));
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "fn-transform-XSLT", "false")]));
        // Nor a schema processor
        AssertEquals("feature-not-claimed:schemaValidation", QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "schemaValidation", "")]));
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("feature", "schemaImport", "false")]));
        // A spec dependency of several tokens admits the engine by any of them
        AssertNull(QT3Dependencies.GetSkipReason([new QT3Dependency("spec", "XQ31+  XP31+", "")]));
        // Test set dependency first in the union
        AssertEquals(QT3Dependencies.SkipSpecInapplicable, QT3Dependencies.GetSkipReason([new QT3Dependency("spec", "XQ30+", ""), new QT3Dependency("spec", "XP31+", "")]));
    }

    [TestMethod]
    public void AValidatedSourceIsNotClaimed()
    {
        var env = QT3CatalogReader.ReadTestSetText("""
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="s">
            <environment name="v"><source role="." file="a.xml" validation="strict"/></environment>
            <environment name="p"><source role="." file="a.xml" validation="skip"/></environment>
            </test-set>
            """, ".").Environments;
        AssertEquals("feature-not-claimed:schemaValidation", QT3Dependencies.GetEnvironmentSkipReason(env["v"]));
        AssertNull(QT3Dependencies.GetEnvironmentSkipReason(env["p"]));
    }
}
