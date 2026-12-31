// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Streaming;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests;

/// <summary>Test class for XPathStreamabilityAnalyzer.</summary>
[TestClass]
public sealed class XPathStreamabilityAnalyzerTest
{
    private const string NsF = "urn:f";
    private static readonly XdmQName Check = new XdmQName(NsF, "check", "f");
    private static readonly SeqType StringOpt = SeqType.Of(ItemType.Atomic(AtomicType.String), Occurrence.ZeroOrOne);

    private static StaticContext CreateStaticContext()
    {
        FunctionLibrary lib = FunctionLibrary.Default .CreateChild();
        lib.Register(Check, [StringOpt], StringOpt, (ctx, args) => XdmSequence.Empty);
        StaticContext ret = new StaticContext();
        ret.DeclareNamespace("f", NsF);
        ret.DeclareNamespace("cac", "urn:cac");
        ret.DeclareNamespace("cbc", "urn:cbc");
        ret.DeclareVariable(new XdmQName("v"));
        ret.DeclareVariable(new XdmQName("ctx"));
        ret.SetFunctionLibrary(lib);
        return ret;
    }

    private static void AssertResult(XPathStreamabilityResult result, StreamabilityVerdict verdict, StreamabilityConstruct? construct, string? name)
    {
        Assert.AreEqual(verdict, result.Verdict, result.ToString());
        if (construct == null)
            Assert.IsNull(result.Reason, result.ToString());
        else
        {
            Assert.AreEqual(construct, result.Reason!.Construct, result.ToString());
            Assert.AreEqual(name, result.Reason!.Name, result.ToString());
        }
    }

    [TestMethod]
    public void TestExpressionsWithStreamedContext()
    {
        StaticContext sc = CreateStaticContext();
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer();
        Assert.IsTrue(analyzer.IsContextStreamed);

        XPathStreamabilityResult attr = analyzer.Analyze("@id = 'x'", sc);
        AssertResult(attr, StreamabilityVerdict.Motionless, null, null);
        Assert.IsTrue(attr.IsMotionless);
        Assert.IsTrue(attr.IsStreamable);

        AssertResult(analyzer.Analyze("exists(cbc:ID)", sc), StreamabilityVerdict.Consuming, StreamabilityConstruct.AxisStep, "child::cbc:ID");
        AssertResult(analyzer.Analyze("ancestor::cac:Invoice/@id", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.Analyze("$v + 1", sc), StreamabilityVerdict.Motionless, null, null);

        XPathStreamabilityResult sibling = analyzer.Analyze("preceding-sibling::cac:Line", sc);
        AssertResult(sibling, StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "preceding-sibling::cac:Line");
        Assert.IsFalse(sibling.IsStreamable);

        // Two consuming operands: the operator is the reason
        AssertResult(analyzer.Analyze("count(cac:A) + count(cac:B)", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Expression, "operator add");
        // The reason is found inside a predicate
        AssertResult(analyzer.Analyze("cac:Line[@id = following::cac:Line/@id]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "following::cac:Line");
        // An extension function that is not declared fails closed
        AssertResult(analyzer.Analyze("f:check(@id)", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "f:check#1");
    }

    [TestMethod]
    public void TestRootedPaths()
    {
        StaticContext sc = CreateStaticContext();
        XPathStreamabilityResult result = new XPathStreamabilityAnalyzer().Analyze("count(//cac:Line)", sc);
        AssertResult(result, StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "//");
        // The first step from which the path is free-ranging
        AssertResult(new XPathStreamabilityAnalyzer().Analyze("cac:Line/preceding::cac:X/@id", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "preceding::cac:X");
    }

    [TestMethod]
    public void TestGroundedContext()
    {
        StaticContext sc = CreateStaticContext();
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().SetContextStreamed(false);
        Assert.IsFalse(analyzer.IsContextStreamed);
        // A buffered context node may be navigated freely
        AssertResult(analyzer.Analyze("count(cac:A) + count(cac:B)", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.Analyze("preceding-sibling::cac:Line", sc), StreamabilityVerdict.Motionless, null, null);
    }

    [TestMethod]
    public void TestStreamedVariables()
    {
        StaticContext sc = CreateStaticContext();
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().AddStreamedVariable(new XdmQName("ctx"));
        AssertResult(analyzer.Analyze("$ctx/@id", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.Analyze("$ctx/cbc:ID", sc), StreamabilityVerdict.Consuming, StreamabilityConstruct.AxisStep, "child::cbc:ID");
        // A predicate runs once per node: no streamed variable inside it
        Assert.AreEqual(StreamabilityVerdict.FreeRanging, analyzer.Analyze("cbc:ID[exists($ctx)]", sc).Verdict);
        Assert.AreEqual(StreamabilityVerdict.FreeRanging, analyzer.Analyze("(cbc:ID)[$ctx/@id = 'a']", sc).Verdict);
        Assert.AreEqual(StreamabilityVerdict.FreeRanging, analyzer.Analyze("$ctx/cbc:ID[$ctx/@id = @ref]", sc).Verdict);
        // Not declared as streamed: grounded
        AssertResult(new XPathStreamabilityAnalyzer().Analyze("$ctx/cbc:ID", sc), StreamabilityVerdict.Motionless, null, null);
    }

    [TestMethod]
    public void TestDeclaredFunctions()
    {
        StaticContext sc = CreateStaticContext();
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().AddFunction(Check, StreamFunctionCategory.Unclassified, [StringOpt]);
        // The string parameter atomises the attribute
        AssertResult(analyzer.Analyze("f:check(@id)", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.Analyze("f:check(cbc:ID)", sc), StreamabilityVerdict.Consuming, StreamabilityConstruct.AxisStep, "child::cbc:ID");
    }

    [TestMethod]
    public void TestPatterns()
    {
        StaticContext sc = CreateStaticContext();
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer();
        AssertResult(analyzer.AnalyzePattern("cac:InvoiceLine", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.AnalyzePattern("cac:InvoiceLine[@id = 'x']", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.AnalyzePattern("cac:InvoiceLine[cbc:Quantity < 0]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "child::cbc:Quantity");
        AssertResult(analyzer.AnalyzePattern("cac:InvoiceLine[1]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.PositionalPredicate, "predicate");
        AssertResult(analyzer.AnalyzePattern("cac:A | cac:B[cbc:Quantity]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "child::cbc:Quantity");
        // A rooted path: the start is the reason
        AssertResult(analyzer.AnalyzePattern("$v/cac:A", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Variable, "$v");
        // With a buffered context, the predicates may read the subtree
        AssertResult(new XPathStreamabilityAnalyzer().SetContextStreamed(false)
                                                                                            .AnalyzePattern("cac:InvoiceLine[cbc:Quantity < 0]", sc), StreamabilityVerdict.Motionless, null, null);
    }

    private static StaticContext CreateXsltStaticContext()
    {
        FunctionLibrary lib = FunctionLibrary.CreateDefaultWithXsltSignatures();
        lib.Register(Check, [StringOpt], StringOpt, (ctx, args) => XdmSequence.Empty);
        StaticContext ret = new StaticContext();
        ret.DeclareNamespace("f", NsF);
        ret.DeclareNamespace("cac", "urn:cac");
        ret.DeclareNamespace("cbc", "urn:cbc");
        ret.DeclareVariable(new XdmQName("v"));
        ret.DeclareVariable(new XdmQName("ext"));
        ret.DeclareVariable(new XdmQName("node"));
        ret.SetFunctionLibrary(lib);
        return ret;
    }

    [TestMethod]
    public void TestBurstContext()
    {
        StaticContext sc = CreateXsltStaticContext();
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().SetContextMode(StreamContextMode.Burst);
        Assert.AreEqual(StreamContextMode.Burst, analyzer.ContextMode);
        Assert.IsFalse(analyzer.IsContextStreamed);

        // Motionless when streamed stays motionless
        AssertResult(analyzer.Analyze("@id = 'x'", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.Analyze("ancestor::cac:X/@id", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.Analyze("ancestor::cac:X/@id = cbc:ID", sc), StreamabilityVerdict.Burst, StreamabilityConstruct.AxisStep, "child::cbc:ID");

        // Needs only the subtree: burst, with the reason of the streamed analysis
        foreach (var expr in new string[] { "cbc:ID", "count(cac:Line) > 0", "cbc:A = 'x' or cbc:B = 'y'", "exists(cbc:A) and exists(cbc:B)", "sum(cac:L/cbc:A) = cbc:Total", "let $x := @id return $x = 'a'", "every $l in cac:Line satisfies $l/cbc:Q > 0", "cac:Line[cbc:Q > 0]/following-sibling::cac:Line", "cac:Line/cbc:A/../cbc:B", "string(.) = 'x'", "current()/cbc:ID = cbc:ID", "reverse(cac:Line)[1]/cbc:ID", "key('k', @id, .)", "count(document('x.xml')//cbc:ID) = count(cbc:ID)", "cac:Line[last()]/cbc:ID = cac:Line[1]/cbc:ID" })
        {
            XPathStreamabilityResult result = analyzer.Analyze(expr, sc);
            Assert.AreEqual(StreamabilityVerdict.Burst, result.Verdict, expr + ": " + result);
            Assert.IsTrue(result.IsBurstStreamable, expr);
            Assert.IsFalse(result.IsStreamable, expr);
            Assert.IsTrue(result.Reason != null, expr);
        }

        // Leaves the subtree
        AssertResult(analyzer.Analyze("../cbc:ID", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "parent::node()");
        AssertResult(analyzer.Analyze("//cbc:ID", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "//");
        AssertResult(analyzer.Analyze("/Invoice/cbc:ID", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Root, "/");
        AssertResult(analyzer.Analyze("preceding-sibling::cac:Line", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "preceding-sibling::cac:Line");
        AssertResult(analyzer.Analyze("cbc:A/preceding::cbc:B", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "preceding::cbc:B");
        AssertResult(analyzer.Analyze("key('k', @id)", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "key#2");
        AssertResult(analyzer.Analyze("key('k', @id, ..)", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "parent::node()");
        AssertResult(analyzer.Analyze("id('x')", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "id#1");
        AssertResult(analyzer.Analyze("count(root()//cbc:ID)", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "root#0");
        AssertResult(analyzer.Analyze("path(cbc:ID) = 'x'", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "path#1");
        // The string value of an ancestor needs its whole subtree
        AssertResult(analyzer.Analyze("string(ancestor::cac:X) = cbc:ID", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "ancestor::cac:X");
        AssertResult(analyzer.Analyze("let $p := .. return $p/cbc:X", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "parent::node()");
        AssertResult(analyzer.Analyze("ancestor::cac:X[cbc:ID]/@id = cbc:ID", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "ancestor::cac:X");
        // Undeclared extension functions fail closed
        AssertResult(analyzer.Analyze("f:check(@id)", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "f:check#1");
        // Function items that may carry nodes of the document fail closed
        AssertResult(analyzer.Analyze("filter(cac:Line, function ($l) { $l/cbc:Q > 0 })", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "filter#2");
        AssertResult(analyzer.Analyze("map { 'a' : cbc:A }?a/../..", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Expression, "mapconstructor");
    }

    [TestMethod]
    public void TestBurstVariablesAndFunctions()
    {
        StaticContext sc = CreateXsltStaticContext();
        XdmQName ext = new XdmQName("ext");
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().SetContextMode(StreamContextMode.Burst)
                                                                                                                                                                    .AddStreamedVariable(new XdmQName("node"))
                                                                                                                                                                    .AddExternalNodeVariable(ext);
        // An undeclared variable is a grounded value
        AssertResult(analyzer.Analyze("$v/cbc:X = cbc:Y", sc), StreamabilityVerdict.Burst, StreamabilityConstruct.AxisStep, "child::cbc:Y");
        // A variable of the subtree
        Assert.AreEqual(StreamabilityVerdict.Burst, analyzer.Analyze("$node/cbc:X = cbc:Y", sc).Verdict);
        // An external node variable can be compared, not navigated from
        Assert.AreEqual(StreamabilityVerdict.Burst, analyzer.Analyze("$ext = cbc:ID", sc).Verdict);
        AssertResult(analyzer.Analyze("$ext/cbc:X = cbc:ID", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Variable, "$ext");
        // Also where the expression is motionless otherwise
        AssertResult(analyzer.Analyze("$ext/cbc:X = 'a'", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Variable, "$ext");
        AssertResult(analyzer.Analyze("$ext/cbc:X", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Variable, "$ext");
        AssertResult(analyzer.Analyze("$ext = @id", sc), StreamabilityVerdict.Motionless, null, null);
        // A local variable shadows the external one
        Assert.AreEqual(StreamabilityVerdict.Burst, analyzer.Analyze("for $ext in cac:Line return $ext/cbc:X = cbc:ID", sc).Verdict);

        // Declared functions
        SeqType nodes = SeqType.Of(ItemType.Node(NodeTest.AnyNode), Occurrence.ZeroOrMore);
        analyzer.AddFunction(Check, StreamFunctionCategory.Absorbing, [nodes]);
        Assert.AreEqual(StreamabilityVerdict.Burst, analyzer.Analyze("f:check(cbc:ID) = cbc:X", sc).Verdict);
        AssertResult(analyzer.Analyze("f:check(..) = cbc:X", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "parent::node()");
        analyzer.AddFunction(Check, StreamFunctionCategory.Unclassified, [nodes]);
        AssertResult(analyzer.Analyze("f:check(cbc:ID) = cbc:X", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "f:check#1");
        // An ascent function climbs: navigation from its result is that of the ancestor axis
        analyzer.AddFunction(Check, StreamFunctionCategory.Ascent, [nodes]);
        AssertResult(analyzer.Analyze("f:check(.)/@id", sc), StreamabilityVerdict.Motionless, null, null);
        Assert.AreEqual(StreamabilityVerdict.FreeRanging, analyzer.Analyze("f:check(.)/*", sc).Verdict);
        Assert.AreEqual(StreamabilityVerdict.FreeRanging, analyzer.Analyze("f:check(.)/following::x", sc).Verdict);
        Assert.AreEqual(StreamabilityVerdict.FreeRanging, analyzer.Analyze("string(f:check(.))", sc).Verdict);
    }

    [TestMethod]
    public void TestBurstPatterns()
    {
        StaticContext sc = CreateXsltStaticContext();
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().SetContextMode(StreamContextMode.Burst)
                                                                                                                                                                    .AddExternalNodeVariable(new XdmQName("ext"));
        // Predicates of the last step that need only the subtree of the matched node
        AssertResult(analyzer.AnalyzePattern("cac:InvoiceLine[cbc:Quantity < 0]", sc), StreamabilityVerdict.Burst, StreamabilityConstruct.AxisStep, "child::cbc:Quantity");
        foreach (var pattern in new string[] { "cac:A[count(cac:B) > 1]", "cac:X/cac:A[cbc:B]", "cac:A[cbc:B] | cac:C[@id]", "//cac:A[cbc:B]", "/cac:X/cac:A[cbc:B][@id = 'a']", ".[cbc:B]", "cac:A[ancestor::cac:X/@id = cbc:B]" })
        {
            XPathStreamabilityResult result = analyzer.AnalyzePattern(pattern, sc);
            Assert.AreEqual(StreamabilityVerdict.Burst, result.Verdict, pattern + ": " + result);
            Assert.IsTrue(result.Reason != null, pattern);
        }
        AssertResult(analyzer.AnalyzePattern("cac:Line", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.AnalyzePattern("cac:Line[@id]", sc), StreamabilityVerdict.Motionless, null, null);
        AssertResult(analyzer.AnalyzePattern("cac:Line[@id = $ext]", sc), StreamabilityVerdict.Motionless, null, null);

        // Positional predicates, predicates that leave the subtree, predicates of other steps
        AssertResult(analyzer.AnalyzePattern("cac:Line[1]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.PositionalPredicate, "predicate");
        AssertResult(analyzer.AnalyzePattern("cac:Line[../cbc:X]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "parent::node()");
        AssertResult(analyzer.AnalyzePattern("cac:Line[key('k', @id)]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Function, "key#2");
        AssertResult(analyzer.AnalyzePattern("cac:X[cbc:Y]/cac:Line", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "child::cbc:Y");
        AssertResult(analyzer.AnalyzePattern("cac:Line[$ext/cbc:X = 'a']", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Variable, "$ext");
        AssertResult(analyzer.AnalyzePattern("$v/cac:A[cbc:B]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Variable, "$v");

        // The streamed mode is unchanged
        AssertResult(new XPathStreamabilityAnalyzer().AnalyzePattern("cac:InvoiceLine[cbc:Quantity < 0]", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "child::cbc:Quantity");
    }

    [TestMethod]
    public void TestDocumentElement()
    {
        StaticContext sc = CreateXsltStaticContext();
        foreach (var mode in new StreamContextMode[] { StreamContextMode.Streamed, StreamContextMode.Burst })
        {
            XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().SetContextMode(mode);
            // The document element is an ancestor-or-self of the context node
            foreach (var expr in new string[] { "/cac:Doc/@classification = 'x'", "/*/@version", "name(/*)", "exists(/cac:Doc[@a = 'b'])" })
            {
                XPathStreamabilityResult result = analyzer.Analyze(expr, sc);
                Assert.AreEqual(StreamabilityVerdict.Motionless, result.Verdict, mode + " " + expr + ": " + result);
            }
            // But not what is below it, or another child of the root
            foreach (var expr in new string[] { "/cac:Doc/cac:Title", "//cac:Para", "string(/*)", "/comment()" })
            {
                XPathStreamabilityResult result = analyzer.Analyze(expr, sc);
                Assert.AreEqual(StreamabilityVerdict.FreeRanging, result.Verdict, mode + " " + expr + ": " + result);
            }
        }
        var burst = new XPathStreamabilityAnalyzer().SetContextMode(StreamContextMode.Burst);
        AssertResult(burst.Analyze("/cac:Doc/@classification = cbc:ID", sc), StreamabilityVerdict.Burst, StreamabilityConstruct.AxisStep, "child::cbc:ID");
        AssertResult(burst.Analyze("/cac:Doc/cac:Title", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.Root, "/");
        AssertResult(burst.Analyze("//cac:Para", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "//");
        AssertResult(burst.AnalyzePattern("cac:Para[/cac:Doc/@classification = 'x']", sc), StreamabilityVerdict.Motionless, null, null);
    }

    [TestMethod]
    public void TestContextModes()
    {
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer();
        Assert.AreEqual(StreamContextMode.Streamed, analyzer.ContextMode);
        analyzer.SetContextStreamed(false);
        Assert.AreEqual(StreamContextMode.Grounded, analyzer.ContextMode);
        analyzer.SetContextStreamed(true);
        Assert.AreEqual(StreamContextMode.Streamed, analyzer.ContextMode);
        // Without burst mode, external node variables are grounded
        analyzer.AddExternalNodeVariable(new XdmQName("ext"));
        Assert.AreEqual(StreamabilityVerdict.Motionless, analyzer.Analyze("$ext/cbc:X = 'a'", CreateXsltStaticContext()).Verdict);
    }

    [TestMethod]
    public void TestBoundVariables()
    {
        StaticContext sc = CreateXsltStaticContext();
        XdmQName a = new XdmQName("a");
        XdmQName b = new XdmQName("b");
        sc.DeclareVariable(a);
        sc.DeclareVariable(b);
        // Motionless, consuming, burst, free-ranging; the second may use the first
        string[] bindings = { "@id", "cbc:ID", ".//cbc:Q", "parent::cac:X", "//cac:Y", "$a/cbc:Z", "'unused'" };
        string[] exprs = { "@id = 'x'", "cbc:ID = $a", "$a/cbc:X", "count($b) > 0", "$a = $b", "$a", "../cbc:ID" };
        foreach (var mode in Enum.GetValues<StreamContextMode>())
            foreach (var x in bindings)
                foreach (var y in bindings)
                    foreach (var expr in exprs)
                    {
                        XPathStreamabilityAnalyzer wrapped = new XPathStreamabilityAnalyzer().SetContextMode(mode);
                        XPathStreamabilityResult expected = wrapped.Analyze("let $a := (" +
                            x +
                            "), $b := (" +
                            y +
                            ") return " +
                            expr, sc);
                        XPathStreamabilityAnalyzer bound = new XPathStreamabilityAnalyzer().SetContextMode(mode);
                        XPathStreamabilityBinding bindingA = bound.AnalyzeBinding(x, sc);
                        bound.AddBoundVariable(a, bindingA);
                        bound.AddBoundVariable(b, bound.AnalyzeBinding(y, sc));
                        XPathStreamabilityResult actual = bound.Analyze(expr, sc);
                        string @case = mode + " $a := " + x + ", $b := " + y + ": " + expr;
                        Assert.AreEqual(expected.Verdict, actual.Verdict, @case);
                        Assert.AreEqual(expected.PostureSweep, actual.PostureSweep, @case);
                        Assert.AreEqual(expected.Reason, actual.Reason, @case);
                        // The binding on its own
                        Assert.AreEqual(new XPathStreamabilityAnalyzer().SetContextMode(mode).Analyze(x, sc).Verdict, bindingA.Result .Verdict, @case);
                    }

        // A free-ranging binding makes every expression free-ranging, used or not
        XPathStreamabilityAnalyzer analyzer = new XPathStreamabilityAnalyzer().SetContextMode(StreamContextMode.Burst);
        analyzer.AddBoundVariable(a, analyzer.AnalyzeBinding("//cac:Y", sc));
        AssertResult(analyzer.Analyze("@id = 'x'", sc), StreamabilityVerdict.FreeRanging, StreamabilityConstruct.AxisStep, "//");
    }
}
