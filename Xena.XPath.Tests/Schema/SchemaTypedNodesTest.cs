// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// The nodes of a schema-validated tree (XDM 3.1 section 3.3): their typed values and the kind tests
/// element(N, T), attribute(N, T), schema-element(N) and schema-attribute(N) by their type annotations.
/// </summary>
[TestClass]
public sealed class SchemaTypedNodesTest
{
    /// <summary>A type of no schema component model: only its name and built-in base are known.</summary>
    private static readonly TestTypeDefinition Opaque = CreateOpaque();

    private static TestTypeDefinition CreateOpaque()
    {
        var ret = TestTypeDefinition.Restriction(TestSchemaSet.Name("opaque"), TestSchemaSet.Small, _ => true);
        ret.HasComponentModel = false;
        return ret;
    }

    private static IXdmNode Typed(IXdmNode parent, string localName, IXdmTypeDefinition type, string? text = null, bool nilled = false)
    {
        var ret = new TestTypedElement(TestSchemaSet.Name(localName), XdmSchemaType.Of(type, type)) { IsNilled = nilled };
        if (text != null)
            ret.AppendChild(IXdmNode.CreateText(text));
        parent.AppendChild(ret);
        return ret;
    }

    /// <summary>
    /// <c>&lt;r&gt;&lt;my:item&gt;5&lt;/my:item&gt;&lt;my:part&gt;2&lt;/my:part&gt;&lt;my:item xsi:nil="true"/&gt;
    /// &lt;my:list&gt;1 2 3&lt;/my:list&gt;&lt;my:priced count="3"&gt;4&lt;/my:priced&gt;&lt;my:box&gt;&lt;x/&gt;&lt;/my:box&gt;
    /// &lt;my:text&gt;a&lt;x/&gt;b&lt;/my:text&gt;&lt;my:empty/&gt;&lt;my:opaque&gt;7&lt;/my:opaque&gt;&lt;/r&gt;</c>
    /// </summary>
    internal static IXdmNode Document()
    {
        var doc = IXdmNode.CreateDocument();
        var root = IXdmNode.CreateElement(new XdmQName("r"));
        doc.AppendChild(root);
        Typed(root, "item", TestSchemaSet.Small, "5");
        Typed(root, "part", TestSchemaSet.Tiny, "2");
        Typed(root, "item", TestSchemaSet.Small, nilled: true);
        Typed(root, "list", TestSchemaSet.Smalls, "1 2 3");
        var priced = Typed(root, "priced", TestSchemaSet.Priced, "4");
        var count = IXdmNode.CreateAttribute(TestSchemaSet.Name("count"), "3");
        count.TypeAnnotation = new XdmQName(XdmConstants.NsXs, "integer", "xs");
        priced.AddAttribute(count);
        priced.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("plain"), "3"));
        Typed(root, "box", TestSchemaSet.Box).AppendChild(IXdmNode.CreateElement(new XdmQName("x")));
        var text = Typed(root, "text", TestSchemaSet.Text, "a");
        text.AppendChild(IXdmNode.CreateElement(new XdmQName("x")));
        text.AppendChild(IXdmNode.CreateText("b"));
        Typed(root, "empty", TestSchemaSet.Empty);
        Typed(root, "opaque", Opaque, "7");
        var code = Typed(root, "code", TestSchemaSet.Code, "my:a");
        code.DeclareNamespace("my", TestSchemaSet.Ns);
        code.DeclareNamespace("", "urn:default");
        doc.AssignDocumentOrder();
        return doc;
    }

    private static string Typed(string expr) => SchemaAwareTypingTest.Typed(expr, Document());

    [TestMethod]
    public void TypedValueOfEachContentType()
    {
        Assert.AreEqual("5:integer", Typed("data(/r/my:item[1])"));
        Assert.AreEqual("true:boolean", Typed("data(/r/my:item[1]) instance of my:small"));
        Assert.AreEqual("", Typed("data(/r/my:item[2])"));
        Assert.AreEqual("1:integer 2:integer 3:integer", Typed("data(/r/my:list)"));
        Assert.AreEqual("4:integer", Typed("data(/r/my:priced)"));
        Assert.AreEqual("ab:untypedAtomic", Typed("data(/r/my:text)"));
        Assert.AreEqual("", Typed("data(/r/my:empty)"));
        Assert.AreEqual("7:integer", Typed("data(/r/my:opaque)"));
        Assert.AreEqual("3:integer", Typed("data(/r/my:priced/@my:count)"));
        Assert.AreEqual("true:boolean", Typed("/r/my:item[1] eq 5"));
        Assert.AreEqual("6:integer", Typed("/r/my:item[1] + 1"));
        SchemaAwareTypingTest.AssertError("FOTY0012", "data(/r/my:box)", Document());
    }

    [TestMethod]
    public void ElementTestByTypeAnnotation()
    {
        Assert.AreEqual("5 2 7", Strings("/r/element(*, my:small)"));
        Assert.AreEqual("5 2  7", Strings("/r/element(*, my:small?)"));
        Assert.AreEqual("2", Strings("/r/element(*, my:tiny)"));
        Assert.AreEqual("5", Strings("/r/element(my:item, my:small)"));
        Assert.AreEqual("1 2 3", Strings("/r/element(*, my:smalls)"));
        Assert.AreEqual("4", Strings("/r/element(*, my:priced)"));
        Assert.AreEqual("5 2 7", Strings("/r/element(*, xs:integer)"));
        Assert.AreEqual("9:integer", Typed("count(/r/element(*, xs:anyType))"));
        Assert.AreEqual("10:integer", Typed("count(/r/element(*, xs:anyType?))"));
        Assert.AreEqual("0:integer", Typed("count(/r/element(*, xs:untyped))"));
        Assert.AreEqual("true:boolean", Typed("/r instance of element(*, xs:untyped)"));
        Assert.AreEqual("false:boolean", Typed("/r/my:box instance of element(*, my:priced)"));
    }

    [TestMethod]
    public void SchemaElementBySubstitutionGroupAndNillable()
    {
        Assert.AreEqual("5 2 ", Strings("/r/schema-element(my:item)"));
        Assert.AreEqual("true:boolean", Typed("/r/my:part instance of schema-element(my:item)"));
        Assert.AreEqual("false:boolean", Typed("/r/my:list instance of schema-element(my:item)"));
        Assert.AreEqual("false:boolean", Typed("/r instance of schema-element(my:item)"));
    }

    [TestMethod]
    public void AttributeTestsByTypeAnnotation()
    {
        Assert.AreEqual("3", Strings("/r/my:priced/@schema-attribute(my:count)"));
        Assert.AreEqual("3", Strings("/r/my:priced/@attribute(*, xs:integer)"));
        Assert.AreEqual("3", Strings("/r/my:priced/@attribute(*, xs:decimal)"));
        Assert.AreEqual("3", Strings("/r/my:priced/@attribute(plain, xs:untypedAtomic)"));
        Assert.AreEqual("false:boolean", Typed("/r/my:priced/@plain instance of schema-attribute(my:count)"));
        Assert.AreEqual("false:boolean", Typed("/r/my:priced/@my:count instance of attribute(*, xs:string)"));
    }

    [TestMethod]
    public void SchemaTypeDescribesTheTypeOfANode()
    {
        var list = XdmSchemaType.Of(TestSchemaSet.Smalls, TestSchemaSet.Smalls);
        Assert.IsTrue(list.IsList);
        Assert.IsTrue(list.IsSimple);
        Assert.AreEqual("integer", list.AtomicBase!.LocalName);
        Assert.IsFalse(list.HasAtomicBase("integer"));
        Assert.AreEqual(TestSchemaSet.Name("smalls"), list.Name);
        Assert.AreSame(TestSchemaSet.Smalls, list.Definition);
        Assert.AreSame(TestSchemaSet.Smalls, list.ValueDefinition);
        Assert.AreSame(TestSchemaSet.Smalls, list.TypeDefinition);
        Assert.AreSame(TestSchemaSet.Smalls, list.ValueTypeDefinition);
        Assert.AreEqual("XdmSchemaType[Q{urn:test}smalls, list of Q{http://www.w3.org/2001/XMLSchema}integer]", list.ToString().Replace("xs:integer", "Q{http://www.w3.org/2001/XMLSchema}integer", StringComparison.Ordinal));

        var priced = XdmSchemaType.Of(TestSchemaSet.Priced, TestSchemaSet.Priced);
        Assert.IsFalse(priced.IsSimple);
        Assert.IsFalse(priced.IsList);
        Assert.IsTrue(priced.HasAtomicBase("integer") || priced.AtomicBase == null);
        Assert.IsTrue(priced.IsDerivedFrom(TestSchemaSet.Ns, "priced"));
        Assert.IsTrue(priced.IsDerivedFrom(XdmConstants.NsXs, "anyType"));
        Assert.IsFalse(priced.IsAnonymous);

        var opaque = XdmSchemaType.Of(Opaque, Opaque);
        Assert.IsNull(opaque.Definition);
        Assert.IsNull(opaque.ValueDefinition);
        Assert.IsTrue(opaque.HasAtomicBase("integer"));
        Assert.IsTrue(opaque.IsDerivedFrom(TestSchemaSet.Ns, "small"));
        Assert.IsFalse(opaque.IsDerivedFrom(TestSchemaSet.Ns, "tiny"));

        var anonymous = TestTypeDefinition.Restriction(null, TestSchemaSet.Integer, _ => true);
        var anonymousType = XdmSchemaType.Of(anonymous, anonymous);
        Assert.IsTrue(anonymousType.IsAnonymous);
        Assert.IsTrue(((IXdmTypeDefinition)anonymous).IsAnonymous);
        Assert.AreEqual("#anonymous", anonymousType.Name.LocalName);
        Assert.ThrowsExactly<ArgumentNullException>(() => XdmSchemaType.Of(null!, anonymous));
        Assert.ThrowsExactly<ArgumentNullException>(() => XdmSchemaType.Of(anonymous, null!));
        Assert.AreEqual("integer", XdmSchemaType.FindBuiltinAtomicType(n => n.LocalName == "integer")!.LocalName);
        Assert.IsNull(XdmSchemaType.FindBuiltinAtomicType(_ => false));
    }

    /// <summary>The string values of the nodes the expression selects, separated by a space.</summary>
    private static string Strings(string expr)
    {
        return string.Join(" ", SchemaAwareTypingTest.Eval(expr, Document()).Select(item => ((IXdmNode)item).StringValue));
    }

    private static readonly TestTypeDefinition OpaqueList = CreateOpaqueList();

    private static TestTypeDefinition CreateOpaqueList()
    {
        var ret = TestTypeDefinition.List(TestSchemaSet.Name("opaqueList"), TestSchemaSet.Small);
        ret.HasComponentModel = false;
        return ret;
    }

    private static readonly TestTypeDefinition OpaqueBox = CreateOpaqueBox();

    private static TestTypeDefinition CreateOpaqueBox()
    {
        var ret = TestTypeDefinition.Complex(TestSchemaSet.Name("opaqueBox"), XdmContentType.ElementOnly);
        ret.HasComponentModel = false;
        return ret;
    }

    [TestMethod]
    public void TypedValueInCornerCases()
    {
        Assert.AreEqual("my:a:QName", Typed("data(/r/my:code)"));
        Assert.AreEqual("true:boolean", Typed("namespace-uri-from-QName(data(/r/my:code)) eq 'urn:test'"));

        var doc = IXdmNode.CreateDocument();
        var root = IXdmNode.CreateElement(new XdmQName("r"));
        doc.AppendChild(root);
        // No schema component model: by the name and built-in base of the type only
        Typed(root, "a", Opaque, "8", nilled: true);
        Typed(root, "b", OpaqueList, "1 2");
        Typed(root, "c", OpaqueBox, "x");
        // Simple content of no simple type; a value no longer valid (changed after validation)
        Typed(root, "d", TestTypeDefinition.Complex(TestSchemaSet.Name("noContent"), XdmContentType.Simple), "y");
        Typed(root, "e", TestSchemaSet.Small, "50");
        doc.AssignDocumentOrder();
        Assert.AreEqual("", SchemaAwareTypingTest.Typed("data(/r/my:a)", doc));
        Assert.AreEqual("1:integer 2:integer", SchemaAwareTypingTest.Typed("data(/r/my:b)", doc));
        Assert.AreEqual("x:untypedAtomic", SchemaAwareTypingTest.Typed("data(/r/my:c)", doc));
        Assert.AreEqual("y:untypedAtomic", SchemaAwareTypingTest.Typed("data(/r/my:d)", doc));
        Assert.AreEqual("50:integer", SchemaAwareTypingTest.Typed("data(/r/my:e)", doc));

        var list = doc.GetChildAtIndex(0).GetChildAtIndex(1);
        Assert.AreEqual("XPTY0004", Assert.ThrowsExactly<XPathException>(() => global::Xena.XPath.Ops.Atomizer.GetTypedValue(list)).Code);
        Assert.AreEqual("50", global::Xena.XPath.Ops.Atomizer.GetTypedValue(doc.GetChildAtIndex(0).GetChildAtIndex(4)).Lexical);
    }

    [TestMethod]
    public void BuiltinTypeTestsOfSchemaTypedNodes()
    {
        Assert.AreEqual("5 2 1 2 3 7 my:a", Strings("/r/element(*, xs:anySimpleType)"));
        Assert.AreEqual("5 2 7 my:a", Strings("/r/element(*, xs:anyAtomicType)"));
        Assert.AreEqual("5 2 7", Strings("/r/element(*, xs:decimal)"));
        // A union by its members needs the component model: not my:opaque
        Assert.AreEqual("5 2", Strings("/r/element(*, my:smallOrDate)"));
        // A union with facets is no pure union type: a member escapes its facets
        Assert.AreEqual("", Strings("/r/element(*, my:facetedSmallOrDate)"));
        Assert.AreEqual("", Strings("/r/my:priced/@attribute(*, my:facetedSmallOrDate)"));
        Assert.AreEqual("", Strings("/r/my:priced/@attribute(*, my:small)"));
        Assert.AreEqual("3", Strings("/r/my:priced/@attribute(my:count, xs:anySimpleType)"));
        Assert.AreEqual("3", Strings("/r/my:priced/@attribute(my:count, xs:anyAtomicType)"));
    }

    [TestMethod]
    public void ANilledElementNeedsANillableDeclaration()
    {
        var doc = IXdmNode.CreateDocument();
        var root = IXdmNode.CreateElement(new XdmQName("r"));
        doc.AppendChild(root);
        Typed(root, "part", TestSchemaSet.Tiny, nilled: true);
        Typed(root, "item", TestSchemaSet.Small, nilled: true);
        doc.AssignDocumentOrder();
        Assert.AreEqual("item", string.Join(" ", SchemaAwareTypingTest.Eval("/r/schema-element(my:item)", doc).Select(n => ((IXdmNode)n).Name!.LocalName)));
        var ex = Assert.ThrowsExactly<XPathException>(() => SchemaAwareTypingTest.Eval("/r/my:part treat as schema-attribute(my:count)", doc));
        StringAssert.Contains(ex.Message, "schema-attribute(");
        ex = Assert.ThrowsExactly<XPathException>(() => SchemaAwareTypingTest.Eval("/r/my:part treat as schema-element(my:item)", doc));
        StringAssert.Contains(ex.Message, "schema-element(");
    }

    [TestMethod]
    public void ATypedQNameResolvesOnlyTheNamespacesOfItsNode()
    {
        var doc = IXdmNode.CreateDocument();
        var root = IXdmNode.CreateElement(new XdmQName("r"));
        doc.AppendChild(root);
        // xs is no namespace of the node, though a new static context declares it
        Typed(root, "code", TestSchemaSet.Code, "xs:foo");
        doc.AssignDocumentOrder();
        var ex = Assert.ThrowsExactly<XPathException>(() => SchemaAwareTypingTest.Eval("data(/r/my:code)", doc));
        Assert.AreEqual("FONS0004", ex.Code, ex.Message);
    }
}
