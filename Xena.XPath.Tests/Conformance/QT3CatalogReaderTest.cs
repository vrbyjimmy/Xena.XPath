// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using static Xena.XPath.Tests.Conformance.JUnitAssert;

namespace Xena.XPath.Tests.Conformance;

/// <summary>Test class for class QT3CatalogReader.</summary>
[TestClass]
public sealed class QT3CatalogReaderTest
{
    private static readonly string Dir = "/suite/fn";

    private static readonly string TestSet = """
        <?xml version="1.0" encoding="UTF-8"?>
        <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="fn-sample">
        <description>Sample</description>
        <dependency type="spec" value="XP31+ XQ31+"/>
        <environment name="local">
        <namespace prefix="a" uri="http://a"/>
        <namespace prefix="" uri="http://default"/>
        <source role="." file="sample/doc.xml" uri="http://www.w3.org/fots/doc.xml" validation="strict">
        <description>ignored</description>
        </source>
        <source role="$in" file="sample/in.xml"/>
        <resource file="sample/t.txt" uri="http://x/t.txt" encoding="iso-8859-1" media-type="text/plain"/>
        <param name="p" select="1 + 1" as="xs:integer" declared="true"/>
        <param name="test:x" xmlns:test="http://test" select="2"/>
        <static-base-uri uri="http://base/"/>
        <collation uri="http://www.w3.org/2013/collation/UCA" default="true"/>
        <decimal-format name="x:df" xmlns:x="http://x" decimal-separator=","/>
        <collection uri="http://coll">
        <source file="sample/c1.xml"/>
        <source file="sample/c2.xml"/>
        </collection>
        <schema uri="http://schema" file="sample/s.xsd"/>
        <context-item select="'London'"/>
        </environment>
        <test-case name="case-1">
        <description>desc</description>
        <created by="x" on="2020-01-01"/>
        <environment ref="local"/>
        <dependency type="feature" value="staticTyping" satisfied="false"/>
        <test>1 + 1</test>
        <result>
        <any-of>
        <assert-eq>2</assert-eq>
        <error code="XPTY0004"/>
        </any-of>
        </result>
        </test-case>
        <test-case name="case-2">
        <environment>
        <source role="." file="inline.xml"/>
        </environment>
        <test><![CDATA[<a/> < 3]]></test>
        <result>
        <assert-xml ignore-prefixes="true"><![CDATA[<x:a xmlns:x="http://x"/>]]></assert-xml>
        </result>
        </test-case>
        <test-case name="case-3">
        <test file="case3.xq"/>
        <result>
        <assert-string-value normalize-space="true">  a  b </assert-string-value>
        </result>
        </test-case>
        <test-case name="case-4">
        <test>()</test>
        <result/>
        </test-case>
        </test-set>
        """;

    [TestMethod]
    public void TestReadTestSet()
    {
        var set = QT3CatalogReader.ReadTestSetText(global::Xena.XPath.Numerics.JavaText.Strip(TestSet), Dir);
        AssertEquals("fn-sample", set.Name);
        AssertEquals(Dir, set.Dir);
        AssertEquals(1, set.Dependencies .Count);
        AssertEquals(new QT3Dependency("spec", "XP31+ XQ31+", ""), set.Dependencies[0]);

        var env = set.Environments ["local"];
        AssertNotNull(env);
        AssertFalse(env.IsReference);
        AssertEquals(Dir, env.BaseDir);
        AssertEquals(2, env.AllNamespaces .Count);
        AssertEquals(new QT3Environment.Namespace("", "http://default"), env.AllNamespaces [1]);
        AssertEquals(2, env.AllSources .Count);
        AssertEquals(new QT3Environment.Source(".", "sample/doc.xml", "http://www.w3.org/fots/doc.xml", "strict"), env.AllSources[0]);
        AssertEquals("$in", env.AllSources [1].Role);
        AssertEquals(new QT3Environment.Resource("sample/t.txt", "http://x/t.txt", "iso-8859-1", "text/plain"), env.AllResources[0]);
        AssertEquals(new QT3Environment.Param("p", "", "1 + 1", "xs:integer", "true"), env.AllParams[0]);
        // The prefix is bound on the param element itself
        AssertEquals(new QT3Environment.Param("test:x", "http://test", "2", "", ""), env.AllParams [1]);
        AssertEquals("http://base/", env.StaticBaseUri);
        AssertEquals(new QT3Environment.Collation("http://www.w3.org/2013/collation/UCA", true), env.AllCollations[0]);
        AssertEquals(",", env.AllDecimalFormats[0] .Attributes["decimal-separator"]);
        AssertEquals("x:df", env.AllDecimalFormats[0] .Attributes["name"]);
        AssertEquals("http://coll", env.AllCollections[0] .Uri);
        AssertEquals(2, env.AllCollections[0] .Sources .Count);
        AssertEquals(new QT3Environment.Schema("http://schema", "sample/s.xsd"), env.AllSchemas[0]);
        AssertEquals("'London'", env.ContextItemSelect);

        AssertEquals(4, set.TestCases .Count);

        var case1 = set.TestCases [0];
        AssertEquals("case-1", case1.Name);
        AssertNotNull(case1.Environment);
        AssertTrue(case1.Environment! .IsReference);
        AssertEquals("local", case1.Environment .Ref);
        AssertEquals(1, case1.Dependencies .Count);
        AssertFalse(case1.Dependencies[0] .IsSatisfied);
        AssertEquals("1 + 1", case1.TestExpr);
        AssertEquals("", case1.TestFile);
        var anyOf = case1.Result;
        AssertNotNull(anyOf);
        AssertEquals("any-of", anyOf!.Kind);
        AssertEquals(2, anyOf.Children.Count);
        AssertEquals("assert-eq", anyOf.Children[0].Kind);
        AssertEquals("2", anyOf.Children[0].Value);
        AssertEquals("error", anyOf.Children[1].Kind);
        AssertEquals("XPTY0004", anyOf.Children[1].GetAttribute("code"));

        var case2 = set.TestCases [1];
        AssertNotNull(case2.Environment);
        AssertFalse(case2.Environment! .IsReference);
        AssertEquals(Dir, case2.Environment .BaseDir);
        AssertEquals("inline.xml", case2.Environment .AllSources[0] .File);
        AssertEquals("<a/> < 3", case2.TestExpr);
        AssertEquals("assert-xml", case2.Result! .Kind);
        AssertEquals("true", case2.Result .GetAttribute("ignore-prefixes"));
        AssertEquals("<x:a xmlns:x=\"http://x\"/>", case2.Result .Value);
        AssertEquals("", case2.Result .GetAttribute("file"));

        var case3 = set.TestCases [2];
        AssertNull(case3.Environment);
        AssertEquals("case3.xq", case3.TestFile);
        AssertEquals("  a  b ", case3.Result! .Value);

        AssertNull(set.TestCases [3].Result);
    }

    [TestMethod]
    public void TestReadCatalog()
    {
        var catalogText = """
            <catalog xmlns="http://www.w3.org/2010/09/qt-fots-catalog" test-suite="FOTS" version="3.1">
            <environment name="empty"/>
            <environment name="works">
            <source role="." file="docs/works.xml"/>
            </environment>
            <test-set name="fn-abs" file="fn/abs.xml"/>
            <test-set name="op-add" file="op/add.xml"/>
            </catalog>
            """;
        var root = "/suite";
        var catalog = QT3CatalogReader.ReadCatalog(new StringReader(catalogText), null, root);
        AssertEquals(root, catalog.RootDir);
        AssertEquals(2, catalog.Environments .Count);
        AssertTrue(catalog.Environments ["empty"].AllSources.Count == 0);
        AssertEquals(root, catalog.Environments ["works"].BaseDir);
        AssertEquals(2, catalog.TestSets .Count);
        AssertEquals(new QT3Catalog.TestSetRef("op-add", "op/add.xml"), catalog.TestSets [1]);
    }

    [TestMethod]
    public void TestAssertionDepthLimit()
    {
        var limit = QT3CatalogReader.MaxAssertionDepth;
        var allowed = string.Concat(Enumerable.Repeat("<all-of>", limit - 1)) + "<assert-true/>" + string.Concat(Enumerable.Repeat("</all-of>", limit - 1));
        var tooDeep = string.Concat(Enumerable.Repeat("<all-of>", limit)) + "<assert-true/>" + string.Concat(Enumerable.Repeat("</all-of>", limit));
        var set = """
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="s">
            <test-case name="c"><test>true()</test><result>{0}</result></test-case>
            </test-set>
            """;
        AssertNotNull(QT3CatalogReader.ReadTestSetText(string.Format(CultureInfo.InvariantCulture, set, allowed), ".").TestCases [0].Result);
        try
        {
            QT3CatalogReader.ReadTestSetText(string.Format(CultureInfo.InvariantCulture, set, tooDeep), ".");
            Assert.Fail();
        }
        catch (IOException ex)
        {
            AssertTrue(ex.Message .Contains("nested deeper"));
        }
    }
}
