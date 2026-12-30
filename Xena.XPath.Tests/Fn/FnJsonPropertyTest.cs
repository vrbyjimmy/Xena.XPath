// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for the JSON functions of FnJson (F&amp;O 3.1
/// sections 17.5 and 17.6) and the json output method of the serializer
/// (Serialization 3.1 section 10). Random JSON texts are built together with an
/// XPath expression for the value <c>fn:parse-json</c> must return
/// (strings with escapes, invalid XML characters replaced by U+FFFD, numbers
/// as <c>xs:double</c>); the JSON round trips through
/// <c>fn:serialize</c> and through <c>fn:json-to-xml</c> /
/// <c>fn:xml-to-json</c> must keep the value; and arbitrary text fails
/// only with the documented error codes.
/// </summary>
[TestClass]
public sealed class FnJsonPropertyTest
{
    private static readonly XdmQName VarV = new XdmQName("v");
    private static readonly XdmQName VarW = new XdmQName("w");
    private const int MaxDepth = 4;

    /// <summary>
    /// A piece of a JSON string: how it is written in the JSON text and the
    /// characters <c>fn:parse-json</c> must make of it.
    /// </summary>
    private sealed record StringPiece(string Json, string Value)
    {}

    private static readonly StringPiece[] StringPieces = { new StringPiece("a", "a"),
        new StringPiece(" ", " "),
        new StringPiece("\\\"", "\""),
        new StringPiece("\\\\", "\\"),
        new StringPiece("\\/", "/"),
        new StringPiece("/", "/"),
        new StringPiece("\\b", "\ufffd"),
        new StringPiece("\\f", "\ufffd"),
        new StringPiece("\\n", "\n"),
        new StringPiece("\\r", "\r"),
        new StringPiece("\\t", "\t"),
        new StringPiece("\\u0000", "\ufffd"),
        new StringPiece("\\u001F", "\ufffd"),
        new StringPiece("\\u0041", "A"),
        new StringPiece("\\u00e9", "\u00e9"),
        new StringPiece("\u00e9", "\u00e9"),
        new StringPiece("\u007f", "\u007f"),
        new StringPiece("\\uFFFF", "\ufffd"),
        new StringPiece("\\uFFFE", "\ufffd"),
        new StringPiece("\\uD83D\\uDE00", "\ud83d\ude00"),
        new StringPiece("\\ud83d\\ude00", "\ud83d\ude00"),
        new StringPiece("\ud83d\ude00", "\ud83d\ude00"),
        new StringPiece("\\uD800", "\ufffd"),
        new StringPiece("a\\uDFFF", "a\ufffd"),
        new StringPiece("\u2028", "\u2028"),
        new StringPiece("<&>", "<&>") };

    /// <summary>Number texts in the JSON grammar (RFC 7159 section 6)</summary>
    private static readonly string[] NumberTexts = { "0",
        "-0",
        "1",
        "-17",
        "1.5",
        "-0.25",
        "1e2",
        "1E+2",
        "2.5e-3",
        "123456789012345678901234567890",
        "1e400",
        "-1e400",
        "4.9e-324",
        "1e-400",
        "0.1",
        "9007199254740993" };

    private static readonly string[] Whitespace = { "", "", " ", "\n", "\t", "\r\n " };

    /// <summary>A JSON text and an XPath expression for the value parse-json gives for it</summary>
    private sealed record JsonCase(string Json, string Expected)
    {
        internal bool HasInfiniteNumber => Json.Contains("e400");
    }

    private static void AppendWhitespace(ChoiceSequence choices, StringBuilder sb)
    {
        sb.Append(Whitespace[(int)choices.Draw(Whitespace.Length - 1)]);
    }


    private static string StringExpr(string s)
    {
        if (s.Length == 0)
            return "''";
        var sb = new StringBuilder("codepoints-to-string((");
        var cPs = Arith.GetCodePoints(s);
        for (var i = 0; i < cPs.Length; ++i)
        {
            if (i > 0)
                sb.Append(',');
            sb.Append(cPs[i]);
        }
        return sb.Append("))").ToString();
    }

    private static string DoubleExpr(string jsonNumber)
    {
        var d = double.Parse(jsonNumber, CultureInfo.InvariantCulture);
        if (double.IsInfinity(d))
            return d > 0 ? "xs:double('INF')" : "xs:double('-INF')";
        return "xs:double('" + JavaNumberText.DoubleToString(d) + "')";
    }

    /// <summary>Draw a string: its JSON text and its value are appended to the two builders.</summary>
    private static void DrawString(ChoiceSequence choices, StringBuilder json, StringBuilder value)
    {
        json.Append('"');
        var count = (int)choices.Draw(5);
        for (var i = 0; i < count; ++i)
        {
            var piece = StringPieces[(int)choices.Draw(StringPieces.Length - 1)];
            json.Append(piece.Json);
            value.Append(piece.Value);
        }
        json.Append('"');
    }

    /// <summary>Append a random JSON value to the JSON text and its expected value to the expression.</summary>
    private static void AppendValue(ChoiceSequence choices, StringBuilder json, StringBuilder expr, int depth)
    {
        var kind = (int)choices.Draw(depth >= MaxDepth ? 3 : 5);
        switch (kind)
        {
            case 0:
                switch ((int)choices.Draw(2))
                {
                    case 0:
                        json.Append("null");
                        expr.Append("()");
                        break;
                    case 1:
                        json.Append("true");
                        expr.Append("true()");
                        break;
                    default:
                        json.Append("false");
                        expr.Append("false()");
                        break;
                }
                break;
            case 1:
            {
                var number = NumberTexts[(int)choices.Draw(NumberTexts.Length - 1)];
                if (choices.Draw(2) == 0)
                {
                    // A double from random bits, written as Java does (a valid JSON number)
                    var d = BitConverter.Int64BitsToDouble(choices.Draw(long.MaxValue - 1));
                    if (!double.IsNaN(d) && !double.IsInfinity(d))
                        number = (choices.Draw(1) == 0 ? "-" : "") + JavaNumberText.DoubleToString(d);
                }
                json.Append(number);
                expr.Append(DoubleExpr(number));
                break;
            }
            case 2:
            {
                var value = new StringBuilder();
                DrawString(choices, json, value);
                expr.Append(StringExpr(value.ToString()));
                break;
            }
            case 3:
            {
                json.Append('[');
                expr.Append('[');
                var count = (int)choices.Draw(3);
                for (var i = 0; i < count; ++i)
                {
                    if (i > 0)
                    {
                        json.Append(',');
                        expr.Append(", ");
                    }
                    AppendWhitespace(choices, json);
                    AppendValue(choices, json, expr, depth + 1);
                    AppendWhitespace(choices, json);
                }
                json.Append(']');
                expr.Append(']');
                break;
            }
            default:
            {
                json.Append('{');
                expr.Append("map{");
                var count = (int)choices.Draw(3);
                // Keys must stay distinct after U+FFFD replacement
                var keys = new HashSet<string>();
                var first = true;
                for (var i = 0; i < count; ++i)
                {
                    var keyJson = new StringBuilder();
                    var keyValue = new StringBuilder();
                    DrawString(choices, keyJson, keyValue);
                    if (!keys.Add(keyValue.ToString()))
                        continue;
                    if (!first)
                    {
                        json.Append(',');
                        expr.Append(", ");
                    }
                    first = false;
                    AppendWhitespace(choices, json);
                    json.Append(keyJson);
                    AppendWhitespace(choices, json);
                    json.Append(':');
                    AppendWhitespace(choices, json);
                    expr.Append(StringExpr(keyValue.ToString())).Append(": ");
                    AppendValue(choices, json, expr, depth + 1);
                    AppendWhitespace(choices, json);
                }
                json.Append('}');
                expr.Append('}');
                break;
            }
        }
    }

    private static readonly Generator<JsonCase> JsonCases = choices => {
        var json = new StringBuilder();
        var expr = new StringBuilder();
        AppendWhitespace(choices, json);
        AppendValue(choices, json, expr, 0);
        AppendWhitespace(choices, json);
        return new JsonCase(json.ToString(), expr.ToString());
    };

    private Dictionary<string, CompiledXPath> cache = new();
    private readonly StaticContext staticCtx = new StaticContext();

    public FnJsonPropertyTest()
    {
        this.staticCtx.DeclareVariable(VarV);
        this.staticCtx.DeclareVariable(VarW);
    }

    private XdmSequence Eval(string expr, XdmSequence v, XdmSequence w)
    {
        var xPath = this.cache.ComputeIfAbsent(expr, x => XPathCompiler.Compile(x, this.staticCtx));
        return xPath.Evaluate(xPath.CreateDynamicContext().WithVariable(VarV, v).WithVariable(VarW, w));
    }

    private bool EvalBoolean(string expr, XdmSequence v, XdmSequence w)
    {
        var result = Eval(expr, v, w);
        Assert.AreEqual(1, result.Count, expr);
        return ((XdmAtomic)result[0]).BooleanValue;
    }


    private XdmSequence EvalExpected(string expr)
    {
        var xPath = XPathCompiler.Compile(expr, this.staticCtx);
        return xPath.Evaluate(xPath.CreateDynamicContext());
    }

    /// <summary>
    /// <c>fn:parse-json</c> gives the value the JSON text describes: JSON
    /// escapes are resolved, characters that are no XML characters (including
    /// unpaired surrogates) become U+FFFD, numbers are <c>xs:double</c>
    /// (out of range as infinity) and <c>null</c> the empty sequence
    /// (F&amp;O 3.1 section 17.5.1).
    /// </summary>
    [TestMethod]
    public void TestParseJson()
    {
        new PropertyChecker().SetTries(1500).ForAll(JsonCases, @case => {
            var expected = EvalExpected(@case.Expected);
            var json = XdmSequence.Of(XdmAtomic.String(@case.Json));
            Assert.IsTrue(EvalBoolean("deep-equal($v, parse-json($w))", expected, json), @case.Json + " vs. " + @case.Expected);
        });
    }

    /// <summary>
    /// Serializing the value of <c>fn:parse-json</c> with the json method
    /// gives a JSON text that parses to the same value (Serialization 3.1
    /// section 10).
    /// </summary>
    [TestMethod]
    public void TestSerializeRoundTrip()
    {
        new PropertyChecker().SetTries(1500).ForAll(JsonCases, Generators.Booleans(), (@case, indent) => {
            if (@case.HasInfiniteNumber)
                return;
            var json = XdmSequence.Of(XdmAtomic.String(@case.Json));
            var parsed = Eval("parse-json($v)", json, XdmSequence.Empty);
            // The json method writes the empty sequence as null
            var serialized = Eval("serialize($v, map{'method':'json', 'indent':$w})", parsed, XdmSequence.Of(XdmAtomic.Bool(indent)));
            var serializedText = ((XdmAtomic)serialized[0]).StringValue;
            Assert.IsTrue(EvalBoolean("deep-equal($v, parse-json($w))", parsed, XdmSequence.Of(XdmAtomic.String(serializedText))), @case.Json + " -> " + serializedText);
        });
    }

    /// <summary>
    /// <c>fn:xml-to-json</c> of <c>fn:json-to-xml</c> gives a JSON
    /// text with the same value as the original (F&amp;O 3.1 sections 17.5.3
    /// and 17.5.4), and <c>fn:json-to-xml</c> represents the top level
    /// value by the element the JSON kind asks for.
    /// </summary>
    [TestMethod]
    public void TestJsonToXmlRoundTrip()
    {
        new PropertyChecker().SetTries(1500).ForAll(JsonCases, @case => {
            // xml-to-json refuses a number element whose value is infinite as xs:double (FOJS0006)
            if (@case.HasInfiniteNumber)
                return;
            var json = XdmSequence.Of(XdmAtomic.String(@case.Json));
            var parsed = Eval("parse-json($v)", json, XdmSequence.Empty);
            var back = Eval("xml-to-json(json-to-xml($v))", json, XdmSequence.Empty);
            var backText = ((XdmAtomic)back[0]).StringValue;
            Assert.IsTrue(EvalBoolean("deep-equal($v, parse-json($w))", parsed, XdmSequence.Of(XdmAtomic.String(backText))), @case.Json + " -> " + backText);
            // The escaped form keeps every character, also those that are no XML characters
            var escaped = Eval("xml-to-json(json-to-xml($v, map{'escape':true()}))", json, XdmSequence.Empty);
            var escapedText = ((XdmAtomic)escaped[0]).StringValue;
            Assert.IsTrue(EvalBoolean("deep-equal($v, parse-json($w))", parsed, XdmSequence.Of(XdmAtomic.String(escapedText))), @case.Json + " -> " + escapedText);
        });
    }

    /// <summary>
    /// A string of XML characters (controls, C1 controls, line separators,
    /// quotes, solidus, supplementary characters) serialized with the json
    /// method, as a value and as a map key, parses back to the same string:
    /// the serializer escapes what JSON requires (Serialization 3.1 section
    /// 10.1, RFC 7159 section 7).
    /// </summary>
    [TestMethod]
    public void TestSerializeStrings()
    {
        var strings = Generators.Lists(Generators.Of("a", "\t", "\n", "\r", "\"", "\\", "/", "</", "\u007f", "\u0085", "\u009f", "\u2028", "\u2029", "\u00e9", "\ufffd", "\ud83d\ude00"), 0, 8)
                                                                                                      .Map(x => string.Join("", x));
        new PropertyChecker().SetTries(1500).ForAll(strings, Generators.Booleans(), (value, indent) => {
            var v = XdmSequence.Of(XdmAtomic.String(value));
            var indentValue = XdmSequence.Of(XdmAtomic.Bool(indent));
            var serialized = ((XdmAtomic)Eval("serialize(map{$v: [$v]}, map{'method':'json', 'indent':$w})", v, indentValue)[0])
                                                                                                                                                                                                                                                                            .StringValue;
            var back = Eval("let $m := parse-json($v) return (map:keys($m), $m?*?*)", XdmSequence.Of(XdmAtomic.String(serialized)), XdmSequence.Empty);
            Assert.AreEqual(2, back.Count, serialized);
            Assert.AreEqual(value, ((XdmAtomic)back[0]).StringValue, serialized);
            Assert.AreEqual(value, ((XdmAtomic)back[1]).StringValue, serialized);
        });
    }

    private static readonly string[] Tokens = { "{",
        "}",
        "[",
        "]",
        ",",
        ":",
        "\"a\"",
        "\"",
        "\\",
        "\\u",
        "\\uD800",
        "1",
        "-",
        "+",
        ".",
        "e",
        "E",
        "0",
        "true",
        "nul",
        "null",
        " ",
        "\n",
        "\u0001",
        "\u00e9",
        "\ud83d\ude00",
        "\ud800",
        "//",
        "/*" };

    /// <summary>Random token soup and mutated valid JSON texts</summary>
    private static readonly Generator<string> ArbitraryTexts = Generators.OneOf(Generators.Lists(Generators.Of(Tokens), 0, 20)
                                                                                                                                                                                  .Map(x => string.Join("", x)), JsonCases.FlatMap<JsonCase, string>(@case => choices => {
                                                                                                                                                                  var sb = new StringBuilder(@case.Json);
                                                                                                                                                                  var edits = 1 + (int)choices.Draw(2);
                                                                                                                                                                  for (var i = 0; i < edits && sb.Length > 0; ++i)
                                                                                                                                                                  {
                                                                                                                                                                      var pos = (int)choices.Draw(sb.Length - 1);
                                                                                                                                                                      if (choices.Draw(1) == 0)
                                                                                                                                                                          sb.Remove(pos, 1);
                                                                                                                                                                      else
                                                                                                                                                                          sb.Insert(pos, Tokens[(int)choices.Draw(Tokens.Length -
                                                                                                                                                                          1)]);
                                                                                                                                                                  }
                                                                                                                                                                  return sb.ToString();
                                                                                                                                                              }), Generators.UnicodeStrings(0, 20));


    private string? TryEval(string expr, string text)
    {
        try
        {
            Eval(expr, XdmSequence.Of(XdmAtomic.String(text)), XdmSequence.Empty);
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Code;
        }
    }

    /// <summary>
    /// On arbitrary input, <c>fn:parse-json</c> and
    /// <c>fn:json-to-xml</c> either succeed or raise FOJS0001 (FOJS0003
    /// for a duplicate key with json-to-xml, which rejects them by default), never
    /// another error or exception; both functions agree on what is valid JSON.
    /// </summary>
    [TestMethod]
    public void TestArbitraryInput()
    {
        new PropertyChecker().SetTries(3000).ForAll(ArbitraryTexts, text => {
            var parseError = TryEval("parse-json($v)", text);
            var xmlError = TryEval("json-to-xml($v)", text);
            var msg = "'" + text + "': " + parseError + " / " + xmlError;
            if (parseError != null && !"FOJS0001".Equals(parseError))
                Assert.Fail(msg);
            if (xmlError != null && !"FOJS0001".Equals(xmlError) && !"FOJS0003".Equals(xmlError))
                Assert.Fail(msg);
            // json-to-xml additionally rejects duplicate keys; otherwise both agree
            if (!"FOJS0003".Equals(xmlError))
                Assert.AreEqual(parseError, xmlError, msg);
        });
    }

    /// <summary>
    /// Deeply nested arrays and objects either parse or raise an error, never a
    /// stack overflow or another Java exception.
    /// </summary>
    [TestMethod]
    public void TestDeepNesting()
    {
        new PropertyChecker().SetTries(20).ForAll(Generators.Ints(1, 200_000), Generators.Booleans(), (depth, @object) => {
            var depthCount = depth;
            var sb = new StringBuilder(depthCount * 6 + 2);
            for (var i = 0; i < depthCount; ++i)
                sb.Append(@object ? "{\"a\":" : "[");
            sb.Append('1');
            for (var i = 0; i < depthCount; ++i)
                sb.Append(@object ? '}' : ']');
            var text = sb.ToString();
            var errors = new List<string>();
            foreach (var expr in new string[] { "parse-json($v)", "json-to-xml($v)", "xml-to-json(json-to-xml($v))" })
            {
                var error = TryEval(expr, text);
                if (error != null)
                    errors.Add(expr + ": " + error);
            }
            // Errors other than a stack overflow (XPDY0130) are not expected for valid JSON
            foreach (var error in errors)
                Assert.IsTrue(error.EndsWith("XPDY0130", StringComparison.Ordinal), "depth " + depthCount + ": " + error);
        });
    }

    /// <summary>
    /// Keys of the duplicate tests: escaped forms of "a" and "b", keys whose hash
    /// codes are equal ("Aa", "BB") or equal in the low bits ("a", "!").
    /// </summary>
    private static readonly string[] DuplicateKeys = { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "!", "Aa", "BB", "\\u0061", "\\u0062" };


    private static string GetDecodedKey(string key)
    {
        return key.Replace("\\u0061", "a").Replace("\\u0062", "b");
    }

    /// <summary>
    /// Objects with up to 20 members whose keys repeat, twice in an array (the
    /// second object sees the keys of the first): <c>fn:parse-json</c>
    /// keeps the first or the last value of a key or rejects duplicates, as the
    /// option says, in the order of the first occurrence; <c>fn:json-to-xml</c>
    /// keeps all members, the first of each key or rejects duplicates; and
    /// <c>fn:xml-to-json</c> rejects a map with a duplicate key after
    /// unescaping, for small and larger maps (F&amp;O 3.1 sections 17.5.1,
    /// 17.5.3 and 17.5.4).
    /// </summary>
    [TestMethod]
    public void TestDuplicateKeys()
    {
        var members = Generators.Lists(Generators.Ints(0, DuplicateKeys.Length - 1), 0, 20);
        new PropertyChecker().SetTries(1500).ForAll(members, keyIndexes => {
            var @object = new StringBuilder("{");
            var first = new Dictionary<string, string>();
            var last = new Dictionary<string, string>();
            var all = new List<string>();
            var duplicate = false;
            for (var i = 0; i < keyIndexes.Count; ++i)
            {
                var key = DuplicateKeys[keyIndexes[i]];
                if (i > 0)
                    @object.Append(',');
                @object.Append('"').Append(key).Append("\":").Append(i);
                var decoded = GetDecodedKey(key);
                var entry = decoded + "=" + i;
                if (!first.TryAdd(decoded, entry))
                    duplicate = true;
                last[decoded] = entry;
                all.Add(entry);
            }
            @object.Append('}');
            var json = "[" + @object + "," + @object + "]";
            var v = XdmSequence.Of(XdmAtomic.String(json));
            var firstText = string.Join(",", first.Values);
            var lastText = string.Join(",", last.Values);
            var allText = string.Join(",", all);
            foreach (var duplicates in new string[] { "use-first", "use-last", "reject", "retain" })
            {
                var w = XdmSequence.Of(XdmAtomic.String(duplicates));
                // retain is no parse-json option
                if (!"retain".Equals(duplicates))
                {
                    var expected = "reject".Equals(duplicates) && duplicate ? "FOJS0003"
                        : "use-last".Equals(duplicates) ? lastText + ";" + lastText
                        : firstText + ";" + firstText;
                    string actual;
                    try
                    {
                        actual = ((XdmAtomic)Eval("string-join(parse-json($v, map{'duplicates':$w})?* ! string-join(map:for-each(., function($k, $x) { $k || '=' || $x }), ','), ';')", v, w)[0]).StringValue;
                    }
                    catch (XPathException ex)
                    {
                        actual = ex.Code;
                    }
                    Assert.AreEqual(expected, actual, json + " parse-json " + duplicates);
                }
                // use-last is no json-to-xml option
                if (!"use-last".Equals(duplicates))
                {
                    var expected = "reject".Equals(duplicates) && duplicate ? "FOJS0003"
                        : "retain".Equals(duplicates) ? allText + ";" + allText
                        : firstText + ";" + firstText;
                    string actual;
                    try
                    {
                        actual = ((XdmAtomic)Eval("string-join(json-to-xml($v, map{'duplicates':$w})/*/* ! string-join(* ! (@key || '=' || .), ','), ';')", v, w)[0]).StringValue;
                    }
                    catch (XPathException ex)
                    {
                        actual = ex.Code;
                    }
                    Assert.AreEqual(expected, actual, json + " json-to-xml " + duplicates);
                }
            }
            // The escaped keys stay escaped in the XML; xml-to-json compares them unescaped
            string? error = null;
            try
            {
                Eval("xml-to-json(json-to-xml($v, map{'escape':true()}))", v, XdmSequence.Empty);
            }
            catch (XPathException ex)
            {
                error = ex.Code;
            }
            Assert.AreEqual(duplicate ? "FOJS0006" : null, error, json + " xml-to-json");
        });
    }
}
