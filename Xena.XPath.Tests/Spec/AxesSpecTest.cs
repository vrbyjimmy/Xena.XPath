// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Specification tests of the axes and node tests, ported from go-xslt's <c>axes_spec_test.go</c>.</summary>
[TestClass]
public sealed class AxesSpecTest
{
    private const string AxesDoc = "<r a=\"0\"><x id=\"1\"><y id=\"2\"/><y id=\"3\">t</y></x><!--c--><?pi d?><?other e?><z id=\"4\"><w id=\"5\" xml:lang=\"en\"/></z></r>";

    private static XdmQName Xs(string local)
    {
        return new XdmQName("http://www.w3.org/2001/XMLSchema", local);
    }

    private static IXdmNode El()
    {
        return IXdmNode.CreateElement(new XdmQName("a"));
    }

    private static IXdmNode Doc(params IXdmNode[] kids)
    {
        var doc = IXdmNode.CreateDocument();
        foreach (var kid in kids)
            doc.AppendChild(kid);
        return doc;
    }

    private static void RunDoc(IXdmNode doc, string want)
    {
        Run(Env().WithContextItem(doc), Ok("count(self::document-node(element(a)))", want));
    }

    /// <summary>
    /// Checks every axis of XPath 3.1 §3.3.2.1 on a small tree, with
    /// reverse-axis positional predicates counted nearest-first (§3.3.2.2) and
    /// path results in document order (§3.3.1.1).
    /// </summary>
    [TestMethod]
    public void CaAxes()
    {
        Run(Env(AxesDoc), Ok("string-join(//y[@id='3']/ancestor::*/name(), ',')", "r,x"), Ok("//y[@id='3']/ancestor::*[1]/name()", "x"), Ok("//y[@id='3']/ancestor::*[last()]/name()", "r"), Ok("count(//y[@id='2']/ancestor-or-self::node())", "4"), Ok("string(//y[@id='3']/ancestor-or-self::*[1]/@id)", "3"), Ok("string(//y[@id='3']/ancestor-or-self::*[2]/@id)", "1"), Ok("count(/..)", "0"), Ok("count(/ancestor::node())", "0"), Ok("name(//y[@id='2']/parent::*)", "x"), Ok("name(//@id[. = '2']/..)", "y"), Ok("count(/r/self::r) + count(/r/self::x)", "1"), Ok("string(/r/descendant::*[2]/@id)", "2"), Ok("string(/r/descendant::*[last()]/@id)", "5"), Ok("string(//x/descendant-or-self::*[1]/@id)", "1"), Ok("string(//x/descendant-or-self::*[3]/@id)", "3"), Ok("count(//x/descendant::node())", "3"), Ok("string-join(//y[@id='2']/following-sibling::*/@id, ',')", "3"), Ok("string(//y[@id='3']/preceding-sibling::*[1]/@id)", "2"), Ok("string(//z/preceding-sibling::*[1]/@id)", "1"), Ok("count(//z/preceding-sibling::node())", "4"), Ok("count(//z/preceding-sibling::node()[2]/self::processing-instruction('pi'))", "1"), Ok("count(/r/preceding-sibling::node()) + count(/following-sibling::node())", "0"), Ok("count(//@a/following-sibling::node())", "0"), Ok("string-join(//y[@id='2']/following::*/@id, ',')", "3,4,5"), Ok("count(//y[@id='2']/following::node())", "7"), Ok("string(//y[@id='2']/following::*[2]/@id)", "4"), Ok("count(//x/following::*)", "2"), Ok("string-join(//w/preceding::*/@id, ',')", "1,2,3"), Ok("string(//w/preceding::*[1]/@id)", "3"), Ok("count(//w/preceding::node())", "7"), Ok("count(/r/preceding::node()) + count(/r/following::node())", "0"),
        // An attribute's following axis includes its parent's descendants;
        // its preceding axis excludes its ancestors (XDM 3.1 §2.4 order).
                  Ok("count(//x/@id/following::*)", "4"), Ok("string(//x/@id/following::*[1]/@id)", "2"), Ok("count(//x/@id/preceding::node())", "0"), Ok("string(//z/@id/preceding::*[1]/@id)", "3"),
        // Node tests on non-principal axes.
                  Ok("count(//processing-instruction())", "2"), Ok("string(//processing-instruction('pi'))", "d"), Ok("count(//processing-instruction('none'))", "0"), Ok("count(//comment()) + count(//text())", "2"), Ok("count(//x/node())", "2"), Ok("count(/r/attribute::node())", "1"), Ok("count(//@*)", "7"), Ok("count(//attribute::*:lang) + count(//@xml:lang)", "2"), Ok("count(//*:y) + count(//Q{}y)", "4"), Ok("count(/self::document-node(element(r)))", "1"), Ok("count(/self::document-node(element(x)))", "0"), Ok("count(/self::document-node())", "1"), Ok("count(/r/self::document-node())", "0"), Ok("count(//element(y)) + count(//element(*))", "8"), Ok("count(//attribute(id)) + count(//attribute(*))", "12"), Ok("count(//x/self::attribute(id)) + count(//@id/self::element(*))", "0"), Ok("count(//self::namespace-node())", "0")
);
    }

    /// <summary>
    /// Checks element(N,T)/attribute(N,T) against untyped
    /// nodes (XPath 3.1 §2.5.5.3/§2.5.5.5): an unvalidated element is annotated
    /// xs:untyped, an unvalidated attribute xs:untypedAtomic.
    /// </summary>
    [TestMethod]
    public void CaKindTestTypes()
    {
        Run(Env("<r><y a=\"1\"/><y/><u:y xmlns:u=\"urn:u\"/></r>").Ns("s", "http://www.w3.org/2001/XMLSchema").Ns("u", "urn:u"), Ok("count(//element(y, xs:untyped))", "2"), Ok("count(//element(y, s:untyped))", "2"), Ok("count(//element(y, Q{http://www.w3.org/2001/XMLSchema}anyType))", "2"), Ok("count(//element(*, xs:anyType))", "4"), Ok("count(//element(y, xs:string))", "0"), Ok("count(//element(y, xs:untypedAtomic))", "0"), Ok("count(//element(y, xs:anyAtomicType))", "0"), Ok("count(//element(u:y))", "1"), Ok("count(//element(Q{urn:u}y))", "1"), Ok("count(//u:*)", "1"), Ok("count(//@attribute(a, xs:untypedAtomic))", "1"), Ok("count(//@attribute(*, xs:anyAtomicType))", "1"), Ok("count(//@attribute(a, xs:anySimpleType))", "1"), Ok("count(//@attribute(a, xs:untyped))", "0"), Ok("count(//@attribute(a, xs:integer))", "0"), Ok("count(//@attribute(u:a))", "0"), Err("count(//zz:y)", "XPST0081")
);
        // xpath-default-namespace applies to unprefixed element names, not to
        // attributes and not to Q{}local.
        Run(Env("<r a=\"1\"><u:y xmlns:u=\"urn:u\" a=\"2\"/></r>").StaticSetup(x => x.SetDefaultElementNamespace("urn:u")), Ok("count(//y) + count(//element(y))", "2"), Ok("count(//Q{}r) + count(/r)", "1"), Ok("count(//@a)", "2"), Ok("count(//*)", "2")
);
        // Q{uri}* matches any local name in exactly that namespace, Q{}* only
        // no-namespace names (XPath 3.1 §3.3.2.2), also on the attribute axis.
        Run(Env("<r><u:a xmlns:u=\"urn:u\" u:x=\"1\" y=\"2\"/><b/><v:c xmlns:v=\"urn:v\"/></r>"), Ok("count(/r/Q{urn:u}*)", "1"), Ok("count(/r/Q{}*)", "1"), Ok("count(/r/Q{urn:w}*)", "0"), Ok("count(//@Q{urn:u}*)", "1"), Ok("count(//@Q{}*)", "1"), Ok("local-name(/r/Q{urn:v}*)", "c")
);
    }

    /// <summary>
    /// Checks the type part of element/attribute tests
    /// against nodes that carry a type annotation (XPath 3.1 §2.5.5.3: matches
    /// when the annotation derives from T; element(N,T) excludes nilled elements,
    /// element(N,T?) does not).
    /// </summary>
    [TestMethod]
    public void CaKindTestAnnotated()
    {
        var doc = Parse("<r a=\"5\" b=\"x y\"><e>7</e><n/><v/></r>");
        var root = doc.GetChildAtIndex(0);
        root.GetAttributeAtIndex(0).TypeAnnotation = Xs("integer");
        root.GetAttributeAtIndex(1).TypeAnnotation = Xs("NMTOKENS");
        root.GetChildAtIndex(0).TypeAnnotation = Xs("integer");
        root.GetChildAtIndex(1).TypeAnnotation = Xs("integer");
        root.GetChildAtIndex(1).IsNilled = true;
        root.GetChildAtIndex(2).TypeAnnotation = Xs("untypedAtomic");
        Run(Env().WithContextItem(doc), Ok("count(/r/@attribute(a, xs:integer))", "1"), Ok("count(/r/@attribute(a, xs:decimal))", "1"), Ok("count(/r/@attribute(a, xs:short))", "0"), Ok("count(/r/@attribute(a, xs:string))", "0"), Ok("count(/r/@attribute(a, xs:untypedAtomic))", "0"), Ok("count(/r/@attribute(b, xs:NMTOKENS))", "1"), Ok("count(/r/@attribute(b, xs:NMTOKEN))", "0"), Ok("count(/r/@attribute(a, xs:NMTOKENS))", "0"), Ok("count(/r/element(e, xs:integer))", "1"), Ok("count(/r/element(e, xs:untyped))", "0"), Ok("count(/r/element(n, xs:integer))", "0"), Ok("count(/r/element(n, xs:integer?))", "1"), Ok("count(/r/element(n))", "1"), Ok("count(/r/element(v, xs:untypedAtomic))", "1"), Ok("count(/r/element(v, xs:untyped))", "0"));
    }

    /// <summary>
    /// Checks the namespace axis (XPath 3.1 §3.3.2.1, XDM 3.1
    /// §6.4): one node per in-scope binding including the implicit xml one, an
    /// xmlns="" undeclaration removes the default, and each element has its own
    /// namespace nodes.
    /// </summary>
    [TestMethod]
    public void CaNamespaceAxis()
    {
        var src = "<r xmlns:p=\"urn:p\"><z xmlns:q=\"urn:q\"><w/></z><d xmlns=\"urn:d\"><s xmlns=\"\"/></d></r>";
        Run(Env(src), Ok("count(/r/z/w/namespace::*)", "3"), Ok("string-join(sort(for $n in /r/z/w/namespace::* return name($n)), ',')", "p,q,xml"), Ok("string(/r/z/w/namespace::q)", "urn:q"), Ok("string(/r/namespace::xml)", "http://www.w3.org/XML/1998/namespace"), Ok("count(/r/namespace::node()) + count(/r/namespace::namespace-node())", "4"), Ok("count(/namespace::*) + count(/r/text()/namespace::*)", "0"), Ok("count(//*:d/namespace::*)", "3"), Ok("count(//*:d/namespace::*[name() = ''])", "1"), Ok("count(//s/namespace::*)", "2"), Ok("count(//s/namespace::*[name() = ''])", "0"), Ok("count(/r/z/w/namespace::* | /r/z/w/namespace::*)", "3"), Ok("count(/r/z/namespace::* | /r/z/w/namespace::*)", "6"), Ok("/r/z/namespace::q/.. is /r/z", "true"), Ok("/r/z/w/namespace::p/.. is /r/z/w", "true"), Ok("count(/r/z/w/namespace::p/ancestor::*)", "3"), Ok("count(/r/z/w/namespace::p/following::*)", "2"), Ok("count(/r/z/w/namespace::p/preceding::*)", "0"), Ok("count(/r/z/w/namespace::*/self::namespace-node())", "3"), Ok("count(/r/z/w/namespace::p/self::*)", "0")
);

        // The namespace nodes of an element are the namespace axis itself.
        var doc = Parse(src);
        var w = doc.GetChildAtIndex(0).GetChildAtIndex(0).GetChildAtIndex(0);
        Assert.AreEqual(3, w.GetNamespaceNodes().Count);
        Assert.AreEqual(0, doc.GetNamespaceNodes().Count);
        // go-xslt also checks its namespace-inheritance barrier (SetNSBarrier); IXdmNode has no such flag.
    }

    /// <summary>
    /// Checks document-node(E) on constructed document
    /// nodes (XPath 3.1 §2.5.5.1): it matches only a document with exactly one
    /// element child, optionally with comments and PIs, and no text.
    /// </summary>
    [TestMethod]
    public void CaDocumentNodeTest()
    {
        RunDoc(Doc(El()), "1");
        RunDoc(Doc(IXdmNode.CreateComment("c"), El()), "1");
        RunDoc(Doc(El(), El()), "0");
        RunDoc(Doc(IXdmNode.CreateText("x"), El()), "0");
        RunDoc(Doc(IXdmNode.CreateText("x")), "0");
        // The axes of an attribute without a parent are empty.
        Run(Env().WithContextItem(IXdmNode.CreateAttribute(new XdmQName("a"), "1")), Ok("count(following::node()) + count(preceding::node()) + count(..)", "0"));
    }

    /// <summary>
    /// Checks XPST0081 for a name test whose prefix the
    /// static context does not bind (XPath 3.1 §2.1.1, §3.3.2.2).
    /// </summary>
    [TestMethod]
    public void CaUnboundPrefix()
    {
        Run(Env("<r><y/></r>").Ns("p", "urn:p"), Err("count(/r/descendant::zz:y)", "XPST0081"), Err("count(//element(zz:y))", "XPST0081"), Err("count(/r/zz:*)", "XPST0081"), Err("count(/r/@zz:a)", "XPST0081")
);
    }
}
