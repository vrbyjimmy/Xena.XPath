// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Test of the adaptive output of attributes, number and word pictures, the comparison operators
/// called with an operator of another kind, attribute types of the internal DTD subset and the
/// resolvers of global variables of a dynamic context.
/// </summary>
[TestClass]
public sealed class OutputAndOperatorBranchTest
{
    [TestMethod]
    public void TestAdaptiveAttributeEscapes()
    {
        Assert.AreEqual("b=\"&amp;&lt;&quot;>\"", EvalString("serialize(parse-xml('<a b=\"&amp;&lt;&quot;&gt;\"/>')//@b, map{'method': 'adaptive'})"));
    }

    [TestMethod]
    public void TestNumberPictures()
    {
        AssertError("FODF1310", "format-number(1, '0e#')");
        AssertError("FODF1310", "format-number(1, 'abc')");
    }

    [TestMethod]
    [DataRow("format-integer(1000000, 'w;o', 'de')", "millionste")]
    [DataRow("format-integer(2000000, 'w;o', 'de')", "zweimillionste")]
    [DataRow("format-integer(1000003, 'w;o', 'de')", "eine Million dritte")]
    [DataRow("format-integer(0, 'w;o', 'it')", "zero")]
    [DataRow("format-integer(0, 'w;o', 'en')", "zeroth")]
    [DataRow("format-integer(0, 'w', 'en')", "zero")]
    public void TestWords(string expr, string expected)
    {
        Assert.AreEqual(expected, EvalString(expr), expr);
    }

    [TestMethod]
    public void TestOperatorsOfAnotherKind()
    {
        var ctx = new DynamicContext(new StaticContext());
        var one = XdmSequence.Of(XdmAtomic.Integer(1));
        Assert.ThrowsExactly<ArgumentException>(() => XPathOperators.ValueCompare(ComparisonOp.GeneralEq, one, one, ctx));
        Assert.ThrowsExactly<ArgumentException>(() => XPathOperators.NodeCompare(ComparisonOp.ValueEq, one, one));
        Assert.AreEqual("a b", EvalString("string-join(data('a b' cast as xs:NMTOKENS), ' ')"));
        AssertError("XPTY0004", "xs:QName('a') cast as xs:NMTOKENS");
    }

    [TestMethod]
    public void TestDtdAttributeTypes()
    {
        var doc = XdmParser.Parse("<!DOCTYPE r [<!ATTLIST r n NOTATION (x|y) #IMPLIED e (p|q) 'p' i ID #IMPLIED>]><r n='x' i='k'/>");
        var r = doc.GetChildAtIndex(0);
        Assert.AreEqual(XdmIdKind.Id, r.GetAttribute(null, "i")!.IdKind);
        Assert.AreEqual(XdmIdKind.None, r.GetAttribute(null, "n")!.IdKind);
    }

    [TestMethod]
    public void TestGlobalVariableResolvers()
    {
        var g = new XdmQName("g");
        var xp = XPathCompiler.Compile("$g + 1", new StaticContext().DeclareVariable(g));
        var ctx = xp.CreateDynamicContext();
        ctx.SetGlobalVariableResolver(name => XdmSequence.Of(XdmAtomic.Integer(name.LocalName.Length * 10)));
        Assert.AreEqual("11", ((XdmAtomic)xp.Evaluate(ctx).First).Lexical);
        var other = xp.CreateDynamicContext();
        other.SetContextGlobalVariableResolver((c, name) => XdmSequence.Of(XdmAtomic.Integer(41)));
        Assert.AreEqual("42", ((XdmAtomic)xp.Evaluate(other).First).Lexical);
    }
}
