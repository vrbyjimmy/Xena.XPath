// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using static Xena.XPath.Tests.Conformance.JUnitAssert;

namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// Test class for class QT3AssertionChecker, with a fake evaluator in
/// place of the engine.
/// </summary>
[TestClass]
public sealed class QT3AssertionCheckerTest
{
    private static readonly XdmSequence True = XdmSequence.Of(XdmAtomic.True);
    private static readonly XdmSequence False = XdmSequence.Of(XdmAtomic.False);
    private static readonly XPathException Error = new XPathException("FOAR0001", "Division by zero");

    /// <summary>Fake engine: answers fixed expressions, fails on anything else.</summary>
    private sealed class FakeEvaluator : IQT3Evaluator
    {
        private readonly Dictionary<string, XdmSequence> answers = new();

        internal List<string> Seen { get; } = [];

        internal Dictionary<XdmQName, XdmSequence> LastVars { get; private set; } = [];

        /// <summary>Gets or sets whether serialize($result) raises SEPM0004.</summary>
        internal bool SerializationError { get; init; }

        internal FakeEvaluator Answer(string expr, XdmSequence result)
        {
            this.answers[expr] = result;
            return this;
        }

        public XdmSequence Evaluate(string expr, Dictionary<XdmQName, XdmSequence> extraVars)
        {
            if (this.SerializationError && "serialize($result)".Equals(expr))
                throw new XPathException("SEPM0004", "Not serialisable");
            this.Seen.Add(expr);
            this.LastVars = extraVars;
            return this.answers.GetValueOrDefault(expr) ?? throw new XPathException("XPST0003", "Fake cannot evaluate " + expr);
        }
    }

    private static QT3Assertion A(string kind, string value, params QT3Assertion[] children)
    {
        return new QT3Assertion(kind, new(), value, new(children));
    }

    private static QT3Assertion A(string kind, string value, string attrName, string attrValue)
    {
        var attrs = new OrderedDictionary<string, string>();
        attrs.Add(attrName, attrValue);
        return new QT3Assertion(kind, attrs, value, new());
    }

    private static QT3AssertionChecker Checker(IQT3Evaluator eval)
    {
        return new QT3AssertionChecker(eval, ".");
    }

    private static XdmSequence Str(string s)
    {
        return XdmSequence.Of(XdmAtomic.String(s));
    }

    [TestMethod]
    public void TestEffectiveBooleanValue()
    {
        AssertSame(false, QT3AssertionChecker.GetEffectiveBooleanValue(XdmSequence.Empty));
        AssertSame(true, QT3AssertionChecker.GetEffectiveBooleanValue(True));
        AssertSame(false, QT3AssertionChecker.GetEffectiveBooleanValue(False));
        AssertSame(true, QT3AssertionChecker.GetEffectiveBooleanValue(Str("a")));
        AssertSame(false, QT3AssertionChecker.GetEffectiveBooleanValue(Str("")));
        AssertSame(true, QT3AssertionChecker.GetEffectiveBooleanValue(XdmSequence.Of(XdmAtomic.Integer(3))));
        AssertSame(false, QT3AssertionChecker.GetEffectiveBooleanValue(XdmSequence.Of(XdmAtomic.Integer(0))));
        AssertSame(false, QT3AssertionChecker.GetEffectiveBooleanValue(XdmSequence.Of(XdmAtomic.Double(double.NaN))));
        var text = IXdmNode.CreateText("x");
        AssertSame(true, QT3AssertionChecker.GetEffectiveBooleanValue(XdmSequence.Of(text, XdmAtomic.True)));
        // Two atomic values: FORG0006
        AssertNull(QT3AssertionChecker.GetEffectiveBooleanValue(XdmSequence.Of(XdmAtomic.True, XdmAtomic.True)));
    }

    [TestMethod]
    public void TestError()
    {
        var checker = Checker(new FakeEvaluator());
        // FOTS: any error passes, a wrong code is only noted
        AssertEquals(QT3Outcome.PassWithNote(QT3Outcome.NoteErrorCode), checker.Check(A("error", "", "code", "XPTY0004"), null, Error));
        AssertSame(QT3Outcome.Pass(), checker.Check(A("error", "", "code", "FOAR0001"), null, Error));
        AssertSame(QT3Outcome.Pass(), checker.Check(A("error", "", "code", "*"), null, Error));
        AssertEquals(QT3Outcome.Fail("error"), checker.Check(A("error", "", "code", "FOAR0001"), True, null));
        // Every value assertion fails inconclusively when the test raised an error
        AssertEquals(QT3Outcome.FailInconclusive("errored:FOAR0001"), checker.Check(A("assert-true", ""), null, Error));
        AssertEquals(QT3Outcome.FailInconclusive("errored:FOAR0001"), checker.Check(A("assert-eq", "1"), null, Error));
        // An unknown kind is a harness failure, not a skip
        AssertEquals(QT3Outcome.FailInconclusive("harness:unknown:assert-foo"), checker.Check(A("assert-foo", ""), null, Error));
        AssertEquals(QT3Outcome.FailInconclusive("harness:unknown:assert-foo"), checker.Check(A("assert-foo", ""), True, null));
    }

    [TestMethod]
    public void TestStrictErrorCode()
    {
        var strict = new QT3AssertionChecker(new FakeEvaluator(), ".", true);
        AssertSame(QT3Outcome.Pass(), strict.Check(A("error", "", "code", "FOAR0001"), null, Error));
        AssertSame(QT3Outcome.Pass(), strict.Check(A("error", "", "code", "*"), null, Error));
        AssertEquals(QT3Outcome.Fail(QT3Outcome.NoteErrorCode), strict.Check(A("error", "", "code", "XPTY0004"), null, Error));
        // any-of(error XPTY0004, assert-true) on FOAR0001: no child passes
        AssertTrue(strict.Check(A("any-of", "", A("error", "", "code", "XPTY0004"), A("assert-true", "")), null, Error)
                                              .IsFail);
    }

    [TestMethod]
    public void TestErrorCodeMatching()
    {
        AssertTrue(QT3AssertionChecker.IsErrorCodeMatching("", Error));
        AssertTrue(QT3AssertionChecker.IsErrorCodeMatching(" * ", Error));
        AssertTrue(QT3AssertionChecker.IsErrorCodeMatching("FOAR0001", Error));
        AssertTrue(QT3AssertionChecker.IsErrorCodeMatching("Q{http://www.w3.org/2005/xqt-errors}FOAR0001", Error));
        AssertFalse(QT3AssertionChecker.IsErrorCodeMatching("FOAR0002", Error));
        AssertFalse(QT3AssertionChecker.IsErrorCodeMatching("Q{}FOAR0001", Error));
        var user = new XPathException(new XdmQName("urn:x", "E1", "x"), "user", null);
        AssertTrue(QT3AssertionChecker.IsErrorCodeMatching("Q{urn:x}E1", user));
        AssertFalse(QT3AssertionChecker.IsErrorCodeMatching("E1", user));
        AssertTrue(QT3AssertionChecker.IsSerializationError(new XPathException("SEPM0004", "x")));
        AssertFalse(QT3AssertionChecker.IsSerializationError(Error));
    }

    [TestMethod]
    public void TestNativeAssertions()
    {
        var checker = Checker(new FakeEvaluator());
        AssertTrue(checker.Check(A("assert-true", ""), True, null).IsPass);
        AssertEquals(QT3Outcome.Fail("assert-true"), checker.Check(A("assert-true", ""), False, null));
        // "$result eq true()" is a type error for a string
        AssertEquals(QT3Outcome.Fail("assert-true"), checker.Check(A("assert-true", ""), Str("true"), null));
        AssertTrue(checker.Check(A("assert-false", ""), False, null).IsPass);
        AssertEquals(QT3Outcome.Fail("assert-false"), checker.Check(A("assert-false", ""), XdmSequence.Of(XdmAtomic.False, XdmAtomic.False), null));
        AssertTrue(checker.Check(A("assert-empty", ""), XdmSequence.Empty, null).IsPass);
        AssertEquals(QT3Outcome.Fail("assert-empty"), checker.Check(A("assert-empty", ""), True, null));
        AssertTrue(checker.Check(A("assert-count", " 2 "), XdmSequence.Of(XdmAtomic.True, XdmAtomic.False), null)
                                                .IsPass);
        AssertEquals(QT3Outcome.Fail("assert-count"), checker.Check(A("assert-count", "1"), XdmSequence.Empty, null));
        AssertEquals(QT3Outcome.FailInconclusive("count-eval"), checker.Check(A("assert-count", "x"), XdmSequence.Empty, null));
    }

    [TestMethod]
    public void TestEngineAssertions()
    {
        var result = XdmSequence.Of(XdmAtomic.Integer(2));
        var eval = new FakeEvaluator().Answer("$result eq (2)", True)
                                                                                                        .Answer("$result eq (3)", False)
                                                                                                        .Answer("deep-equal($result, (2))", True)
                                                                                                        .Answer("$result instance of xs:integer", True)
                                                                                                        .Answer("$result instance of xs:string", False)
                                                                                                        .Answer("$result = 2", True)
                                                                                                        .Answer("string-join(for $r in $result return string($r), ' ')", Str("  2 \n x "));
        var checker = Checker(eval);
        AssertTrue(checker.Check(A("assert-eq", "2"), result, null).IsPass);
        // $result is bound for the engine
        AssertSame(result, eval.LastVars[QT3AssertionChecker.ResultVar]);
        AssertEquals(QT3Outcome.Fail("assert-eq"), checker.Check(A("assert-eq", "3"), result, null));
        AssertEquals(QT3Outcome.FailInconclusive("eq-eval"), checker.Check(A("assert-eq", "4"), result, null));
        AssertTrue(checker.Check(A("assert-deep-eq", "2"), result, null).IsPass);
        AssertTrue(checker.Check(A("assert-type", " xs:integer\n"), result, null).IsPass);
        AssertEquals(QT3Outcome.Fail("assert-type"), checker.Check(A("assert-type", "xs:string"), result, null));
        AssertEquals(QT3Outcome.FailInconclusive("type-parse"), checker.Check(A("assert-type", "xs:foo"), result, null));
        AssertTrue(checker.Check(A("assert", "$result = 2"), result, null).IsPass);
        AssertEquals(QT3Outcome.FailInconclusive("assert-eval"), checker.Check(A("assert", "$result = 3"), result, null));

        AssertEquals(QT3Outcome.Fail("assert-string-value"), checker.Check(A("assert-string-value", "2 x"), result, null));
        AssertTrue(checker.Check(A("assert-string-value", " 2  x", "normalize-space", "true"), result, null)
                                                .IsPass);
        AssertTrue(checker.Check(A("assert-string-value", "  2 \n x "), result, null).IsPass);
    }

    [TestMethod]
    public void TestCombinators()
    {
        var checker = Checker(new FakeEvaluator());
        var @true = A("assert-true", "");
        var empty = A("assert-empty", "");
        var unknown = A("assert-foo", "");
        AssertTrue(checker.Check(A("all-of", "", @true, A("assert-count", "1")), True, null).IsPass);
        AssertEquals(QT3Outcome.Fail("assert-empty"), checker.Check(A("all-of", "", @true, empty), True, null));
        AssertTrue(checker.Check(A("any-of", "", empty, @true), True, null).IsPass);
        AssertEquals(QT3Outcome.Fail("any-of"), checker.Check(A("any-of", "", empty), True, null));
        // A child that cannot be evaluated does not turn a failing any-of into a
        // skip
        AssertEquals(QT3Outcome.FailInconclusive("any-of"), checker.Check(A("any-of", "", empty, unknown), True, null));
        AssertTrue(checker.Check(A("any-of", "", @true, A("error", "")), null, Error).IsPass);
        AssertTrue(checker.Check(A("not", "", empty), True, null).IsPass);
        AssertEquals(QT3Outcome.Fail("not"), checker.Check(A("not", "", @true), True, null));
        // not(error) passes when the test succeeds
        AssertTrue(checker.Check(A("not", "", A("error", "")), True, null).IsPass);
        // not(assert-true) does not pass because the test raised an error
        AssertEquals(QT3Outcome.FailInconclusive("not:errored:FOAR0001"), checker.Check(A("not", "", @true), null, Error));
        // not over an assertion that cannot be evaluated
        AssertEquals(QT3Outcome.FailInconclusive("not:assert-eval"), checker.Check(A("not", "", A("assert", "unknown()")), True, null));
        AssertEquals(QT3Outcome.FailInconclusive("not:harness:unknown:assert-foo"), checker.Check(A("not", "", unknown), True, null));
        AssertEquals(QT3Outcome.FailInconclusive("harness:not-children"), checker.Check(A("not", ""), True, null));
    }

    [TestMethod]
    public void TestCombineAnyOf()
    {
        var skip = QT3Outcome.Skip("s");
        var fail = QT3Outcome.Fail("f");
        // Only skipped children: a skip
        AssertEquals(skip, QT3AssertionChecker.CombineAnyOf([skip, QT3Outcome.Skip("t")]));
        // A skipped child among failing ones: a fail, never a skip
        AssertEquals(QT3Outcome.FailInconclusive("any-of"), QT3AssertionChecker.CombineAnyOf([skip, fail]));
        AssertEquals(QT3Outcome.Fail("any-of"), QT3AssertionChecker.CombineAnyOf([fail, fail]));
        AssertSame(QT3Outcome.Pass(), QT3AssertionChecker.CombineAnyOf([skip, fail, QT3Outcome.Pass()]));
    }

    [TestMethod]
    public void TestNegate()
    {
        AssertSame(QT3Outcome.Pass(), QT3AssertionChecker.Negate(QT3Outcome.Fail("x")));
        AssertEquals(QT3Outcome.Fail("not"), QT3AssertionChecker.Negate(QT3Outcome.Pass()));
        AssertEquals(QT3Outcome.Fail("not"), QT3AssertionChecker.Negate(QT3Outcome.PassWithNote(QT3Outcome.NoteErrorCode)));
        AssertEquals(QT3Outcome.FailInconclusive("not:s"), QT3AssertionChecker.Negate(QT3Outcome.Skip("s")));
        AssertEquals(QT3Outcome.FailInconclusive("not:e"), QT3AssertionChecker.Negate(QT3Outcome.FailInconclusive("e")));
    }

    [TestMethod]
    public void TestSerializationAssertions()
    {
        var result = XdmSequence.Of(IXdmNode.CreateText("ignored by the fake"));
        var eval = new FakeEvaluator().Answer("serialize($result)", Str("<a xmlns:p='urn:p' p:x='1' y='2'>t</a>"))
                                                                                                        .Answer("matches($qt3-s, $qt3-p, $qt3-f)", True);
        var checker = Checker(eval);
        AssertTrue(checker.Check(A("assert-xml", "<a y=\"2\" xmlns:p='urn:p' p:x=\"1\">t</a>"), result, null)
                                                .IsPass);
        AssertTrue(checker.Check(A("assert-serialization", "<a y='2' xmlns:p='urn:p' p:x='1'>t</a>"), result, null)
                                                .IsPass);
        AssertEquals(QT3Outcome.Fail("assert-xml"), checker.Check(A("assert-xml", "<a y='2' xmlns:q='urn:p' q:x='1'>t</a>"), result, null));
        AssertTrue(checker.Check(A("assert-xml", "<a y='2' xmlns:q='urn:p' q:x='1'>t</a>", "ignore-prefixes", "true"), result, null)
                                                .IsPass);
        AssertEquals(QT3Outcome.FailInconclusive("xml-file"), checker.Check(A("assert-xml", "", "file", "does-not-exist.xml"), result, null));

        AssertTrue(checker.Check(A("serialization-matches", "^<a"), result, null).IsPass);
        AssertEquals("^<a", ((XdmAtomic)eval.LastVars[new XdmQName("qt3-p")].First).StringValue);
        // Serialising succeeds, so assert-serialization-error fails
        AssertEquals(QT3Outcome.Fail("assert-serialization-error"), checker.Check(A("assert-serialization-error", "", "code", "SEPM0004"), result, null));

        // An engine whose serialisation raises a non-serialization error
        var noSer = Checker(new FakeEvaluator());
        AssertEquals(QT3Outcome.Fail("serialization-error-code"), noSer.Check(A("assert-serialization-error", "", "code", "SEPM0004"), result, null));
        AssertEquals(QT3Outcome.FailInconclusive("serialize"), noSer.Check(A("assert-xml", "<a/>"), result, null));
        AssertEquals(QT3Outcome.FailInconclusive("serialize"), noSer.Check(A("serialization-matches", "a"), result, null));

        // An engine whose serialisation raises a serialization error
        var serErr = new FakeEvaluator { SerializationError = true };
        AssertSame(QT3Outcome.Pass(), Checker(serErr).Check(A("assert-serialization-error", "", "code", "SEPM0004"), result, null));
        AssertEquals(QT3Outcome.PassWithNote(QT3Outcome.NoteErrorCode), Checker(serErr).Check(A("assert-serialization-error", "", "code", "SERE0014"), result, null));
        AssertEquals(QT3Outcome.Fail(QT3Outcome.NoteErrorCode), new QT3AssertionChecker(serErr, ".", true).Check(A("assert-serialization-error", "", "code", "SERE0014"), result, null));
    }

    [TestMethod]
    public void TestPermutation()
    {
        var eval = new FakeEvaluator();
        var checker = Checker(eval);
        AssertEquals(QT3Outcome.FailInconclusive("permutation-eval"), checker.Check(A("assert-permutation", "1, 2"), XdmSequence.Empty, null));
        AssertTrue(eval.Seen[^1] .StartsWith("let $e := (1, 2) return count($result) eq count($e)", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TestNormalizeSpace()
    {
        AssertEquals("a b c", QT3AssertionChecker.NormalizeSpace("\n a \t b\r\nc  "));
        AssertEquals("", QT3AssertionChecker.NormalizeSpace("   "));
    }
}
