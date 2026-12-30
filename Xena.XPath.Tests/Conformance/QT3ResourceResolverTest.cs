// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Context;
using Xena.XPath.Xdm;

using static Xena.XPath.Tests.Conformance.JUnitAssert;

namespace Xena.XPath.Tests.Conformance;

/// <summary>Test class for class QT3ResourceResolver.</summary>
[TestClass]
public sealed class QT3ResourceResolverTest
{
    private readonly string tmp = Directory.CreateTempSubdirectory("qt3-resolver-").FullName;

    [TestCleanup]
    public void DeleteTemporaryFolder() => Directory.Delete(this.tmp, recursive: true);

    [TestMethod]
    public void TestDecodeText()
    {
        var utf8 = Encoding.UTF8.GetBytes("äb");
        AssertEquals("äb", QT3ResourceResolver.DecodeText(utf8, null, null));
        // Declared ISO-8859-1 wins
        AssertEquals("Ã¤b", QT3ResourceResolver.DecodeText(utf8, "ISO-8859-1", null));
        // Requested encoding when there is no BOM
        AssertEquals("Ã¤b", QT3ResourceResolver.DecodeText(utf8, null, "iso-8859-1"));
        // BOMs
        AssertEquals("ab", QT3ResourceResolver.DecodeText([0xfe, 0xff, 0, (byte)'a', 0, (byte)'b'], null, null));
        AssertEquals("ab", QT3ResourceResolver.DecodeText([0xff, 0xfe, (byte)'a', 0, (byte)'b', 0], null, null));
        AssertEquals("ab", QT3ResourceResolver.DecodeText([0xef, 0xbb, 0xbf, (byte)'a', (byte)'b'], null, "iso-8859-1"));
        // Malformed UTF-8 is unavailable
        AssertNull(QT3ResourceResolver.DecodeText([(byte)'a', 0xc3], null, null));
    }

    [TestMethod]
    public void TestResolve()
    {
        var dir = this.tmp;
        Directory.CreateDirectory(Path.Combine(dir, "sub"));
        File.WriteAllText(Path.Combine(dir, "sub/doc.xml"), "<doc>1</doc>");
        File.WriteAllText(Path.Combine(dir, "sub/other.xml"), "<other/>");
        File.WriteAllText(Path.Combine(dir, "sub/bad.xml"), "<bad>");
        File.WriteAllText(Path.Combine(dir, "sub/t.txt"), "text");

        var xml = """
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="s">
            <environment name="e">
            <source role="." file="sub/doc.xml" uri="http://x/doc.xml"/>
            <source role="$bad" file="sub/bad.xml"/>
            <resource file="sub/t.txt" uri="http://x/t.txt"/>
            <collection uri="http://x/coll">
            <source file="sub/doc.xml"/>
            <source file="sub/other.xml"/>
            </collection>
            </environment>
            </test-set>
            """;
        var env = QT3CatalogReader.ReadTestSetText(xml, dir).Environments["e"];
        var cache = new QT3DocumentCache();
        var resolver = new QT3ResourceResolver(env, cache);

        var doc = resolver.GetSourceDocument(env.AllSources[0]);
        AssertNotNull(doc);
        var fileUri = QT3ResourceResolver.GetFileUri(Path.Combine(dir, "sub/doc.xml"));
        AssertEquals(fileUri, doc!.DocumentUri);
        // Stable: the source, its declared URI and its file URI are the same node
        AssertSame(doc, resolver.ResolveDocument(ResourceUri.Of("http://x/doc.xml")));
        AssertSame(doc, resolver.ResolveDocument(ResourceUri.Of(fileUri)));
        // A malformed source is unavailable
        AssertNull(resolver.GetSourceDocument(env.AllSources[1]));
        // Undeclared URIs are unavailable, except existing file URIs
        AssertNull(resolver.ResolveDocument(ResourceUri.Of("http://x/other.xml")));
        AssertNotNull(resolver.ResolveDocument(ResourceUri.Of(QT3ResourceResolver.GetFileUri(Path.Combine(dir, "sub/other.xml")))));
        AssertNull(resolver.ResolveDocument(ResourceUri.Of(QT3ResourceResolver.GetFileUri(Path.Combine(dir, "sub/missing.xml")))));

        AssertEquals("text", resolver.ResolveText(ResourceUri.Of("http://x/t.txt"), null));
        // Relative references and file URIs for unparsed text
        AssertEquals("text", resolver.ResolveText(ResourceUri.Of("sub/t.txt"), null));
        AssertEquals("text", resolver.ResolveText(ResourceUri.Of(QT3ResourceResolver.GetFileUri(Path.Combine(dir, "sub/t.txt"))), null));
        AssertNull(resolver.ResolveText(ResourceUri.Of("http://x/none.txt"), null));
        AssertNull(resolver.ResolveText(ResourceUri.Of("sub/none.txt"), null));

        var coll = resolver.ResolveCollection(ResourceUri.Of("http://x/coll"));
        AssertNotNull(coll);
        AssertEquals(2, coll!.Count);
        AssertSame(doc, coll[0]);
        AssertNull(resolver.ResolveCollection(ResourceUri.Of(string.Empty)));
    }
}
