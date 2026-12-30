// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Parser;
using Xena.XPath.Value;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// Test of static typing with a schema: typed nodes atomise to any atomic values, types of the schema
/// in casts and instance-of tests; the values are the same with and without static typing.
/// </summary>
[TestClass]
public sealed class SchemaStaticTypingTest
{
    private static string Eval(string expr, bool staticTyping)
    {
        var sc = SchemaAwareTypingTest.Context().SetStaticTyping(staticTyping)
            .SetContextItemStaticType(ItemType.Node(NodeTest.OfKind(NodeTestKind.Document)));
        var xp = XPathCompiler.Compile(expr, sc);
        var ctx = xp.CreateDynamicContext().WithFocus(SchemaTypedNodesTest.Document(), 1, 1);
        return string.Join(' ', xp.Evaluate(ctx).Select(x => x is XdmAtomic atomic ? atomic.Lexical : x.GetType().Name));
    }

    private static string TypeOf(string expr)
    {
        var ctx = SchemaAwareTypingTest.Context().SetStaticTyping(true);
        return XPathStaticTyping.CheckTypes(XPathParser.Parse(expr, ctx), ctx).ToString();
    }

    [TestMethod]
    [DataRow("sum(/r/my:item ! data())", "5")]
    [DataRow("'7' cast as my:small", "7")]
    [DataRow("5 instance of my:small", "false")]
    [DataRow("('7' cast as my:small) instance of my:small", "true")]
    [DataRow("(1, 2.5e0)[2] + 1", "3.5")]
    [DataRow("(1, xs:float(2))[1] + 1", "2")]
    [DataRow("count(concat#5('a', 'b', 'c', 'd', 'e'))", "1")]
    [DataRow("substring('abc', ?)(2)", "bc")]
    public void TheValueIsTheSameWithStaticTyping(string expr, string value)
    {
        Assert.AreEqual(value, Eval(expr, false), "without");
        Assert.AreEqual(value, Eval(expr, true), "with");
    }

    [TestMethod]
    [DataRow("data(/r/my:item[1]) + 1", "6")]
    [DataRow("/r/my:item[1] + 1", "6")]
    [DataRow("/r/@my:count + 1", "")]
    public void ATypedNodeMayAtomiseToSeveralValues(string expr, string value)
    {
        // without static typing the one value is added; static typing is pessimistic: a typed node may atomise to a list
        Assert.AreEqual(value, Eval(expr, false));
        var error = Assert.ThrowsExactly<XPathException>(() => Eval(expr, true));
        Assert.AreEqual("XPTY0004", error.Code);
    }

    [TestMethod]
    public void ACastToAListTypeGivesAnyNumberOfValues()
    {
        Assert.AreEqual("xs:anyAtomicType*", TypeOf("'1 2' cast as my:smalls"));
        Assert.AreEqual("xs:anyAtomicType*", TypeOf("my:smalls('1 2')"));
        Assert.AreEqual("xs:anyAtomicType*", TypeOf("'a b' cast as xs:NMTOKENS"));
        Assert.AreEqual("xs:anyAtomicType*", TypeOf("'1 2' cast as my:smallsOrDate"));
    }

    [TestMethod]
    public void AValueOfAUserTypePromotesByItsBuiltinBase()
    {
        var ctx = SchemaAwareTypingTest.Context().SetStaticTyping(true);
        var xpath = XPathCompiler.Compile("math:sqrt(my:small('4'))", ctx);
        Assert.AreEqual("2", ((global::Xena.XPath.Value.XdmAtomic)xpath.Evaluate(xpath.CreateDynamicContext())[0]).Lexical);
        Assert.AreEqual("xs:double?", TypeOf("math:sqrt(my:small('4'))"));
        // A user type is required exactly
        var ex = Assert.ThrowsExactly<XPathException>(() => TypeOf("function($x as my:small) { $x }(4)"));
        Assert.AreEqual("XPTY0004", ex.Code);
    }
}
