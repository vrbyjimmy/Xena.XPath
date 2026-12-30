// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for <c>fn:path</c> (FnAccessor, F&amp;O
/// 3.1 section 14.5.2) on random documents, also with parents of more than 16
/// children, whose sibling positions are kept in the run cache.
/// </summary>
[TestClass]
public sealed class FnAccessorPropertyTest
{
    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();

    /// <summary>
    /// The path of every node (computed for all nodes in one run, so that the
    /// cached sibling positions are reused) equals the path computed in a run of
    /// its own, and evaluating it as an expression from the document node
    /// selects exactly that node.
    /// </summary>
    [TestMethod]
    public void TestPathSelectsNode()
    {
        new PropertyChecker().SetTries(300).ForAll(XPathPropertyTestHelper.Documents, xml => {
            var doc = XPathPropertyTestHelper.Parse(xml);
            var nodes = this.helper.Eval("(/, //node(), //@*)", doc);
            var paths = this.helper.Eval("(/, //node(), //@*) ! path(.)", doc);
            Assert.AreEqual(nodes.Count, paths.Count);
            for (var i = 0; i < nodes.Count; ++i)
            {
                var path = ((XdmAtomic)paths[i]).StringValue;
                Assert.AreEqual(path, ((XdmAtomic)this.helper.Eval("path(.)", nodes[i])[0]).StringValue);
                var selected = this.helper.Eval(path, doc);
                Assert.AreEqual(1, selected.Count, xml + " " + path);
                Assert.AreSame(nodes[i], selected[0], xml + " " + path);
            }
        });
    }
}
