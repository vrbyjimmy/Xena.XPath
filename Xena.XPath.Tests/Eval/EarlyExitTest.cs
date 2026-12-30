// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Eval;

namespace Xena.XPath.Tests.Eval;

/// <summary>
/// Test class for the early exit of existence tests and effective boolean values
/// in XPathEvaluator (XPath 3.1 section 2.3.4).
/// </summary>
[TestClass]
public sealed class EarlyExitTest
{
    private const string NsCac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string NsCbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    private static readonly string LineBv = "<cac:LineResponse><cac:Response><cac:Status>" +
        "<cbc:StatusReasonCode>BV</cbc:StatusReasonCode>" +
        "</cac:Status></cac:Response></cac:LineResponse>";
    // A duplicated cac:Status: normalize-space gets two items (XPTY0004)
    private static readonly string LineDup = "<cac:LineResponse><cac:Response><cac:Status>" +
        "<cbc:StatusReasonCode>BV</cbc:StatusReasonCode>" +
        "</cac:Status><cac:Status>" +
        "<cbc:StatusReasonCode>BW</cbc:StatusReasonCode>" +
        "</cac:Status></cac:Response></cac:LineResponse>";

    private const string MlsTest = "exists(cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']])";

    private const string Doc = "<r><x a='1'>p</x><x>q</x><x a='3'>r</x><y/></r>";

    private static IXdmNode ParseImpl(string xml)
    {
        return XdmParser.Parse(xml);
    }

    private static IXdmNode Mls(string lines)
    {
        var doc = ParseImpl("<ApplicationResponse xmlns:cac='" +
            NsCac +
            "' xmlns:cbc='" +
            NsCbc +
            "'><cac:DocumentResponse>" +
            lines +
            "</cac:DocumentResponse></ApplicationResponse>");
        // The cac:DocumentResponse element
        return doc.GetChildAtIndex(0).GetChildAtIndex(0);
    }

    private static StaticContext CreateStaticContext()
    {
        var ret = new StaticContext();
        ret.DeclareNamespace("cac", NsCac);
        ret.DeclareNamespace("cbc", NsCbc);
        return ret;
    }

    private static string EvalExpr(string expr, IXdmItem? context)
    {
        var compiled = XPathCompiler.Compile(expr, CreateStaticContext());
        var ctx = compiled.CreateDynamicContext().WithFocus(context, 1, 1);
        var sb = new StringBuilder();
        foreach (var item in compiled.Evaluate(ctx))
        {
            if (sb.Length != 0)
                sb.Append(' ');
            sb.Append(FnAccessor.GetStringValue(item));
        }
        return sb.ToString();
    }

    private static bool Ebv(string expr, IXdmItem context)
    {
        var compiled = XPathCompiler.Compile(expr, CreateStaticContext());
        return compiled.EvaluateEffectiveBooleanValue(compiled.CreateDynamicContext().WithFocus(context, 1, 1));
    }

    private static void AssertError(string code, string expr, IXdmItem context)
    {
        try
        {
            EvalExpr(expr, context);
            Assert.Fail(expr + " should raise " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, expr);
        }
    }

    private static void AssertEbvError(string code, string expr, IXdmItem context)
    {
        try
        {
            Ebv(expr, context);
            Assert.Fail(expr + " should raise " + code);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, expr);
        }
    }

    [TestMethod]
    public void TestMlsDuplicatedStatus()
    {
        // The matching line comes first: the line with the duplicate is not looked at
        var matchFirst = Mls(LineBv + LineDup);
        Assert.AreEqual("true", EvalExpr(MlsTest, matchFirst));
        Assert.AreEqual("false", EvalExpr("empty(cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']])", matchFirst));
        Assert.AreEqual("true", EvalExpr("boolean(cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']])", matchFirst));
        Assert.AreEqual("false", EvalExpr("not(cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']])", matchFirst));
        Assert.IsTrue(Ebv("cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']]", matchFirst));
        Assert.IsTrue(Ebv("//cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']]", matchFirst));
        // A full evaluation still sees the duplicate
        AssertError("XPTY0004", "count(cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']])", matchFirst);

        // The line with the duplicate comes first: the error is raised before a match
        var dupFirst = Mls(LineDup + LineBv);
        AssertError("XPTY0004", MlsTest, dupFirst);
    }

    /// <summary>
    /// The existence of a path of child steps is answered depth-first: the first match ends the walk,
    /// and the results are those of the full evaluation for early, late and absent matches.
    /// </summary>
    [TestMethod]
    public void TestDepthFirst()
    {
        var early = ParseImpl("<r><s><x a='1'/></s><s><x/></s><s><x/></s></r>");
        var late = ParseImpl("<r><s><x/></s><s><x/></s><s><x/><x a='3'/></s></r>");
        var absent = ParseImpl("<r><s><x/></s><s><x/></s><s/></r>");
        foreach (var path in new string[] { "/r/s/x/@a", "r/s/x/@a", "//s/x/@a", "/r/s[last()]/x[@a]", "/r/s[2]/x/@a", "/r/s[x/@a]/x", "/r/s[x[@a = '3']]/x[not(@a)]" })
            foreach (var doc in new IXdmNode[] { early, late, absent })
            {
                var expected = EvalExpr("count(" + path + ") gt 0", doc);
                Assert.AreEqual(expected, EvalExpr("exists(" + path + ")", doc), path);
                Assert.AreEqual(("true".Equals(expected)), (Ebv(path, doc)), path);
            }
        Assert.AreEqual("true", EvalExpr("exists(/r/s/x/@a)", late.GetChildAtIndex(0).GetChildAtIndex(1)));
        Assert.AreEqual("true", EvalExpr("exists(/r/s[last()]/x[@a])", late));
        Assert.AreEqual("false", EvalExpr("exists(/r/s[2]/x/@a)", late));

        // A later context node whose predicate raises an error is not looked at after the first match;
        // the full evaluation raises it
        var error = ParseImpl("<r><s><x a='1'/></s><s><x a='z'/></s></r>");
        Assert.AreEqual("true", EvalExpr("exists(/r/s/x[xs:integer(@a) gt 0])", error));
        AssertError("FORG0001", "count(/r/s/x[xs:integer(@a) gt 0])", error);
        // The same for a boolean predicate of an earlier step, tested on the visited nodes only
        Assert.AreEqual("true", EvalExpr("exists(/r/s[xs:integer(x/@a) gt 0]/x)", error));
        AssertError("FORG0001", "count(/r/s[xs:integer(x/@a) gt 0]/x)", error);
        // Before the first match it is raised
        var errorFirst = ParseImpl("<r><s><x a='z'/></s><s><x a='1'/></s></r>");
        AssertError("FORG0001", "exists(/r/s/x[xs:integer(@a) gt 0])", errorFirst);
        // XPDY0050 for an absolute path in a tree without document root
        var parentless = IXdmNode.CreateElement(new XdmQName("r"));
        var s = IXdmNode.CreateElement(new XdmQName("s"));
        s.AppendChild(IXdmNode.CreateElement(new XdmQName("x")));
        parentless.AppendChild(s);
        AssertError("XPDY0050", "exists(/r/s/x)", parentless);
    }

    /// <summary>A long depth-first walk without a match stops when the evaluation is cancelled.</summary>
    [TestMethod]
    public void TestDepthFirstInterrupt()
    {
        var sb = new StringBuilder("<r>");
        for (var i = 0; i < 1000; ++i)
            sb.Append("<s><x/></s>");
        var doc = ParseImpl(sb.Append("</r>").ToString());
        var compiled = XPathCompiler.Compile("exists(/r/s/x/@a)", CreateStaticContext());
        var ctx = compiled.CreateDynamicContext().WithFocus(doc, 1, 1);
        // Cancelled within the walk, after the first context nodes were tried
        var calls = new AtomicInteger();
        ctx.SetInterrupt(() => calls.IncrementAndGet() > 500);
        try
        {
            compiled.Evaluate(ctx);
            Assert.Fail("Not cancelled");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("FOER0000", ex.Code);
        }
    }

    [TestMethod]
    public void TestBooleanContexts()
    {
        var matchFirst = Mls(LineBv + LineDup);
        var lines = "cac:LineResponse[cac:Response[normalize-space(cac:Status/cbc:StatusReasonCode) = 'BV']]";
        Assert.AreEqual("yes", EvalExpr("if (" + lines + ") then 'yes' else 'no'", matchFirst));
        Assert.AreEqual("true", EvalExpr("true() and " + lines, matchFirst));
        Assert.AreEqual("true", EvalExpr("false() or " + lines, matchFirst));
        Assert.AreEqual("true", EvalExpr("some $d in . satisfies $d/" + lines, matchFirst));
        // A predicate whose value is a node sequence
        Assert.AreEqual("1", EvalExpr("count(.[" + lines + "])", matchFirst));
        // Parenthesised
        Assert.AreEqual("true", EvalExpr("exists((" + lines + "))", matchFirst));
        // Left-to-right: the left operand is evaluated first and raises
        AssertError("XPTY0004", "normalize-space(cac:LineResponse/cac:Response/cac:Status/cbc:StatusReasonCode) = 'BV' or " + lines, matchFirst);
    }

    [TestMethod]
    public void TestResults()
    {
        var doc = ParseImpl(Doc);
        var root = doc.GetChildAtIndex(0);
        Assert.AreEqual("true", EvalExpr("exists(x)", root));
        Assert.AreEqual("false", EvalExpr("exists(z)", root));
        Assert.AreEqual("true", EvalExpr("exists(x[@a = 3])", root));
        Assert.AreEqual("false", EvalExpr("exists(x[@a = 2])", root));
        Assert.AreEqual("true", EvalExpr("exists(//x[@a])", root));
        Assert.AreEqual("true", EvalExpr("exists(/r/x[. = 'q'])", root));
        Assert.AreEqual("false", EvalExpr("exists(/r/x[. = 'z'])", root));
        Assert.AreEqual("true", EvalExpr("empty(/r/x[. = 'z'])", root));
        Assert.AreEqual("true", EvalExpr("exists(x/@a)", root));
        Assert.AreEqual("true", EvalExpr("exists(y/preceding-sibling::x[1][@a = 3])", root));
        Assert.AreEqual("false", EvalExpr("exists(y/preceding-sibling::x[1][@a = 1])", root));
        Assert.AreEqual("true", EvalExpr("exists(y/preceding-sibling::x[last()][@a = 1])", root));
        // Several context nodes, also through the name index
        Assert.AreEqual("true", EvalExpr("exists(/r/x/following-sibling::y)", root));
        Assert.AreEqual("true", EvalExpr("exists((x, y)//text()[. = 'r'])", root));
        Assert.AreEqual("true", EvalExpr("exists(/descendant::x//text())", root));
    }

    [TestMethod]
    public void TestPositionalPredicates()
    {
        var root = ParseImpl(Doc).GetChildAtIndex(0);
        // Earlier predicates filter completely, the last one counts on their result
        Assert.AreEqual("true", EvalExpr("exists(x[@a][2][. = 'r'])", root));
        Assert.AreEqual("false", EvalExpr("exists(x[@a][2][. = 'q'])", root));
        Assert.AreEqual("true", EvalExpr("exists(x[2])", root));
        Assert.AreEqual("false", EvalExpr("exists(x[4])", root));
        Assert.AreEqual("true", EvalExpr("exists(x[last()][. = 'r'])", root));
        Assert.AreEqual("false", EvalExpr("exists(x[last()][. = 'p'])", root));
        Assert.AreEqual("true", EvalExpr("exists(x[position() = 3])", root));
        Assert.AreEqual("true", EvalExpr("exists(x[@a][last()])", root));
        Assert.AreEqual("false", EvalExpr("exists(x[@a][3])", root));
        Assert.AreEqual("true", EvalExpr("let $n := 2 return exists(x[$n])", root));
        Assert.AreEqual("false", EvalExpr("let $n := 5 return exists(x[$n])", root));
        // Atomic sequences
        Assert.AreEqual("true", EvalExpr("exists((1, 2, 3)[. = 2])", root));
        Assert.AreEqual("false", EvalExpr("exists((1, 2, 3)[. = 4])", root));
        Assert.AreEqual("true", EvalExpr("exists((1, 2, 3)[3])", root));
        Assert.AreEqual("false", EvalExpr("exists((1, 2, 3)[4])", root));
        Assert.AreEqual("true", EvalExpr("exists((5, 6, 7)[last() - 1][. = 6])", root));
    }

    [TestMethod]
    public void TestEffectiveBooleanValue()
    {
        var root = ParseImpl(Doc).GetChildAtIndex(0);
        // One atomic value decides by its value
        Assert.IsTrue(Ebv("(0, 1, 2)[. = 2]", root));
        Assert.IsFalse(Ebv("(0, 1, 2)[. = 0]", root));
        Assert.IsFalse(Ebv("(0, 1, 2)[1]", root));
        Assert.IsTrue(Ebv("(0, 1, 2)[2]", root));
        Assert.IsFalse(Ebv("('', 'a')[1]", root));
        Assert.IsFalse(Ebv("(0, 1, 2)[. = 5]", root));
        Assert.AreEqual("false", EvalExpr("boolean((0, 1)[. = 0])", root));
        Assert.AreEqual("true", EvalExpr("not((0, 1)[. = 0])", root));
        // A node first: true
        Assert.IsTrue(Ebv("(x, 1)[true()]", root));
        Assert.AreEqual("true", EvalExpr("boolean((x, 1, 2)[true()])", root));
        // An atomic value first and a second item: FORG0006
        AssertEbvError("FORG0006", "(1, 2)", root);
        AssertEbvError("FORG0006", "(1, 2)[. > 0]", root);
        AssertEbvError("FORG0006", "(1, x)[true()]", root);
        AssertError("FORG0006", "boolean((1, 2)[. > 0])", root);
        AssertError("FORG0006", "not((1, 2)[. > 0])", root);
        AssertError("FORG0006", "if ((1, 2)[. > 0]) then 1 else 0", root);
        AssertError("FORG0006", "(1, 2)[. > 0] and true()", root);
        // Not a node and not a single atomic value
        AssertEbvError("FORG0006", "(map { }, 1)[1]", root);
        // Errors in parts that decide the result are raised
        AssertError("FOER0000", "exists(x[error()])", root);
        AssertEbvError("FOER0000", "x[if (@a = 3) then error() else false()]", root);
        // A context item that is not a node is an error before any match
        AssertError("XPTY0019", "exists((x, 1)/@a)", root);
        AssertError("XPTY0019", "exists((1, x)/@a)", root);
    }

    [TestMethod]
    public void TestSubtreeAttributes()
    {
        // "//@name" is answered from the attribute index; the early exit must
        // neither consume the attribute step in the prefix nor bypass the index
        var doc = ParseImpl(Doc);
        var root = doc.GetChildAtIndex(0);
        Assert.AreEqual("true", EvalExpr("exists(//@a)", doc));
        Assert.AreEqual("false", EvalExpr("exists(//@b)", doc));
        Assert.AreEqual("false", EvalExpr("not(//@a)", root));
        Assert.AreEqual("true", EvalExpr("empty(//@b)", root));
        Assert.IsTrue(Ebv("//@a", root));
        Assert.IsTrue(Ebv("//@a[. = '3']", root));
        Assert.IsFalse(Ebv("//@a[. = '2']", root));
        Assert.IsTrue(Ebv("x//@a", root));
        Assert.IsFalse(Ebv("y//@a", root));
        // The attribute step inside the prefix, a later step decides
        Assert.IsTrue(Ebv("//@a/..", root));
        Assert.AreEqual("true", EvalExpr("exists(//@a/parent::x)", doc));
        Assert.AreEqual("false", EvalExpr("exists(//@a/parent::y)", doc));
    }

    [TestMethod]
    public void TestEmptyByNameIndex()
    {
        // The last step names an element the document does not contain: the
        // name index answers without evaluating the prefix
        var doc = ParseImpl("<Invoice xmlns:cac='" +
            NsCac +
            "' xmlns:cbc='" +
            NsCbc +
            "'><cac:InvoiceLine><cbc:ID>1</cbc:ID><cac:Item><cbc:Name>a</cbc:Name></cac:Item>" +
            "</cac:InvoiceLine><cac:InvoiceLine><cbc:ID>2</cbc:ID></cac:InvoiceLine>" +
            "<cbc:Note>n</cbc:Note></Invoice>");
        var root = doc.GetChildAtIndex(0);
        Assert.AreEqual("true", EvalExpr("not((cac:InvoiceLine|cac:CreditNoteLine)/cbc:UUID)", root));
        Assert.AreEqual("true", EvalExpr("empty((cac:InvoiceLine|cac:CreditNoteLine)/cac:Item/cac:TaxScheme/cbc:TaxTypeCode)", root));
        Assert.IsFalse(Ebv("(cac:InvoiceLine|cac:CreditNoteLine)/cbc:UUID", root));
        Assert.IsFalse(Ebv("/Invoice/cac:InvoiceLine//cbc:UUID", root));
        Assert.IsFalse(Ebv("cac:InvoiceLine/descendant::cbc:UUID[1]", root));
        Assert.AreEqual("0", EvalExpr("count((cac:InvoiceLine|cac:CreditNoteLine)/cbc:UUID)", root));
        Assert.AreEqual("", EvalExpr("(cac:InvoiceLine|cac:CreditNoteLine)/cbc:UUID", root));
        // The name occurs: the path is evaluated
        Assert.AreEqual("true", EvalExpr("exists((cac:InvoiceLine|cac:CreditNoteLine)/cbc:ID)", root));
        Assert.AreEqual("1 2", EvalExpr("(cac:InvoiceLine|cac:CreditNoteLine)/cbc:ID", root));
        Assert.AreEqual("a", EvalExpr("((cac:InvoiceLine)/cac:Item | cac:Nothing)/cbc:Name", root));
        // The name occurs elsewhere in the document only
        Assert.AreEqual("false", EvalExpr("exists(cac:InvoiceLine/cbc:Note)", root));
        Assert.AreEqual("0", EvalExpr("count(cac:InvoiceLine/cac:Item/cbc:ID)", root));

        // Errors of the prefix are still raised: a context item that is no node
        // or is absent
        AssertError("XPTY0020", "exists((cac:InvoiceLine|cac:CreditNoteLine)/cbc:UUID)", XdmAtomic.Integer(1));
        AssertEbvError("XPTY0020", "cac:InvoiceLine/cbc:UUID", XdmAtomic.String("x"));
        AssertError("XPTY0020", "count(/Invoice/cbc:UUID)", XdmAtomic.Integer(1));
        var noFocus = XPathCompiler.Compile("exists(cac:InvoiceLine/cbc:UUID)", CreateStaticContext());
        try
        {
            noFocus.Evaluate(noFocus.CreateDynamicContext());
            Assert.Fail("XPDY0002 expected");
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPDY0002", ex.Code);
        }
        // Prefixes that may raise an error are evaluated
        AssertError("FOER0000", "exists(cac:InvoiceLine[error()]/cbc:UUID)", root);
        AssertError("FOER0000", "exists((cac:InvoiceLine[error()] | cac:CreditNoteLine)/cbc:UUID)", root);
        AssertError("FOER0000", "count(cac:InvoiceLine/cac:Item[error()]/cbc:UUID)", root);
        AssertEbvError("XPTY0019", "(1, cac:InvoiceLine)/cbc:UUID", root);
        AssertError("XPTY0019", "let $v := 1 return exists($v/cac:Item/cbc:UUID)", root);
        AssertError("XPTY0004", "exists((cac:InvoiceLine except 1)/cbc:UUID)", root);

        // A tree whose root is no document node: "/" raises XPDY0050
        var element = IXdmNode.CreateElement(new XdmQName("r"));
        element.AppendChild(IXdmNode.CreateElement(new XdmQName("x")));
        AssertError("XPDY0050", "exists(/r/x/zz)", element);
        Assert.AreEqual("false", EvalExpr("exists(x/zz)", element));

        // A structural change drops the index: the new element is found
        var line = root.GetChildAtIndex(0);
        Assert.AreEqual("false", EvalExpr("exists(cac:InvoiceLine/cac:Item/cbc:UUID)", root));
        line.GetChildAtIndex(1).AppendChild(IXdmNode.CreateElement(new XdmQName(NsCbc, "UUID", "cbc")));
        Assert.AreEqual("true", EvalExpr("exists(cac:InvoiceLine/cac:Item/cbc:UUID)", root));
        doc.AssignDocumentOrder();
        Assert.AreEqual("true", EvalExpr("exists(cac:InvoiceLine/cac:Item/cbc:UUID)", root));
        Assert.AreEqual("1", EvalExpr("count((cac:InvoiceLine|cac:CreditNoteLine)/cac:Item/cbc:UUID)", root));
    }

    private static bool IsEmptyByNameIndexImpl(string path, IXdmItem context)
    {
        var compiled = XPathCompiler.Compile(path, CreateStaticContext());
        return XPathOperators.IsEmptyByNameIndex((IExpr.PathExpr)compiled.Expression, compiled.CreateDynamicContext().WithFocus(context, 1, 1));
    }

    [TestMethod]
    public void TestPublicEmptyByNameIndex()
    {
        var doc = ParseImpl("<Invoice xmlns:cac='" +
            NsCac +
            "' xmlns:cbc='" +
            NsCbc +
            "'><cac:InvoiceLine><cbc:ID>1</cbc:ID><cac:Item><cbc:Name>a</cbc:Name></cac:Item>" +
            "</cac:InvoiceLine><cbc:Note>n</cbc:Note></Invoice>");
        var root = doc.GetChildAtIndex(0);
        var line = root.GetChildAtIndex(0);
        // A last descendant step builds the index at once (its evaluation would build it anyway)
        Assert.IsTrue(IsEmptyByNameIndexImpl("/Invoice/cac:InvoiceLine//cbc:UUID", root));
        // Now the index is there and child steps use it
        Assert.IsTrue(IsEmptyByNameIndexImpl("cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReason", line));
        Assert.IsTrue(IsEmptyByNameIndexImpl("(cac:InvoiceLine|cac:CreditNoteLine)/cbc:UUID", root));
        // Not decidable: the name occurs, a single step, a predicate in the prefix,
        // a context item that is no node
        Assert.IsFalse(IsEmptyByNameIndexImpl("cac:Item/cbc:Name", line));
        Assert.IsFalse(IsEmptyByNameIndexImpl("cbc:UUID", line));
        Assert.IsFalse(IsEmptyByNameIndexImpl("cac:Item[1]/cbc:UUID", line));
        Assert.IsFalse(IsEmptyByNameIndexImpl("cac:Item/cbc:UUID", XdmAtomic.Integer(1)));
    }

    [TestMethod]
    public void TestEmptyByNameIndexBuiltWhenRepeated()
    {
        var sb = new StringBuilder("<Invoice xmlns:cac='" + NsCac + "' xmlns:cbc='" + NsCbc + "'>");
        for (var i = 0; i < 100; ++i)
            sb.Append("<cac:InvoiceLine><cbc:ID>").Append(i).Append("</cbc:ID></cac:InvoiceLine>");
        var doc = ParseImpl(sb.Append("</Invoice>").ToString());
        var line = doc.GetChildAtIndex(0).GetChildAtIndex(0);
        // The per-line shape with a last child step: without an index it is evaluated, until it was
        // asked often enough to pay for building the index (a quarter of the 301 nodes)
        var path = "cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReason";
        var calls = 1;
        while (!IsEmptyByNameIndexImpl(path, line))
        {
            Assert.IsTrue(calls < 100);
            ++calls;
        }
        Assert.AreEqual(doc.EndOrder / 4, calls);
        // The result is the same either way
        Assert.AreEqual("false", EvalExpr("exists(" + path + ")", line));
        Assert.IsTrue(IsEmptyByNameIndexImpl(path, line));
    }
}
