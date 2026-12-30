// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Parser;

/// <summary>The token kinds of the XPath 3.1 lexer.</summary>
public enum TokenKind
{
    Eof,
    Lparen,
    Rparen,
    Lbracket,
    Rbracket,
    Lbrace,
    Rbrace,
    /// <summary><c>.</c></summary>
    Dot,
    /// <summary><c>..</c></summary>
    Dotdot,
    At,
    Comma,
    /// <summary><c>::</c></summary>
    Coloncolon,
    /// <summary>A lone <c>:</c> (map entry separator)</summary>
    Colon,
    /// <summary><c>:=</c></summary>
    Assign,
    Slash,
    Slashslash,
    Pipe,
    /// <summary><c>||</c></summary>
    Concat,
    Plus,
    Minus,
    /// <summary><c>*</c>: multiplication, wildcard or occurrence indicator, decided by the parser</summary>
    Star,
    Eq,
    Ne,
    Lt,
    Le,
    Gt,
    Ge,
    /// <summary><c>&lt;&lt;</c></summary>
    Precedes,
    /// <summary><c>&gt;&gt;</c></summary>
    Follows,
    Dollar,
    Question,
    Hash,
    /// <summary><c>!</c></summary>
    Bang,
    /// <summary><c>=&gt;</c></summary>
    Arrow,
    Integer,
    Decimal,
    Double,
    /// <summary>A string literal; the text is the unescaped value</summary>
    String,
    /// <summary>An NCName or a lexical QName <c>prefix:local</c></summary>
    Name,
    /// <summary><c>Q{uri}local</c>; the text is the local name, the URI is separate</summary>
    BracedName,
    /// <summary><c>prefix:*</c>; the text is the prefix</summary>
    PrefixWildcard,
    /// <summary><c>*:local</c>; the text is the local name</summary>
    LocalWildcard,
    /// <summary><c>Q{uri}*</c>; the URI is separate</summary>
    BracedWildcard
}
