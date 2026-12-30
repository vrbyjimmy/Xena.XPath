// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>
/// The ID, IDREF and IDREFS attributes that the <c>ATTLIST</c> declarations of the internal DTD subset of a document declare, so that
/// <c>fn:id</c> and <c>fn:idref</c> find them (phoxtrot gets the types from its SAX parser; XmlReader does not report them).
/// </summary>
public sealed class DtdAttributeTypes
{
    private readonly Dictionary<(string Element, string Attribute), XdmIdKind> kinds = [];

    /// <summary>Gets a value indicating whether no ID, IDREF or IDREFS attribute is declared.</summary>
    public bool IsEmpty => this.kinds.Count == 0;

    /// <summary>Reads the attribute list declarations of an internal DTD subset; anything else in it is skipped.</summary>
    /// <param name="internalSubset">The text of the internal subset.</param>
    /// <returns>The declared ID kinds.</returns>
    public static DtdAttributeTypes Parse(string? internalSubset)
    {
        var ret = new DtdAttributeTypes();
        if (string.IsNullOrEmpty(internalSubset))
        {
            return ret;
        }

        var tokens = new List<string>();
        var pos = 0;
        while (true)
        {
            var start = internalSubset.IndexOf("<!ATTLIST", pos, StringComparison.Ordinal);
            if (start < 0)
            {
                break;
            }

            tokens.Clear();
            pos = Tokenize(internalSubset, start + "<!ATTLIST".Length, tokens);
            if (tokens.Count == 0)
            {
                continue;
            }

            var element = tokens[0];
            var i = 1;
            while (i + 1 < tokens.Count)
            {
                var attribute = tokens[i];
                var type = tokens[i + 1];
                i += 2;
                if (type == "NOTATION" && i < tokens.Count)
                {
                    i++;
                }

                // the default: #REQUIRED, #IMPLIED, #FIXED "v" or "v"
                if (i < tokens.Count && tokens[i] == "#FIXED")
                {
                    i += 2;
                }
                else
                {
                    i++;
                }

                var kind = type switch
                {
                    "ID" => XdmIdKind.Id,
                    "IDREF" => XdmIdKind.IdRef,
                    "IDREFS" => XdmIdKind.IdRefs,
                    _ => XdmIdKind.None,
                };
                if (kind != XdmIdKind.None)
                {
                    // the first declaration of an attribute is binding (XML 1.0 section 3.3)
                    ret.kinds.TryAdd((element, attribute), kind);
                }
            }
        }

        return ret;
    }

    /// <summary>Gets the declared ID kind of an attribute.</summary>
    /// <param name="element">The qualified name of the element.</param>
    /// <param name="attribute">The qualified name of the attribute.</param>
    /// <returns>The kind, <see cref="XdmIdKind.None"/> if it is not declared ID, IDREF or IDREFS.</returns>
    public XdmIdKind GetKind(string element, string attribute) => this.kinds.GetValueOrDefault((element, attribute));

    /// <summary>Splits the rest of a declaration up to its closing <c>&gt;</c> into names, quoted values and groups.</summary>
    private static int Tokenize(string text, int pos, List<string> tokens)
    {
        while (pos < text.Length)
        {
            var c = text[pos];
            if (c == '>')
            {
                return pos + 1;
            }

            if (char.IsWhiteSpace(c))
            {
                pos++;
                continue;
            }

            int end;
            if (c is '"' or '\'')
            {
                end = text.IndexOf(c, pos + 1);
                end = end < 0 ? text.Length : end + 1;
            }
            else if (c == '(')
            {
                end = text.IndexOf(')', pos + 1);
                end = end < 0 ? text.Length : end + 1;
            }
            else
            {
                end = pos;
                while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] != '>' && text[end] != '(')
                {
                    end++;
                }
            }

            tokens.Add(text[pos..end]);
            pos = end;
        }

        return pos;
    }
}
