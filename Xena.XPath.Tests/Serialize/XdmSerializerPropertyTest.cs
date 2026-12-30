// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Context;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// Property based tests for XdmSerializer and
/// XdmIncrementalSerializer on random documents with awkward
/// characters: markup characters, <c>]]&gt;</c>, carriage returns, tabs
/// and line ends in text and attributes, supplementary characters and
/// characters the output encoding cannot represent. The xml and xhtml methods
/// must give a document that parses to the same tree (Serialization 3.1
/// sections 5 and 6), the text method the string value (section 8), and the
/// incremental serializer the same characters as the plain one.
/// </summary>
[TestClass]
public sealed class XdmSerializerPropertyTest
{
    private const string NsP = "urn:p";
    private const string NsXhtml = "http://www.w3.org/1999/xhtml";

    /// <summary>Pieces of text and attribute values, each a complete code point sequence</summary>
    private static readonly string[] TextPieces = { "a",
        "x y",
        "<",
        ">",
        "&",
        "]]>",
        "]",
        "\"",
        "'",
        "\r",
        "\n",
        "\r\n",
        "\t",
        " ",
        "\u007f",
        "\u0085",
        "\u00a0",
        "\u00e9",
        "\u20ac",
        "\u2028",
        "\ud83d\ude00",
        "\ufffd" };

    /// <summary>Pieces of comments and PI data: no "--", no trailing "-" and no "?>" can arise</summary>
    private static readonly string[] CommentPieces = { "a", " ", "-x", "<", "&", ">", "\u00e9", "\ud83d\ude00" };

    private static readonly string[] ElementNames = { "a", "b", "br", "p", "script", "p:d" };
    private static readonly string[] AttributeNames = { "x", "y", "p:z", "href" };
    /// <summary>The xml method with version 1.1</summary>
    private const string Xml11 = "xml1.1";
    private static readonly string[] Encodings = { "UTF-8", "US-ASCII", "ISO-8859-1" };
    private const int MaxDepth = 4;

    private static void AppendEscaped(StringBuilder sb, string s)
    {
        foreach (var cp in Arith.GetCodePoints(s))
        {
            if ((cp >= 'a' && cp <= 'z') || cp == ' ')
                sb.AppendCodePoint(cp);
            else
                sb.Append("&#").Append(cp).Append(';');
        }
    }

    private static string DrawPieces(ChoiceSequence choices, string[] pieces, int max)
    {
        var sb = new StringBuilder();
        var count = (int)choices.Draw(max);
        for (var i = 0; i < count; ++i)
            sb.Append(pieces[(int)choices.Draw(pieces.Length - 1)]);
        return sb.ToString();
    }

    private static void AppendComment(ChoiceSequence choices, StringBuilder sb)
    {
        // Comments and PIs take no character references: the content is written as is
        if (choices.Draw(1) == 0)
            sb.Append("<!--").Append(DrawPieces(choices, CommentPieces, 4)).Append("-->");
        else
            sb.Append("<?pi ").Append(DrawPieces(choices, CommentPieces, 4)).Append("?>");
    }

    private static void AppendElement(ChoiceSequence choices, StringBuilder sb, int depth)
    {
        var name = ElementNames[(int)choices.Draw(ElementNames.Length - 1)];
        sb.Append('<').Append(name);
        if (depth == 0)
            sb.Append(" xmlns:p=\"" + NsP + "\"");
        switch ((int)choices.Draw(7))
        {
            case 0:
                sb.Append(" xmlns=\"" + NsXhtml + "\"");
                break;
            case 1:
                sb.Append(" xmlns=\"urn:d\"");
                break;
            case 2:
                // Undeclares a default namespace declared above, harmless otherwise
                sb.Append(" xmlns=\"\"");
                break;
            default:
                break;
        }
        var used = new HashSet<string>();
        var attrs = (int)choices.Draw(2);
        for (var i = 0; i < attrs; ++i)
        {
            var attr = AttributeNames[(int)choices.Draw(AttributeNames.Length - 1)];
            var value = DrawPieces(choices, TextPieces, 4);
            if (used.Add(attr))
            {
                sb.Append(' ').Append(attr).Append("=\"");
                AppendEscaped(sb, value);
                sb.Append('"');
            }
        }
        sb.Append('>');
        if (depth < MaxDepth)
        {
            var children = (int)choices.Draw(3);
            for (var i = 0; i < children; ++i)
                switch ((int)choices.Draw(4))
                {
                    case 0:
                    case 1:
                        AppendEscaped(sb, DrawPieces(choices, TextPieces, 5));
                        break;
                    case 2:
                        AppendComment(choices, sb);
                        break;
                    default:
                        AppendElement(choices, sb, depth + 1);
                        break;
                }
        }
        sb.Append("</").Append(name).Append('>');
    }

    /// <summary>Source texts of documents, with comments and PIs also around the document element</summary>
    private static readonly Generator<string> Documents = choices => {
        var sb = new StringBuilder();
        if (choices.Draw(3) == 0)
            AppendComment(choices, sb);
        AppendElement(choices, sb, 0);
        if (choices.Draw(3) == 0)
            AppendComment(choices, sb);
        return sb.ToString();
    };

    private static IXdmNode ParseImpl(string xml)
    {
        try
        {
            return XdmParser.Parse(xml);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new ArgumentException("Not well-formed: " + xml, ex);
        }
    }

    /// <summary>
    /// Compare two trees: kinds, names, attributes (in any order), in-scope
    /// namespaces, values of text, comment and PI nodes and the children in order.
    /// The depth is bounded by the generator.
    /// </summary>
    private static void AssertSameTree(string msg, IXdmNode expected, IXdmNode actual)
    {
        Assert.AreEqual(expected.Kind, actual.Kind, msg + ": kind");
        switch (expected.Kind)
        {
            case XdmNodeKind.Text:
            case XdmNodeKind.Comment:
                Assert.AreEqual(expected.Value, actual.Value, msg + ": value");
                return;
            case XdmNodeKind.ProcessingInstruction:
                Assert.AreEqual(expected.Name, actual.Name, msg + ": PI target");
                Assert.AreEqual(expected.Value, actual.Value, msg + ": PI data");
                return;
            case XdmNodeKind.Element:
            {
                var eName = expected.Name;
                var aName = actual.Name;
                Assert.AreEqual(eName!.ClarkName, aName!.ClarkName, msg + ": element name");
                CollectionAssert.AreEqual(expected.GetInScopeNamespaces(), actual.GetInScopeNamespaces(), msg + ": in-scope namespaces of " + eName);
                Assert.AreEqual(expected.AttributeCount, actual.AttributeCount, msg + ": attribute count of " + eName);
                foreach (var eAttr in expected.GetAllAttributes())
                {
                    var name = eAttr.Name;
                    var aAttr = actual.GetAttribute(name!.NamespaceUri, name.LocalName);
                    Assert.IsNotNull(aAttr, msg + ": attribute " + name.ClarkName + " of " + eName);
                    Assert.AreEqual(eAttr.Value, aAttr.Value, msg + ": attribute " + name.ClarkName + " of " + eName);
                }
                break;
            }
            default:
                break;
        }
        Assert.AreEqual(expected.ChildCount, actual.ChildCount, msg + ": child count");
        for (var i = 0; i < expected.ChildCount; ++i)
            AssertSameTree(msg, expected.GetChildAtIndex(i), actual.GetChildAtIndex(i));
    }

    /// <summary>The encoding of the name that throws on a character it cannot encode (Java's CharsetEncoder).</summary>
    private static Encoding EncoderOf(string encoding)
    {
        var charset = CodePagesEncodingProvider.Instance.GetEncoding(encoding) ?? Encoding.GetEncoding(encoding);
        return Encoding.GetEncoding(charset.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    private static bool CanEncode(Encoding encoder, string text)
    {
        try
        {
            encoder.GetByteCount(text);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    private static bool HasUnencodableMarkupText(IXdmNode node, Encoding encoder)
    {
        if (node.Kind == XdmNodeKind.Comment || node.Kind == XdmNodeKind.ProcessingInstruction)
            return !CanEncode(encoder, node.Value!);
        foreach (var child in node.GetAllChildren())
            if (HasUnencodableMarkupText(child, encoder))
                return true;
        return false;
    }

    private static SerializationParams Params(string method, string encoding, bool cdata)
    {
        // URI attributes (href) would otherwise be %-escaped by the xhtml and html methods
        var @params = new SerializationParams().SetMethod(method)
                                                                                                                                    .SetEncoding(encoding)
                                                                                                                                    .SetEscapeUriAttributes(false);
        if (cdata)
        {
            @params.AddCdataSectionElement(new XdmQName("a"));
            @params.AddCdataSectionElement(new XdmQName(NsXhtml, "p"));
        }
        return @params;
    }


    private static string? TrySerialize(IXdmNode doc, SerializationParams @params, StringBuilder errorCode)
    {
        try
        {
            return XdmSerializer.Serialize(XdmSequence.Of(doc), @params);
        }
        catch (XPathException ex)
        {
            errorCode.Append(ex.Code);
            return null;
        }
    }

    /// <summary>
    /// The xml method (XML 1.0 and 1.1) and the xhtml method, with and without CDATA sections and with
    /// encodings that cannot represent every character, produce a document that
    /// parses to the same tree. Documents with a comment or PI that the
    /// encoding cannot represent are left to
    /// .testUnencodableCommentOrPI().
    /// </summary>
    [TestMethod]
    public void TestMarkupRoundTrip()
    {
        new PropertyChecker().SetTries(1500)
                                                    .ForAll(Documents, Generators.Of(SerializationParams.MethodXml, SerializationParams.MethodXhtml, Xml11), Generators.Of(Encodings), Generators.Booleans(), (source, method, encoding, cdata) => {
                                                                          var doc = ParseImpl(source);
                                                                          var xml11 = Xml11.Equals(method);
                                                                          // A carriage return in a CDATA section, and CDATA with XML 1.1, are left to
                                                                          // testCdataSpecialCharacters (the JDK XML 1.1 parser also misreads "]]]>")
                                                                          var cdataFlag = cdata && !xml11 && doc.StringValue.IndexOf('\r') < 0;
                                                                          // U+2028 with XML 1.1 is left to testXml11LineSeparator; the JDK XML 1.1 parser
                                                                          // rejects a supplementary character in a comment or PI, which XML 1.1 allows
                                                                          if (xml11 && (source.Contains("&#8232;") || source.Contains("\ud83d")))
                                                                              return;
                                                                          var @params = Params(xml11 ? SerializationParams.MethodXml : method, encoding, cdataFlag);
                                                                          if (xml11)
                                                                          {
                                                                              // The declaration tells the parser to apply the XML 1.1 rules (NEL and LS are line ends)
                                                                              @params.SetVersion("1.1").SetOmitXmlDeclaration(false);
                                                                          }
                                                                          var errorCode = new StringBuilder();
                                                                          var serialized = TrySerialize(doc, @params, errorCode);
                                                                          var msg = method + " " + encoding + " cdata=" + cdataFlag + " " + source;
                                                                          var unencodable = HasUnencodableMarkupText(doc, EncoderOf(encoding));
                                                                          if (unencodable)
                                                                              return;
                                                                          Assert.AreEqual("", errorCode.ToString(), msg + ": error");
                                                                          // Every character of the output must be encodable
                                                                          Assert.IsTrue(CanEncode(EncoderOf(encoding), serialized!), msg + ": unencodable output " + serialized);
                                                                          IXdmNode reparsed;
                                                                          try
                                                                          {
                                                                              reparsed = XdmParser.Parse(serialized!);
                                                                          }
                                                                          catch (System.Xml.XmlException ex)
                                                                          {
                                                                              Assert.Fail(msg + ": output is not well-formed: " + serialized + " - " + ex.Message);
                                                                              return;
                                                                          }
                                                                          AssertSameTree(msg + " -> " + serialized, doc, reparsed);
                                                                      });
    }

    /// <summary>
    /// A comment or processing instruction with a character the output encoding
    /// cannot represent is SERE0008 with the xml and xhtml methods, as there is
    /// no character reference in that context (Serialization 3.1 section 5.1.3
    /// and the definition of SERE0008).
    /// </summary>
    [TestMethod]
    public void TestUnencodableCommentOrPI()
    {
        new PropertyChecker().SetTries(300)
                                                    .ForAll(Documents, Generators.Of(SerializationParams.MethodXml, SerializationParams.MethodXhtml), Generators.Of("US-ASCII", "ISO-8859-1"), (source, method, encoding) => {
                                                                          var doc = ParseImpl(source);
                                                                          PropertyAssume.That(HasUnencodableMarkupText(doc, EncoderOf(encoding)));
                                                                          var errorCode = new StringBuilder();
                                                                          var serialized = TrySerialize(doc, Params(method, encoding, false), errorCode);
                                                                          Assert.AreEqual("SERE0008", errorCode.ToString(), method + " " + encoding + " " + source + " -> " + serialized);
                                                                      });
    }

    /// <summary>
    /// A carriage return in the text of a CDATA section element survives the
    /// round trip: written raw inside a CDATA section, the parser would turn it
    /// into a line feed (XML 1.0 section 2.11), so it has to be written as a
    /// character reference between two sections (the round-trip requirement of
    /// Serialization 3.1 section 5). With XML 1.1 the same holds for NEL, and a
    /// restricted character (U+007F to U+009F except NEL) may not appear raw at
    /// all (XML 1.1 section 2.2).
    /// </summary>
    [TestMethod]
    public void TestCdataSpecialCharacters()
    {
        new PropertyChecker().SetTries(200)
                                                    .ForAll(Generators.Lists(Generators.Of("a", "\r", "\r\n", "]]>", "\n", "\u007f", "\u0085"), 1, 6), Generators.Of(SerializationParams.MethodXml, SerializationParams.MethodXhtml, Xml11), (pieces, method) => {
                                                                          var xml11 = Xml11.Equals(method);
                                                                          // The JDK XML 1.1 parser misreads a "]" directly before the end of a CDATA section
                                                                          if (xml11 && pieces.Contains("]]>"))
                                                                              return;
                                                                          var sb = new StringBuilder("<a>");
                                                                          AppendEscaped(sb, string.Join("", pieces));
                                                                          sb.Append("</a>");
                                                                          var doc = ParseImpl(sb.ToString());
                                                                          var @params = Params(xml11 ? SerializationParams.MethodXml : method, "UTF-8", true);
                                                                          if (xml11)
                                                                              @params.SetVersion("1.1").SetOmitXmlDeclaration(false);
                                                                          var serialized = XdmSerializer.Serialize(XdmSequence.Of(doc), @params);
                                                                          IXdmNode reparsed;
                                                                          try
                                                                          {
                                                                              reparsed = XdmParser.Parse(serialized);
                                                                          }
                                                                          catch (System.Xml.XmlException ex)
                                                                          {
                                                                              Assert.Fail(method + " " + sb + ": output is not well-formed: " + serialized + " - " + ex.Message);
                                                                              return;
                                                                          }
                                                                          AssertSameTree(method + " " + sb + " -> " + serialized, doc, reparsed);
                                                                      });
    }

    /// <summary>
    /// With version 1.1 a LINE SEPARATOR (U+2028) in text or an attribute value
    /// survives the round trip: an XML 1.1 parser turns a raw one into a line
    /// feed (XML 1.1 section 2.11), so it has to be written as a character
    /// reference (the round-trip requirement of Serialization 3.1 section 5).
    /// </summary>
    [TestMethod]
    public void TestXml11LineSeparator()
    {
        new PropertyChecker().SetTries(200)
                                                    .ForAll(Generators.Lists(Generators.Of("a", "\u2028", "\u0085", "\n"), 1, 6), Generators.Booleans(), (pieces, inAttribute) => {
                                                                          var sb = new StringBuilder("<a");
                                                                          var value = string.Join("", pieces);
                                                                          if (inAttribute)
                                                                          {
                                                                              sb.Append(" x=\"");
                                                                              AppendEscaped(sb, value);
                                                                              sb.Append("\">");
                                                                          }
                                                                          else
                                                                          {
                                                                              sb.Append('>');
                                                                              AppendEscaped(sb, value);
                                                                          }
                                                                          sb.Append("</a>");
                                                                          var doc = ParseImpl(sb.ToString());
                                                                          var @params = Params(SerializationParams.MethodXml, "UTF-8", false).SetVersion("1.1")
                                                                                                                                                                                                                                                                  .SetOmitXmlDeclaration(false);
                                                                          var serialized = XdmSerializer.Serialize(XdmSequence.Of(doc), @params);
                                                                          AssertSameTree(sb + " -> " + serialized, doc, ParseImpl(serialized));
                                                                      });
    }

    /// <summary>
    /// The text method writes the string value of the document without escaping
    /// (Serialization 3.1 section 8); a character the encoding cannot represent
    /// is SERE0008.
    /// </summary>
    [TestMethod]
    public void TestTextMethod()
    {
        new PropertyChecker().SetTries(1500).ForAll(Documents, Generators.Of(Encodings), (source, encoding) => {
            var doc = ParseImpl(source);
            var expected = doc.StringValue;
            var errorCode = new StringBuilder();
            var serialized = TrySerialize(doc, Params(SerializationParams.MethodText, encoding, false), errorCode);
            var encodable = CanEncode(EncoderOf(encoding), expected);
            var msg = encoding + " " + source;
            if (encodable)
                Assert.AreEqual(expected, serialized, msg);
            else
                Assert.AreEqual("SERE0008", errorCode.ToString(), msg);
        });
    }

    /// <summary>
    /// Write the node to the incremental serializer, opening an element with
    /// startElement and writing its children one by one, or writing it as a
    /// whole, as the random source decides.
    /// </summary>
    private static void WriteIncrementally(XdmIncrementalSerializer ser, IXdmNode node, Random random)
    {
        // An element without children is always written as a whole, see testIncrementalEmptyElement
        if (node.Kind == XdmNodeKind.Element && node.ChildCount > 0 && (random.Next(2) == 1))
        {
            ser.StartElement(node);
            foreach (var child in node.GetAllChildren())
                WriteIncrementally(ser, child, random);
            ser.EndElement();
        }
        else
            ser.WriteNode(node);
    }

    /// <summary>
    /// XdmIncrementalSerializer writes the same characters as
    /// XdmSerializer for every method and parameter set it supports,
    /// however the tree is split into start tags, end tags and complete nodes,
    /// and fails with the same error code where the plain one fails.
    /// </summary>
    [TestMethod]
    public void TestIncrementalMatchesPlain()
    {
        new PropertyChecker().SetTries(1500)
                                                    .ForAll(Documents, Generators.Of(SerializationParams.MethodXml, SerializationParams.MethodXhtml, SerializationParams.MethodHtml, SerializationParams.MethodText), Generators.Of(Encodings), Generators.Ints(), (source, method, encoding, seed) => {
                                                                          var doc = ParseImpl(source);
                                                                          var random = new Random(seed);
                                                                          var @params = Params(method, encoding, (random.Next(2) == 1));
                                                                          @params.SetIncludeContentType(false);
                                                                          if ((random.Next(2) == 1))
                                                                              @params.SetOmitXmlDeclaration(false);
                                                                          // The text method supports neither a character map nor normalisation incrementally
                                                                          if (!SerializationParams.MethodText.Equals(method))
                                                                          {
                                                                              if ((random.Next(2) == 1))
                                                                                  @params.AddCharacterMapping('a', "[x]").AddCharacterMapping(0xe9, "e&");
                                                                              if ((random.Next(2) == 1))
                                                                                  @params.SetNormalizationForm((random.Next(2) == 1) ? "NFC" : "NFD");
                                                                          }
                                                                          Assert.IsTrue(XdmIncrementalSerializer.IsSupported(@params));
                                                                          var msg = method + " " + encoding + " seed=" + seed + " " + source;
                                                                          var errorCode = new StringBuilder();
                                                                          var plain = TrySerialize(doc, @params, errorCode);
                                                                          var sw = new StringWriter();
                                                                          string? incrementalError = null;
                                                                          try
                                                                          {
                                                                              var ser = new XdmIncrementalSerializer(@params, sw);
                                                                              foreach (var child in doc.GetAllChildren())
                                                                                  WriteIncrementally(ser, child, random);
                                                                              ser.Finish();
                                                                          }
                                                                          catch (XPathException ex)
                                                                          {
                                                                              incrementalError = ex.Code;
                                                                          }
                                                                          if (plain == null)
                                                                              Assert.AreEqual(errorCode.ToString(), incrementalError, msg);
                                                                          else
                                                                          {
                                                                              Assert.AreEqual(null, incrementalError, msg + ": error " + incrementalError);
                                                                              Assert.AreEqual(plain, sw.ToString(), msg);
                                                                          }
                                                                      });
    }

    /// <summary>
    /// An element opened with startElement and closed with endElement without
    /// any content in between is written as the plain serializer writes the same
    /// empty element (the class contract: the same characters as
    /// XdmSerializer).
    /// </summary>
    [TestMethod]
    public void TestIncrementalEmptyElement()
    {
        new PropertyChecker().SetTries(200)
                                                    .ForAll(Generators.Of("<a/>", "<a xmlns=\"urn:d\" x=\"1\"/>", "<p:a xmlns:p=\"urn:p\"/>"), Generators.Of(SerializationParams.MethodXml, SerializationParams.MethodXhtml, SerializationParams.MethodHtml), (source, method) => {
                                                                          var doc = ParseImpl(source);
                                                                          var @params = Params(method, "UTF-8", false).SetIncludeContentType(false);
                                                                          var sw = new StringWriter();
                                                                          var ser = new XdmIncrementalSerializer(@params, sw);
                                                                          ser.StartElement(doc.GetChildAtIndex(0));
                                                                          ser.EndElement();
                                                                          ser.Finish();
                                                                          Assert.AreEqual(XdmSerializer.Serialize(XdmSequence.Of(doc), @params), sw.ToString(), method + " " + source);
                                                                      });
    }
    /// <summary>Element names of the built trees: namespace URI, prefix, local name</summary>
    private static readonly string[][] BuiltElementNames = [ [ "", "", "a" ],
                                                                                                                        [ "urn:a", "p", "b" ],
                                                                                                                        [ "urn:a", "", "c" ],
                                                                                                                        [ "urn:b", "p", "d" ],
                                                                                                                        [ "urn:b", "q", "e" ] ];
    /// <summary>Namespace declarations of the built trees: prefix, URI (empty: undeclaration)</summary>
    private static readonly string[][] BuiltDeclarations = [ [ "p", "urn:a" ],
                                                                                                                      [ "p", "urn:b" ],
                                                                                                                      [ "", "urn:a" ],
                                                                                                                      [ "", "" ],
                                                                                                                      [ "q", "" ],
                                                                                                                      [ "q", "urn:b" ] ];
    /// <summary>Attribute names of the built trees: namespace URI, prefix, local name</summary>
    private static readonly string[][] BuiltAttributeNames = [ [ "", "", "x" ],
                                                                                                                            [ "urn:a", "p", "y" ],
                                                                                                                            [ "urn:a", "", "z" ],
                                                                                                                            [ "urn:c", "r", "w" ],
                                                                                                                            [ "http://www.w3.org/XML/1998/namespace", "xml", "lang" ] ];
    /// <summary>A name never used in the generated trees: in suppress-indentation it forces the general path</summary>
    private static readonly XdmQName UnusedName = new XdmQName("urn:never", "never");

    private static IXdmNode BuildElement(ChoiceSequence choices, int depth)
    {
        var name = BuiltElementNames[(int)choices.Draw(BuiltElementNames.Length - 1)];
        var element = IXdmNode.CreateElement(new XdmQName(name[0], name[2], name[1]));
        var decls = (int)choices.Draw(2);
        for (var i = 0; i < decls; ++i)
        {
            var decl = BuiltDeclarations[(int)choices.Draw(BuiltDeclarations.Length - 1)];
            element.DeclareNamespace(decl[0], decl[1]);
        }
        var attrs = (int)choices.Draw(3);
        for (var i = 0; i < attrs; ++i)
        {
            var attrName = BuiltAttributeNames[(int)choices.Draw(BuiltAttributeNames.Length - 1)];
            var value = DrawPieces(choices, TextPieces, 3);
            if (element.GetAttribute(attrName[0], attrName[2]) == null)
                element.AddAttribute(IXdmNode.CreateAttribute(new XdmQName(attrName[0], attrName[2], attrName[1]), value));
        }
        if (depth < MaxDepth)
        {
            var children = (int)choices.Draw(3);
            for (var i = 0; i < children; ++i)
                switch ((int)choices.Draw(6))
                {
                    case 0:
                    case 1:
                        element.AppendChild(IXdmNode.CreateText(DrawPieces(choices, TextPieces, 4)));
                        break;
                    case 2:
                        element.AppendChild(IXdmNode.CreateComment(DrawPieces(choices, CommentPieces, 3)));
                        break;
                    case 3:
                        // Rarely a control character, which XML 1.0 cannot carry (SERE0006)
                        element.AppendChild(IXdmNode.CreateText(choices.Draw(7) == 0 ? "x" + (char)1 : "&<"));
                        break;
                    default:
                        element.AppendChild(BuildElement(choices, depth + 1));
                        break;
                }
        }
        return element;
    }

    /// <summary>
    /// Trees built without a parser: element and attribute names whose prefixes are declared, not
    /// declared, declared for another URI or missing, default namespace undeclarations and prefix
    /// undeclarations, as a stylesheet can construct them. Either a document node or a parentless
    /// element.
    /// </summary>
    private static readonly Generator<IXdmNode> BuiltTrees = choices => {
        var element = BuildElement(choices, 0);
        if (choices.Draw(1) == 0)
            return element;
        var doc = IXdmNode.CreateDocument();
        doc.AppendChild(element);
        return doc;
    };


    private static SerializationParams PlainParams(Random random)
    {
        var ret = new SerializationParams().SetMethod(SerializationParams.MethodXml)
                                                                                                                            .SetEncoding(Encodings[random.Next(Encodings.Length)]);
        if ((random.Next(2) == 1))
        {
            ret.SetVersion("1.1");
            ret.SetUndeclarePrefixes((random.Next(2) == 1));
        }
        ret.SetOmitXmlDeclaration((random.Next(2) == 1));
        ret.SetByteOrderMark(random.Next(4) == 0);
        if (random.Next(4) == 0)
            ret.SetEscapeUriAttributes(false);
        return ret;
    }


    private static string SerializeOrError(IXdmNode node, SerializationParams @params)
    {
        try
        {
            return XdmSerializer.Serialize(XdmSequence.Of(node), @params);
        }
        catch (XPathException ex)
        {
            return "error:" + ex.Code;
        }
    }


    private static string SerializeIncrementallyOrError(IXdmNode node, SerializationParams @params, int seed)
    {
        var sw = new StringWriter();
        try
        {
            var ser = new XdmIncrementalSerializer(@params, sw);
            var random = new Random(seed);
            if (node.Kind == XdmNodeKind.Document)
                foreach (var child in node.GetAllChildren())
                    WriteIncrementally(ser, child, random);
            else
                WriteIncrementally(ser, node, random);
            ser.Finish();
            return sw.ToString();
        }
        catch (XPathException ex)
        {
            return "error:" + ex.Code;
        }
    }

    /// <summary>
    /// Check that the plain path gives the same characters (or the same error) as the general path,
    /// which an unused suppress-indentation name forces (without indentation it changes nothing), in
    /// the plain and in the incremental serializer.
    /// </summary>
    private static int AssertPlainMatchesGeneral(IXdmNode node, int seed)
    {
        var random = new Random(seed);
        var plain = PlainParams(random);
        var general = new SerializationParams(plain).AddSuppressIndentation(UnusedName);
        var msg = "seed=" + seed + " encoding=" + plain.Encoding + " version=" + plain.Version;

        // The plain path is decided once per writer
        var sb = new StringBuilder();
        var plainWriter = new MarkupWriter(plain, new OutputCharset(plain), sb, SerializationParams.MethodXml);
        Assert.IsTrue(plainWriter.IsPlain, msg);
        Assert.IsFalse(new MarkupWriter(general, new OutputCharset(general), new StringBuilder(), SerializationParams.MethodXml).IsPlain, msg);

        var expected = SerializeOrError(node, general);
        Assert.AreEqual(expected, SerializeOrError(node, plain), msg);
        Assert.AreEqual(SerializeIncrementallyOrError(node, general, seed), SerializeIncrementallyOrError(node, plain, seed), msg + " (incremental)");
        try
        {
            plainWriter.Write(XdmSerializer.Normalize(XdmSequence.Of(node), null));
        }
        catch (XPathException)
        {
            // Compared above
        }
        return plainWriter.PlainStartTagCount;
    }

    /// <summary>
    /// The plain path of the xml method writes the same characters as the general path for parsed
    /// documents, for encodings that cannot represent every character, XML 1.0 and 1.1, with and
    /// without XML declaration, byte order mark and undeclare-prefixes, in the plain and in the
    /// incremental serializer.
    /// </summary>
    [TestMethod]
    public void TestPlainPathMatchesGeneralOnParsedDocuments()
    {
        long plainTags = 0;
        new PropertyChecker().SetTries(1500).ForAll(Documents, Generators.Ints(), (source, seed) => {
            plainTags += AssertPlainMatchesGeneral(ParseImpl(source), seed);
        });
        // The plain path must really have written start tags
        Assert.IsTrue(plainTags > 0);
    }

    /// <summary>
    /// The plain path of the xml method writes the same characters, or raises the same error, as the
    /// general path for built trees whose names need declarations or prefixes of the serializer's
    /// choice, which the plain path leaves to the general path.
    /// </summary>
    [TestMethod]
    public void TestPlainPathMatchesGeneralOnBuiltTrees()
    {
        long plainTags = 0;
        new PropertyChecker().SetTries(3000).ForAll(BuiltTrees, Generators.Ints(), (node, seed) => {
            plainTags += AssertPlainMatchesGeneral(node, seed);
        });
        Assert.IsTrue(plainTags > 0);
    }
}
