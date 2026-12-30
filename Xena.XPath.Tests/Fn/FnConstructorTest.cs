// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnConstructor.</summary>
[TestClass]
public sealed class FnConstructorTest
{
    [TestMethod]
    public void TestRegistration()
    {
        var lib = FunctionLibrary.Default;
        foreach (var type in Enum.GetValues<AtomicType>())
        {
            var name = new XdmQName(XdmConstants.NsXs, type.LocalName);
            if (type == AtomicType.AnyAtomicType || type == AtomicType.Notation)
                Assert.IsNull(lib.GetFunction(name, 1), type.ToString());
            else
                Assert.IsNotNull(lib.GetFunction(name, 1), type.ToString());
        }
        Assert.IsNotNull(lib.GetFunction(new XdmQName(XdmConstants.NsXs, "NMTOKENS"), 1));
    }

    [TestMethod]
    public void TestAtomic()
    {
        AssertTyped("integer:12", "xs:integer(' 12 ')");
        AssertTyped("byte:-5", "xs:byte('-5')");
        AssertTyped("", "xs:integer(())");
        AssertTyped("double:1", "xs:double(true())");
        AssertTyped("string:3.5", "xs:string(3.5)");
        AssertTyped("untypedAtomic:a", "xs:untypedAtomic('a')");
        AssertTyped("double:1", "xs:numeric('1')");
        AssertTyped("decimal:1.5", "xs:numeric(1.5)");
        AssertTyped("QName:xs:integer", "xs:QName('xs:integer')");
        AssertLex("true", "xs:QName('fn:abs') eq function-name(abs#1)");
        AssertTyped("", "xs:error(())");
        AssertLex("true", "xs:error#1 instance of function(xs:anyAtomicType?) as empty-sequence()");
        AssertXPathError("FORG0001", "xs:error('x')");
        AssertXPathError("FORG0001", "xs:integer('x')");
        AssertXPathError("FORG0001", "xs:byte(300)");
        AssertXPathError("XPTY0004", "xs:integer((1, 2))");
        AssertXPathError("XPST0017", "xs:NOTATION('a')");
        AssertXPathError("XPST0017", "xs:anyAtomicType('a')");
    }

    [TestMethod]
    public void TestList()
    {
        AssertTyped("NMTOKEN:a NMTOKEN:b NMTOKEN:c", "xs:NMTOKENS(' a b  c ')");
        AssertTyped("IDREF:x", "xs:IDREFS('x')");
        AssertTyped("ENTITY:e1 ENTITY:e2", "xs:ENTITIES('e1 e2')");
        AssertTyped("", "xs:NMTOKENS(())");
        AssertXPathError("FORG0001", "xs:NMTOKENS(' ')");
        AssertXPathError("FORG0001", "xs:IDREFS('1a')");
        AssertXPathError("XPTY0004", "xs:NMTOKENS(1)");
    }
}
