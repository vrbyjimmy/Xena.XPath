// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Serialize;
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// The characters an XML version does not allow (Serialization 3.1 section 5.1.1, SERE0006) in
/// every construct the xml and xhtml methods write: text, attribute values, comments, processing
/// instructions, text with disable-output-escaping and CDATA sections, through
/// XdmSerializer and XdmIncrementalSerializer.
/// </summary>
[TestClass]
public sealed class MarkupWriterXmlCharTest
{
    private const string Text = "text";
    private const string Attribute = "attribute";
    private const string Comment = "comment";
    private const string Pi = "pi";
    private const string Doe = "doe";
    private const string Cdata = "cdata";
    private static readonly string[] Constructs = { Text, Attribute, Comment, Pi, Doe, Cdata };


    private static IXdmNode CreateDocumentImpl(string construct, string s)
    {
        var doc = IXdmNode.CreateDocument();
        var element = IXdmNode.CreateElement(new XdmQName("a"));
        doc.AppendChild(element);
        switch (construct)
        {
            case Attribute:
                element.AddAttribute(IXdmNode.CreateAttribute(new XdmQName("x"), s));
                break;
            case Comment:
                element.AppendChild(IXdmNode.CreateComment(s));
                break;
            case Pi:
                element.AppendChild(IXdmNode.CreateProcessingInstruction("pi", s));
                break;
            case Doe:
            {
                var text = IXdmNode.CreateText(s);
                text.DisableOutputEscaping = true;
                element.AppendChild(text);
                break;
            }
            default:
                element.AppendChild(IXdmNode.CreateText(s));
                break;
        }
        return doc;
    }

    private static SerializationParams Params(string method, string version, string construct)
    {
        var ret = new SerializationParams().SetMethod(method)
            .SetVersion(version)
            .SetIncludeContentType(false);
        if (Cdata.Equals(construct))
            ret.AddCdataSectionElement(new XdmQName("a"));
        return ret;
    }


    private static string SerializeImpl(string method, string version, string construct, string s)
    {
        try
        {
            return XdmSerializer.Serialize(XdmSequence.Of(CreateDocumentImpl(construct, s)), Params(method, version, construct));
        }
        catch (XPathException ex)
        {
            return "error:" + ex.Code;
        }
    }


    private static string SerializeIncrementally(string method, string version, string construct, string s)
    {
        var element = CreateDocumentImpl(construct, s).GetChildAtIndex(0);
        var sw = new StringWriter();
        try
        {
            var ser = new XdmIncrementalSerializer(Params(method, version, construct), sw);
            ser.StartElement(element);
            for (var i = 0; i < element.ChildCount; ++i)
                ser.WriteNode(element.GetChildAtIndex(i));
            ser.EndElement();
            ser.Finish();
            return sw.ToString();
        }
        catch (XPathException ex)
        {
            return "error:" + ex.Code;
        }
    }

    private static void AssertBoth(string expected, string method, string version, string construct, string s)
    {
        var msg = method + " " + version + " " + construct + " " + "[" + string.Join(", ", Arith.GetCodePoints(s)) + "]";
        Assert.AreEqual(expected, SerializeImpl(method, version, construct, s), msg);
        Assert.AreEqual(expected, SerializeIncrementally(method, version, construct, s), msg + " (incremental)");
    }

    /// <summary>With XML 1.0, a non-whitespace C0 control character cannot be written in any construct.</summary>
    [TestMethod]
    public void TestXml10C0Control()
    {
        foreach (var method in new string[] { SerializationParams.MethodXml, SerializationParams.MethodXhtml })
            foreach (var construct in Constructs)
                foreach (var cp in new int[] { 0x1, 0x8, 0xB, 0xC, 0xE, 0x1F })
                    AssertBoth("error:SERE0006", method, "1.0", construct, "x" + (char)cp + "y");
    }

    /// <summary>
    /// No XML version allows U+0000, U+FFFE, U+FFFF or a surrogate without its pair, in any
    /// construct.
    /// </summary>
    [TestMethod]
    public void TestNoXmlCharacter()
    {
        foreach (var version in new string[] { "1.0", "1.1" })
            foreach (var construct in Constructs)
                foreach (var cp in new int[] { 0x0, 0xD800, 0xDFFF, 0xFFFE, 0xFFFF })
                    AssertBoth("error:SERE0006", SerializationParams.MethodXml, version, construct, "x" + (char)cp + "y");
    }

    /// <summary>
    /// With XML 1.1, the C0 controls and the C1 controls other than NEL are RestrictedChar: allowed
    /// as character references in text and attribute values (in a CDATA section between two
    /// sections), but not in comments and processing instructions, which take no character references,
    /// nor in text with disable-output-escaping, which is written without references.
    /// </summary>
    [TestMethod]
    public void TestXml11RestrictedChar()
    {
        foreach (var cp in new int[] { 0x1, 0x1F, 0x7F, 0x80, 0x84, 0x86, 0x9F })
        {
            var s = "x" + (char)cp + "y";
            var @ref = "x&#" + cp + ";y";
            AssertBoth("<a>" + @ref + "</a>", SerializationParams.MethodXml, "1.1", Text, s);
            AssertBoth("<a x=\"" + @ref + "\"/>", SerializationParams.MethodXml, "1.1", Attribute, s);
            AssertBoth("error:SERE0006", SerializationParams.MethodXml, "1.1", Doe, s);
            AssertBoth("error:SERE0006", SerializationParams.MethodXhtml, "1.1", Doe, s);
            AssertBoth("<a><![CDATA[x]]>&#" + cp + ";<![CDATA[y]]></a>", SerializationParams.MethodXml, "1.1", Cdata, s);
            AssertBoth("error:SERE0006", SerializationParams.MethodXml, "1.1", Comment, s);
            AssertBoth("error:SERE0006", SerializationParams.MethodXml, "1.1", Pi, s);
            AssertBoth("error:SERE0006", SerializationParams.MethodXhtml, "1.1", Comment, s);
        }
    }

    /// <summary>
    /// What the XML version allows literally stays literal in comments, processing instructions and
    /// text with disable-output-escaping: with XML 1.0 the C1 controls, with both versions NEL, LINE
    /// SEPARATOR, tab, LF and CR and a supplementary character.
    /// </summary>
    [TestMethod]
    public void TestAllowedLiterally()
    {
        foreach (var construct in new string[] { Comment, Pi, Doe })
        {
            var start = Comment.Equals(construct) ? "<!--" : Pi.Equals(construct) ? "<?pi " : "";
            var end = Comment.Equals(construct) ? "-->" : Pi.Equals(construct) ? "?>" : "";
            var s10 = "x\u0080\u009F\u0085\u2028\t\n\r\uD83D\uDE00y";
            AssertBoth("<a>" + start + s10 + end + "</a>", SerializationParams.MethodXml, "1.0", construct, s10);
            var s11 = "x\u0085\u2028\t\n\r\uD83D\uDE00y";
            AssertBoth("<a>" + start + s11 + end + "</a>", SerializationParams.MethodXml, "1.1", construct, s11);
        }
    }

    /// <summary>The html method has no XML version: a control character in a comment is written as it is.</summary>
    [TestMethod]
    public void TestHtmlUnchecked()
    {
        var @params = new SerializationParams().SetMethod(SerializationParams.MethodHtml)
                                                                                                                                    .SetIncludeContentType(false);
        Assert.AreEqual("<a><!--x\u0001y--></a>", XdmSerializer.Serialize(XdmSequence.Of(CreateDocumentImpl(Comment, "x\u0001y")), @params));
    }
}
