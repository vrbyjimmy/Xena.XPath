// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ops;
using System.Text;
using Xena.XPath;
using Xena.XPath.Numerics;
using Xena.XPath.Xdm;

namespace Xena.XPath.Parser;

/// <summary>
/// The XPath 3.1 tokenizer (a port of go-xslt's <c>lexer.go</c>). It
/// applies the terminal delimitation rules of XPath 3.1 A.2 but leaves the
/// operator-versus-name decision (<c>div</c>, <c>*</c>, ...) to the
/// parser, which always knows whether it expects an operand or an operator.
/// </summary>
sealed class XPathLexer
{
    private readonly string src;
    private readonly int len;
    private readonly List<XPathToken> tokens = new();
    private int pos;

    private XPathLexer(string src)
    {
        this.src = src;
        this.len = src.Length;
    }

    private static bool IsDigit(int c)
    {
        return c >= '0' && c <= '9';
    }


    private XPathException Error(string msg, int pos)
    {
        return XPathException.Syntax(msg + " at offset " + pos + " in '" + XPathParserImpl.Abbreviate(this.src) + "'")
                                                  .SetExpressionPosition(this.src, pos);
    }

    private int Peek(int offset)
    {
        var idx = this.pos + offset;
        return idx < this.len ? src[idx] : -1;
    }

    private int CodePointAtImpl(int idx)
    {
        return idx < this.len ? src.CodePointAt(idx) : -1;
    }

    /// <summary>
    /// Append a token without a namespace URI that starts at the given offset.
    /// The position is not moved; the caller has already consumed the text.
    /// </summary>
    private void Push(TokenKind kind, string text, int start)
    {
        this.tokens.Add(new XPathToken(kind, text, null, start));
    }

    /// <summary>
    /// Append a fixed-text token at the current position and move past it. Used
    /// for punctuation and operators, whose text is the source text.
    /// </summary>
    private void Emit(TokenKind kind, string text)
    {
        Push(kind, text, this.pos);
        this.pos += text.Length;
    }

    /// <summary>
    /// Skip an XPath comment <c>(: ... :)</c> starting at the current
    /// position. Comments nest: every <c>(:</c> inside opens a further
    /// level and the comment ends with the <c>:)</c> that closes the
    /// outermost one. The content is not tokenised, so a string literal inside
    /// does not hide a <c>:)</c>. No token is produced.
    /// </summary>
    private void SkipComment()
    {
        var start = this.pos;
        var depth = 0;
        while (this.pos < this.len)
        {
            var c = this.src[this.pos];
            if (c == '(' && Peek(1) == ':')
            {
                depth++;
                this.pos += 2;
                continue;
            }
            if (c == ':' && Peek(1) == ')')
            {
                depth--;
                this.pos += 2;
                if (depth == 0)
                    return;
                continue;
            }
            this.pos++;
        }
        throw Error("Unterminated comment", start);
    }

    /// <summary>Reads an NCName starting at the current position; the caller has checked the start char.</summary>
    private string ReadNCName()
    {
        var start = this.pos;
        while (this.pos < this.len)
        {
            var c = this.src.CodePointAt(this.pos);
            if (!XmlNames.IsNCNameChar(c))
                break;
            this.pos += Arith.CharCount(c);
        }
        return this.src[start..this.pos];
    }

    /// <summary>
    /// Read a URIQualifiedName <c>Q{uri}local</c> or a braced wildcard
    /// <c>Q{uri}*</c> starting at the <c>Q</c>. The URI is whitespace
    /// collapsed and may be empty (no namespace); it is stored in the token's
    /// URI, the local name (or <c>*</c>) in its text. No whitespace is
    /// allowed between the closing brace and the local name.
    /// </summary>
    private void BracedNameImpl()
    {
        var start = this.pos;
        this.pos += 2;
        var uriStart = this.pos;
        while (this.pos < this.len && this.src[this.pos] != '}')
        {
            if (this.src[this.pos] == '{')
                throw Error("'{' is not allowed in a braced URI literal", this.pos);
            this.pos++;
        }
        if (this.pos >= this.len)
            throw Error("Unterminated braced URI literal", start);
        var uri = XsdLexical.CollapseWhitespace(src[uriStart..this.pos]);
        this.pos++;
        if (Peek(0) == '*')
        {
            this.pos++;
            this.tokens.Add(new XPathToken(TokenKind.BracedWildcard, "*", uri, start));
            return;
        }
        if (!XmlNames.IsNCNameStartChar(CodePointAtImpl(this.pos)))
            throw Error("Braced URI literal must be followed by a local name", start);
        var local = ReadNCName();
        this.tokens.Add(new XPathToken(TokenKind.BracedName, local, uri, start));
    }

    /// <summary>
    /// Read a string literal delimited by the given quote character, starting at
    /// the opening quote. A doubled delimiter inside stands for one quote
    /// character (XPath 3.1 EscapeQuot/EscapeApos); there are no other escapes
    /// and no entity or character references. The token text is the unescaped
    /// value.
    /// </summary>
    private void Literal(char quote)
    {
        var start = this.pos;
        var pos = this.pos + 1;
        var sb = new StringBuilder();
        while (true)
        {
            var end = this.src.IndexOf(quote, pos);
            if (end < 0)
                throw Error("Unterminated string literal", start);
            sb.Append(this.src, pos, end - pos);
            pos = end + 1;
            if (pos < this.len && this.src[pos] == quote)
            {
                // Doubled delimiter stands for one quote character
                sb.Append(quote);
                pos++;
                continue;
            }
            break;
        }
        this.pos = pos;
        Push(TokenKind.String, sb.ToString(), start);
    }

    /// <summary>
    /// Read a numeric literal starting at a digit or at a <c>.</c> followed
    /// by a digit. The kind follows XPath 3.1 A.2: with an exponent it is a
    /// ETokenKind.DOUBLE, else with a decimal point a
    /// ETokenKind.DECIMAL (also <c>1.</c> and <c>.5</c>),
    /// else an ETokenKind.INTEGER. The token text is the source text,
    /// the value is built by the parser.
    /// </summary>
    private void Number()
    {
        var start = this.pos;
        var dot = false;
        var exp = false;
        while (this.pos < this.len && IsDigit(this.src[this.pos]))
            this.pos++;
        if (this.pos < this.len && this.src[this.pos] == '.')
        {
            dot = true;
            this.pos++;
            while (this.pos < this.len && IsDigit(this.src[this.pos]))
                this.pos++;
        }
        if (this.pos < this.len && (this.src[this.pos] == 'e' || this.src[this.pos] == 'E'))
        {
            exp = true;
            this.pos++;
            if (this.pos < this.len && (this.src[this.pos] == '+' || this.src[this.pos] == '-'))
                this.pos++;
            var digits = this.pos;
            while (this.pos < this.len && IsDigit(this.src[this.pos]))
                this.pos++;
            if (digits == this.pos)
                throw Error("Missing exponent digits in numeric literal '" + this.src[start..this.pos] + "'", start);
        }
        if (this.pos < this.len)
        {
            // A numeric literal must be delimited: "10div 3" and "1.2.3" are errors.
            // ':' is a delimiter (map constructor key separator).
            var c = this.src.CodePointAt(this.pos);
            if (c == '.' || XmlNames.IsNCNameStartChar(c))
                throw Error("Numeric literal '" + this.src[start..this.pos] + "' must be followed by a delimiter", start);
        }
        var kind = exp ? TokenKind.Double : dot ? TokenKind.Decimal : TokenKind.Integer;
        Push(kind, this.src[start..this.pos], start);
    }

    /// <summary>
    /// At a <c>*</c>: emit a ETokenKind.LOCAL_WILDCARD for
    /// <c>*:local</c> (written without whitespace), otherwise a plain
    /// ETokenKind.STAR, whose meaning the parser decides.
    /// </summary>
    private void StarImpl()
    {
        var start = this.pos;
        // "*:local" (no whitespace allowed)
        if (Peek(1) == ':' && XmlNames.IsNCNameStartChar(CodePointAtImpl(this.pos + 2)))
        {
            this.pos += 2;
            var local = ReadNCName();
            Push(TokenKind.LocalWildcard, local, start);
            return;
        }
        Emit(TokenKind.Star, "*");
    }

    /// <summary>
    /// Read a name starting at an NCName start character: a lexical QName
    /// <c>prefix:local</c> as one ETokenKind.NAME token when the
    /// colon is directly followed by an NCName start character, a
    /// ETokenKind.PREFIX_WILDCARD for <c>prefix:*</c>, otherwise
    /// the NCName alone (a following <c>::</c> or <c>:</c> becomes
    /// its own token). Keywords are not recognised here; they are plain names.
    /// </summary>
    private void NameImpl()
    {
        var start = this.pos;
        var first = ReadNCName();
        if (Peek(0) == ':')
        {
            var c = CodePointAtImpl(this.pos + 1);
            if (XmlNames.IsNCNameStartChar(c))
            {
                this.pos++;
                var local = ReadNCName();
                Push(TokenKind.Name, first + ":" + local, start);
                return;
            }
            if (c == '*')
            {
                this.pos += 2;
                Push(TokenKind.PrefixWildcard, first, start);
                return;
            }
        }
        Push(TokenKind.Name, first, start);
    }

    /// <summary>
    /// Tokenise the whole source into the token list, skipping whitespace and
    /// comments, and finish with an ETokenKind.EOF token. Multi-char
    /// operators are matched longest first (<c>||</c>, <c>=&gt;</c>,
    /// <c>!=</c>, <c>&lt;=</c>, <c>&lt;&lt;</c>,
    /// <c>&gt;=</c>, <c>&gt;&gt;</c>, <c>//</c>,
    /// <c>::</c>, <c>:=</c>, <c>..</c>). A <c>Q</c>
    /// directly followed by <c>{</c> starts a braced name.
    /// </summary>
    private void Run()
    {
        while (true)
        {
            while (this.pos < this.len && XsdLexical.IsXmlWhitespace(src[this.pos]))
                this.pos++;
            if (this.pos >= this.len)
            {
                Push(TokenKind.Eof, "", this.pos);
                return;
            }
            var c = this.src[this.pos];
            var c1 = Peek(1);
            switch (c)
            {
                case '(':
                    if (c1 == ':')
                        SkipComment();
                    else
                        Emit(TokenKind.Lparen, "(");
                    break;
                case ')':
                    Emit(TokenKind.Rparen, ")");
                    break;
                case '[':
                    Emit(TokenKind.Lbracket, "[");
                    break;
                case ']':
                    Emit(TokenKind.Rbracket, "]");
                    break;
                case '{':
                    Emit(TokenKind.Lbrace, "{");
                    break;
                case '}':
                    Emit(TokenKind.Rbrace, "}");
                    break;
                case '@':
                    Emit(TokenKind.At, "@");
                    break;
                case ',':
                    Emit(TokenKind.Comma, ",");
                    break;
                case '|':
                    if (c1 == '|')
                        Emit(TokenKind.Concat, "||");
                    else
                        Emit(TokenKind.Pipe, "|");
                    break;
                case '+':
                    Emit(TokenKind.Plus, "+");
                    break;
                case '-':
                    Emit(TokenKind.Minus, "-");
                    break;
                case '=':
                    if (c1 == '>')
                        Emit(TokenKind.Arrow, "=>");
                    else
                        Emit(TokenKind.Eq, "=");
                    break;
                case '!':
                    if (c1 == '=')
                        Emit(TokenKind.Ne, "!=");
                    else
                        Emit(TokenKind.Bang, "!");
                    break;
                case '<':
                    if (c1 == '=')
                        Emit(TokenKind.Le, "<=");
                    else
                        if (c1 == '<')
                            Emit(TokenKind.Precedes, "<<");
                        else
                            Emit(TokenKind.Lt, "<");
                    break;
                case '>':
                    if (c1 == '=')
                        Emit(TokenKind.Ge, ">=");
                    else
                        if (c1 == '>')
                            Emit(TokenKind.Follows, ">>");
                        else
                            Emit(TokenKind.Gt, ">");
                    break;
                case '/':
                    if (c1 == '/')
                        Emit(TokenKind.Slashslash, "//");
                    else
                        Emit(TokenKind.Slash, "/");
                    break;
                case ':':
                    if (c1 == ':')
                        Emit(TokenKind.Coloncolon, "::");
                    else
                        if (c1 == '=')
                            Emit(TokenKind.Assign, ":=");
                        else
                            Emit(TokenKind.Colon, ":");
                    break;
                case '$':
                    Emit(TokenKind.Dollar, "$");
                    break;
                case '?':
                    Emit(TokenKind.Question, "?");
                    break;
                case '#':
                    Emit(TokenKind.Hash, "#");
                    break;
                case '.':
                    if (c1 == '.')
                        Emit(TokenKind.Dotdot, "..");
                    else
                        if (IsDigit(c1))
                            Number();
                        else
                            Emit(TokenKind.Dot, ".");
                    break;
                case '*':
                    StarImpl();
                    break;
                case '\'':
                case '"':
                    Literal(c);
                    break;
                default:
                    if (IsDigit(c))
                        Number();
                    else
                        if (c == 'Q' && c1 == '{')
                            BracedNameImpl();
                        else
                        {
                            var cp = this.src.CodePointAt(this.pos);
                            if (!XmlNames.IsNCNameStartChar(cp))
                                throw Error("Unexpected character '" + JavaCharacter.ToString(cp) + "'", this.pos);
                            NameImpl();
                        }
                    break;
            }
        }
    }

    /// <summary>Tokenize an expression.</summary>
    internal static List<XPathToken> Tokenize(string src)
    {
        var lexer = new XPathLexer(src);
        lexer.Run();
        return lexer.tokens;
    }
}
