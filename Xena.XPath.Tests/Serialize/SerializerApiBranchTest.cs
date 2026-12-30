// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Serialize;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// Test of the character map of the serialization parameters, a text node of disabled output escaping,
/// deep-equal of function items, string comparisons and the fractional seconds of a picture.
/// </summary>
[TestClass]
public sealed class SerializerApiBranchTest
{
    [TestMethod]
    public void TestTheCharacterMapIsReplacedAndCopied()
    {
        var @params = new SerializationParams().SetMethod(SerializationParams.MethodXml).AddCharacterMapping('a', "[a]");
        @params.SetCharacterMap(new Dictionary<int, string> { ['b'] = "[b]" });
        var copy = @params.CharacterMap;
        CollectionAssert.AreEquivalent(new[] { (int)'b' }, copy.Keys.ToArray());
        copy['c'] = "[c]";
        Assert.HasCount(1, @params.CharacterMap, "A copy.");
        Assert.ThrowsExactly<ArgumentNullException>(() => @params.SetCharacterMap(null!));
        @params.SetOmitXmlDeclaration(true);
        Assert.AreEqual("[b]a", XdmSerializer.Serialize(XdmSequence.Of(IXdmNode.CreateText("ba")), @params));
    }

    [TestMethod]
    public void TestATextOfDisabledEscapingIsNotEscaped()
    {
        var text = IXdmNode.CreateText("<b/>");
        text.DisableOutputEscaping = true;
        var @params = new SerializationParams().SetMethod(SerializationParams.MethodXml).SetOmitXmlDeclaration(true);
        Assert.AreEqual("x<b/>", XdmSerializer.Serialize(XdmSequence.Of(XdmAtomic.String("x"), text), @params));
    }

    [TestMethod]
    public void TestComparisons()
    {
        AssertError("FOTY0015", "deep-equal(abs#1, abs#1)");
        Assert.AreEqual("true", EvalString("('a', 'c') < 'b'"));
        Assert.AreEqual("true", EvalString("xs:untypedAtomic('a') < xs:untypedAtomic('b')"));
        Assert.AreEqual("false", EvalString("xs:anyURI('b') lt xs:anyURI('a')"));
        Assert.AreEqual("500", EvalString("format-time(xs:time('10:00:00.5'), '[f,3-4]')"));
    }
}
