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
/// Test class for the kept values of named function references and of maps built from literals
/// and function references: the item of a function that captures nothing and such a map are
/// returned again for the same resolved functions, a focus-dependent function and any other map
/// are created per evaluation, and a change of the function library is seen.
/// </summary>
[TestClass]
public sealed class FunctionReferenceTest
{
    private const string NsF = "urn:f";
    private static readonly XdmQName FX = new XdmQName(NsF, "x", "f");
    private static readonly SeqType IntegerOne = SeqType.Of(ItemType.Atomic(AtomicType.Integer), Occurrence.One);

    private static readonly IXdmNode DocNode;

    static FunctionReferenceTest()
    {
        DocNode = XdmParser.Parse("<r><a/><b/><c/></r>");
    }

    private static DynamicContext Ctx(CompiledXPath compiled)
    {
        return compiled.CreateDynamicContext().WithFocus(DocNode, 1, 1);
    }

    private static string Joined(XdmSequence seq)
    {
        var sb = new StringBuilder();
        foreach (var item in seq)
        {
            if (sb.Length != 0)
                sb.Append(' ');
            sb.Append(FnAccessor.GetStringValue(item));
        }
        return sb.ToString();
    }

    private static string EvalOrError(string expr)
    {
        try
        {
            var compiled = XPathCompiler.Compile(expr, new StaticContext());
            return Joined(compiled.Evaluate(Ctx(compiled)));
        }
        catch (XPathException ex)
        {
            return "error " + ex.Code;
        }
    }

    [TestMethod]
    public void TestFunctionItemKept()
    {
        var compiled = XPathCompiler.Compile("abs#1", new StaticContext());
        var first = compiled.Evaluate(Ctx(compiled));
        Assert.AreSame(first, compiled.Evaluate(Ctx(compiled)));
        Assert.AreEqual("3", Joined(XPathEvaluator.CallFunction(Ctx(compiled), first.First, [XdmSequence.Of(XdmAtomic.Integer(-3))])));
        // Called in a loop, the kept item gives the same results as the static call
        Assert.AreEqual(EvalOrError("for $i in (-2 to 2) return abs($i)"), EvalOrError("for $i in (-2 to 2) return abs#1($i)"));
    }

    [TestMethod]
    public void TestFocusDependentNotKept()
    {
        var compiled = XPathCompiler.Compile("name#0", new StaticContext());
        Assert.AreNotSame(compiled.Evaluate(Ctx(compiled)).First, compiled.Evaluate(Ctx(compiled)).First);
        // Each item captures the focus of its reference
        Assert.AreEqual("a b c", EvalOrError("/r/* ! name#0()"));
        Assert.AreEqual("a b c", EvalOrError("/r/* ! map { 'n' : name#0 }('n')()"));
        Assert.AreEqual("a b c", EvalOrError("/r/* ! map { 'n' : name#0, 'm' : abs#1 }('n')()"));
        // The form of XPathEvaluatorPropertyTest.testConstantMaps
        Assert.AreEqual("a,2.5 b,2.5 c,2.5", EvalOrError("/r/* ! (let $m := map { 'a' : abs#1, 1 : name#0 } return string-join(" +
            "for $k in sort(map:keys($m), (), function ($x) { string($x) || ($x instance of xs:integer) }) " +
            "return let $v := $m($k) return string(if ($v instance of function(*)) " +
            "then (if (function-arity($v) eq 0) then $v() else $v(-2.5)) else $v), ','))"));
    }

    [TestMethod]
    public void TestConstantMapKept()
    {
        foreach (var expr in new string[] { "map { 'a' : abs#1, 'b' : 1, 3 : string#1 }", "map { 'a' : 1 }", "map { }" })
        {
            var compiled = XPathCompiler.Compile(expr, new StaticContext());
            var first = compiled.Evaluate(Ctx(compiled));
            Assert.AreSame(first, compiled.Evaluate(Ctx(compiled)), expr);
        }
        // A key that is no literal or a value that is neither a literal nor a function reference:
        // built per evaluation
        foreach (var expr in new string[] { "map { string('a') : abs#1 }", "map { 'a' : abs#1, 'b' : (1, 2) }" })
        {
            var compiled = XPathCompiler.Compile(expr, new StaticContext());
            Assert.AreNotSame(compiled.Evaluate(Ctx(compiled)), compiled.Evaluate(Ctx(compiled)), expr);
        }
        // The kept map in a loop: the same results as the map built each time
        Assert.AreEqual(EvalOrError("for $k in ('a', 'b', 'c') return map { string('a') : abs#1, 'b' : round#1 }($k)(-2.5)"), EvalOrError("for $k in ('a', 'b', 'c') return map { 'a' : abs#1, 'b' : round#1 }($k)(-2.5)"));
    }

    [TestMethod]
    public void TestDuplicateKeyRaisedEveryTime()
    {
        CompiledXPath compiled;
        try
        {
            compiled = XPathCompiler.Compile("map { 'a' : abs#1, 'a' : 2 }", new StaticContext());
        }
        catch (XPathException ex)
        {
            // Raised statically: nothing is evaluated
            Assert.AreEqual("XQDY0137", ex.Code);
            return;
        }
        for (var i = 0; i < 2; ++i)
            try
            {
                compiled.Evaluate(Ctx(compiled));
                Assert.Fail();
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("XQDY0137", ex.Code);
            }
    }

    [TestMethod]
    public void TestLibraryChangeSeen()
    {
        var lib = FunctionLibrary.Default.CreateChild();
        lib.Register(FX, [IntegerOne], IntegerOne, (ctx, args) => XdmSequence.Of(XdmAtomic.Integer(1)));
        var sc = new StaticContext().SetFunctionLibrary(lib);
        sc.DeclareNamespace("f", NsF);
        var @ref = XPathCompiler.Compile("f:x#1(0)", sc);
        var map = XPathCompiler.Compile("map { 'k' : f:x#1 }('k')(0)", sc);
        Assert.AreEqual("1", Joined(@ref.Evaluate(Ctx(@ref))));
        Assert.AreEqual("1", Joined(map.Evaluate(Ctx(map))));
        // The registration replaces the function: the references resolve to the new one
        lib.Register(FX, [IntegerOne], IntegerOne, (ctx, args) => XdmSequence.Of(XdmAtomic.Integer(2)));
        Assert.AreEqual("2", Joined(@ref.Evaluate(Ctx(@ref))));
        Assert.AreEqual("2", Joined(map.Evaluate(Ctx(map))));
    }
}
