// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Serialize;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Serialize;

/// <summary>The serializer writing to a writer of the host, and the charset of the encoding parameter.</summary>
[TestClass]
public sealed class XdmSerializerWriterTest
{
    [TestMethod]
    public void TheSerializationIsWrittenToTheWriterAndFlushed()
    {
        var doc = XdmParser.Parse("<a x='1'>t<!--c--></a>");
        var @params = new SerializationParams().SetMethod(SerializationParams.MethodXml);
        var writer = new FlushCountingWriter();
        XdmSerializer.Serialize(XdmSequence.Of(doc), @params, writer);
        Assert.AreEqual(XdmSerializer.Serialize(XdmSequence.Of(doc), @params), writer.ToString());
        StringAssert.Contains(writer.ToString(), "<a x=\"1\">t<!--c--></a>");
        Assert.AreEqual(1, writer.Flushed);
        Assert.ThrowsExactly<ArgumentNullException>(() => XdmSerializer.Serialize(XdmSequence.Empty, @params, null!));
    }

    [TestMethod]
    public void AWriterThatFailsGivesAnIOException()
    {
        var @params = new SerializationParams().SetMethod(SerializationParams.MethodText);
        var ex = Assert.ThrowsExactly<IOException>(() => XdmSerializer.Serialize(XdmSequence.Of(XdmAtomic.String("x")), @params, new FailingWriter()));
        Assert.AreEqual("disk full", ex.Message);
        Assert.IsInstanceOfType<IOException>(ex.InnerException);
    }

    [TestMethod]
    public void TheCharsetOfTheEncodingParameter()
    {
        Assert.AreEqual(Encoding.UTF8.WebName, XdmSerializer.GetEncodingCharset(new SerializationParams()).WebName);
        Assert.AreEqual("utf-16", XdmSerializer.GetEncodingCharset(new SerializationParams().SetEncoding("UTF-16")).WebName);
        Assert.ThrowsExactly<ArgumentNullException>(() => XdmSerializer.GetEncodingCharset(null!));
    }

    private sealed class FlushCountingWriter : StringWriter
    {
        public int Flushed { get; private set; }

        public override void Flush()
        {
            ++this.Flushed;
            base.Flush();
        }
    }

    private sealed class FailingWriter : StringWriter
    {
        public override void Write(StringBuilder? value) => throw new IOException("disk full");
    }
}
