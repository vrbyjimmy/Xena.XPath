// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Value;

using Xena.XPath.Serialize;
using Xena.XPath.Fn;
using Xena.XPath.Xdm;
using Xena.XPath.Context;
using Xena.XPath.Tests.Property;

namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// Property based tests for JsonWriter: JSON strings written in runs against the form that
/// escapes every code point on its own, and the duplicate name check of small and large objects.
/// </summary>
[TestClass]
public sealed class JsonWriterPropertyTest
{
    /// <summary>
    /// Code points of every escape class: the escaped ASCII characters, the other C0 and C1 controls,
    /// printable ASCII, characters ISO-8859-1 can and US-ASCII cannot encode, characters neither can
    /// encode, LINE SEPARATOR, surrogate code points without their pair, a supplementary character,
    /// and characters a character map or normalisation changes.
    /// </summary>
    private static readonly int[] CodePoints = { '"',
        '\\',
        '/',
        '\b',
        '\f',
        '\n',
        '\r',
        '\t',
        0x0,
        0x1,
        0x1F,
        ' ',
        'a',
        'z',
        '~',
        0x7F,
        0x80,
        0x85,
        0x9F,
        0xA0,
        0xE9,
        0xFF,
        0x301,
        0x20AC,
        0x2028,
        0xD800,
        0xDC00,
        0xFFFD,
        0x1F600 };
    private static readonly string[] Encodings = { "UTF-8", "US-ASCII", "ISO-8859-1", "UTF-16" };

    /// <summary>Strings of up to 12 code points from .CODE_POINTS</summary>
    private static readonly Generator<string> Strings = choices => DrawString(choices);

    private static string DrawString(ChoiceSequence choices)
    {
        var sb = new StringBuilder();
        var count = (int)choices.Draw(12);
        for (var i = 0; i < count; ++i)
            sb.AppendCodePoint(CodePoints[(int)choices.Draw(CodePoints.Length - 1)]);
        return sb.ToString();
    }

    /// <summary>
    /// The form before the runs: every code point escaped on its own, as JsonWriter wrote JSON strings
    /// before.
    /// </summary>
    private static void AppendStringPerCharacter(StringBuilder sb, string s, OutputCharset? charset, bool applyCharMap)
    {
        sb.Append('"');
        OutputCharset.IEscaper escaper = (target, run) => {
            for (var i = 0; i < run.Length;)
            {
                var cp = run.CodePointAt(i);
                i += Arith.CharCount(cp);
                switch (cp)
                {
                    case '"':
                        target.Append("\\\"");
                        break;
                    case '\\':
                        target.Append("\\\\");
                        break;
                    case '/':
                        target.Append("\\/");
                        break;
                    case '\b':
                        target.Append("\\b");
                        break;
                    case '\f':
                        target.Append("\\f");
                        break;
                    case '\n':
                        target.Append("\\n");
                        break;
                    case '\r':
                        target.Append("\\r");
                        break;
                    case '\t':
                        target.Append("\\t");
                        break;
                    default:
                        if (cp < 0x20 || (cp >= 0x7F && cp <= 0x9F))
                            target.Append("\\u").Append(cp.ToString("X4", CultureInfo.InvariantCulture));
                        else
                            if (charset != null && !charset.CanEncode(cp))
                            {
                                foreach (var c in global::Xena.XPath.Numerics.JavaCharacter.ToString(cp))
                                    target.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                                target.AppendCodePoint(cp);
                        break;
                }
            }
        };
        if (charset == null)
            escaper(sb, s);
        else
            if (applyCharMap)
                charset.MapAndEscape(sb, s, escaper);
            else
                escaper(sb, charset.Normalize(s));
        sb.Append('"');
    }

    /// <summary>
    /// JSON strings written in runs are the same as written per code point: without output charset,
    /// and with encodings that can and cannot represent every character, with and without character
    /// map and Unicode normalisation.
    /// </summary>
    [TestMethod]
    public void TestStringRunsMatchPerCharacter()
    {
        new PropertyChecker().SetTries(5000)
                                                    .ForAll(Strings, Generators.Ints(), (value, seed) => {
                                                                          var seedCount = seed;
                                                                          OutputCharset? charset;
                                                                          if ((seedCount & 7) == 0)
                                                                              charset = null;
                                                                          else
                                                                          {
                                                                              var @params = new SerializationParams().SetMethod(SerializationParams.MethodJson)
                                                                                                                                                                                                          .SetEncoding(Encodings[(seedCount >>> 3) %
                                                                                                                                                                                                              Encodings.Length]);
                                                                              if ((seedCount & 0x100) != 0)
                                                                                  @params.AddCharacterMapping('a', "[x]").AddCharacterMapping(0xE9, "/e\"");
                                                                              if ((seedCount & 0x200) != 0)
                                                                                  @params.SetNormalizationForm((seedCount & 0x400) != 0 ? "NFC" : "NFD");
                                                                              charset = new OutputCharset(@params);
                                                                          }
                                                                          var applyCharMap = (seedCount & 0x800) != 0;
                                                                          var expected = new StringBuilder();
                                                                          AppendStringPerCharacter(expected, value, charset, applyCharMap);
                                                                          var actual = new StringBuilder();
                                                                          JsonWriter.AppendString(actual, value, charset, applyCharMap);
                                                                          Assert.AreEqual(expected.ToString(), actual.ToString(), "[" + string.Join(", ", Arith.GetCodePoints(value)) + "]" + " seed=" + seedCount);
                                                                      });
    }

    /// <summary>
    /// Maps whose keys are the strings and integers 0 to 9 (an integer and the string of its digits
    /// have the same JSON name), of up to 14 entries, so that both the linear and the hash set check
    /// run: SERE0022 exactly when two keys have the same string value, nothing checked with
    /// allow-duplicate-names.
    /// </summary>
    [TestMethod]
    public void TestDuplicateNames()
    {
        Generator<XdmMap> maps = choices => {
            var builder = new XdmMap.Builder();
            var count = (int)choices.Draw(14);
            for (var i = 0; i < count; ++i)
            {
                var keyCount = (int)choices.Draw(9);
                var key = choices.Draw(1) == 0 ? XdmAtomic.Integer(keyCount) : XdmAtomic.String(Convert.ToString(keyCount, CultureInfo.InvariantCulture));
                builder.Put(key, XdmSequence.Of(XdmAtomic.Integer(i)));
            }
            return builder.Build();
        };
        new PropertyChecker().SetTries(2000).ForAll(maps, map => {
            var names = new HashSet<string>();
            var duplicate = false;
            foreach (var entry in map.AllEntries)
                if (!names.Add(entry.Key.Lexical))
                    duplicate = true;
            var @params = new SerializationParams().SetMethod(SerializationParams.MethodJson);
            string? code = null;
            try
            {
                XdmSerializer.Serialize(XdmSequence.Of(map), @params);
            }
            catch (XPathException ex)
            {
                code = ex.Code;
            }
            Assert.AreEqual(duplicate ? "SERE0022" : null, code, map.ToString());
            // With allow-duplicate-names every member is written
            var allowed = XdmSerializer.Serialize(XdmSequence.Of(map), @params.SetAllowDuplicateNames(true));
            Assert.AreEqual(map.Count, allowed.Count(c => c == ':'), map.ToString());
        });
    }
}
