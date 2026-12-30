// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Collation;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Test of the libraries of functions inherited from a parent (lookups of their own, hidden
/// functions, the list of all functions), of the collations by URI and of the decimal formats copied
/// to a builder.
/// </summary>
[TestClass]
public sealed class LibraryAndCollationTest
{
    private const string Ns = "urn:test";

    private static XdmSequence One(DynamicContext ctx, List<XdmSequence> args) => XdmSequence.Of(XdmAtomic.Integer(1));

    private static XdmSequence Two(DynamicContext ctx, List<XdmSequence> args) => XdmSequence.Of(XdmAtomic.Integer(2));

    private static string Eval(string expr, FunctionLibrary library)
    {
        var xp = XPathCompiler.Compile(expr, new StaticContext().DeclareNamespace("t", Ns).SetFunctionLibrary(library));
        return string.Join(' ', xp.Evaluate(xp.CreateDynamicContext()).Select(x => ((XdmAtomic)x).Lexical));
    }

    [TestMethod]
    public void TestDynamicCallImplementation()
    {
        var library = FunctionLibrary.CreateDefault().CreateChild();
        Assert.AreSame(library, library.Register(Ns, "f", "() as xs:integer", One, false, Two));
        var def = library.GetFunction(new XdmQName(Ns, "f"), 0)!;
        Assert.AreEqual("() as xs:integer", def.Signature);
        // A static call takes the implementation, a call through a function item the other one
        Assert.AreEqual("1", Eval("t:f()", library));
        Assert.AreEqual("2", Eval("t:f#0()", library));
    }

    [TestMethod]
    public void TestFunctionsOfParent()
    {
        var parent = new FunctionLibrary();
        parent.Register(Ns, "p", "(xs:integer) as xs:integer", One);
        parent.Register(Ns, "p", "(xs:integer, xs:integer) as xs:integer", One);
        parent.Register(Ns, "q", "() as xs:integer", One);
        var child = parent.CreateChild();
        child.Register(Ns, "c", "() as xs:integer", Two);
        var p = new XdmQName(Ns, "p");
        Assert.IsTrue(child.ContainsName(p));
        child.Hide(p, 1);
        Assert.IsTrue(child.ContainsName(p));
        child.Hide(p, 2);
        Assert.IsFalse(child.ContainsName(p));
        var all = child.AllFunctions.Select(x => x.Name.LocalName + "#" + x.Arity).Order().ToList();
        CollectionAssert.AreEqual(new[] { "c#0", "q#0" }, all);
        Assert.AreEqual(3, parent.AllFunctions.Count);
    }

    [TestMethod]
    public void TestLookups()
    {
        var parent = FunctionLibrary.CreateDefault().CreateChild();
        parent.Register(Ns, "f", "() as xs:integer", One);
        var child = parent.CreateChild();
        var f = new XdmQName(Ns, "f");
        var parentDef = parent.GetFunction(f, 0)!;
        // A function for the lookup only: function-lookup finds it, a static call the other one
        Assert.AreSame(child, child.RegisterForLookup(f, parentDef.ParamTypes, parentDef.ReturnType, Two, false));
        Assert.AreEqual("1", Eval("t:f()", child));
        Assert.AreEqual("2", Eval("function-lookup(xs:QName('t:f'), 0)()", child));
        Assert.AreSame(Two, child.GetFunctionForLookup(f, 0)!.Impl);
        // Hidden from the lookup alone
        var other = parent.CreateChild();
        Assert.AreSame(other, other.HideFromLookup(f, 0));
        Assert.IsNull(other.GetFunctionForLookup(f, 0));
        Assert.IsNotNull(other.GetFunction(f, 0));
        Assert.AreEqual("0", Eval("count(function-lookup(xs:QName('t:f'), 0))", other));
    }

    [TestMethod]
    public void TestCaseInsensitiveCollation()
    {
        var collation = CollationRegistry.ResolveCollation(CollationRegistry.HtmlAsciiCaseInsensitiveUri, null);
        Assert.AreEqual(CollationRegistry.HtmlAsciiCaseInsensitiveUri, collation.Uri);
        Assert.IsTrue(collation.StartsWith("ABCdef", "abc"));
        Assert.IsTrue(collation.EndsWith("ABCdef", "DEF"));
        Assert.IsFalse(collation.EndsWith("ABCdef", "abc"));
        CollectionAssert.AreEqual(new[] { 2, 4 }, collation.FindSubstring("abCDe", "cd"));
        Assert.IsNull(collation.FindSubstring("abCDe", "x"));
        var uri = "'" + CollationRegistry.HtmlAsciiCaseInsensitiveUri + "'";
        var library = FunctionLibrary.Default;
        Assert.AreEqual("true true ab", Eval("starts-with('ABC', 'ab', " + uri + "), ends-with('ABC', 'bc', " + uri + "), substring-before('abCDe', 'cd', " + uri + ")", library));
        Assert.AreEqual(CollationRegistry.CodepointUri, CollationRegistry.Codepoint.Uri);
        Assert.AreEqual(CollationRegistry.Qt3CaseBlindUri, CollationRegistry.ResolveCollation(CollationRegistry.Qt3CaseBlindUri, null).Uri);
    }

    [TestMethod]
    public void TestCollationUris()
    {
        // A base URI that is no URI leaves the relative collation as it is
        Assert.AreEqual("rel", CollationRegistry.ResolveUri("rel", "not a uri"));
        Assert.AreEqual("http://x/c/rel", CollationRegistry.ResolveUri("rel", "http://x/c/base"));
        // Many different UCA collations: the cache is emptied when full, the collations stay usable
        for (var i = 0; i < 300; ++i)
        {
            var collation = CollationRegistry.GetCollationOrThrow(CollationRegistry.UcaUri + "?strength=primary&reorder=Latn&maxVariable=punct&fallback=yes&version=" + i);
            Assert.IsTrue(collation.Compare("a", "b") < 0);
        }
    }

    [TestMethod]
    public void TestDecimalFormatToBuilder()
    {
        var format = FormatDecimalFormat.Default.ToBuilder().DecimalSeparator(',').GroupingSeparator('.').Build();
        var copy = format.ToBuilder().Build();
        Assert.AreEqual(format.DecimalSeparator, copy.DecimalSeparator);
        Assert.AreEqual(format.GroupingSeparator, copy.GroupingSeparator);
        Assert.AreEqual(FormatDecimalFormat.Default.Percent, copy.Percent);
    }
}
