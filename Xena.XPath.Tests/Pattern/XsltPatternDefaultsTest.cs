// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Pattern;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Pattern;

/// <summary>
/// What a pattern of a host (an XsltPattern of its own, not compiled by the engine) answers by the
/// default members of the interface: it can match anything, has no final names, node kinds or
/// parent names to index it by, and explains itself as a general pattern.
/// </summary>
[TestClass]
public sealed class XsltPatternDefaultsTest
{
    [TestMethod]
    public void AHostPatternIsMatchedByTheGeneralSearch()
    {
        XsltPattern pattern = new HostPattern();
        var node = IXdmNode.CreateElement(new XdmQName("a"));
        Assert.IsTrue(pattern.CanMatch(node));
        Assert.IsFalse(pattern.IsCanMatchTestedByMatches);
        Assert.IsNull(pattern.FinalNames);
        Assert.IsNull(pattern.NodeKinds);
        Assert.IsFalse(pattern.IsMatchedByNodeKind);
        Assert.IsNull(pattern.ParentNames);
        Assert.IsTrue(pattern.Matches(node, new DynamicContext(new StaticContext())));

        var explained = pattern.Explain(new ExplainNode("root")).AllAttributes;
        Assert.AreEqual("host()", explained["source"]);
        Assert.AreEqual("0.5", explained["default-priority"]);
        Assert.AreEqual("general", explained["matcher"]);
    }

    /// <summary>A pattern that matches every element.</summary>
    internal sealed class HostPattern : XsltPattern
    {
        public string Source => "host()";

        public double DefaultPriority => 0.5;

        public List<XsltPattern> Alternatives => [this];

        public bool Matches(IXdmItem item, DynamicContext ctx) => item is IXdmNode { IsElement: true };
    }
}
