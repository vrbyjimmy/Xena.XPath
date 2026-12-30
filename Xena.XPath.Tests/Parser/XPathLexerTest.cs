// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Xdm;
using Xena.XPath.Parser;

namespace Xena.XPath.Tests.Parser;

/// <summary>Test class for XPathLexer.</summary>
[TestClass]
public sealed class XPathLexerTest
{
    private static string Kinds(string s)
    {
        var tokens = XPathLexer.Tokenize(s);
        var sb = new StringBuilder();
        foreach (var t in tokens)
        {
            if (t.Kind == TokenKind.Eof)
                break;
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(JavaText.EnumName(t.Kind));
            if (t.Kind == TokenKind.Name ||
                t.Kind == TokenKind.String ||
                t.Kind == TokenKind.Integer ||
                t.Kind == TokenKind.Decimal ||
                t.Kind == TokenKind.Double ||
                t.Kind == TokenKind.PrefixWildcard ||
                t.Kind == TokenKind.LocalWildcard)
                sb.Append('(').Append(t.Text).Append(')');
            if (t.Kind == TokenKind.BracedName || t.Kind == TokenKind.BracedWildcard)
                sb.Append("({").Append(t.Uri).Append('}').Append(t.Text).Append(')');
        }
        return sb.ToString();
    }

    [TestMethod]
    public void TestOperators()
    {
        Assert.AreEqual("LPAREN RPAREN LBRACKET RBRACKET LBRACE RBRACE", Kinds("()[]{}"));
        Assert.AreEqual("DOT DOTDOT AT COMMA COLONCOLON COLON ASSIGN", Kinds(". .. @ , :: : :="));
        Assert.AreEqual("SLASH SLASHSLASH PIPE CONCAT PLUS MINUS STAR", Kinds("/ // | || + - *"));
        Assert.AreEqual("EQ NE LT LE GT GE PRECEDES FOLLOWS", Kinds("= != < <= > >= << >>"));
        Assert.AreEqual("DOLLAR QUESTION HASH BANG ARROW", Kinds("$ ? # ! =>"));
        Assert.AreEqual("NAME(a) SLASHSLASH NAME(b)", Kinds("a//b"));
        Assert.AreEqual("NAME(a) BANG EQ NAME(b)", Kinds("a ! = b"));
    }

    [TestMethod]
    public void TestNames()
    {
        Assert.AreEqual("NAME(a-b.c)", Kinds("a-b.c"));
        Assert.AreEqual("NAME(p:local)", Kinds("p:local"));
        Assert.AreEqual("NAME(p) COLON NAME(local)", Kinds("p : local"));
        Assert.AreEqual("NAME(child) COLONCOLON NAME(a)", Kinds("child::a"));
        Assert.AreEqual("DOLLAR NAME(x) ASSIGN INTEGER(1)", Kinds("$x:=1"));
        Assert.AreEqual("NAME(a) COLON INTEGER(1)", Kinds("a:1"));
        Assert.AreEqual("PREFIX_WILDCARD(p)", Kinds("p:*"));
        Assert.AreEqual("LOCAL_WILDCARD(a)", Kinds("*:a"));
        Assert.AreEqual("STAR COLON STAR", Kinds("*:*"));
        Assert.AreEqual("BRACED_NAME({urn:x}a)", Kinds("Q{urn:x}a"));
        Assert.AreEqual("BRACED_NAME({}a)", Kinds("Q{}a"));
        Assert.AreEqual("BRACED_NAME({urn:x y}a)", Kinds("Q{ urn:x \n y }a"));
        Assert.AreEqual("BRACED_WILDCARD({urn:x}*)", Kinds("Q{urn:x}*"));
        Assert.AreEqual("NAME(Q)", Kinds("Q"));
        Assert.AreEqual("NAME(élève)", Kinds("élève"));
        Assert.AreEqual("NAME(a·b)", Kinds("a·b"));
        // Supplementary characters
        Assert.AreEqual("NAME(𐀀x)", Kinds("𐀀x"));
        Assert.IsTrue(XmlNames.IsNCName("a.b-c_d"));
        Assert.IsFalse(XmlNames.IsNCName("1a"));
        Assert.IsFalse(XmlNames.IsNCName("a:b"));
        Assert.IsFalse(XmlNames.IsNCName(""));
        Assert.IsFalse(XmlNames.IsNCNameStartChar(0xB5));
    }

    [TestMethod]
    public void TestNumbers()
    {
        Assert.AreEqual("INTEGER(12)", Kinds("12"));
        Assert.AreEqual("DECIMAL(1.5)", Kinds("1.5"));
        Assert.AreEqual("DECIMAL(.5)", Kinds(".5"));
        Assert.AreEqual("DECIMAL(5.)", Kinds("5."));
        Assert.AreEqual("DOUBLE(1e5)", Kinds("1e5"));
        Assert.AreEqual("DOUBLE(1.5E-3)", Kinds("1.5E-3"));
        Assert.AreEqual("DOUBLE(.5e+2)", Kinds(".5e+2"));
        Assert.AreEqual("INTEGER(1) PLUS INTEGER(2)", Kinds("1+2"));
        Assert.AreEqual("INTEGER(1) MINUS INTEGER(2)", Kinds("1-2"));
        Assert.AreEqual("DOTDOT INTEGER(5)", Kinds("..5"));
    }

    [TestMethod]
    public void TestStringsAndComments()
    {
        Assert.AreEqual("STRING(a'b)", Kinds("'a''b'"));
        Assert.AreEqual("STRING(a\"b)", Kinds("\"a\"\"b\""));
        Assert.AreEqual("STRING(a\"b)", Kinds("'a\"b'"));
        Assert.AreEqual("STRING((: no comment :))", Kinds("'(: no comment :)'"));
        Assert.AreEqual("INTEGER(1) INTEGER(2)", Kinds("1(: a (: b :) c :)2"));
        Assert.AreEqual("", Kinds("(::)"));
        Assert.AreEqual("", Kinds(" \t\r\n"));
    }
}
