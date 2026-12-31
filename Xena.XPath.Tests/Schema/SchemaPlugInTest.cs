// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Tests.Schema;

/// <summary>The plug-in of a schema processor: schema types set on nodes, the provider interface and its lookup.</summary>
[TestClass]
public sealed class SchemaPlugInTest
{
    private sealed class OpenProvider : IXdmSchemaProvider
    {
        public List<IReadOnlyList<XdmSchemaSource>> Compiled { get; } = [];

        public IXdmSchemaSet Compile(IReadOnlyList<XdmSchemaSource> sources)
        {
            this.Compiled.Add(sources);
            return new TestSchemaSet();
        }
    }

    [TestMethod]
    public void ElementAndAttributeKeepTheirSchemaType()
    {
        var type = XdmSchemaType.Of(TestSchemaSet.Small, TestSchemaSet.Small);
        var element = IXdmNode.CreateElement(new XdmQName("e"));
        var attribute = IXdmNode.CreateAttribute(new XdmQName("a"), "1");
        Assert.IsNull(element.SchemaType);
        element.SchemaType = type;
        attribute.SchemaType = type;
        Assert.AreSame(type, element.SchemaType);
        Assert.AreSame(type, attribute.SchemaType);
        element.SchemaType = null;
        Assert.IsNull(element.SchemaType);
    }

    [TestMethod]
    public void TypeAnnotationIsTheNameOfTheSchemaType()
    {
        var element = IXdmNode.CreateElement(new XdmQName("e"));
        var builtin = new XdmQName(XdmConstants.NsXs, "string", "xs");
        element.TypeAnnotation = builtin;
        Assert.AreEqual(builtin, element.TypeAnnotation);
        element.SchemaType = XdmSchemaType.Of(TestSchemaSet.Small, TestSchemaSet.Small);
        Assert.AreEqual(TestSchemaSet.Name("small"), element.TypeAnnotation);
        element.SchemaType = null;
        Assert.AreEqual(builtin, element.TypeAnnotation);
    }

    [TestMethod]
    public void OtherNodesRefuseASchemaType()
    {
        var text = IXdmNode.CreateText("x");
        text.SchemaType = null;
        Assert.IsNull(text.SchemaType);
        Assert.ThrowsExactly<InvalidOperationException>(() => text.SchemaType = XdmSchemaType.Of(TestSchemaSet.Small, TestSchemaSet.Small));
        Assert.ThrowsExactly<InvalidOperationException>(() => IXdmNode.CreateDocument().SchemaType = XdmSchemaType.Of(TestSchemaSet.Small, TestSchemaSet.Small));
    }

    [TestMethod]
    public void ProviderWithoutRestrictedReadsFailsClosed()
    {
        IXdmSchemaProvider provider = new OpenProvider();
        var sources = new List<XdmSchemaSource> { new(null, "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'/>") };
        var ex = Assert.ThrowsExactly<XdmSchemaException>(() => provider.Compile(sources, false));
        Assert.IsInstanceOfType<NotSupportedException>(ex.InnerException);
        Assert.IsNotNull(provider.Compile([], false));
        Assert.IsNotNull(provider.Compile(sources, true));
        Assert.HasCount(2, ((OpenProvider)provider).Compiled);
    }

    [TestMethod]
    public void NoProviderWithoutXenaXsd()
    {
        Assert.IsFalse(XdmSchemaSupport.IsAvailable);
        Assert.IsNull(XdmSchemaSupport.ProviderName);
        Assert.ThrowsExactly<InvalidOperationException>(() => XdmSchemaSupport.GetBuiltinSchemaSet());
        Assert.ThrowsExactly<InvalidOperationException>(() => XdmSchemaSupport.Compile([]));
    }

    [TestMethod]
    public void ValidationExceptionCarriesTheDocumentConstraint()
    {
        var cause = new InvalidOperationException("cause");
        Assert.IsFalse(new XdmValidationException("m").IsDocumentConstraint);
        Assert.IsFalse(new XdmValidationException("m", cause).IsDocumentConstraint);
        var ex = new XdmValidationException("m", cause, true);
        Assert.IsTrue(ex.IsDocumentConstraint);
        Assert.AreSame(cause, ex.InnerException);
    }
}
