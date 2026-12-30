// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.FnCoreTestHelper;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/fn_node_spec_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FnNodeSpecTest
{
    /// <summary>The F&amp;O 3.1 §14.5.2 fn:path example document (the parse-xml form).</summary>
    private const string NdPathDoc = "<?xml version=\"1.0\"?><p xmlns=\"http://example.com/one\" xml:lang=\"de\" author=\"Friedrich von Schiller\">Freude, schöner Götterfunken,<br/>Tochter aus Elysium,<br/>Wir betreten feuertrunken,<br/>Himmlische, dein Heiligtum.</p>";

    /// <summary>
    /// Covers fn:path with the REC's examples plus the step
    /// forms for comments, processing instructions and namespace nodes.
    /// </summary>
    [TestMethod]
    public void NodeSpecPath()
    {
        CoreRun(NdPathDoc, Ok("path(/)", "/"), Ok("path(/*:p)", "/Q{http://example.com/one}p[1]"), Ok("path(/*:p/@xml:lang)", "/Q{http://example.com/one}p[1]/@Q{http://www.w3.org/XML/1998/namespace}lang"), Ok("path(/*:p/@author)", "/Q{http://example.com/one}p[1]/@author"), Ok("path(/*:p/*:br[2])", "/Q{http://example.com/one}p[1]/Q{http://example.com/one}br[2]"), Ok("path(//text()[starts-with(normalize-space(), 'Tochter')])", "/Q{http://example.com/one}p[1]/text()[2]"), Ok("path(())", "()"),
            // the context item is the default argument
            Ok("/*:p/*:br[1]/path()", "/Q{http://example.com/one}p[1]/Q{http://example.com/one}br[1]")
);
        CoreRun("<r xmlns:q=\"urn:q\"><!--c1--><?pi a?><x/><!--c2--><?pi b?><?other?><y xmlns=\"urn:d\"/></r>", Ok("path(/r/comment()[2])", "/Q{}r[1]/comment()[2]"), Ok("path(/r/processing-instruction('pi')[2])", "/Q{}r[1]/processing-instruction(pi)[2]"), Ok("path(/r/processing-instruction('other'))", "/Q{}r[1]/processing-instruction(other)[1]"), Ok("path(/r/namespace::q)", "/Q{}r[1]/namespace::q"), Ok("path(/r/*:y/namespace::*[local-name() = ''])", "/Q{}r[1]/Q{urn:d}y[1]/namespace::*[Q{http://www.w3.org/2005/xpath-functions}local-name()=\"\"]")
);
    }

    /// <summary>
    /// Covers fn:path of a tree whose root is not a
    /// document node: the path starts with a call to fn:root() (F&amp;O 3.1 §14.5.2,
    /// the $emp example).
    /// </summary>
    [TestMethod]
    public void NodeSpecPathParentless()
    {
        var emp = IXdmNode.CreateElement(new XdmQName("employee"));
        emp.AddAttribute(IXdmNode.CreateAttribute(new XdmQName(XdmConstants.NsXml, "id", "xml"), "ID21256"));
        var empNr = IXdmNode.CreateElement(new XdmQName("empnr"));
        empNr.AppendChild(IXdmNode.CreateText("E21543"));
        emp.AppendChild(empNr);
        var root = "Q{http://www.w3.org/2005/xpath-functions}root()";
        Run(Env().WithContextItem(emp), Ok("path(.)", root), Ok("path(@xml:id)", root + "/@Q{http://www.w3.org/XML/1998/namespace}id"), Ok("path(empnr)", root + "/Q{}empnr[1]")
);
    }

    /// <summary>
    /// Covers fn:has-children, fn:innermost and
    /// fn:outermost (F&amp;O 3.1 §14.5.4-§14.5.6).
    /// </summary>
    [TestMethod]
    public void NodeSpecInnermostOutermost()
    {
        var doc = "<r><a><b/></a><c/></r>";
        CoreRun(doc,
            // has-children($node) = exists($node/child::node())
            Ok("has-children(/r)", "true"), Ok("has-children(/r/c)", "false"), Ok("has-children(/)", "true"), Ok("has-children(())", "false"), Ok("/r/a/has-children()", "true"), Ok("/r/a/b/has-children()", "false"), Err("has-children(1)", "XPTY0004"), Err("has-children(/r/*)", "XPTY0004"),
            // innermost: drop every node that is an ancestor of another input node
            Ok("innermost(//*) ! name()", "b|c"), Ok("innermost((//b, //a, //b)) ! name()", "b"), Ok("innermost(()) ! name()", "()"), Err("innermost((/r, 1))", "XPTY0004"),
            // outermost: drop every node that has an ancestor in the input
            Ok("outermost(//*) ! name()", "r"), Ok("outermost((//c, //b, //a)) ! name()", "a|c"), Ok("outermost(()) ! name()", "()"), Err("outermost(('x'))", "XPTY0004")
);
        // no focus: XPDY0002
        Run(Env().NoContext(), Err("has-children()", "XPDY0002"));
    }
}
