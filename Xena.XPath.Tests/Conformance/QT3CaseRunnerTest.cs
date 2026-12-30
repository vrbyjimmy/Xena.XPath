// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Conformance.JUnitAssert;

namespace Xena.XPath.Tests.Conformance;

/// <summary>Test class for class QT3CaseRunner.</summary>
[TestClass]
public sealed class QT3CaseRunnerTest
{
    private static readonly string Dir = Path.GetFullPath("target/does-not-exist");

    private static QT3CaseRunner. CaseResult RunImpl(QT3CaseRunner runner, QT3TestCase @case, List<QT3Dependency> allDeps)
    {
        var env = @case.Environment != null ? @case.Environment : new QT3Environment("", "", Dir);
        return runner.Run(@case, allDeps, env, Dir, new QT3DocumentCache());
    }

    private static QT3CaseRunner. CaseResult RunImpl(QT3CaseRunner runner, QT3TestCase @case)
    {
        return RunImpl(runner, @case, new());
    }

    [TestMethod]
    public void TestHarnessFailures()
    {
        var set = QT3CatalogReader.ReadTestSetText("""
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="s">
            <test-case name="no-assert"><test>1</test><result/></test-case>
            <test-case name="no-file"><test file="missing.xq"/><result><assert-true/></result></test-case>
            </test-set>
            """, Dir);
        var runner = new QT3CaseRunner(DateTimeOffset.Now);
        // Neither is a skip any more: a broken case must be fixed or documented
        AssertEquals(QT3Outcome.FailInconclusive("harness:no-assertion"), RunImpl(runner, set.TestCases [0]).Outcome);
        AssertEquals(QT3Outcome.FailInconclusive("harness:test-file"), RunImpl(runner, set.TestCases [1]).Outcome);
    }

    [TestMethod]
    public void TestParams()
    {
        var set = QT3CatalogReader.ReadTestSetText("""
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="s">
            <test-case name="as-ok">
            <environment><param name="d" as="xs:date" select="xs:date('2003-12-07')" declared="true"/></environment>
            <test>$d instance of xs:date</test><result><assert-true/></result>
            </test-case>
            <test-case name="as-mismatch">
            <environment><param name="d" as="xs:date" select="'2003-12-07'"/></environment>
            <test>1</test><result><error code="*"/></result>
            </test-case>
            <test-case name="select-error">
            <environment><param name="d" select="1 div 0"/></environment>
            <test>1</test><result><error code="*"/></result>
            </test-case>
            </test-set>
            """, Dir);
        var runner = new QT3CaseRunner(DateTimeOffset.Now);
        AssertTrue(RunImpl(runner, set.TestCases [0]).Outcome .IsPass);
        // A param that does not match its type, or does not evaluate, must not
        // stay unbound (where an expected error would then pass)
        var mismatch = RunImpl(runner, set.TestCases [1]);
        AssertEquals(QT3Outcome.FailInconclusive("harness:param"), mismatch.Outcome);
        AssertTrue(mismatch.Got.Contains("does not match"));
        AssertEquals(QT3Outcome.FailInconclusive("harness:param"), RunImpl(runner, set.TestCases [2]).Outcome);
    }

    [TestMethod]
    public void TestParamDeclaredTypeUnderStaticTyping()
    {
        var set = QT3CatalogReader.ReadTestSetText("""
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="s">
            <dependency type="feature" value="staticTyping"/>
            <test-case name="empty-declared">
            <environment><param name="p" as="xs:integer*" select="()"/></environment>
            <test>$p</test><result><assert-empty/></result>
            </test-case>
            <test-case name="empty-undeclared">
            <environment><param name="p" select="()"/></environment>
            <test>$p</test><result><error code="XPST0005"/></result>
            </test-case>
            <test-case name="wider-declared">
            <environment><param name="p" as="item()*" select="1"/></environment>
            <test>$p + 1</test><result><error code="XPTY0004"/></result>
            </test-case>
            <test-case name="wider-undeclared">
            <environment><param name="p" select="1"/></environment>
            <test>$p + 1</test><result><assert-eq>2</assert-eq></result>
            </test-case>
            </test-set>
            """, Dir);
        var runner = new QT3CaseRunner(DateTimeOffset.Now, true);
        // The declared type is the static type: an empty value is no XPST0005
        // and a wider type than the value's raises the static type error
        foreach (var @case in set.TestCases)
            AssertEquals(@case.Name, QT3Outcome.Pass(), RunImpl(runner, @case, set.Dependencies).Outcome);
    }

    [TestMethod]
    public void TestStrictCode()
    {
        var set = QT3CatalogReader.ReadTestSetText("""
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="s">
            <test-case name="wrong-code"><test>1 div 0</test><result><error code="XPTY0004"/></result></test-case>
            <test-case name="right-code"><test>1 div 0</test><result><error code="FOAR0001"/></result></test-case>
            </test-set>
            """, Dir);
        AssertEquals(QT3Outcome.PassWithNote(QT3Outcome.NoteErrorCode), RunImpl(new QT3CaseRunner(DateTimeOffset.Now), set.TestCases [0]).Outcome);
        var strict = new QT3CaseRunner(DateTimeOffset.Now, true);
        AssertEquals(QT3Outcome.Fail(QT3Outcome.NoteErrorCode), RunImpl(strict, set.TestCases [0]).Outcome);
        AssertTrue(RunImpl(strict, set.TestCases [1]).Outcome .IsPass);
    }
}
