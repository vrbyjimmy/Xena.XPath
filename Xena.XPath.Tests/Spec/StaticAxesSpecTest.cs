// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Specification tests of the narrow static-emptiness axis analysis of the
/// optional XPath 3.1 Static Typing Feature, ported from go-xslt's
/// <c>static_axes_test.go</c> (see also <c>XPathStaticAxesTest</c>).
/// With static typing on, "it is a static error if the static type assigned to
/// an expression other than () or data(()) is empty-sequence()" (XPath 3.1
/// §2.4.1, XPST0005).
/// </summary>
[TestClass]
public sealed class StaticAxesSpecTest
{
    private static bool IsStaticallyEmpty(string expr)
    {
        try
        {
            // go-xslt resolves no names at parse time; p, $x and $f are declared here
            // The context item and $x are nodes, so that the paths pass the type
            // checks of the feature
            var sc = new StaticContext().DeclareNamespace("p", "urn:p")
                                                                                                        .SetContextItemStaticType(ItemType.Node(NodeTest.AnyNode))
                                                                                                        .SetStaticTyping(true);
            sc.DeclareVariable(new XdmQName("x"), SeqType.Of(ItemType.Node(NodeTest.AnyNode), Occurrence.ZeroOrMore));
            sc.DeclareVariable(new XdmQName("f"));
            XPathCompiler.Compile(expr, sc);
            return false;
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPST0005", ex.Code, expr + ": " + ex.Message);
            return true;
        }
    }

    private static void Check(string[]? exprs, bool wantEmpty)
    {
        List<string> errors = new();
        foreach (var expr in exprs!)
            if (IsStaticallyEmpty(expr) != wantEmpty)
                errors.Add(expr + (wantEmpty ? ": want XPST0005" : ": unexpected XPST0005"));
        if (errors.Count != 0)
            Assert.Fail(string.Join("\n", errors));
    }

    /// <summary>
    /// Axis steps whose static type is empty-sequence() by the XDM's structural
    /// rules alone (XDM 3.1 §6: document nodes have no parent and no attributes;
    /// attribute, text, comment, PI and namespace nodes have no children; a node
    /// has exactly one kind and name).
    /// </summary>
    [TestMethod]
    public void SpStaticAxesEmpty()
    {
        Check(new string[] { "/attribute::a", "/..", "/self::a", "self::a/self::b", "@a/child::b", "@a/descendant::node()", "text()/child::node()", "comment()/b", "processing-instruction()/b", "text()/descendant-or-self::b", "@a/descendant-or-self::b", "@a/@b", "text()/@b", "parse-xml-fragment('<a/>')/..", "/a/parse-xml-fragment('<a/>')/..", "b/self::element(b)/self::c", "document-node()/self::text()", "attribute(a)/b" }, true);
    }

    /// <summary>
    /// Shapes the structural analysis must NOT reject, since each can select
    /// something on some document.
    /// </summary>
    [TestMethod]
    public void SpStaticAxesNotEmpty()
    {
        Check(new string[] { "/a", "//a", "a/b/@c", "self::node()/a", "self::a/self::a", "self::a/self::*", "@a/..", "text()/..", "a/ancestor::b", "@a/following-sibling::b", "a/preceding::b", "a/namespace::*", "a/descendant-or-self::node()", "a/descendant-or-self::a", "text()/descendant-or-self::text()", "@a/self::attribute()", "self::a/descendant-or-self::b", "//text()", "/node()", "/descendant-or-self::node()/@a", "p:a/self::b", "*:a/self::b", "a/self::element()", "a/element(x, xs:string)/c", "$x/..", "(a)/..", "a/string()", "a/@b/self::attribute(b)", "a/descendant-or-self::node()/self::a", "()", "1 + 2" }, false);
        // Without static typing the check is never performed
        XPathCompiler.Compile("/..", new StaticContext());
    }

    /// <summary>
    /// The check reaches every expression that can contain a path, so a
    /// provably-empty step nested anywhere is still found.
    /// </summary>
    [TestMethod]
    public void SpStaticAxesNested()
    {
        // Attributes have no children
        var empty = "@a/b";
        string[] wraps = { "count(%s)",
            "1 + count(%s)",
            "-count(%s)",
            "x | %s",
            "%s | x",
            "x[%s]",
            "x/y[%s]",
            "(x)[%s]",
            "(%s)[1]",
            "(1, %s)",
            "1 to count(%s)",
            "count(%s) to 1",
            "for $v in %s return 1",
            "for $v in 1 return %s",
            "let $v := %s return 1",
            "let $v := 1 return %s",
            "some $v in %s satisfies true()",
            "every $v in 1 satisfies %s",
            "if (%s) then 1 else 2",
            "if (1) then %s else 2",
            "if (1) then 2 else %s",
            "map{(%s): 1}",
            "map{1: %s}",
            "[%s]",
            "array{%s}",
            "function() {%s}",
            "(%s)?1",
            "map{}?(%s)",
            "$f(%s)",
            "(%s)(1)",
            "%s = 1",
            "1 eq count(%s)",
            "'a' || %s",
            "x intersect %s",
            "%s except x",
            "%s instance of node()",
            "%s treat as node()*",
            "%s cast as xs:string?",
            "%s => count()",
                                                              // go-xslt uses f, which it does not resolve at parse time
                                                              "1 => concat(%s)",
                                                                  "x ! %s",
                                                                  "x/(%s)" };
        List<string> errors = new();
        foreach (var wrap in wraps)
        {
            var expr = wrap.Replace("%s", empty);
            if (!IsStaticallyEmpty(expr))
                errors.Add(expr + ": want XPST0005 from the nested " + empty);
        }
        Assert.IsTrue(errors.Count == 0, string.Join("\n", errors));
    }
}
