// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FunctionLibrary.</summary>
[TestClass]
public sealed class FunctionLibraryTest
{
    private static readonly XdmQName FnConcat = new XdmQName(XdmConstants.NsFn, "concat");

    [TestMethod]
    public void TestVariadicOfParentInChild()
    {
        var root = FunctionLibrary.CreateDefault();
        var child = root.CreateChild();
        Assert.IsTrue(root.ContainsName(FnConcat));
        // No arity of the variadic fn:concat was created yet
        Assert.IsTrue(child.ContainsName(FnConcat));
        Assert.IsTrue(child.CreateChild().ContainsName(FnConcat));
        Assert.IsNotNull(child.GetFunction(FnConcat, 5));
        // Hiding single arities leaves the others
        child.Hide(FnConcat, 2);
        Assert.IsNull(child.GetFunction(FnConcat, 2));
        Assert.IsNotNull(child.GetFunction(FnConcat, 3));
        Assert.IsTrue(child.ContainsName(FnConcat));
        Assert.IsFalse(child.ContainsName(new XdmQName(XdmConstants.NsFn, "no-such-function")));
    }

    [TestMethod]
    public void TestVariadicOfChild()
    {
        var name = new XdmQName("urn:test", "v");
        var child = new FunctionLibrary().CreateChild();
        child.RegisterVariadic("urn:test", "v", 1, "item()*", "item()*", (ctx, args) => XdmSequence.Empty);
        Assert.IsTrue(child.ContainsName(name));
        var def = child.GetFunction(name, 3);
        Assert.IsNotNull(def);
        Assert.AreEqual(3, def.Arity);
        Assert.AreSame(def, child.GetFunction(name, 3));
        Assert.AreSame(def, child.GetFunctionForLookup(name, 3));
        Assert.IsNull(child.GetFunction(name, 0));
        // Not visible in the parent
        Assert.IsNull(new FunctionLibrary().GetFunction(name, 3));
    }

    private static void AssertReadOnly(Action change)
    {
        try
        {
            change();
            Assert.Fail("A frozen library must refuse the change");
        }
        catch (InvalidOperationException)
        {
            // expected
        }
    }

    [TestMethod]
    public void TestSharedDefaultIsReadOnly()
    {
        var @default = FunctionLibrary.Default;
        Assert.AreSame(@default, FunctionLibrary.Default);
        var name = new XdmQName("urn:test", "f");
        var stamp = @default.ModificationStamp;
        XPathFunction impl = (ctx, args) => XdmSequence.Empty;
        AssertReadOnly(() => @default.Register("urn:test", "f", "() as item()*", impl));
        AssertReadOnly(() => @default.Register("urn:test", "f", "() as item()*", impl, true, impl));
        AssertReadOnly(() => @default.RegisterVariadic("urn:test", "f", 1, "item()*", "item()*", impl));
        AssertReadOnly(() => @default.Hide(FnConcat, 2));
        AssertReadOnly(() => @default.HideFromLookup(FnConcat, 2));
        var concat2 = @default.GetFunction(FnConcat, 2);
        Assert.IsNotNull(concat2);
        AssertReadOnly(() => @default.RegisterParsed(name, concat2.ParamTypes, concat2.ReturnType, impl, false));
        AssertReadOnly(() => @default.RegisterForLookup(name, concat2.ParamTypes, concat2.ReturnType, impl, false));
        // The on-demand arities of fn:concat are still created, without changing the stamp
        Assert.IsNotNull(@default.GetFunction(FnConcat, 17));
        Assert.AreEqual(stamp, @default.ModificationStamp);
        Assert.IsNull(@default.GetFunction(name, 0));

        // A child takes the changes and shadows the default
        var child = @default.CreateChild();
        child.RegisterParsed(FnConcat, concat2.ParamTypes, concat2.ReturnType, impl, false);
        Assert.AreSame(impl, child.GetFunction(FnConcat, 2)!.Impl);
        Assert.AreSame(concat2, @default.GetFunction(FnConcat, 2));
        // A library of createDefault stays writable
        FunctionLibrary.CreateDefault().Hide(FnConcat, 2);
        Assert.IsTrue(@default.IsFrozen);
    }

    private static string EvalExt(FunctionLibrary lib, string expr)
    {
        var sc = new StaticContext().SetFunctionLibrary(lib).DeclareNamespace("ext", "urn:ext");
        return Atomizer.GetStringValue(XPathCompiler.Compile(expr, sc).Evaluate(new DynamicContext(sc))[0]);
    }

    private static string EvalExtError(FunctionLibrary lib, string expr)
    {
        try
        {
            EvalExt(lib, expr);
            Assert.Fail(expr);
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    [TestMethod]
    public void TestTypedRegistration()
    {
        var @double = SeqType.Of(ItemType.Atomic(AtomicType.Double), Occurrence.One);
        var lib = FunctionLibrary.Default.CreateChild();
        lib.Register(new XdmQName("urn:ext", "twice"), [@double], @double, (ctx, args) => XdmSequence.Of(XdmAtomic.Double(((XdmAtomic)args[0][0]).GetAsDouble() * 2)));
        var def = lib.GetFunction(new XdmQName("urn:ext", "twice"), 1);
        Assert.IsNotNull(def);
        Assert.IsFalse(def.IsFocusDependent);
        // Numeric promotion, untyped value cast, atomisation of a node without type
        Assert.AreEqual("4", EvalExt(lib, "ext:twice(2)"));
        Assert.AreEqual("7", EvalExt(lib, "ext:twice(xs:untypedAtomic('3.5'))"));
        Assert.AreEqual("10", EvalExt(lib, "ext:twice(parse-xml('<a>5</a>')/a)"));
        // Wrong type, wrong cardinality, untyped value that is no number
        Assert.AreEqual("XPTY0004", EvalExtError(lib, "ext:twice('3')"));
        Assert.AreEqual("XPTY0004", EvalExtError(lib, "ext:twice((1, 2))"));
        Assert.AreEqual("XPTY0004", EvalExtError(lib, "ext:twice(())"));
        Assert.AreEqual("FORG0001", EvalExtError(lib, "ext:twice(xs:untypedAtomic('x'))"));
    }

    [TestMethod]
    public void TestFreeze()
    {
        var name = new XdmQName("urn:test", "f");
        XPathFunction impl = (ctx, args) => XdmSequence.Empty;
        var root = new FunctionLibrary();
        root.Register("urn:test", "f", "() as item()*", impl);
        var child = root.CreateChild();
        Assert.IsFalse(root.IsFrozen);
        Assert.IsFalse(child.IsFrozen);
        // The parent must be frozen first
        AssertReadOnly(() => child.Freeze());
        Assert.IsFalse(child.IsFrozen);

        Assert.AreSame(root, root.Freeze());
        Assert.IsTrue(root.IsFrozen);
        // Freezing again does nothing
        root.Freeze();
        var stamp = root.ModificationStamp;
        AssertReadOnly(() => root.Register("urn:test", "g", "() as item()*", impl));
        AssertReadOnly(() => root.Hide(name, 0));
        AssertReadOnly(() => root.HideFromLookup(name, 0));
        Assert.AreEqual(stamp, root.ModificationStamp);
        Assert.IsNotNull(root.GetFunction(name, 0));

        // The child is still writable until it is frozen itself
        child.Hide(name, 0);
        Assert.IsNull(child.GetFunction(name, 0));
        child.Freeze();
        Assert.IsTrue(child.IsFrozen);
        AssertReadOnly(() => child.Register("urn:test", "g", "() as item()*", impl));
        // A new child of a frozen library is writable
        var grandChild = child.CreateChild();
        Assert.IsFalse(grandChild.IsFrozen);
        grandChild.Register("urn:test", "g", "() as item()*", impl);
        Assert.IsNotNull(grandChild.GetFunction(new XdmQName("urn:test", "g"), 0));
    }

    [TestMethod]
    public void TestXsltSignatures()
    {
        var lib = FunctionLibrary.CreateDefaultWithXsltSignatures();
        Assert.IsFalse(lib.IsFrozen);
        Assert.IsNotNull(lib.GetFunction(new XdmQName(XdmConstants.NsFn, "key"), 3));
        Assert.IsNotNull(lib.GetFunction(new XdmQName(XdmConstants.NsFn, "accumulator-after"), 1));
        // The F&O functions are still there
        Assert.IsNotNull(lib.GetFunction(new XdmQName(XdmConstants.NsFn, "count"), 1));
        // The default library itself is unchanged
        Assert.IsNull(FunctionLibrary.Default.GetFunction(new XdmQName(XdmConstants.NsFn, "key"), 2));

        var sc = new StaticContext();
        sc.SetFunctionLibrary(lib);
        foreach (var expr in new string[] { "key('k', 'a')", "current()", "document('x.xml')" })
        {
            try
            {
                XPathCompiler.Compile(expr, sc).Evaluate(new DynamicContext(sc));
                Assert.Fail(expr);
            }
            catch (XPathException ex)
            {
                Assert.AreEqual("XPST0017", ex.Code, expr);
            }
        }
        // Without the XSLT signatures, the call does not compile
        var plain = new StaticContext();
        try
        {
            XPathCompiler.Compile("key('k', @id)", plain);
            Assert.Fail();
        }
        catch (XPathException ex)
        {
            Assert.AreEqual("XPST0017", ex.Code);
        }
    }
}
