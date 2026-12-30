// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Test of the rarer paths of the JSON functions (xml-to-json of fragments, escapes, refused
/// options) and of the date/time pictures (widths, modifiers, a lone closing bracket).
/// </summary>
[TestClass]
public sealed class FnJsonAndFormatBranchTest
{
    private const string F = "http://www.w3.org/2005/xpath-functions";

    [TestMethod]
    public void TestJsonOptionsAndUris()
    {
        AssertError("FOJS0005", "json-to-xml('{}', map{'validate': true(), 'duplicates': 'retain'})");
        AssertError("FOUT1170", "json-doc('http://[x')");
    }

    [TestMethod]
    public void TestXmlToJsonInputs()
    {
        AssertError("FOJS0006", "xml-to-json(parse-xml('<map xmlns=\"" + F + "\"><number>1</number></map>'))");
        AssertError("FOJS0006", "xml-to-json(parse-xml('<foo xmlns=\"" + F + "\"/>'))");
        AssertError("FOJS0006", "xml-to-json(parse-xml-fragment('<null xmlns=\"" + F + "\"/><null xmlns=\"" + F + "\"/>'))");
        AssertError("FOJS0006", "xml-to-json(parse-xml-fragment('x<null xmlns=\"" + F + "\"/>'))");
        AssertError("FOJS0006", "xml-to-json(parse-xml-fragment(''))");
        AssertError("FOJS0006", "xml-to-json(parse-xml('<a b=\"1\"/>')//@b)");
        Assert.AreEqual("null", EvalString("xml-to-json(parse-xml-fragment(' <null xmlns=\"" + F + "\"/> '))"));
    }

    [TestMethod]
    public void TestParseXmlFragmentProlog()
    {
        Assert.AreEqual("1", EvalString("count(parse-xml-fragment(codepoints-to-string(65279) || '<a/>')/*)"));
        AssertError("FODC0006", "parse-xml-fragment('<?xml version=\"1.0\" <a/>')");
    }

    [TestMethod]
    [DataRow("format-date(xs:date('2020-01-02'), '[D,x]')", "2")]
    [DataRow("format-date(xs:date('2020-01-02'), '[D,*-x]')", "2")]
    [DataRow("format-date(xs:date('2020-01-02'), '[D1a]')", "2")]
    [DataRow("format-time(xs:time('00:10:00'), '[HI]:[m]')", "0:10")]
    [DataRow("format-date(xs:date('2020-01-02'), 'a]b')", "a]b")]
    [DataRow("format-time(xs:time('10:00:00.5'), '[f,3-3]')", "500")]
    public void TestPictures(string expr, string expected)
    {
        Assert.AreEqual(expected, EvalString(expr), expr);
    }
}
