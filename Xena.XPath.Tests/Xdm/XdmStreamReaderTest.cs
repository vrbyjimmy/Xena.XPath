// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using System.Xml;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Xdm;

/// <summary>Test class for <see cref="XdmStreamReader"/>.</summary>
[TestClass]
public sealed class XdmStreamReaderTest
{
    private const string Uri = "file:///tmp/doc.xml";

    private static XdmStreamReader Open(string xml) => XdmStreamReader.OpenText(xml, Uri);

    private static MemoryStream Bytes(string xml) => new(Encoding.UTF8.GetBytes(xml));

    private static string Describe(IXdmNode root)
    {
        var sb = new StringBuilder();
        var stack = new Stack<IXdmNode>();
        stack.Push(root);
        while (stack.Count != 0)
        {
            var cur = stack.Pop();
            sb.Append(cur.Kind).Append(' ').Append(cur.Order).Append(' ');
            if (cur.Name != null)
                sb.Append(cur.Name.EQName).Append(" pfx=").Append(cur.Name.Prefix).Append(' ');
            if (cur.Value != null)
                sb.Append('[').Append(cur.Value).Append("] ");
            if (cur.IsDocument || cur.IsElement)
                sb.Append("end=").Append(cur.EndOrder).Append(' ');
            if (cur.IsElement)
            {
                sb.Append("ns=").Append(string.Join(",", cur.GetDeclaredNamespaces().Select(kv => kv.Key + "=" + kv.Value))).Append(' ');
                for (var i = 0; i < cur.AttributeCount; ++i)
                {
                    var attr = cur.GetAttributeAtIndex(i);
                    sb.Append('@').Append(attr.Name!.EQName).Append('=').Append(attr.Value).Append('/').Append(attr.IdKind).Append('/').Append(attr.Order).Append(' ');
                }
            }

            sb.Append('\n');
            for (var i = cur.ChildCount - 1; i >= 0; --i)
                stack.Push(cur.GetChildAtIndex(i));
        }

        return sb.ToString();
    }

    private static IXdmNode StreamAll(string xml, bool external = false)
    {
        using var reader = XdmStreamReader.Open(Bytes(xml), Uri, external, null, false, false);
        while (reader.Next() != XdmStreamReader.Event.End)
        {
            // Keep everything
        }

        return reader.Document;
    }

    private static void AssertSameAsParser(string xml)
    {
        var parsed = XdmParser.Parse(xml, documentUri: Uri);
        parsed.AssignDocumentOrder();
        var streamed = StreamAll(xml);
        Assert.AreEqual(Describe(parsed), Describe(streamed), xml);
        Assert.AreEqual(parsed.DocumentUri, streamed.DocumentUri);

        // The same through characters
        using var reader = Open(xml);
        Assert.AreEqual(Describe(parsed), Describe(reader.ReadAll()), xml);
    }

    private static string Events(string xml)
    {
        var sb = new StringBuilder();
        using (var reader = Open(xml))
        {
            XdmStreamReader.Event e;
            do
            {
                e = reader.Next();
                var node = reader.Node;
                sb.Append(e.ToString().ToUpperInvariant()).Append(reader.Depth);
                if (node.IsElement)
                    sb.Append(':').Append(node.Name!.LocalName);
                else if (!node.IsDocument)
                    sb.Append(':').Append(node.StringValue);
                sb.Append(' ');
            }
            while (e != XdmStreamReader.Event.End);
        }

        return sb.ToString().Trim();
    }

    [TestMethod]
    public void TestSameTreeAsParser()
    {
        AssertSameAsParser("<a/>");
        AssertSameAsParser("<!--c1--><?pi data?>\n<a xmlns='urn:d' xmlns:p='urn:p' x='1' p:y='2'>t1<b/>t2<!--c2--></a>\n<!--c3-->");
        AssertSameAsParser("<a>x<![CDATA[<y>]]>z&amp;&#x41;<b xml:space='preserve'>  </b>  <c/></a>");
        AssertSameAsParser("<r><x xmlns=''><y xmlns='urn:y'><z/></y></x><p:q xmlns:p='urn:p'/></r>");
        AssertSameAsParser("<a t='a&#10;b\tc' id='  x  ' xml:id=' i1 '/>");
        AssertSameAsParser("<a><b/><c></c><d><e/></d></a>");
    }

    [TestMethod]
    public void TestInternalSubset()
    {
        var xml = "<?xml version='1.0'?>\n" +
                  "<!DOCTYPE doc [<!ELEMENT doc (e*)><!ELEMENT e (#PCDATA)>" +
                  "<!ATTLIST e id ID #IMPLIED d CDATA 'dflt' r IDREFS #IMPLIED>" +
                  "<!ENTITY ent 'EV'><!ENTITY u SYSTEM 'u.gif' NDATA gif><!NOTATION gif SYSTEM 'g'>]>\n" +
                  "<doc>\n  <e id=' a1 ' r=' x  y '>t&ent;</e>\n  <!--c--><?pi data?>\n</doc>";
        AssertSameAsParser(xml);
        var doc = StreamAll(xml);
        var e = doc.GetChildAtIndex(0).GetChildAtIndex(0);
        Assert.AreEqual(XdmIdKind.Id, e.GetAttribute("", "id")!.IdKind);
        Assert.AreEqual("a1", e.GetAttribute("", "id")!.Value);
        Assert.AreEqual("dflt", e.GetAttribute("", "d")!.Value);
        Assert.AreEqual("tEV", e.StringValue);
        Assert.AreEqual("file:///tmp/u.gif", doc.GetUnparsedEntity("u")![0]);
    }

    [TestMethod]
    public void TestEvents()
    {
        Assert.AreEqual("LEAF1:c ENTER1:a LEAF2:t ENTER2:b LEAF3:u EXIT2:b LEAF2:v EXIT1:a END0", Events("<!--c--><a>t<b>u</b>v</a>"));

        // Adjacent character data is one text node
        Assert.AreEqual("ENTER1:a LEAF2:xyz EXIT1:a END0", Events("<a>x<![CDATA[y]]>&#x7A;</a>"));

        // An empty element tag gives its enter and its exit
        Assert.AreEqual("ENTER1:a ENTER2:b EXIT2:b EXIT1:a END0", Events("<a><b/></a>"));
        Assert.AreEqual("ENTER1:a EXIT1:a END0", Events("<a/>"));
    }

    [TestMethod]
    public void TestDropAndSkip()
    {
        // The skipped elements once with content and once as an empty element tag
        foreach (var skip in new[] { "<skip><deep><x/></deep></skip>", "<skip/>", "<skip></skip>" })
        {
            var xml = "<doc>" + skip + "<rec n='1'>a</rec><rec n='2'>b</rec><tail/></doc>";
            var seen = new List<string>();
            using var reader = Open(xml);
            IXdmNode? docElement = null;
            XdmStreamReader.Event e;
            while ((e = reader.Next()) != XdmStreamReader.Event.End)
            {
                var node = reader.Node;
                if (e == XdmStreamReader.Event.Enter && reader.Depth == 1)
                    docElement = node;
                if (e == XdmStreamReader.Event.Enter && node.Name!.LocalName == "skip")
                {
                    reader.SkipSubtree();
                }
                else if (e == XdmStreamReader.Event.Exit && reader.Depth == 2)
                {
                    seen.Add(node.Name!.LocalName + "=" + node.StringValue);

                    // Only the record and the spine are attached
                    Assert.AreEqual(1, docElement!.ChildCount, xml);
                    Assert.AreSame(docElement, node.Parent);
                    reader.Drop(node);
                    Assert.IsNull(node.Parent);
                    Assert.IsTrue(reader.IsIncomplete(docElement));
                }
            }

            Assert.IsNotNull(docElement);
            Assert.AreEqual(0, docElement.ChildCount);
            Assert.AreEqual("rec=a, rec=b, tail=", string.Join(", ", seen), xml);
            Assert.ThrowsExactly<InvalidOperationException>(reader.ReadAll);
        }
    }

    [TestMethod]
    public void TestSkipMisused()
    {
        using var reader = Open("<a><b>t</b></a>");
        Assert.ThrowsExactly<InvalidOperationException>(reader.SkipSubtree);
        Assert.AreEqual(XdmStreamReader.Event.Enter, reader.Next());
        Assert.AreEqual(XdmStreamReader.Event.Enter, reader.Next());

        // An open element can not be dropped
        Assert.ThrowsExactly<ArgumentException>(() => reader.Drop(reader.Node.Parent!));
        Assert.AreEqual(XdmStreamReader.Event.Leaf, reader.Next());
        Assert.ThrowsExactly<InvalidOperationException>(reader.SkipSubtree);
        Assert.ThrowsExactly<InvalidOperationException>(() => Open("<a/>").Node);
    }

    [TestMethod]
    public void TestDocumentOrderWhileStreaming()
    {
        using var reader = Open("<a x='1'><b/><c/></a>");
        Assert.AreEqual(XdmStreamReader.Event.Enter, reader.Next());
        var a = reader.Node;
        Assert.AreEqual(XdmStreamReader.Event.Enter, reader.Next());
        var b = reader.Node;

        // The open element covers what is read later
        Assert.IsTrue(a.EndOrder > b.Order);
        Assert.IsTrue(IXdmNode.CompareDocumentOrder(a, b) < 0);
        Assert.IsTrue(IXdmNode.CompareDocumentOrder(a.GetAttributeAtIndex(0), b) < 0);
        Assert.AreEqual(XdmStreamReader.Event.Exit, reader.Next());
        reader.Drop(b);
        Assert.AreEqual(XdmStreamReader.Event.Enter, reader.Next());
        var c = reader.Node;

        // Dropping does not renumber
        Assert.IsTrue(IXdmNode.CompareDocumentOrder(b, c) < 0);
        Assert.AreEqual(4, c.Order);

        // No question about the whole document is answered from a streamed one
        var doc = (XdmDocumentNode)a.Root;
        Assert.IsTrue(doc.IsStreamed);
        Assert.IsNull(doc.GetElementsByName(c.Name!));
        Assert.IsNull(doc.GetAttributesByName(new XdmQName("x")));
        Assert.IsNull(doc.GetChildElementsByName(a, c.Name!));
        Assert.IsNull(doc.GetElementsByNameWhenRepeated(c.Name!));
        Assert.AreEqual(-1, doc.MaxElementDepth);
    }

    [TestMethod]
    public void TestReadAll()
    {
        using var reader = Open("<a><b/>t</a>");
        Assert.AreEqual(XdmStreamReader.Event.Enter, reader.Next());
        var doc = (XdmDocumentNode)reader.ReadAll();
        Assert.IsFalse(doc.IsStreamed);
        Assert.AreEqual(1, doc.GetElementsByName(new XdmQName("b"))!.Count);
        Assert.AreEqual(XdmStreamReader.Event.End, reader.Next());
        Assert.AreEqual(XdmStreamReader.Event.End, reader.Next());
    }

    [TestMethod]
    public void TestDeepDocument()
    {
        // The recursion of the reader of System.Xml does not depend on the depth either
        var depth = 100_000;
        var sb = new StringBuilder();
        for (var i = 0; i < depth; ++i)
            sb.Append("<e>");
        for (var i = 0; i < depth; ++i)
            sb.Append("</e>");
        using var reader = Open(sb.ToString());
        var max = 0;
        while (reader.Next() != XdmStreamReader.Event.End)
            max = Math.Max(max, reader.OpenDepth);
        Assert.AreEqual(depth, max);
    }

    private static void AssertUnsupported(string xml, bool external = false)
    {
        Assert.ThrowsExactly<XdmStreamUnsupportedException>(() => XdmStreamReader.Open(Bytes(xml), Uri, external, null, false, false).Dispose(), xml);
    }

    [TestMethod]
    public void TestRefused()
    {
        AssertUnsupported("<?xml version='1.1'?><a/>");
        Assert.ThrowsExactly<XdmStreamUnsupportedException>(() => XdmStreamReader.OpenText("<?xml version='1.1'?><a/>"));
        AssertUnsupported("<!DOCTYPE a [<!ENTITY e SYSTEM 'e.xml'>]><a>&e;</a>");
        AssertUnsupported("<!DOCTYPE a SYSTEM 'a.dtd'><a/>", true);
        // An external parameter entity likewise, where the full parse reads it
        var parameterEntity = "<!DOCTYPE a [<!ENTITY % ext SYSTEM 'defs.dtd'> %ext;]><a/>";
        AssertUnsupported(parameterEntity, true);
        Assert.AreEqual(1, StreamAll(parameterEntity).ChildCount);

        // Without external entities, the external subset is not read anyway
        Assert.AreEqual(1, StreamAll("<!DOCTYPE a SYSTEM 'a.dtd'><a/>").ChildCount);

        // A name of XML 1.0 fifth edition in the prolog: read in full, where the parser reads it
        var fifth = "<\u0EDC/>";
        AssertUnsupported(fifth);
        Assert.AreEqual("\u0EDC", XdmParser.Parse(fifth).GetChildAtIndex(0).Name!.LocalName);

        // In the middle of the document such a name stays an error
        Assert.ThrowsExactly<XmlException>(() => StreamAll("<a><\u0EDC/></a>"));
    }

    private static XmlException? ParseError(string xml)
    {
        try
        {
            using var reader = Open(xml);
            while (reader.Next() != XdmStreamReader.Event.End)
            {
                // Read on
            }

            return null;
        }
        catch (XmlException ex)
        {
            return ex;
        }
    }

    [TestMethod]
    public void TestMalformed()
    {
        Assert.IsNotNull(ParseError("<a><b></a>"));
        Assert.IsNotNull(ParseError("<a>"));
        Assert.IsNotNull(ParseError("<a/><b/>"));
        Assert.IsNotNull(ParseError("<a><b>"));
        Assert.IsNotNull(ParseError("<a>&undeclared;</a>"));

        // A well-formedness error inside a skipped subtree is still an error
        Assert.ThrowsExactly<XmlException>(() =>
        {
            using var reader = Open("<a><b><c></b></a>");
            reader.Next();
            reader.Next();
            reader.SkipSubtree();
            while (reader.Next() != XdmStreamReader.Event.End)
            {
                // Read on
            }
        });

        // Billion laughs is refused by the entity limits
        var sb = new StringBuilder("<!DOCTYPE a [<!ENTITY e0 'xxxxxxxxxx'>");
        for (var i = 1; i < 10; ++i)
            sb.Append("<!ENTITY e" + i + " '" + string.Concat(Enumerable.Repeat("&e" + (i - 1) + ";", 10)) + "'>");
        sb.Append("]><a>&e9;</a>");
        Assert.IsNotNull(ParseError(sb.ToString()));
        Assert.IsNull(ParseError("<a/>"));
        Assert.IsFalse(ParseError("<a><b></a>") is XdmStreamUnsupportedException);
    }

    [TestMethod]
    public void TestWhitespaceStripping()
    {
        using var reader = XdmStreamReader.OpenText("<a> <b> </b><c xml:space='preserve'> <b> </b></c> x </a>", null, name => name.LocalName != "c");
        var a = reader.ReadAll().GetChildAtIndex(0);

        // " " in a and b stripped; inside c (preserve) kept; " x " is no whitespace
        Assert.AreEqual(3, a.ChildCount);
        Assert.AreEqual(0, a.GetChildAtIndex(0).ChildCount);
        Assert.AreEqual(2, a.GetChildAtIndex(1).ChildCount);
        Assert.AreEqual(1, a.GetChildAtIndex(1).GetChildAtIndex(1).ChildCount);
        Assert.AreEqual(" x ", a.GetChildAtIndex(2).Value);
    }

    [TestMethod]
    public void TestElementContentWhitespace()
    {
        // Whitespace in an element the DTD declares with element content is no text, as in the parser
        AssertSameAsParser("<!DOCTYPE a [<!ELEMENT a (b*)><!ELEMENT b (#PCDATA)>]><a>\n  <b> </b>\n</a>");
    }

    [TestMethod]
    public void TestByteStream()
    {
        var bytes = Encoding.Latin1.GetBytes("<?xml version='1.0' encoding='ISO-8859-1'?><a>\u00E4</a>");
        using (var reader = XdmStreamReader.Open(new MemoryStream(bytes)))
        {
            Assert.AreEqual("\u00E4", reader.ReadAll().StringValue);
        }

        // A version 1.x other than 1.0 and 1.1 is read as 1.0
        Assert.AreEqual("x", StreamAll("<?xml version='1.5'?><a>x</a>").StringValue);

        // A long prolog: the stream is not read whole for its head
        var longProlog = "<!--" + new string('c', 2000) + "--><a>\u20AC</a>";
        using (var reader = XdmStreamReader.Open(Bytes(longProlog)))
        {
            Assert.AreEqual("\u20AC", reader.ReadAll().GetChildAtIndex(1).StringValue);
        }

        // UTF-16 with a byte order mark
        var utf16 = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("<?xml version='1.0' encoding='UTF-16'?><a>\u00E4</a>")).ToArray();
        using (var reader = XdmStreamReader.Open(new MemoryStream(utf16)))
        {
            Assert.AreEqual("\u00E4", reader.ReadAll().StringValue);
        }
    }

    [TestMethod]
    public void TestStreamOwnership()
    {
        var kept = Bytes("<a/>");
        XdmStreamReader.Open(kept, null, false, null, false, leaveOpen: true).Dispose();
        Assert.IsTrue(kept.CanRead);
        var closed = Bytes("<a/>");
        XdmStreamReader.Open(closed).Dispose();
        Assert.IsFalse(closed.CanRead);

        // Closed when refused too
        var refused = Bytes("<?xml version='1.1'?><a/>");
        Assert.ThrowsExactly<XdmStreamUnsupportedException>(() => XdmStreamReader.Open(refused));
        Assert.IsFalse(refused.CanRead);

        // A refused stream left open is back where it started, so the parser reads it in full
        foreach (var xml in new[] { "<?xml version='1.1'?><a/>", "<!DOCTYPE a [<!ENTITY e SYSTEM 'e.xml'>]><a>&e;</a>" })
        {
            var source = new MemoryStream();
            source.Write("junk"u8);
            source.Write(Encoding.UTF8.GetBytes(xml));
            source.Position = 4;
            Assert.ThrowsExactly<XdmStreamUnsupportedException>(() => XdmStreamReader.Open(source, null, false, null, false, leaveOpen: true), xml);
            Assert.AreEqual(4, source.Position, xml);
        }
    }

    [TestMethod]
    public void TestDropAtTwoLevels()
    {
        // A record that lost a child and is then dropped itself takes its incomplete mark with it
        using var reader = Open("<r><inv><line><amt>1</amt><q/></line></inv><inv/></r>");
        IXdmNode? line = null;
        XdmStreamReader.Event e;
        while ((e = reader.Next()) != XdmStreamReader.Event.End)
        {
            if (e != XdmStreamReader.Event.Exit)
                continue;
            var name = reader.Node.Name!.LocalName;
            if (name == "amt")
            {
                line = reader.Node.Parent;
                reader.Drop(reader.Node);
                Assert.IsTrue(reader.IsIncomplete(line));
            }
            else if (name == "inv")
            {
                reader.Drop(reader.Node);
                Assert.IsTrue(reader.IsIncomplete(reader.Document.GetChildAtIndex(0)));
            }
        }

        Assert.IsNotNull(line);
        Assert.IsFalse(reader.IsIncomplete(line));
        Assert.IsTrue(reader.IsIncomplete(reader.Document.GetChildAtIndex(0)));

        // A node of a subtree dropped before marks no node of the document
        var invoice = line.Parent!;
        reader.Drop(line);
        Assert.IsNull(line.Parent);
        Assert.IsFalse(reader.IsIncomplete(invoice));
    }

    [TestMethod]
    [Timeout(60000, CooperativeCancellation = true)]
    public void TestManyKeptIncompleteNodes()
    {
        // Every order is kept and loses its lines: each drop costs the same, whatever was dropped before
        const int Count = 200_000;
        var xml = new StringBuilder("<r>");
        for (var i = 0; i < Count; ++i)
            xml.Append("<order><lines><l/></lines></order>");
        xml.Append("</r>");
        using var reader = Open(xml.ToString());
        XdmStreamReader.Event e;
        while ((e = reader.Next()) != XdmStreamReader.Event.End)
            if (e == XdmStreamReader.Event.Exit && reader.Node.Name!.LocalName == "lines")
                reader.Drop(reader.Node);

        var root = reader.Document.GetChildAtIndex(0);
        Assert.AreEqual(Count, root.ChildCount);
        Assert.IsTrue(reader.IsIncomplete(root.GetChildAtIndex(Count - 1)));
        Assert.IsFalse(reader.IsIncomplete(root));
    }

    [TestMethod]
    public void TestFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "xena-stream-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, "<a>f</a>");
        try
        {
            using var reader = XdmStreamReader.OpenFile(path);
            Assert.AreEqual(new Uri(path).AbsoluteUri, reader.Document.DocumentUri);
            Assert.AreEqual("f", reader.ReadAll().StringValue);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static IXdmNode StreamWithLocations(string xml, bool recordLocations)
    {
        using var reader = XdmStreamReader.OpenText(xml, Uri, null, recordLocations);
        Assert.AreEqual(recordLocations, reader.IsRecordLocations);
        return reader.ReadAll();
    }

    [TestMethod]
    public void TestLocations()
    {
        var xml = "<a>\n  <b x='1'>t</b>\n  <!--c-->\n  <?p d?>\n</a>";

        // Default: no locations, as XdmParser
        using (var reader = Open(xml))
        {
            Assert.IsFalse(reader.IsRecordLocations);
        }

        foreach (var doc in new[] { StreamAll(xml), StreamWithLocations(xml, false) })
        {
            var root = doc.GetChildAtIndex(0);
            for (var i = 0; i < root.ChildCount; ++i)
                Assert.AreEqual(0, root.GetChildAtIndex(i).Line);
            Assert.AreEqual(0, root.Line);
            Assert.AreEqual(0, root.Column);
        }

        // On request: elements, comments and PIs with the parser's location, attributes and text with the one of their parent
        var a = StreamWithLocations(xml, true).GetChildAtIndex(0);
        Assert.AreEqual(1, a.Line);
        IXdmNode? b = null;
        IXdmNode? comment = null;
        IXdmNode? pi = null;
        for (var i = 0; i < a.ChildCount; ++i)
        {
            var child = a.GetChildAtIndex(i);
            if (child.IsElement)
                b = child;
            else if (child.Kind == XdmNodeKind.Comment)
                comment = child;
            else if (child.Kind == XdmNodeKind.ProcessingInstruction)
                pi = child;
        }

        Assert.IsNotNull(b);
        Assert.AreEqual(2, b.Line);
        Assert.IsTrue(b.Column > 0);
        Assert.AreEqual(2, b.GetAttributeAtIndex(0).Line);
        Assert.AreEqual(2, b.GetChildAtIndex(0).Line);
        Assert.IsNotNull(comment);
        Assert.AreEqual(3, comment.Line);
        Assert.IsNotNull(pi);
        Assert.AreEqual(4, pi.Line);
    }
}
