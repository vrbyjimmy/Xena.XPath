// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Serialize;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// Test of XdmIncrementalSerializer: the parameters it takes, the order of its calls, a large output
/// written to the writer in parts and the errors of the writer.
/// </summary>
[TestClass]
public sealed class IncrementalSerializerTest
{
    /// <summary>A writer that fails on every write, or on the flush only.</summary>
    private sealed class FailingWriter(bool onFlushOnly) : StringWriter
    {
        public override void Write(StringBuilder? value)
        {
            if (!onFlushOnly)
                throw new IOException("write failed");
            base.Write(value);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            if (!onFlushOnly)
                throw new IOException("write failed");
            base.Write(buffer, index, count);
        }

        public override void Write(string? value)
        {
            if (!onFlushOnly)
                throw new IOException("write failed");
            base.Write(value);
        }

        public override void Flush()
        {
            throw new IOException("flush failed");
        }
    }

    private static SerializationParams Xml()
    {
        return new SerializationParams().SetMethod(SerializationParams.MethodXml).SetOmitXmlDeclaration(true);
    }

    [TestMethod]
    public void TestSupportedParams()
    {
        Assert.IsTrue(XdmIncrementalSerializer.IsSupported(Xml()));
        Assert.IsFalse(XdmIncrementalSerializer.IsSupported(Xml().SetIndent(true)));
        Assert.IsFalse(XdmIncrementalSerializer.IsSupported(Xml().SetItemSeparator(",")));
        Assert.IsFalse(XdmIncrementalSerializer.IsSupported(new SerializationParams().SetMethod(SerializationParams.MethodJson)));
        Assert.IsFalse(XdmIncrementalSerializer.IsSupported(new SerializationParams().SetMethod("adaptive")));
        Assert.ThrowsExactly<ArgumentException>(() => new XdmIncrementalSerializer(Xml().SetIndent(true), new StringWriter()));
    }

    [TestMethod]
    public void TestCallOrder()
    {
        var ser = new XdmIncrementalSerializer(Xml(), new StringWriter());
        Assert.ThrowsExactly<ArgumentException>(() => ser.StartElement(IXdmNode.CreateText("t")));
        Assert.ThrowsExactly<InvalidOperationException>(() => ser.EndElement());
        ser.StartElement(IXdmNode.CreateElement(new XdmQName("r")));
        Assert.ThrowsExactly<InvalidOperationException>(() => ser.Finish());
    }

    [TestMethod]
    public void TestLargeOutput()
    {
        // More than the buffer holds is written to the writer while the elements are open
        var sw = new StringWriter();
        var ser = new XdmIncrementalSerializer(Xml(), sw);
        var root = IXdmNode.CreateElement(new XdmQName("r"));
        ser.StartElement(root);
        var big = XdmParser.Parse("<a>" + new string('x', 40_000) + "</a>").GetChildAtIndex(0);
        for (var i = 0; i < 3; ++i)
            ser.WriteNode(big);
        Assert.IsTrue(sw.ToString().Length > 40_000, "written before the end");
        ser.EndElement();
        ser.Finish();
        var text = sw.ToString();
        Assert.IsTrue(text.StartsWith("<r><a>xxx", StringComparison.Ordinal));
        Assert.IsTrue(text.EndsWith("xxx</a></r>", StringComparison.Ordinal));
        Assert.AreEqual(3 * 40_000 + "<r></r>".Length + 3 * "<a></a>".Length, text.Length);
    }

    [TestMethod]
    public void TestWriterErrors()
    {
        var failing = new XdmIncrementalSerializer(Xml(), new FailingWriter(false));
        failing.StartElement(IXdmNode.CreateElement(new XdmQName("r")));
        var big = XdmParser.Parse("<a>" + new string('x', 40_000) + "</a>").GetChildAtIndex(0);
        var ex = Assert.ThrowsExactly<IOException>(() => failing.WriteNode(big));
        Assert.AreEqual("write failed", ex.Message);
        Assert.IsNotNull(ex.InnerException);
        var onFlush = new XdmIncrementalSerializer(Xml(), new FailingWriter(true));
        onFlush.StartElement(IXdmNode.CreateElement(new XdmQName("r")));
        onFlush.EndElement();
        var flushEx = Assert.ThrowsExactly<IOException>(() => onFlush.Flush());
        Assert.AreEqual("flush failed", flushEx.Message);
    }
}
