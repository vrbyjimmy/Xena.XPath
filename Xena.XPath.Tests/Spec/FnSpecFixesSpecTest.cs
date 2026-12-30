// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt <c>internal/xpath/fn_spec_fixes_test.go</c> (commit 04ccada):
/// regression tests for wrong results on valid input, each expectation taken
/// from the F&amp;O 3.1 REC text quoted beside it.
/// </summary>
[TestClass]
public sealed class FnSpecFixesSpecTest
{
    [TestMethod]
    public void ReplaceQFlagLiteralReplacement()
    {
        // §5.6.4: "If the q flag is present, the replacement string is used as
        // is." — with 'i' too, the pattern stays literal as well.
        Run(Ok("replace(\"A.b\", \"a.\", \"\\\", \"iq\")", "\\b"), Ok("replace(\"A.b\", \"a.\", \"$1\", \"iq\")", "$1b"), Ok("replace(\"AxB\", \"a.\", \"z\", \"iq\")", "AxB"), Ok("replace(\"a.b\", \"a.\", \"\\\", \"q\")", "\\b")
);
    }

    [TestMethod]
    public void NamespaceURIForPrefixUndeclaredDefault()
    {
        // §10.2.5: "If $element has no default namespace, the function returns
        // the empty sequence." — xmlns="" undeclares it (the REC's own example).
        Run("<z:a xmlns=\"http://example.org/one\" xmlns:z=\"http://example.org/two\"><b xmlns=\"\"/></z:a>", Ok("count(namespace-uri-for-prefix(\"\", //b))", "0"), Ok("count(namespace-uri-for-prefix((), //b))", "0"), Ok("namespace-uri-for-prefix(\"\", /*)", "http://example.org/one"), Ok("namespace-uri-for-prefix(\"z\", //b)", "http://example.org/two")
);
    }

    [TestMethod]
    public void FormatDateWidthAndDefaults()
    {
        Run(Ok("format-date(xs:date('2002-12-31'), '[FNn,3-3]')", "Tue"),
            // §9.8.4.4: the year IS reduced modulo 10^max-width.
            Ok("format-date(xs:date('2002-12-31'), '[Y,2-2]')", "02"), Ok("format-date(xs:date('2002-12-31'), '[Y01]')", "02")
);
    }

    [TestMethod]
    public void FormatDateDefaultsAndPadding()
    {
        Run(
            // §9.8.4.1 table: the default presentation modifier of F is n.
            Ok("format-date(xs:date('2002-12-31'), '[F]')", "tuesday"),
            // §9.8.4.3: with a width modifier on a decimal digit pattern "The
            // maximum width, if specified, is ignored."
            Ok("format-date(xs:date('2002-12-31'), '[D,1-1]')", "31"), Ok("format-date(xs:date('2002-12-31'), '[M,1-1]')", "12"),
            // §9.8.4.3: "If FN is shorter than the minimum width, then it is
            // padded by appending spaces to the end of the name."
            Ok("format-date(xs:date('2002-12-31'), '[MNn,10]')", "December  ")
);
    }

    [TestMethod]
    public void CurrentDateTimeIsDateTimeStamp()
    {
        // §15.3: fn:current-dateTime() as xs:dateTimeStamp; the operators on it
        // still return plain xs:dateTime.
        Run(Ok("current-dateTime() instance of xs:dateTimeStamp", "true"), Ok("current-dateTime() instance of xs:dateTime", "true"), Ok("adjust-dateTime-to-timezone(current-dateTime(), ()) instance of xs:dateTimeStamp", "false"), Ok("current-dateTime() eq current-dateTime()", "true")
);
    }

    [TestMethod]
    public void CurrentDateTimePlusDurationIsDateTime()
    {
        // §15.3 / §10.8.10: adding a duration to an xs:dateTimeStamp gives a
        // plain xs:dateTime.
        Run(Ok("(current-dateTime() + xs:dayTimeDuration('PT1H')) instance of xs:dateTimeStamp", "false"));
    }

    [TestMethod]
    public void RandomNumberGeneratorFunctionsAnonymous()
    {
        // §4.9.1: next and permute have "name: absent"; §16.1.2 function-name
        // returns () for an anonymous function.
        Run(Ok("count(function-name(random-number-generator()?next))", "0"), Ok("count(function-name(random-number-generator()?permute))", "0"), Ok("function-arity(random-number-generator()?permute)", "1")
);
    }
}
