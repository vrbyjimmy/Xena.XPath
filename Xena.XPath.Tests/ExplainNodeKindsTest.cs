// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests;

/// <summary>
/// The explanation of a compiled expression shows every kind of node with its operands (dynamic calls, ranges, unary minus, string
/// concatenation, instance of, treat, cast, lookups) and a variable a host binds in a slot of its frame (StaticContext.DeclareFrameVariable),
/// which the expression reads from the frame of the dynamic context.
/// </summary>
[TestClass]
public sealed class ExplainNodeKindsTest
{
    [TestMethod]
    [DataRow("$v(1)", "dynamic-call expr=\"$v(1)\"|var-ref role=\"function\" expr=\"$v\" lookup=\"by name\"|literal role=\"arg\" expr=\"1\"")]
    [DataRow("$v to $w", "range expr=\"$v to $w\"|var-ref expr=\"$v\" lookup=\"by name\"|var-ref expr=\"$w\" lookup=\"by name\"")]
    [DataRow("-$v", "unary expr=\"-$v\"|var-ref expr=\"$v\" lookup=\"by name\"")]
    [DataRow("$v || $w", "string-concat expr=\"$v || $w\"|var-ref expr=\"$v\" lookup=\"by name\"|var-ref expr=\"$w\" lookup=\"by name\"")]
    [DataRow("$v instance of xs:integer", "instance-of expr=\"$v instance of xs:integer\"|var-ref expr=\"$v\" lookup=\"by name\"")]
    [DataRow("$v treat as xs:integer", "treat expr=\"$v treat as xs:integer\"|var-ref expr=\"$v\" lookup=\"by name\"")]
    [DataRow("$v cast as xs:string", "cast expr=\"$v cast as xs:string\"|var-ref expr=\"$v\" lookup=\"by name\"")]
    [DataRow("$v?a", "lookup expr=\"$v?a\"|var-ref role=\"base\" expr=\"$v\" lookup=\"by name\"|literal role=\"key\" expr=\"'a'\"")]
    [DataRow("$v?*", "lookup expr=\"$v?*\"|var-ref role=\"base\" expr=\"$v\" lookup=\"by name\"")]
    [DataRow("$slot + 1", "binary expr=\"$slot + 1\"|frame-var-ref expr=\"$slot\" lookup=\"host frame slot 0\"|literal expr=\"1\"")]
    public void EveryNodeIsExplainedWithItsOperands(string expr, string explained)
    {
        var (context, _) = Context();
        var lines = XPathCompiler.Compile(expr, context).Explain().AsText.Split('\n').Select(x => x.Trim()).Where(x => x.Length != 0).ToList();

        Assert.AreEqual("xpath source=\"" + expr + "\"", lines[0]);
        Assert.AreEqual(explained, string.Join("|", lines.Skip(1)), expr);
    }

    [TestMethod]
    public void AVariableOfTheFrameOfTheHostIsReadFromItsSlot()
    {
        var (context, slot) = Context();
        var xpath = XPathCompiler.Compile("$slot + 1", context);
        var frame = new VariableFrame(slot.Layout);

        frame.Set(slot, XdmSequence.Of(XdmAtomic.Integer(41)));

        Assert.AreEqual("42", ((XdmAtomic)xpath.Evaluate(xpath.CreateDynamicContext().WithFrame(frame))[0]).Lexical);
        Assert.AreEqual("VariableFrameLayout[1]", slot.Layout.ToString());
        Assert.AreEqual("VariableSlot[$slot@0]", slot.ToString());
        Assert.AreSame(slot, context.GetFrameVariable(new XdmQName("slot")));
    }

    private static (StaticContext Context, VariableSlot Slot) Context()
    {
        var slot = new VariableFrameLayout().AllocateSlot(new XdmQName("slot"));
        var context = new StaticContext();

        context.DeclareVariable(new XdmQName("v"));
        context.DeclareVariable(new XdmQName("w"));
        context.DeclareFrameVariable(slot);
        return (context, slot);
    }
}
