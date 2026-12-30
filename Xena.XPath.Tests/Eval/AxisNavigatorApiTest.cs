// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test of the public axis helpers of AxisNavigator (the axes they refuse, parentless nodes, the
/// following siblings' subtrees) and of the printing of the expressions the parser does not make.
/// </summary>
[TestClass]
public sealed class AxisNavigatorApiTest
{
    private static readonly XdmQName B = new XdmQName("b");

    [TestMethod]
    public void TestRefusedAxes()
    {
        var doc = XdmParser.Parse("<r><a/></r>");
        var list = new List<IXdmNode>();
        Assert.ThrowsExactly<ArgumentException>(() => AxisNavigator.CollectNamedDescendants(Axis.Child, [doc], B, list));
        Assert.ThrowsExactly<ArgumentException>(() => AxisNavigator.ExistsOnPrecedingOrFollowing(Axis.Child, doc, null));
        Assert.ThrowsExactly<ArgumentException>(() => AxisNavigator.CollectNamedPrecedingOrFollowing(Axis.Descendant, doc, B, list));
        Assert.IsNull(AxisNavigator.GetNamedIndexList(Axis.Parent, doc, B));
    }

    [TestMethod]
    public void TestFollowingAndPreceding()
    {
        var doc = XdmParser.Parse("<r><a x='1'><c/></a><d><b/></d></r>");
        var a = doc.GetChildAtIndex(0).GetChildAtIndex(0);
        var attr = a.GetAttributeAtIndex(0);
        Assert.IsTrue(AxisNavigator.ExistsOnPrecedingOrFollowing(Axis.Following, a, x => x.Name?.LocalName == "b"));
        Assert.IsFalse(AxisNavigator.ExistsOnPrecedingOrFollowing(Axis.Following, a, x => x.Name?.LocalName == "c"));
        Assert.IsTrue(AxisNavigator.ExistsOnPrecedingOrFollowing(Axis.Following, attr, x => x.Name?.LocalName == "c"));
        Assert.IsFalse(AxisNavigator.ExistsOnPrecedingOrFollowing(Axis.Preceding, a, null));
        // A parentless attribute has nothing before or after it
        var lone = IXdmNode.CreateAttribute(new XdmQName("y"), "2");
        Assert.IsFalse(AxisNavigator.ExistsOnPrecedingOrFollowing(Axis.Following, lone, null));
        Assert.IsFalse(AxisNavigator.CollectNamedPrecedingOrFollowing(Axis.Following, lone, B, new List<IXdmNode>()));
        // The named elements before and after a node
        var list = new List<IXdmNode>();
        Assert.IsTrue(AxisNavigator.CollectNamedPrecedingOrFollowing(Axis.Following, attr, B, list));
        Assert.AreEqual(1, list.Count);
        list.Clear();
        Assert.IsTrue(AxisNavigator.CollectNamedPrecedingOrFollowing(Axis.Preceding, doc.GetChildAtIndex(0).GetChildAtIndex(1).GetChildAtIndex(0), new XdmQName("c"), list));
        Assert.AreEqual(1, list.Count);
    }

    [TestMethod]
    public void TestAxisNodes()
    {
        var doc = XdmParser.Parse("<r><a/><b/><a/></r>");
        var r = doc.GetChildAtIndex(0);
        Assert.AreEqual(3, AxisNavigator.GetAxisNodes(Axis.Child, r).Count);
        Assert.AreEqual(4, AxisNavigator.GetAxisNodes(Axis.Descendant, doc).Count);
        Assert.AreEqual(2, AxisNavigator.GetAxisNodes(Axis.FollowingSibling, r.GetChildAtIndex(0)).Count);
        // A namespace node and a parentless tree have no name index
        Assert.IsNull(AxisNavigator.GetNamedIndexList(Axis.Descendant, IXdmNode.CreateElement(B), B));
    }

    [TestMethod]
    public void TestPrintedExpressions()
    {
        var date = XdmAtomic.Of(AtomicType.Date, XPathTestEval.Eval("xs:date('2020-01-02')").First is XdmAtomic d ? d.Value : null!);
        Assert.AreEqual("xs:date('2020-01-02')", ExprPrinter.GetAsString(new IExpr.LiteralExpr(date)));
        Assert.AreEqual("item()*", ExprPrinter.GetAsString((SeqType?)null));
        var sc = new StaticContext();
        Assert.AreEqual("a >> b", ExprPrinter.GetAsString(XPathCompiler.Compile("a >> b", sc).Expression));
        Assert.AreEqual("map { 'a' : 1, 'b' : 2 }", ExprPrinter.GetAsString(XPathCompiler.Compile("map{'a': 1, 'b': 2}", sc).Expression));
    }
}
