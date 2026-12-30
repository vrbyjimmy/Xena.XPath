// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;

namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// Reads the FOTS catalog and test-set files with the JDK DOM. Elements are
/// matched by local name, like the Go harness does.
/// </summary>
public sealed class QT3CatalogReader
{
    /// <summary>
    /// The maximum nesting depth of assertions (<c>all-of</c>,
    /// <c>any-of</c>, <c>not</c>); the catalogue nests at most a
    /// few levels.
    /// </summary>
    public const int MaxAssertionDepth = 64;

    private static readonly QT3CatalogReader Instance = new QT3CatalogReader();

    private QT3CatalogReader()
    {}

    /// <summary>
    /// Parse a FOTS file namespace aware, without validation, with secure
    /// processing and without loading an external DTD.
    /// </summary>
    private static XmlDocument ParseImpl(TextReader source, string? baseUri)
    {
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            using var reader = baseUri == null ? XmlReader.Create(source, settings) : XmlReader.Create(source, settings, baseUri);
            var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            doc.Load(reader);
            return doc;
        }
        catch (XmlException ex)
        {
            throw new IOException("Failed to parse FOTS file: " + ex.Message, ex);
        }
    }

    private static string LocalNameImpl(XmlNode node)
    {
        return node.LocalName;
    }


    private static List<XmlElement> ChildElements(XmlElement parent, string? localName)
    {
        var ret = new List<XmlElement>();
        for (var child = parent.FirstChild; child != null; child = child.NextSibling)
            if (child is XmlElement element && (localName == null || localName.Equals(LocalNameImpl(element))))
                ret.Add(element);
        return ret;
    }


    private static XmlElement? FirstChildElement(XmlElement parent, string localName)
    {
        for (var child = parent.FirstChild; child != null; child = child.NextSibling)
            if (child is XmlElement element && localName.Equals(LocalNameImpl(element)))
                return element;
        return null;
    }

    /// <summary>The direct text and CDATA content, like Go's <c>xml:",chardata"</c>.</summary>
    private static string DirectText(XmlElement element)
    {
        var sb = new StringBuilder();
        for (var child = element.FirstChild; child != null; child = child.NextSibling)
        {
            if (child.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace)
                sb.Append(child.Value);
        }
        return sb.ToString();
    }

    private static string Attr(XmlElement element, string name)
    {
        // Returns "" when absent
        return element.GetAttribute(name);
    }


    private static List<QT3Dependency> ReadDependencies(XmlElement parent)
    {
        var ret = new List<QT3Dependency>();
        foreach (var dep in ChildElements(parent, "dependency"))
            ret.Add(new QT3Dependency(Attr(dep, "type"), Attr(dep, "value"), Attr(dep, "satisfied")));
        return ret;
    }

    private static QT3Environment.Source ReadSource(XmlElement source)
    {
        return new QT3Environment.Source(Attr(source, "role"), Attr(source, "file"), Attr(source, "uri"), Attr(source, "validation"));
    }


    private static OrderedDictionary<string, string> AllAttributes(XmlElement element, bool byLocalName)
    {
        var ret = new OrderedDictionary<string, string>();
        foreach (XmlAttribute attr in element.Attributes)
        {
            ret[byLocalName ? attr.LocalName : attr.Name] = attr.Value;
        }
        return ret;
    }

    /// <summary>
    /// Read one environment element: its <c>name</c> and
    /// <c>ref</c>, and the children <c>source</c>,
    /// <c>resource</c>, <c>namespace</c>, <c>param</c> (with
    /// the namespace URI of a prefixed name resolved against the declarations
    /// in scope on the param element), <c>static-base-uri</c>,
    /// <c>schema</c>, <c>collection</c> (with its sources),
    /// <c>collation</c>, <c>decimal-format</c> (all attributes by
    /// qualified name) and <c>context-item</c>. Other children are
    /// ignored; a repeated <c>static-base-uri</c> or
    /// <c>context-item</c> replaces the earlier one.
    /// </summary>
    internal static QT3Environment ReadEnvironment(XmlElement env, string baseDir)
    {
        var ret = new QT3Environment(Attr(env, "name"), Attr(env, "ref"), baseDir);
        foreach (var child in ChildElements(env, null))
        {
            switch (LocalNameImpl(child))
            {
                case "source":
                    ret.AddSource(ReadSource(child));
                    break;
                case "resource":
                    ret.AddResource(new QT3Environment.Resource(Attr(child, "file"), Attr(child, "uri"), Attr(child, "encoding"), Attr(child, "media-type")));
                    break;
                case "namespace":
                    ret.AddNamespace(new QT3Environment.Namespace(Attr(child, "prefix"), Attr(child, "uri")));
                    break;
                case "param":
                {
                    var name = Attr(child, "name");
                    var colon = name.IndexOf(':');
                    var nsUri = colon > 0 ? child.GetNamespaceOfPrefix(name[0..colon]) : null;
                    if (nsUri?.Length == 0)
                        nsUri = null;
                    if (nsUri == null)
                        nsUri = "";
                    ret.AddParam(new QT3Environment.Param(name, nsUri, Attr(child, "select"), Attr(child, "as"), Attr(child, "declared")));
                    break;
                }
                case "static-base-uri":
                    ret.SetStaticBaseUri(Attr(child, "uri"));
                    break;
                case "schema":
                    ret.AddSchema(new QT3Environment.Schema(Attr(child, "uri"), Attr(child, "file")));
                    break;
                case "collection":
                {
                    var sources = new List<QT3Environment.Source>();
                    foreach (var source in ChildElements(child, "source"))
                        sources.Add(ReadSource(source));
                    ret.AddCollection(new QT3Environment.Collection(Attr(child, "uri"), sources));
                    break;
                }
                case "collation":
                    ret.AddCollation(new QT3Environment.Collation(Attr(child, "uri"), "true".Equals(Attr(child, "default"))));
                    break;
                case "decimal-format":
                    ret.AddDecimalFormat(new QT3Environment.DecimalFormat(AllAttributes(child, false)));
                    break;
                case "context-item":
                    ret.SetContextItemSelect(Attr(child, "select"));
                    break;
                default:
                    // description, created, modified etc. are not relevant
                    break;
            }
        }
        return ret;
    }

    /// <summary>
    /// Read an assertion with its nested assertions (for <c>all-of</c>,
    /// <c>any-of</c>, <c>not</c>): every child element is read as an
    /// assertion, recursively, down to .MAX_ASSERTION_DEPTH levels.
    /// </summary>
    private static QT3Assertion ReadAssertionRecursive(XmlElement element, int depth)

    {
        if (depth > MaxAssertionDepth)
            throw new IOException("Assertions nested deeper than " + MaxAssertionDepth + " levels");
        var children = new List<QT3Assertion>();
        foreach (var child in ChildElements(element, null))
            children.Add(ReadAssertionRecursive(child, depth + 1));
        return new QT3Assertion(LocalNameImpl(element), AllAttributes(element, true), DirectText(element), children);
    }

    /// <summary>
    /// Read an assertion with its nested assertions, see
    /// int).
    /// </summary>
    internal static QT3Assertion ReadAssertion(XmlElement element)
    {
        return ReadAssertionRecursive(element, 1);
    }

    /// <summary>
    /// Read one test case: name, dependencies, the first
    /// <c>environment</c> (a reference or inline declaration), the text
    /// and <c>file</c> attribute of the first <c>test</c>, and the
    /// first assertion element below the first <c>result</c>.
    /// </summary>
    private static QT3TestCase ReadTestCase(XmlElement tc, string dir)
    {
        var env = FirstChildElement(tc, "environment");
        var test = FirstChildElement(tc, "test");
        var result = FirstChildElement(tc, "result");
        QT3Assertion? assertion = null;
        if (result != null)
        {
            var asserts = ChildElements(result, null);
            if (asserts.Count != 0)
                assertion = ReadAssertion(asserts[0]);
        }
        return new QT3TestCase(Attr(tc, "name"), ReadDependencies(tc), env == null ? null : ReadEnvironment(env, dir), test == null ? "" : DirectText(test), test == null ? "" : Attr(test, "file"), assertion);
    }

    /// <summary>
    /// Read the catalog: its named <c>environment</c> children (by name;
    /// a later one with the same name replaces an earlier one) and its
    /// <c>test-set</c> references in order.
    /// </summary>
    public static QT3Catalog ReadCatalog(TextReader source, string? baseUri, string rootDir)
    {
        var root = ParseImpl(source, baseUri).DocumentElement!;
        var envs = new Dictionary<string, QT3Environment>();
        foreach (var env in ChildElements(root, "environment"))
        {
            var parsed = ReadEnvironment(env, rootDir);
            envs[parsed.Name] = parsed;
        }
        var sets = new List<QT3Catalog.TestSetRef>();
        foreach (var set in ChildElements(root, "test-set"))
            sets.Add(new QT3Catalog.TestSetRef(Attr(set, "name"), Attr(set, "file")));
        return new QT3Catalog(rootDir, envs, sets);
    }

    /// <summary>Read the catalog from a file.</summary>
    public static QT3Catalog ReadCatalog(string catalogFile)
    {
        var abs = Path.GetFullPath(catalogFile);
        using var reader = File.OpenText(abs);
        return ReadCatalog(reader, new Uri(abs).AbsoluteUri, Path.GetDirectoryName(abs)!);
    }

    /// <summary>
    /// Read a test-set file: its <c>name</c>, its own dependencies, its
    /// named environments (by name, a later one replaces an earlier one) and
    /// its test cases in document order.
    /// </summary>
    public static QT3TestSet ReadTestSet(TextReader source, string? baseUri, string dir)
    {
        var root = ParseImpl(source, baseUri).DocumentElement!;
        var envs = new Dictionary<string, QT3Environment>();
        foreach (var env in ChildElements(root, "environment"))
        {
            var parsed = ReadEnvironment(env, dir);
            envs[parsed.Name] = parsed;
        }
        var cases = new List<QT3TestCase>();
        foreach (var tc in ChildElements(root, "test-case"))
            cases.Add(ReadTestCase(tc, dir));
        return new QT3TestSet(Attr(root, "name"), dir, ReadDependencies(root), envs, cases);
    }

    /// <summary>Read a test-set file.</summary>
    public static QT3TestSet ReadTestSet(string file)
    {
        var abs = Path.GetFullPath(file);
        using var reader = File.OpenText(abs);
        return ReadTestSet(reader, new Uri(abs).AbsoluteUri, Path.GetDirectoryName(abs)!);
    }

    /// <summary>Convenience for tests: read a test set from a string.</summary>
    public static QT3TestSet ReadTestSetText(string xml, string dir)
    {
        return ReadTestSet(new StringReader(xml), null, dir);
    }
}
