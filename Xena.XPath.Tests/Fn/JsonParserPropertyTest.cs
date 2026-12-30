// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;

using Xena.XPath.Value;
using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Context;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Property based tests for the string tokens of JsonParser: a string
/// without escapes and without characters that need replacement or escaping is
/// taken as written (suggestion S77), which must give the same result as the
/// per-character path in every option combination.
/// </summary>
[TestClass]
public sealed class JsonParserPropertyTest
{
    /// <summary>
    /// Pieces of string content: plain ASCII, C1 controls (escaped with the
    /// escape option), the edges of the XML character ranges, a byte order mark,
    /// surrogate pairs and lone surrogates, raw control characters and quotes
    /// (errors or early ends), and escape sequences.
    /// </summary>
    private static readonly string[] Pieces = { "a",
        "Z",
        " ",
        "~",
        "\u007f",
        "\u0080",
        "\u0085",
        "\u009f",
        "\u00a0",
        "\u00e9",
        "\ud7ff",
        "\ue000",
        "\ufeff",
        "\ufffd",
        "\ufffe",
        "\uffff",
        "\ud83d\ude00",
        "\udbff\udfff",
        "\ud800",
        "\udc00",
        "\u0001",
        "\t",
        "\"",
        "\\\"",
        "\\\\",
        "\\/",
        "\\n",
        "\\t",
        "\\u0000",
        "\\u001f",
        "\\u007F",
        "\\uD800",
        "\\uDC00",
        "\\uD83D\\uDE00",
        "\\uFFFE" };

    /// <summary>Up to 12 pieces, mostly plain ones</summary>
    private static readonly Generator<string> Contents = Generators.Lists(Generators.OneOf(Generators.Of("abc", "x y", "\u00e9t\u00e9", "\ud83d\ude00"), Generators.Of(Pieces)), 0, 12)
                                                                                                                                  .Map(x => string.Join("", x));

    /// <summary>The JSON texts a content is tested in: as a value, as a key, twice in an array.</summary>
    private static readonly string[] Templates = { "\"#\"", "{\"#\":1}", "[\"#\",\"#\"]" };

    /// <summary>Records the strings and keys a parse reports, with their escaped flag.</summary>
    private sealed class Recorder : JsonParser.IHandler
    {
        private readonly bool stripFirst;
        internal readonly List<string> events = new();

        internal Recorder(bool stripFirst)
        {
            this.stripFirst = stripFirst;
        }

        private string Text(string s)
        {
            if (!this.stripFirst)
                return s;
            // The forced form starts every string with an escaped 'A'
            Assert.IsTrue(s.StartsWith("A", StringComparison.Ordinal), s);
            return s[1..];
        }

        public void StartObject()
        {
            this.events.Add("{");
        }

        public void Key(string key, bool escaped)
        {
            this.events.Add("key " + escaped + " " + Text(key));
        }

        public void EndObject()
        {
            this.events.Add("}");
        }

        public void StartArray()
        {
            this.events.Add("[");
        }

        public void EndArray()
        {
            this.events.Add("]");
        }

        public void String(string value, bool escaped)
        {
            this.events.Add("string " + escaped + " " + Text(value));
        }

        public void Number(string lexical)
        {
            this.events.Add(lexical);
        }

        public void Bool(bool value)
        {
            this.events.Add(value ? "true" : "false");
        }

        public void Nul()
        {
            this.events.Add("null");
        }
    }


    private static string ParseImpl(string json, bool escape, Func<string, string>? fallback, bool stripFirst)
    {
        var recorder = new Recorder(stripFirst);
        try
        {
            new JsonParser(json, escape, fallback).Parse(recorder);
        }
        catch (XPathException ex)
        {
            return "error " + ex.Code;
        }
        return string.Join("|", recorder.events);
    }

    /// <summary>
    /// A string token gives the same events (value, escaped flag, errors) as the
    /// same token that starts with the escape sequence of 'A', which the parser
    /// decodes character by character from the start, with every option
    /// combination: defaults, a fallback function, the escape option.
    /// </summary>
    [TestMethod]
    public void TestPlainStringsMatchPerCharacterPath()
    {
        new PropertyChecker().SetTries(3000).ForAll(Contents, Generators.Ints(0, 2), (content, mode) => {
            var modeCount = mode;
            var escape = modeCount == 2;
            Func<string, string>? fallback = modeCount == 1 ? x => "[" + x + "]" : null;
            foreach (var template in Templates)
            {
                var plain = template.Replace("#", content);
                var forced = template.Replace("#", "\\u0041" + content);
                Assert.AreEqual(ParseImpl(forced, escape, fallback, true), ParseImpl(plain, escape, fallback, false), plain + " (mode " + modeCount + ")");
            }
        });
    }
}
