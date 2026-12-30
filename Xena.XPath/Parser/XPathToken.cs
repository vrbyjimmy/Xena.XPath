// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Parser;

/// <summary>A single token of an XPath expression.</summary>
public sealed record XPathToken(TokenKind Kind, string Text, string? Uri, int Pos)
{
    public bool IsNCName(string text)
    {
        return Kind == TokenKind.Name && Text.Equals(text);
    }

    public bool IsEQName => Kind == TokenKind.Name || Kind == TokenKind.BracedName;

    public bool IsUnprefixedName => Kind == TokenKind.Name && Text.IndexOf(':') < 0;


    public string DisplayText
    {
        get
        {
            return (Kind) switch
            {
                TokenKind.Eof => "end of expression",
                TokenKind.String => "string literal",
                TokenKind.BracedName => "Q{" + Uri + "}" + Text,
                TokenKind.PrefixWildcard => Text + ":*",
                TokenKind.LocalWildcard => "*:" + Text,
                TokenKind.BracedWildcard => "Q{" + Uri + "}*",
                _ => Text,
            };
        }
    }
}
