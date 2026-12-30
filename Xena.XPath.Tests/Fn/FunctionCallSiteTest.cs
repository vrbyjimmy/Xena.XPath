// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Parser;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Test class for FunctionCallSite: the cached resolution of a static
/// call is always the one of a direct int).
/// </summary>
[TestClass]
public sealed class FunctionCallSiteTest
{
    private const string Ns = "urn:test:site";
    private static readonly XdmQName F = new XdmQName(Ns, "f");
    private static readonly SeqType String = SeqType.Of(ItemType.Atomic(AtomicType.String), Occurrence.One);

    private static XPathFunction Const(string s)
    {
        return (ctx, args) => XdmSequence.Of(XdmAtomic.String(s));
    }

    private static XPathFunction Prefix(string prefix)
    {
        return (ctx, args) => XdmSequence.Of(XdmAtomic.String(prefix + ((XdmAtomic)args[0][0]).StringValue));
    }

    /// <summary>The type name and the value of the first argument.</summary>
    private static XPathFunction DescribeArg()
    {
        return (ctx, args) =>
        {
            var arg = (XdmAtomic)args[0][0];
            return XdmSequence.Of(XdmAtomic.String(arg.Type.QualifiedName + ":" + arg.Lexical));
        };
    }

    private static string EvalExpr(IExpr expr, FunctionLibrary? lib, bool compat)
    {
        var sc = new StaticContext().SetFunctionLibrary(lib!).SetXPath10Compatibility(compat);
        return ((XdmAtomic)XPathEvaluator.Evaluate(expr, new DynamicContext(sc))[0]).StringValue;
    }

    private static string EvalExpr(IExpr expr, FunctionLibrary? lib)
    {
        return EvalExpr(expr, lib, false);
    }

    private static string EvalError(IExpr expr, FunctionLibrary lib, bool compat)
    {
        try
        {
            EvalExpr(expr, lib, compat);
            Assert.Fail();
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    private static IExpr ParseImpl(string expr, FunctionLibrary lib)
    {
        var sc = new StaticContext().SetFunctionLibrary(lib).DeclareNamespace("t", Ns);
        return XPathParser.Parse(expr, sc);
    }

    [TestMethod]
    public void TestSameAsDirectLookup()
    {
        var lib = FunctionLibrary.CreateDefault();
        var site = new FunctionCallSite();
        var siteNone = new FunctionCallSite();
        var concat = new XdmQName(XdmConstants.NsFn, "concat");
        var substring = new XdmQName(XdmConstants.NsFn, "substring");
        for (var i = 0; i < 3; ++i)
        {
            Assert.AreSame(lib.GetFunction(substring, 2), site.GetFunction(lib, substring, 2));
            Assert.IsNull(siteNone.GetFunction(lib, new XdmQName(Ns, "none"), 1));
        }
        // A variadic function: the one created on demand
        var site2 = new FunctionCallSite();
        var def = site2.GetFunction(lib, concat, 4);
        Assert.IsNotNull(def);
        Assert.AreSame(lib.GetFunction(concat, 4), def);
        Assert.AreSame(def, site2.GetFunction(lib, concat, 4));
    }

    [TestMethod]
    public void TestRegistrationAfterFirstCall()
    {
        var lib = new FunctionLibrary();
        var site = new FunctionCallSite();
        // Unknown first, cached as such
        Assert.IsNull(site.GetFunction(lib, F, 0));
        Assert.IsNull(site.GetFunction(lib, F, 0));
        lib.RegisterParsed(F, [], String, Const("a"), false);
        var a = site.GetFunction(lib, F, 0);
        Assert.IsNotNull(a);
        Assert.AreSame(lib.GetFunction(F, 0), a);
        // Replacing the function with the same name and arity
        lib.RegisterParsed(F, [], String, Const("b"), false);
        var b = site.GetFunction(lib, F, 0);
        Assert.AreNotEqual(a, b);
        Assert.AreSame(lib.GetFunction(F, 0), b);
        // A registration of another name changes nothing for this site
        lib.Register(Ns, "g", "() as xs:string", Const("g"));
        Assert.AreSame(b, site.GetFunction(lib, F, 0));
    }

    [TestMethod]
    public void TestFrozenLibrary()
    {
        var root = new FunctionLibrary();
        root.RegisterParsed(F, [], String, Const("a"), false);
        var child = root.CreateChild();
        var site = new FunctionCallSite();
        var a = site.GetFunction(child, F, 0);
        Assert.AreSame(root.GetFunction(F, 0), a);
        // Changed after the entry was made, then frozen: the entry of the unfrozen library is not kept
        child.RegisterParsed(F, [], String, Const("b"), false);
        root.Freeze();
        child.Freeze();
        var b = site.GetFunction(child, F, 0);
        Assert.AreSame(child.GetFunction(F, 0), b);
        Assert.AreNotEqual(a, b);
        for (var i = 0; i < 3; ++i)
            Assert.AreSame(b, site.GetFunction(child, F, 0));
        // Another library at the same site still gets its own result
        Assert.AreSame(a, site.GetFunction(root, F, 0));
        Assert.AreSame(b, site.GetFunction(child, F, 0));

        // Frozen without a change after the entry was made: the definition is kept
        var other = FunctionLibrary.Default.CreateChild();
        other.RegisterParsed(F, [], String, Const("c"), false);
        var site2 = new FunctionCallSite();
        var c = site2.GetFunction(other, F, 0);
        other.Freeze();
        Assert.AreSame(c, site2.GetFunction(other, F, 0));
        Assert.AreSame(c, site2.GetFunction(other, F, 0));
        Assert.AreEqual("c", EvalExpr(ParseImpl("t:f()", other), other));
    }

    [TestMethod]
    public void TestChildLibraries()
    {
        var root = new FunctionLibrary();
        root.RegisterParsed(F, [], String, Const("root"), false);
        var child = root.CreateChild();
        var grandChild = child.CreateChild();
        var site = new FunctionCallSite();
        var rootDef = root.GetFunction(F, 0);
        Assert.AreSame(rootDef, site.GetFunction(grandChild, F, 0));
        // Overridden in the middle library after the first call
        child.RegisterParsed(F, [], String, Const("child"), false);
        var childDef = child.GetFunction(F, 0);
        Assert.AreNotEqual(rootDef, childDef);
        Assert.AreSame(childDef, site.GetFunction(grandChild, F, 0));
        // Hidden in the grandchild
        grandChild.Hide(F, 0);
        Assert.IsNull(site.GetFunction(grandChild, F, 0));
        // Alternating libraries at one site: each gets its own result
        for (var i = 0; i < 3; ++i)
        {
            Assert.AreSame(rootDef, site.GetFunction(root, F, 0));
            Assert.AreSame(childDef, site.GetFunction(child, F, 0));
            Assert.IsNull(site.GetFunction(grandChild, F, 0));
        }
        // Replaced in the root: visible through the root only, the child keeps its own
        root.RegisterParsed(F, [], String, Const("root2"), false);
        Assert.AreSame(root.GetFunction(F, 0), site.GetFunction(root, F, 0));
        Assert.AreNotEqual(rootDef, site.GetFunction(root, F, 0));
        Assert.AreSame(childDef, site.GetFunction(child, F, 0));
    }

    [TestMethod]
    public void TestVariadicRegisteredLater()
    {
        var root = new FunctionLibrary();
        var child = root.CreateChild();
        var site = new FunctionCallSite();
        Assert.IsNull(site.GetFunction(child, F, 3));
        root.RegisterVariadic(Ns, "f", 1, "item()*", "xs:string", Const("v"));
        var def = site.GetFunction(child, F, 3);
        Assert.IsNotNull(def);
        Assert.AreSame(child.GetFunction(F, 3), def);
    }

    /// <summary>
    /// One parsed expression evaluated with several libraries and with a library
    /// changed between evaluations gives the result of a fresh lookup each time.
    /// </summary>
    [TestMethod]
    public void TestExpressionWithSeveralLibraries()
    {
        var @base = FunctionLibrary.CreateDefault();
        @base.RegisterParsed(F, [String], String, Prefix("base:"), false);
        var pkg = @base.CreateChild();
        pkg.RegisterParsed(F, [String], String, Prefix("pkg:"), false);
        var expr = ParseImpl("t:f('x') || '/' || concat('a', 'b', 'c')", @base);
        for (var i = 0; i < 3; ++i)
        {
            Assert.AreEqual("base:x/abc", EvalExpr(expr, @base));
            Assert.AreEqual("pkg:x/abc", EvalExpr(expr, pkg));
        }
        // Hidden in the package after the first evaluation: XPST0017
        pkg.Hide(F, 1);
        try
        {
            EvalExpr(expr, pkg);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPST0017", ex.Code);
        }
        Assert.AreEqual("base:x/abc", EvalExpr(expr, @base));
        // Registered again
        pkg.RegisterParsed(F, [String], String, Const("again"), false);
        Assert.AreEqual("again/abc", EvalExpr(expr, pkg));
    }

    /// <summary>
    /// A literal argument is converted once per resolved definition and
    /// compatibility mode: the result is always the one of the conversion of the
    /// current definition, also when the definition changes between calls.
    /// </summary>
    [TestMethod]
    public void TestConvertedLiterals()
    {
        var @double = SeqType.Of(ItemType.Atomic(AtomicType.Double), Occurrence.One);
        var @decimal = SeqType.Of(ItemType.Atomic(AtomicType.Decimal), Occurrence.One);
        var @base = FunctionLibrary.CreateDefault();
        @base.RegisterParsed(F, [@double], String, DescribeArg(), false);
        var pkg = @base.CreateChild();
        pkg.RegisterParsed(F, [String], String, DescribeArg(), false);
        var expr = ParseImpl("t:f(2)", @base);
        var stringExpr = ParseImpl("t:f('2')", @base);
        for (var i = 0; i < 3; ++i)
        {
            // Promoted to xs:double for the base definition
            Assert.AreEqual("xs:double:2", EvalExpr(expr, @base));
            // No conversion to xs:string: XPTY0004 on every call
            Assert.AreEqual("XPTY0004", EvalError(expr, pkg, false));
            // XPath 1.0 compatibility mode: fn:string
            Assert.AreEqual("xs:string:2", EvalExpr(expr, pkg, true));
            // XPath 1.0 compatibility mode: fn:number, otherwise an error
            Assert.AreEqual("xs:double:2", EvalExpr(stringExpr, @base, true));
            Assert.AreEqual("XPTY0004", EvalError(stringExpr, @base, false));
            Assert.AreEqual("xs:string:2", EvalExpr(stringExpr, pkg, false));
        }
        // Replaced after the first calls: the literal is converted for the new
        // definition
        @base.RegisterParsed(F, [@decimal], String, DescribeArg(), false);
        Assert.AreEqual("xs:integer:2", EvalExpr(expr, @base));
        Assert.AreEqual("XPTY0004", EvalError(stringExpr, @base, false));
    }

    /// <summary>
    /// A literal whose conversion fails raises its error at the time of the call
    /// of a direct conversion: after the errors of the arguments before it.
    /// </summary>
    [TestMethod]
    public void TestLiteralConversionErrorMoment()
    {
        var lib = FunctionLibrary.CreateDefault();
        var bad = ParseImpl("substring('abc', 'x')", lib);
        var earlier = ParseImpl("substring(error(QName('urn:test:site', 'first')), 'x')", lib);
        var good = ParseImpl("substring('abcd', 2) || substring('abcd', 2, 2)", lib);
        for (var i = 0; i < 3; ++i)
        {
            Assert.AreEqual("XPTY0004", EvalError(bad, lib, false));
            Assert.AreEqual("first", EvalError(earlier, lib, false));
            Assert.AreEqual("bcdbc", EvalExpr(good, lib));
        }
    }

    /// <summary>
    /// Every arity gets its arguments in order, literal and computed ones mixed,
    /// whatever list the evaluator passes for that arity.
    /// </summary>
    [TestMethod]
    public void TestArgumentsOfEveryArity()
    {
        var lib = FunctionLibrary.CreateDefault();
        for (var arity = 0; arity <= 5; ++arity)
        {
            List<SeqType> @params = new();
            for (var i = 0; i < arity; ++i)
                @params.Add(String);
            lib.RegisterParsed(F, @params, String, (ctx, args) =>
            {
                var sb = new StringBuilder().Append(args.Count).Append(':');
                foreach (var arg in args)
                    sb.Append(((XdmAtomic)arg[0]).StringValue);
                return XdmSequence.Of(XdmAtomic.String(sb.ToString()));
            }, false);
        }
        var expr = ParseImpl("t:f() || t:f('a') || t:f('a', string(1 + 1)) || t:f(string(3), 'b', 'c') ||" +
            " t:f('a', 'b', 'c', 'd') || t:f('a', 'b', string(5), 'd', 'e')", lib);
        for (var i = 0; i < 2; ++i)
            Assert.AreEqual("0:1:a2:a23:3bc4:abcd5:ab5de", EvalExpr(expr, lib));
    }

    /// <summary>
    /// The site does not take part in the equality of the call node: two nodes
    /// with the same name and argument list are equal, also after one of them
    /// was evaluated.
    /// </summary>
    [TestMethod]
    public void TestEquality()
    {
        var lib = FunctionLibrary.CreateDefault();
        var a = (IExpr.FunctionCallExpr)ParseImpl("concat('a', 'b')", lib);
        var b = new IExpr.FunctionCallExpr(a.Name, a.Args);
        EvalExpr(a, lib);
        Assert.AreEqual(a, b);
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
    }

    /// <summary>Concurrent evaluation with two libraries at one call site.</summary>
    [TestMethod]
    public void TestConcurrent()
    {
        var @base = FunctionLibrary.CreateDefault();
        @base.RegisterParsed(F, [], String, Const("base"), false);
        var pkg = @base.CreateChild();
        pkg.RegisterParsed(F, [], String, Const("pkg"), false);
        var expr = ParseImpl("t:f()", @base);
        var tasks = new List<Task<string>>();
        for (var t = 0; t < 8; ++t)
        {
            var pkgFlag = (t % 2) == 0;
            tasks.Add(Task.Run(() =>
            {
                for (var i = 0; i < 2_000; ++i)
                {
                    var got = EvalExpr(expr, pkgFlag ? pkg : @base);
                    if (!got.Equals(pkgFlag ? "pkg" : "base", StringComparison.Ordinal))
                        return got;
                }
                return "ok";
            }));
        }
        foreach (var task in tasks)
            Assert.AreEqual("ok", task.Result);
    }
}
