// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;

namespace Xena.XPath.Fn;

/// <summary>
/// A strict JSON (RFC 7159) parser for fn:parse-json, fn:json-doc and
/// fn:json-to-xml. Nesting is handled with an explicit stack, and strings are
/// decoded with the escape and fallback rules of F&amp;O 3.1 section 17.5.
/// </summary>
sealed class JsonParser
{
    /// <summary>Receives the parse events.</summary>
    internal interface IHandler
    {
        void StartObject();

        void Key(string key, bool escaped);

        void EndObject();

        void StartArray();

        void EndArray();

        void String(string value, bool escaped);

        void Number(string lexical);

        void Bool(bool value);

        void Nul();
    }

    private readonly string input;
    private readonly bool escape;
    private readonly Func<string, string>? fallback;
    private int pos;
    // Whether the last string token contained an escape sequence (escape option)
    private bool lastEscaped;

    internal JsonParser(string input, bool escape, Func<string, string>? fallback)
    {
        this.input = input;
        this.escape = escape;
        this.fallback = fallback;
        this.pos = input.StartsWith("﻿", StringComparison.Ordinal) ? 1 : 0;
    }


    private XPathException Error(string message)
    {
        return XPathException.Of("FOJS0001", "Invalid JSON at offset " + this.pos + ": " + message);
    }

    /// <summary>Advance over JSON whitespace (space, tab, line feed, carriage return).</summary>
    private void SkipWhitespace()
    {
        while (this.pos < this.input.Length)
        {
            var c = this.input[this.pos];
            if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                this.pos++;
            else
                break;
        }
    }

    /// <summary>Skip whitespace and look at the next character without consuming it.</summary>
    private char PeekImpl()
    {
        SkipWhitespace();
        if (this.pos >= this.input.Length)
            throw Error("unexpected end of input");
        return this.input[this.pos];
    }

    /// <summary>Skip whitespace and consume the given character.</summary>
    private void Expect(char c)
    {
        if (PeekImpl() != c)
            throw Error("expected '" + c + "'");
        this.pos++;
    }

    /// <summary>
    /// Consume a keyword at the current position, which must be written exactly
    /// (case-sensitive). The characters after it are not checked here; trailing
    /// garbage is found by the caller as an unexpected character.
    /// </summary>
    private void Literal(string literal)
    {
        if (string.CompareOrdinal(this.input, this.pos, literal, 0, literal.Length) != 0)
            throw Error("invalid token");
        this.pos += literal.Length;
    }

    private static bool IsDigit(char c)
    {
        return c >= '0' && c <= '9';
    }

    /// <summary>
    /// Consume a number per the RFC 7159 grammar: an optional minus, either a
    /// single <c>0</c> or a digit sequence without leading zero, an
    /// optional fraction with at least one digit and an optional exponent with at
    /// least one digit. A leading zero followed by more digits ends the number
    /// after the zero, so the rest is rejected by the caller.
    /// </summary>
    private string NumberImpl()
    {
        var start = this.pos;
        var s = this.input;
        if (this.pos < s.Length && s[this.pos] == '-')
            this.pos++;
        if (this.pos >= s.Length || !IsDigit(s[this.pos]))
            throw Error("invalid number");
        if (s[this.pos] == '0')
            this.pos++;
        else
            while (this.pos < s.Length && IsDigit(s[this.pos]))
                this.pos++;
        if (this.pos < s.Length && s[this.pos] == '.')
        {
            this.pos++;
            if (this.pos >= s.Length || !IsDigit(s[this.pos]))
                throw Error("invalid number");
            while (this.pos < s.Length && IsDigit(s[this.pos]))
                this.pos++;
        }
        if (this.pos < s.Length && (s[this.pos] == 'e' || s[this.pos] == 'E'))
        {
            this.pos++;
            if (this.pos < s.Length && (s[this.pos] == '+' || s[this.pos] == '-'))
                this.pos++;
            if (this.pos >= s.Length || !IsDigit(s[this.pos]))
                throw Error("invalid number");
            while (this.pos < s.Length && IsDigit(s[this.pos]))
                this.pos++;
        }
        return s[start..this.pos];
    }

    internal static bool IsXmlChar(int cp)
    {
        return cp == 0x9 ||
            cp == 0xA ||
            cp == 0xD ||
            (cp >= 0x20 && cp <= 0xD7FF) ||
            (cp >= 0xE000 && cp <= 0xFFFD) ||
            (cp >= 0x10000 && cp <= 0x10FFFF);
    }

    /// <summary>Append <c>&amp;#92;uXXXX</c> with four upper-case hex digits.</summary>
    private static void AppendHex(StringBuilder sb, int c)
    {
        sb.Append("\\u").Append(c.ToString("X4", CultureInfo.InvariantCulture));
    }

    /// <summary>Emit one decoded character with the escape/fallback rules.</summary>
    private void Emit(StringBuilder sb, int cp, string? seq)
    {
        if (this.escape)
        {
            switch (cp)
            {
                case '\\':
                    sb.Append("\\\\");
                    return;
                case '\b':
                    sb.Append("\\b");
                    return;
                case '\f':
                    sb.Append("\\f");
                    return;
                case '\n':
                    sb.Append("\\n");
                    return;
                case '\r':
                    sb.Append("\\r");
                    return;
                case '\t':
                    sb.Append("\\t");
                    return;
                default:
                    if (cp < 0x20 || (cp >= 0x7F && cp <= 0x9F) || !IsXmlChar(cp))
                    {
                        if (Arith.IsSupplementary(cp))
                        {
                            AppendHex(sb, JavaCharacter.HighSurrogate(cp));
                            AppendHex(sb, JavaCharacter.LowSurrogate(cp));
                        }
                        else
                            AppendHex(sb, cp);
                    }
                    else
                        sb.AppendCodePoint(cp);
                    return;
            }
        }
        if (IsXmlChar(cp))
            sb.AppendCodePoint(cp);
        else
            if (this.fallback == null)
                sb.Append('�');
            else
            {
                var escape = seq;
                if (escape == null)
                {
                    var tmp = new StringBuilder();
                    AppendHex(tmp, cp);
                    escape = tmp.ToString();
                }
                sb.Append(this.fallback(escape));
            }
    }

    private int Hex4(int start)
    {
        if (start + 4 > input.Length)
            throw Error("truncated \\u escape");
        var ret = 0;
        for (var i = start; i < start + 4; ++i)
        {
            var d = JavaCharacter.Digit(this.input[i], 16);
            if (d < 0)
                throw Error("invalid \\u escape");
            ret = ret * 16 + d;
        }
        return ret;
    }

    /// <summary>
    /// Find the end of the leading part of a string token that
    /// String) would copy unchanged: no
    /// quote, no backslash, no control character (an error), only XML
    /// characters (a surrogate only as part of a pair), and with the escape
    /// option no C1 control character (U+007F to U+009F), which it escapes.
    /// </summary>
    private int GetPlainEnd(int start)
    {
        var s = this.input;
        var len = s.Length;
        var i = start;
        while (i < len)
        {
            var c = s[i];
            if (c < 0x20 || c == '"' || c == '\\')
                return i;
            // Printable ASCII, the common case
            if (c < 0x7F)
            {
                i++;
                continue;
            }
            if (c <= 0x9F)
            {
                // C1 controls are XML characters, but the escape option escapes them
                if (this.escape)
                    return i;
                i++;
                continue;
            }
            if (c < 0xD800 || (c >= 0xE000 && c <= 0xFFFD))
            {
                i++;
                continue;
            }
            // A surrogate pair is a supplementary character, always an XML character
            if (char.IsHighSurrogate(c) && i + 1 < len && char.IsLowSurrogate(s[i + 1]))
            {
                i += 2;
                continue;
            }
            // A lone surrogate, U+FFFE or U+FFFF: replaced, escaped or passed to
            // the fallback
            return i;
        }
        return i;
    }

    /// <summary>
    /// Parse a string token. m_nPos is at the opening quote.
    /// Sets m_bLastEscaped when the result contains a backslash escape.
    /// </summary>
    private string StringImpl()
    {
        this.pos++;
        var s = this.input;
        var plainEnd = GetPlainEnd(this.pos);
        // Fast path: a string that needs no decoding, replacement or escaping is
        // its text as written (it contains no backslash, so nothing is escaped)
        if (plainEnd < s.Length && s[plainEnd] == '"')
        {
            var innerRet = s[this.pos..plainEnd];
            this.pos = plainEnd + 1;
            this.lastEscaped = false;
            return innerRet;
        }
        // The plain part is copied as it is; the rest character by character
        var sb = new StringBuilder(plainEnd - this.pos + 16);
        sb.Append(s, this.pos, plainEnd - this.pos);
        this.pos = plainEnd;
        while (true)
        {
            if (this.pos >= s.Length)
                throw Error("unterminated string");
            var c = s[this.pos];
            if (c == '"')
            {
                this.pos++;
                break;
            }
            if (c < 0x20)
                throw Error("unescaped control character in string");
            if (c != '\\')
            {
                var innerCp = s.CodePointAt(this.pos);
                this.pos += Arith.CharCount(innerCp);
                Emit(sb, innerCp, null);
                continue;
            }
            if (this.pos + 1 >= s.Length)
                throw Error("unterminated escape");
            var esc = s[this.pos + 1];
            int cp;
            var len = 2;
            switch (esc)
            {
                case '"':
                    cp = '"';
                    break;
                case '\\':
                    cp = '\\';
                    break;
                case '/':
                    cp = '/';
                    break;
                case 'b':
                    cp = '\b';
                    break;
                case 'f':
                    cp = '\f';
                    break;
                case 'n':
                    cp = '\n';
                    break;
                case 'r':
                    cp = '\r';
                    break;
                case 't':
                    cp = '\t';
                    break;
                case 'u':
                    {
                        cp = Hex4(this.pos + 2);
                        len = 6;
                        if (char.IsHighSurrogate((char)cp) &&
                            this.pos + 12 <= s.Length &&
                            s[this.pos + 6] == '\\' &&
                            s[this.pos + 7] == 'u')
                        {
                            var low = Hex4(this.pos + 8);
                            if (char.IsLowSurrogate((char)low))
                            {
                                cp = char.ConvertToUtf32((char)cp, (char)low);
                                len = 12;
                            }
                        }
                        break;
                    }
                default:
                    throw Error("invalid escape \\" + esc);
            }
            var seq = s[this.pos..(this.pos + len)];
            this.pos += len;
            Emit(sb, cp, seq);
        }
        var ret = sb.ToString();
        this.lastEscaped = this.escape && ret.IndexOf('\\') >= 0;
        return ret;
    }

    /// <summary>Parse the whole input.</summary>
    internal void Parse(IHandler handler)
    {
        // Container stack: true = object, false = array
        Deque<bool> stack = new();
        // State: expecting a value
        var expectValue = true;
        while (true)
        {
            if (expectValue)
            {
                var innerC = PeekImpl();
                switch (innerC)
                {
                    case '{':
                        this.pos++;
                        handler.StartObject();
                        if (PeekImpl() == '}')
                        {
                            this.pos++;
                            handler.EndObject();
                            expectValue = false;
                        }
                        else
                        {
                            stack.Push(true);
                            if (PeekImpl() != '"')
                                throw Error("expected an object key");
                            var key = StringImpl();
                            handler.Key(key, this.lastEscaped);
                            Expect(':');
                        }
                        continue;
                    case '[':
                        this.pos++;
                        handler.StartArray();
                        if (PeekImpl() == ']')
                        {
                            this.pos++;
                            handler.EndArray();
                            expectValue = false;
                        }
                        else
                            stack.Push(false);
                        continue;
                    case '"':
                        {
                            var value = StringImpl();
                            handler.String(value, this.lastEscaped);
                            break;
                        }
                    case 't':
                        Literal("true");
                        handler.Bool(true);
                        break;
                    case 'f':
                        Literal("false");
                        handler.Bool(false);
                        break;
                    case 'n':
                        Literal("null");
                        handler.Nul();
                        break;
                    default:
                        if (innerC == '-' || IsDigit(innerC))
                            handler.Number(NumberImpl());
                        else
                            throw Error("unexpected character '" + innerC + "'");
                        break;
                }
                expectValue = false;
                continue;
            }
            // After a value
            if (stack.Count == 0)
            {
                SkipWhitespace();
                if (this.pos < this.input.Length)
                    throw Error("unexpected content after the JSON value");
                return;
            }
            var @object = stack.Peek();
            var c = PeekImpl();
            if (c == ',')
            {
                this.pos++;
                if (@object)
                {
                    if (PeekImpl() != '"')
                        throw Error("expected an object key");
                    var key = StringImpl();
                    handler.Key(key, this.lastEscaped);
                    Expect(':');
                }
                expectValue = true;
            }
            else
                if (@object && c == '}')
                {
                    this.pos++;
                    stack.Pop();
                    handler.EndObject();
                }
                else
                    if (!@object && c == ']')
                    {
                        this.pos++;
                        stack.Pop();
                        handler.EndArray();
                    }
                    else
                        throw Error("unexpected character '" + c + "'");
        }
    }
}
