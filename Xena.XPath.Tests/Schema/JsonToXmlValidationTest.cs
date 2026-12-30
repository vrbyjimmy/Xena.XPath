// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// fn:json-to-xml with validate=true (F&amp;O 3.1 section 17.5.1): the result is validated against
/// the schema of the in-scope schema definitions, which must declare its root.
/// </summary>
[TestClass]
public sealed class JsonToXmlValidationTest
{
    private const string Call = "json-to-xml('{\"a\":1}', map{'validate': true()})";

    private static readonly XdmQName Map = new(XdmConstants.NsFn, "map");

    [TestMethod]
    public void TheResultIsValidatedWhenTheSchemaDeclaresItsRoot()
    {
        var schema = new TestSchemaSet().Declare(Map, TestSchemaSet.Box);
        var doc = (IXdmNode)SchemaAwareTypingTest.Eval(Call, schema: schema)[0];
        Assert.AreEqual("map", doc.GetChildAtIndex(0).Name!.LocalName);
        CollectionAssert.AreEqual(new[] { Map }, schema.Validated);
    }

    [TestMethod]
    public void AnInvalidResultOrAnUndeclaredRootIsAnError()
    {
        var refusing = new TestSchemaSet { RefuseAll = true }.Declare(Map, TestSchemaSet.Box);
        var ex = Assert.ThrowsExactly<XPathException>(() => SchemaAwareTypingTest.Eval(Call, schema: refusing));
        Assert.AreEqual("FOJS0004", ex.Code);
        StringAssert.Contains(ex.Message, "refused by the test schema");

        var undeclared = new TestSchemaSet();
        Assert.AreEqual("FOJS0004", Assert.ThrowsExactly<XPathException>(() => SchemaAwareTypingTest.Eval(Call, schema: undeclared)).Code);
        Assert.AreEqual(0, undeclared.Validated.Count);
        Assert.AreEqual(1, SchemaAwareTypingTest.Eval("json-to-xml('[1]', map{'validate': false()})", schema: undeclared).Count);
    }
}
