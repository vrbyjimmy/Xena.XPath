// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// Schema-aware typing (XPath 3.1 sections 2.5.4-2.5.6, 3.14 and 3.12): the types and declarations of
/// the in-scope schema (<see cref="TestSchemaSet"/>) in constructor functions, casts, instance of,
/// element(N, T), schema-element and schema-attribute.
/// </summary>
[TestClass]
public sealed class SchemaAwareTypingTest
{
    internal static StaticContext Context(TestSchemaSet? schema = null)
    {
        return new StaticContext().DeclareNamespace("my", TestSchemaSet.Ns).SetSchemaSet(schema ?? new TestSchemaSet());
    }

    internal static XdmSequence Eval(string expr, IXdmItem? item = null, TestSchemaSet? schema = null)
    {
        var xpath = XPathCompiler.Compile(expr, Context(schema));
        var ctx = xpath.CreateDynamicContext();
        return xpath.Evaluate(item == null ? ctx : ctx.WithFocus(item, 1, 1));
    }

    /// <summary>The lexical forms of the atomic results and their built-in types, as "5:integer 6:integer".</summary>
    internal static string Typed(string expr, IXdmItem? item = null)
    {
        var sb = new StringBuilder();
        foreach (var result in Eval(expr, item))
        {
            if (sb.Length > 0)
                sb.Append(' ');
            var atomic = (XdmAtomic)result;
            sb.Append(atomic.Lexical).Append(':').Append(atomic.Type.QualifiedName.Replace("xs:", "", StringComparison.Ordinal));
        }
        return sb.ToString();
    }

    internal static void AssertError(string code, string expr, IXdmItem? item = null)
    {
        var ex = Assert.ThrowsExactly<XPathException>(() => Eval(expr, item));
        Assert.AreEqual(code, ex.Code, expr + ": " + ex.Message);
    }

    [TestMethod]
    public void ConstructorFunctionOfAUserTypeCastsAndChecksItsFacets()
    {
        Assert.AreEqual("5:integer", Typed("my:small('5')"));
        Assert.AreEqual("5:integer", Typed("my:small(' 5 ')"));
        Assert.AreEqual("6:integer", Typed("my:small('5') + 1"));
        Assert.AreEqual("3:integer", Typed("my:tiny(3)"));
        AssertError("FORG0001", "my:small('11')");
        AssertError("FORG0001", "my:tiny(5)");
        AssertError("FORG0001", "my:small('x')");
        Assert.AreEqual("", Typed("my:small(())"));
    }

    [TestMethod]
    public void CastCastableAndInstanceOfAUserType()
    {
        Assert.AreEqual("7:integer", Typed("'7' cast as my:small"));
        Assert.AreEqual("true:boolean", Typed("'7' castable as my:small"));
        Assert.AreEqual("false:boolean", Typed("'70' castable as my:small"));
        Assert.AreEqual("true:boolean", Typed("() castable as my:small?"));
        // A value is an instance of a user type only by its annotation
        Assert.AreEqual("false:boolean", Typed("5 instance of my:small"));
        Assert.AreEqual("true:boolean", Typed("my:small('5') instance of my:small"));
        Assert.AreEqual("true:boolean", Typed("my:tiny('2') instance of my:small"));
        Assert.AreEqual("false:boolean", Typed("my:small('5') instance of my:tiny"));
        Assert.AreEqual("true:boolean", Typed("my:small('5') instance of xs:integer"));
        Assert.AreEqual("true:boolean", Typed("my:small('5') instance of my:smallOrDate"));
        Assert.AreEqual("true:boolean", Typed("xs:date('2020-01-01') instance of my:smallOrDate"));
        Assert.AreEqual("false:boolean", Typed("'x' instance of my:smallOrDate"));
        Assert.AreEqual("2:integer", Typed("(my:tiny('2') treat as my:small)"));
        AssertError("XPDY0050", "my:small('5') treat as my:tiny");
    }

    [TestMethod]
    public void ListAndUnionTypes()
    {
        Assert.AreEqual("1:integer 2:integer 3:integer", Typed("my:smalls('1 2  3')"));
        Assert.AreEqual("true:boolean", Typed("every $i in my:smalls('1 2') satisfies $i instance of my:small"));
        AssertError("FORG0001", "my:smalls('1 20')");
        AssertError("XPTY0004", "my:smalls(1)");
        Assert.AreEqual("4:integer", Typed("my:smallOrDate('4')"));
        Assert.AreEqual("2020-01-01:date", Typed("my:smallOrDate('2020-01-01')"));
        Assert.AreEqual("4:integer", Typed("my:smallOrDate(4)"));
        Assert.AreEqual("2020-01-01:date", Typed("my:smallOrDate(xs:date('2020-01-01'))"));
        AssertError("FORG0001", "my:smallOrDate('x')");
        Assert.AreEqual("1:integer 2:integer", Typed("my:smallsOrDate('1 2')"));
        Assert.AreEqual("1:integer", Typed("my:smallOrDate(true())"));
        AssertError("XPTY0004", "my:smallOrDate(xs:time('10:00:00'))");
    }

    [TestMethod]
    public void ConstructorFunctionAsAFunctionItem()
    {
        Assert.AreEqual("3:integer", Typed("my:small#1('3')"));
        Assert.AreEqual("3:integer", Typed("my:small(?)('3')"));
        Assert.AreEqual("1:integer 2:integer", Typed("my:smalls#1('1 2')"));
        Assert.AreEqual("1:integer 2:integer", Typed("('1', '2') ! my:small(.)"));
        Assert.AreEqual("4:integer", Typed("for-each(('4'), my:small#1)"));
        AssertError("XPST0017", "my:small#2");
        AssertError("XPST0017", "my:unknown('1')");
    }

    [TestMethod]
    public void QNameTypesResolveByTheStaticNamespaces()
    {
        Assert.AreEqual("my:a:QName", Typed("my:code('my:a')"));
        Assert.AreEqual("true:boolean", Typed("namespace-uri-from-QName(my:code('my:a')) eq 'urn:test'"));
        AssertError("XPTY0004", "my:code(1)");
    }

    [TestMethod]
    public void UnknownTypesAndDeclarationsAreStaticErrors()
    {
        AssertError("XPST0051", "1 instance of my:none");
        AssertError("XPST0008", "() instance of element(*, my:none)");
        AssertError("XPST0008", "() instance of schema-element(my:none)");
        AssertError("XPST0008", "() instance of schema-attribute(my:none)");
        Assert.AreEqual("true:boolean", Typed("() instance of element(*, my:box)?"));
    }

    [TestMethod]
    public void CastOfAnEmptyOrLongSequenceToAUserType()
    {
        AssertError("XPTY0004", "() cast as my:small");
        AssertError("XPTY0004", "(1, 2) cast as my:small");
        Assert.AreEqual("false:boolean", Typed("(1, 2) castable as my:small"));
        Assert.AreEqual("false:boolean", Typed("() castable as my:small"));
    }

    [TestMethod]
    public void NotationAndUntypedAtomicTypes()
    {
        Assert.AreEqual("my:a:NOTATION", Typed("my:note('my:a')"));
        Assert.AreEqual("x:untypedAtomic", Typed("my:untyped('x')"));
        Assert.AreEqual("true:boolean", Typed("my:untyped('x') instance of my:untyped"));
    }

    [TestMethod]
    public void FunctionCoercionCastsUntypedValuesToAUserType()
    {
        Assert.AreEqual("3:integer", Typed("function($x as my:small) { $x }(xs:untypedAtomic('3'))"));
        Assert.AreEqual("true:boolean", Typed("function($x as my:small) { $x instance of my:small }(xs:untypedAtomic('3'))"));
        AssertError("FORG0001", "function($x as my:small) { $x }(xs:untypedAtomic('30'))");
        Assert.AreEqual("3:integer", Typed("function($x as my:small) { $x }(/a)", global::Xena.XPath.Xdm.XdmParser.Parse("<a>3</a>")));
        Assert.AreEqual("2:integer", Typed("function($x as my:small*) { $x }(my:tiny('2'))"));
        AssertError("XPTY0004", "function($x as my:small) { $x }(3)");
    }

    [TestMethod]
    public void SubtypesOfFunctionTypesWithUserTypes()
    {
        Assert.AreEqual("true:boolean", Typed("function($x as my:small) as my:tiny { my:tiny(1) } instance of function(my:tiny) as my:small"));
        Assert.AreEqual("false:boolean", Typed("function() as my:small { my:small(1) } instance of function() as my:tiny"));
        Assert.AreEqual("false:boolean", Typed("function() as xs:integer { 1 } instance of function() as my:small"));
        Assert.AreEqual("true:boolean", Typed("function() as my:small { my:small(1) } instance of function() as xs:anyAtomicType"));
    }

    [TestMethod]
    public void ACastToTheBuiltinBaseDropsTheUserType()
    {
        Assert.AreEqual("false:boolean", Typed("(my:small('5') cast as xs:integer) instance of my:small"));
        Assert.AreEqual("true:boolean", Typed("(my:small('5') cast as xs:integer) instance of xs:integer"));
        // Function conversion keeps it (a subtype is substituted as it is)
        Assert.AreEqual("true:boolean", Typed("function($x as xs:integer) { $x instance of my:small }(my:small('5'))"));
    }

    [TestMethod]
    public void AQNameKeepsItsOwnNamespaceWhenCast()
    {
        Assert.AreEqual("urn:a:anyURI", Typed("namespace-uri-from-QName(QName('urn:a', 'p:x') cast as my:code)"));
        Assert.AreEqual("urn:other:anyURI", Typed("namespace-uri-from-QName(QName('urn:other', 'my:x') cast as my:code)"));
        Assert.AreEqual("urn:d:anyURI", Typed("namespace-uri-from-QName(QName('urn:d', 'x') cast as my:code)"));
        Assert.AreEqual("p:x:QName", Typed("QName('urn:a', 'p:x') cast as my:code"));
    }

    [TestMethod]
    public void SubtypesOfFunctionTypesWithTypedNodeTests()
    {
        Assert.AreEqual("true:boolean", Typed("function($e as element(*, my:small)) { 1 } instance of function(element(*, my:small)) as item()*"));
        Assert.AreEqual("true:boolean", Typed("function($e as element(*, my:small)) { 1 } instance of function(element(*, my:tiny)) as item()*"));
        Assert.AreEqual("false:boolean", Typed("function($e as element(*, my:tiny)) { 1 } instance of function(element(*, my:small)) as item()*"));
        Assert.AreEqual("false:boolean", Typed("function($e as element(*, my:small)) { 1 } instance of function(element(*, xs:integer)) as item()*"));
        Assert.AreEqual("true:boolean", Typed("function() as element(*, my:tiny)? { () } instance of function() as element(*, xs:integer)?"));
        Assert.AreEqual("false:boolean", Typed("function() as element(*, xs:integer)? { () } instance of function() as element(*, my:small)?"));
        Assert.AreEqual("true:boolean", Typed("function($a as attribute(*, my:small)) { 1 } instance of function(attribute(*, my:tiny)) as item()*"));
        Assert.AreEqual("true:boolean", Typed("function() as schema-element(my:part)? { () } instance of function() as schema-element(my:item)?"));
        Assert.AreEqual("false:boolean", Typed("function() as schema-element(my:item)? { () } instance of function() as schema-element(my:part)?"));
    }
}
