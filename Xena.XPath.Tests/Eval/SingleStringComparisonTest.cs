// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Differential test for the general <c>=</c> and <c>!=</c> of operands that are
/// no literals, which compare strings when one operand is one string or untyped value (see
/// <c>XPathEvaluator.ComparisonNode</c>): the comparison gives the same result or error as
/// the generic comparison (DynamicContext)) of the two operands evaluated on their own (left first), with every node of
/// the document as context item, also against a sequence long enough for the equality index.
/// </summary>
[TestClass]
public sealed class SingleStringComparisonTest
{
    /// <summary>Operands that are no literals: strings, untyped values, nodes, and values to leave alone</summary>
    private static readonly string[] Operands = { "@x",
        "@y",
        "$v",
        "$w",
        "a",
        "*",
        "text()",
        ".",
        "..",
        "/",
        "string(@x)",
        "data(@x)",
        "@x/string()",
        "upper-case(@x)",
        "name()",
        "(@x, 1)",
        "(@x, @y)",
        "($v, $w)",
        "comment()",
        "processing-instruction()",
        "xs:anyURI(string(@x))",
        "xs:token(string(@x))",
        "number(@x)",
        "//@x",
        "(//@x)[1]",
        "//text()",
        "//@x ! xs:untypedAtomic(.)",
        "(for $i in 1 to 70 return string($i))",
        "(for $i in 1 to 70 return xs:untypedAtomic($i))",
        "error()" };

    private static readonly Generator<XdmSequence> Values = Generators.Of(XdmSequence.Empty, XdmSequence.Of(XdmAtomic.String("a")), XdmSequence.Of(XdmAtomic.String("1")), XdmSequence.Of(XdmAtomic.Untyped("a")), XdmSequence.Of(XdmAtomic.Untyped("2")), XdmSequence.Of(XdmAtomic.AnyUri("a")), XdmSequence.Of(XdmAtomic.String("a"), XdmAtomic.String("1")), XdmSequence.Of(XdmAtomic.Integer(1)), XdmSequence.Of(XdmAtomic.Double(2.0)));

    private readonly XPathPropertyTestHelper helper = new XPathPropertyTestHelper();


    private string? TryEval(string expr, IXdmItem contextItem, XdmSequence v, XdmSequence w, Wrapper<XdmSequence> result)
    {
        try
        {
            result.Set(this.helper.Eval(expr, contextItem, v, w));
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }


    private string? TryGeneric(ComparisonOp op, XdmSequence left, XdmSequence right, Wrapper<XdmSequence> result)
    {
        // A fresh context of the same static context (codepoint collation, no XPath 1.0 mode)
        var ctx = this.helper.Compile("1").CreateDynamicContext();
        try
        {
            result.Set(global::Xena.XPath.Eval.XPathOperators.Compare(op, left, right, ctx));
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    private static List<IXdmItem> GetContextItems(IXdmNode doc)
    {
        var ret = new List<IXdmItem>();
        ret.Add(doc);
        var stack = new List<IXdmNode>();
        stack.Add(doc);
        while (stack.Count != 0)
        {
            var node = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            for (var i = 0; i < node.AttributeCount; ++i)
                ret.Add(node.GetAttributeAtIndex(i));
            for (var i = 0; i < node.ChildCount; ++i)
            {
                var child = node.GetChildAtIndex(i);
                ret.Add(child);
                stack.Add(child);
            }
        }
        return ret;
    }

    /// <summary>
    /// <c>A = B</c> and <c>A != B</c> give what the generic comparison gives for the
    /// values of A and B, or the error of A, else of B, else of the comparison.
    /// </summary>
    [TestMethod]
    public void TestMatchesGenericComparison()
    {
        new PropertyChecker().SetTries(150)
                                                    .ForAll(XPathPropertyTestHelper.Documents, Generators.Lists(Generators.Ints(0, 1000), 3, 3), Values, Values, (xml, choice, v, w) => {
                                                                          var doc = XPathPropertyTestHelper.Parse(xml);
                                                                          var leftText = Operands[choice[0] % Operands.Length];
                                                                          var rightText = Operands[choice[1] % Operands.Length];
                                                                          var equal = choice[2] % 2 == 0;
                                                                          var op = equal ? ComparisonOp.GeneralEq : ComparisonOp.GeneralNe;
                                                                          var expr = leftText + (equal ? " = " : " != ") + rightText;
                                                                          foreach (var contextItem in GetContextItems(doc))
                                                                          {
                                                                              var msg = expr + " at " + contextItem;
                                                                              var left = new Wrapper<XdmSequence>();
                                                                              var right = new Wrapper<XdmSequence>();
                                                                              var expected = new Wrapper<XdmSequence>();
                                                                              var expectedError = TryEval(leftText, contextItem, v, w, left);
                                                                              if (expectedError == null)
                                                                                  expectedError = TryEval(rightText, contextItem, v, w, right)!;
                                                                              if (expectedError == null)
                                                                                  expectedError = TryGeneric(op, left.Get()!, right.Get()!, expected)!;
                                                                              var actual = new Wrapper<XdmSequence>();
                                                                              var actualError = TryEval(expr, contextItem, v, w, actual);
                                                                              Assert.AreEqual(expectedError, actualError, msg + ": error code");
                                                                              if (expectedError == null)
                                                                                  XPathPropertyTestHelper.AssertSameItems(msg, expected.Get()!, actual.Get()!);
                                                                          }
                                                                      });
    }

    /// <summary>The fixed cases: a single string against untyped nodes, both orders, and the declined ones.</summary>
    [TestMethod]
    public void TestFixedCases()
    {
        var doc = XPathPropertyTestHelper.Parse("<r><a x='p'/><a x='q'>p</a><!--p--></r>");
        var p = XdmSequence.Of(XdmAtomic.String("p"));
        var pu = XdmSequence.Of(XdmAtomic.Untyped("p"));
        foreach (var @case in new string[][] { [ "//@x = $v", "true" ], [ "$v = //@x", "true" ], [ "//@x != $v", "true" ], [ "//a[1]/@x != $v", "false" ], [ "//a = $v", "true" ], [ "//comment() = $v", "true" ], [ "//@x = $w", "false" ], [ "() = $v", "false" ], [ "() != $v", "false" ] })
        {
            Assert.AreEqual(@case[1], ((XdmAtomic)this.helper.Eval(@case[0], doc, p, XdmSequence.Empty).First).Lexical, @case[0]);
            Assert.AreEqual(@case[1], ((XdmAtomic)this.helper.Eval(@case[0], doc, pu, XdmSequence.Empty).First).Lexical, @case[0]);
        }
        // A number against untyped nodes casts the nodes: FORG0001 for 'p'
        try
        {
            this.helper.Eval("//@x = $v", doc, XdmSequence.Of(XdmAtomic.Integer(1)), XdmSequence.Empty);
            Assert.Fail("FORG0001 expected");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FORG0001", ex.Code);
        }
    }
}
