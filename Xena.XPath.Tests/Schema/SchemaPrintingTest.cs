// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;

namespace Xena.XPath.Tests.Schema;

/// <summary>Test of the printed form of the tests and types of a schema: schema-element, schema-attribute and a type of the schema.</summary>
[TestClass]
public sealed class SchemaPrintingTest
{
    [TestMethod]
    [DataRow("//schema-element(my:item)", "//schema-element(my:item)")]
    [DataRow("//schema-attribute(my:count)", "//@schema-attribute(my:count)")]
    [DataRow("'7' cast as my:small", "'7' cast as my:small")]
    [DataRow("() instance of element(*, my:small)", "() instance of element(*, my:small)")]
    [DataRow("() instance of attribute(*, xs:integer)", "() instance of attribute(*, xs:integer)")]
    public void TestPrinted(string expr, string printed)
    {
        var compiled = XPathCompiler.Compile(expr, SchemaAwareTypingTest.Context());
        Assert.AreEqual(printed, ExprPrinter.GetAsString(compiled.Expression, int.MaxValue));
    }
}
