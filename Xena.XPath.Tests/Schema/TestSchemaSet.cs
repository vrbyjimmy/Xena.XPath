// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Tests.Schema;

/// <summary>
/// The small schema of the tests, in the namespace <c>urn:test</c> (prefix <c>my</c>):
/// <list type="bullet">
/// <item><c>my:small</c> - xs:integer from 0 to 10; <c>my:tiny</c> - my:small up to 3</item>
/// <item><c>my:smalls</c> - a list of my:small</item>
/// <item><c>my:smallOrDate</c> - a union of my:small and xs:date; <c>my:smallsOrDate</c> - of my:smalls and xs:date</item>
/// <item><c>my:code</c> - an xs:QName; <c>my:note</c> - an xs:NOTATION; <c>my:untyped</c> - an xs:untypedAtomic</item>
/// <item><c>my:priced</c> - a complex type of simple content my:small; <c>my:box</c> element-only;
/// <c>my:text</c> mixed; <c>my:empty</c> empty</item>
/// <item>elements <c>my:item</c> (my:small, nillable) with its substitution member <c>my:part</c>
/// (my:tiny); <c>my:map</c> of the fn namespace for json-to-xml; attribute <c>my:count</c> (xs:integer)</item>
/// </list>
/// </summary>
internal sealed class TestSchemaSet : IXdmSchemaSet
{
    public const string Ns = "urn:test";

    public static readonly TestTypeDefinition Integer = TestTypeDefinition.Builtin("integer");

    public static readonly TestTypeDefinition Date = TestTypeDefinition.Builtin("date");

    public static readonly TestTypeDefinition Small = TestTypeDefinition.Restriction(Name("small"), Integer, v => int.TryParse(v, out var i) && i is >= 0 and <= 10);

    public static readonly TestTypeDefinition Tiny = TestTypeDefinition.Restriction(Name("tiny"), Small, v => int.Parse(v, System.Globalization.CultureInfo.InvariantCulture) <= 3);

    public static readonly TestTypeDefinition Smalls = TestTypeDefinition.List(Name("smalls"), Small);

    public static readonly TestTypeDefinition SmallOrDate = TestTypeDefinition.Union(Name("smallOrDate"), Small, Date);

    public static readonly TestTypeDefinition FacetedSmallOrDate = TestTypeDefinition.FacetedUnion(Name("facetedSmallOrDate"), Small, Date);

    public static readonly TestTypeDefinition SmallsOrDate = TestTypeDefinition.Union(Name("smallsOrDate"), Smalls, Date);

    public static readonly TestTypeDefinition Code = TestTypeDefinition.Restriction(Name("code"), TestTypeDefinition.Builtin("QName"), v => true);

    public static readonly TestTypeDefinition Note = TestTypeDefinition.Restriction(Name("note"), TestTypeDefinition.Builtin("NOTATION"), v => true);

    public static readonly TestTypeDefinition Untyped = TestTypeDefinition.Restriction(Name("untyped"), TestTypeDefinition.Builtin("untypedAtomic"), v => true);

    public static readonly TestTypeDefinition Priced = TestTypeDefinition.Complex(Name("priced"), XdmContentType.Simple, Small);

    public static readonly TestTypeDefinition Box = TestTypeDefinition.Complex(Name("box"), XdmContentType.ElementOnly);

    public static readonly TestTypeDefinition Text = TestTypeDefinition.Complex(Name("text"), XdmContentType.Mixed);

    public static readonly TestTypeDefinition Empty = TestTypeDefinition.Complex(Name("empty"), XdmContentType.Empty);

    private readonly Dictionary<XdmQName, IXdmTypeDefinition> types = [];

    private readonly Dictionary<XdmQName, IXdmElementDeclaration> elements = [];

    private readonly Dictionary<XdmQName, IXdmAttributeDeclaration> attributes = [];

    public TestSchemaSet()
    {
        foreach (var type in new[] { Small, Tiny, Smalls, SmallOrDate, FacetedSmallOrDate, SmallsOrDate, Code, Note, Untyped, Priced, Box, Text, Empty })
            this.types.Add(type.Name!, type);
        var item = new TestElementDeclaration(Name("item"), Small, true);
        var part = new TestElementDeclaration(Name("part"), Tiny);
        item.AddMember(part);
        this.elements.Add(item.Name, item);
        this.elements.Add(part.Name, part);
        this.attributes.Add(Name("count"), new TestAttributeDeclaration(Name("count"), Integer));
    }

    /// <summary>The names json-to-xml validated (the element of each call of ValidateElement).</summary>
    public List<XdmQName> Validated { get; } = [];

    /// <summary>Whether ValidateElement refuses what it is given.</summary>
    public bool RefuseAll { get; set; }

    public static XdmQName Name(string localName) => new(Ns, localName, "my");

    /// <summary>Declare an element (json-to-xml validates only a root that is declared).</summary>
    public TestSchemaSet Declare(XdmQName name, IXdmTypeDefinition type)
    {
        this.elements[name] = new TestElementDeclaration(name, type);
        return this;
    }

    public IXdmTypeDefinition? GetTypeDefinition(XdmQName name) => this.types.GetValueOrDefault(name);

    public IXdmElementDeclaration? GetElementDeclaration(XdmQName name) => this.elements.GetValueOrDefault(name);

    public IXdmAttributeDeclaration? GetAttributeDeclaration(XdmQName name) => this.attributes.GetValueOrDefault(name);

    public void ValidateElement(IXdmNode element, IXdmTypeDefinition? type, bool documentLevel)
    {
        this.Validated.Add(element.Name!);
        if (this.RefuseAll)
            throw new XdmValidationException("refused by the test schema");
    }

    public void ValidateDocument(IXdmNode document)
    {
        throw new NotSupportedException();
    }
}
