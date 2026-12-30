// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Pattern;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Pattern;

/// <summary>
/// The explanation of a compiled pattern tells its default priority, the names and node kinds it can match, the matcher of each path of a union
/// (bottom-up direct, search with the last step pre-tested, search) and how the predicates are taken, with the explanation of each predicate.
/// </summary>
[TestClass]
public sealed class PatternExplainTest
{
    [TestMethod]
    [DataRow("a", "pattern source=\"a\" default-priority=\"0\" element-names=\"a\" node-kinds=\"element\"|pattern-path expr=\"a\" matcher=\"direct\"")]
    [DataRow("a/b[1]", "pattern source=\"a/b[1]\" default-priority=\"0.5\" element-names=\"b\" parent-names=\"a\" node-kinds=\"element\"|pattern-path expr=\"a/b[1]\" matcher=\"direct, a numeric predicate value hands it to the search\" predicates=\"effective boolean value where they cannot be a number, else by value\"")]
    [DataRow("a[@x = 'y']/b", "pattern source=\"a[@x = 'y']/b\" default-priority=\"0.5\" element-names=\"b\" parent-names=\"a\" node-kinds=\"element\"|pattern-path expr=\"a[@x = 'y']/b\" matcher=\"direct\" predicates=\"effective boolean value (early exit)\"")]
    [DataRow("@id", "pattern source=\"@id\" default-priority=\"0\" attribute-names=\"id\" node-kinds=\"attribute\"|pattern-path expr=\"@id\" matcher=\"direct\"")]
    [DataRow("text() | comment()", "pattern source=\"text() | comment()\" default-priority=\"-0.5\" node-kinds=\"text comment\"|pattern-path expr=\"text()\" matcher=\"direct\"|pattern-path expr=\"comment()\" matcher=\"direct\"")]
    [DataRow("a[b]//c[. = $v]", "pattern source=\"a[b]//c[. = $v]\" default-priority=\"0.5\" element-names=\"c\" node-kinds=\"element\"|pattern-path expr=\"a[b]//c[. = $v]\" matcher=\"search, last step pre-tested\"")]
    [DataRow("processing-instruction()", "pattern source=\"processing-instruction()\" default-priority=\"-0.5\" node-kinds=\"processing_instruction\"|pattern-path expr=\"processing-instruction()\" matcher=\"direct\"")]
    [DataRow("Q{u}a | Q{u}b/@c", "pattern source=\"Q{u}a | Q{u}b/@c\" default-priority=\"0.5\" element-names=\"Q{u}a\" attribute-names=\"c\" node-kinds=\"element attribute\"|pattern-path expr=\"Q{u}a\" matcher=\"direct\"|pattern-path expr=\"Q{u}b/@c\" matcher=\"direct\"")]
    [DataRow(".[. instance of element()]", "pattern source=\".[. instance of element()]\" default-priority=\"1\" matcher=\"search\"")]
    [DataRow("a[position() = $v]", "pattern source=\"a[position() = $v]\" default-priority=\"0.5\" element-names=\"a\" node-kinds=\"element\"|pattern-path expr=\"a[position() = $v]\" matcher=\"search\"")]
    [DataRow("id('x')", "pattern source=\"id('x')\" default-priority=\"0.5\"|pattern-path expr=\"id('x')\" matcher=\"search\"")]
    public void APatternIsExplainedByItsMatchers(string source, string explained)
    {
        var lines = Explained(source);

        Assert.AreEqual(explained, string.Join("|", lines.Where(x => x.StartsWith("pattern", StringComparison.Ordinal))), source);
    }

    [TestMethod]
    public void ThePredicatesOfAPatternAreExplainedAsCompiled()
    {
        var lines = Explained("a[b]//c[. = $v]");

        CollectionAssert.Contains(lines, "path expr=\"b\" exists=\"from the context node, children directly\" role=\"predicate\"");
        CollectionAssert.Contains(lines, "var-ref expr=\"$v\" lookup=\"by name\"");
        CollectionAssert.Contains(Explained("a/b[1]"), "literal expr=\"1\" role=\"predicate\"");
        CollectionAssert.Contains(Explained(".[. instance of element()]"), "instance-of role=\"predicate\" expr=\". instance of element(*)\" evaluation=\"per item\"");
    }

    private static List<string> Explained(string source)
    {
        var context = new StaticContext();

        context.DeclareVariable(new XdmQName("v"));
        var root = XsltPatternParser.Parse(source, context).Explain(new ExplainNode("root"));

        return root.AsText.Split('\n').Select(x => x.Trim()).Where(x => x.Length != 0).ToList();
    }
}
