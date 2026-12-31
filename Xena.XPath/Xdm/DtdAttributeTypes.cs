// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>
/// The ID, IDREF and IDREFS attributes that the <c>ATTLIST</c> declarations of the DTD of a document declare, so that
/// <c>fn:id</c> and <c>fn:idref</c> find them, and the unparsed entities (<c>ENTITY</c> with <c>NDATA</c>) it declares, for
/// <c>unparsed-entity-uri</c> (phoxtrot gets both from its SAX parser; XmlReader does not report them).
/// </summary>
public sealed class DtdAttributeTypes
{
    private readonly Dictionary<(string Element, string Attribute), XdmIdKind> kinds = [];

    private readonly List<DtdUnparsedEntity> unparsedEntities = [];

    private readonly HashSet<string> entityNames = [];
    private readonly List<string> externalParsedEntities = [];

    private readonly List<string> externalParameterEntities = [];

    private readonly Dictionary<string, bool> elementContent = [];

    /// <summary>Gets the unparsed entities declared, in the order of their declarations (the first of a name is binding).</summary>
    public IReadOnlyList<DtdUnparsedEntity> UnparsedEntities => this.unparsedEntities;

    /// <summary>Gets the names of the external parsed entities (<c>ENTITY</c> with a system identifier and without <c>NDATA</c>).</summary>
    public IReadOnlyList<string> ExternalParsedEntities => this.externalParsedEntities;

    /// <summary>Gets the names of the external parameter entities the DTD declares (<c>&lt;!ENTITY % name SYSTEM ...&gt;</c>).</summary>
    public IReadOnlyList<string> ExternalParameterEntities => this.externalParameterEntities;

    /// <summary>Gets a value indicating whether no ID, IDREF or IDREFS attribute is declared.</summary>
    public bool IsEmpty => this.kinds.Count == 0;

    /// <summary>Reads the attribute list declarations of an internal DTD subset; anything else in it is skipped.</summary>
    /// <param name="internalSubset">The text of the internal subset.</param>
    /// <returns>The declared ID kinds.</returns>
    public static DtdAttributeTypes Parse(string? internalSubset)
    {
        var ret = new DtdAttributeTypes();
        ret.Add(internalSubset, null);
        return ret;
    }

    /// <summary>
    /// Reads the declarations of the internal and the external DTD subset: the internal subset comes first, so its declarations are
    /// binding (XML 1.0 sections 2.8, 3.3 and 4.2).
    /// </summary>
    /// <param name="internalSubset">The text of the internal subset, may be <c>null</c>.</param>
    /// <param name="internalBaseUri">The base URI of the internal subset (the document's), for the system identifiers of its unparsed entities.</param>
    /// <param name="externalSubset">The text of the external subset, may be <c>null</c>.</param>
    /// <param name="externalBaseUri">The URI of the external subset, for the system identifiers of its unparsed entities.</param>
    /// <returns>The declared ID kinds and unparsed entities.</returns>
    public static DtdAttributeTypes Parse(string? internalSubset, string? internalBaseUri, string? externalSubset, string? externalBaseUri)
    {
        var ret = new DtdAttributeTypes();
        ret.Add(internalSubset, internalBaseUri);
        ret.Add(externalSubset, externalBaseUri);
        return ret;
    }

    /// <summary>Resolves a system identifier against a base URI, as the parser reports it; left as it is without a usable base.</summary>
    private static string Resolve(string systemId, string? baseUri)
    {
        if (string.IsNullOrEmpty(baseUri) || !Uri.TryCreate(baseUri, UriKind.Absolute, out var baseAbs))
        {
            return systemId;
        }

        // OriginalString: the system identifier as written (a backslash or space stays), only made absolute
        return Uri.TryCreate(baseAbs, systemId, out var ret) ? ret.OriginalString : systemId;
    }

    private static string Unquote(string token) => token.Length >= 2 && token[0] is '"' or '\'' && token[^1] == token[0] ? token[1..^1] : token;

    /// <summary>The index after a quoted literal or up to a terminator: the end of the text if it never comes.</summary>
    private static int After(string text, int pos, string terminator)
    {
        var end = text.IndexOf(terminator, pos, StringComparison.Ordinal);
        return end < 0 ? text.Length : end + terminator.Length;
    }

    /// <summary>The index after the <c>&gt;</c> that closes a markup declaration, skipping its quoted literals.</summary>
    private static int EndOfDeclaration(string text, int pos)
    {
        while (pos < text.Length)
        {
            var c = text[pos];
            if (c == '>')
            {
                return pos + 1;
            }

            pos = c is '"' or '\'' ? After(text, pos + 1, c.ToString()) : pos + 1;
        }

        return pos;
    }

    /// <summary>The index after the <c>]]&gt;</c> that closes an ignored section (whose <c>&lt;![</c> ends at the index), nested ones too.</summary>
    private static int EndOfIgnoredSection(string text, int pos)
    {
        var depth = 1;
        while (pos < text.Length)
        {
            if (string.CompareOrdinal(text, pos, "<![", 0, 3) == 0)
            {
                depth++;
                pos += 3;
            }
            else if (string.CompareOrdinal(text, pos, "]]>", 0, 3) == 0)
            {
                pos += 3;
                if (--depth == 0)
                {
                    return pos;
                }
            }
            else
            {
                pos++;
            }
        }

        return pos;
    }

    /// <summary>
    /// Reads a subset in one pass: comments, processing instructions and quoted literals are skipped, an IGNORE section is skipped,
    /// an INCLUDE section is read. A section whose keyword is a parameter entity reference can be either: its declarations are not
    /// read (none is taken that may be ignored), and its element types count as unknown (no element content).
    /// </summary>
    private void Add(string? subset, string? baseUri)
    {
        if (string.IsNullOrEmpty(subset))
        {
            return;
        }

        // for each open conditional section whether its keyword is unknown
        var sections = new Stack<bool>();
        var unknown = 0;
        var tokens = new List<string>();
        var pos = 0;
        while (pos < subset.Length)
        {
            var c = subset[pos];
            if (c != '<' && c != ']')
            {
                pos++;
                continue;
            }

            if (string.CompareOrdinal(subset, pos, "<!--", 0, 4) == 0)
            {
                pos = After(subset, pos + 4, "-->");
            }
            else if (string.CompareOrdinal(subset, pos, "<?", 0, 2) == 0)
            {
                pos = After(subset, pos + 2, "?>");
            }
            else if (string.CompareOrdinal(subset, pos, "<![", 0, 3) == 0)
            {
                var open = subset.IndexOf('[', pos + 3);
                if (open < 0)
                {
                    break;
                }

                var keyword = subset[(pos + 3)..open].Trim();
                pos = open + 1;
                if (keyword == "IGNORE")
                {
                    pos = EndOfIgnoredSection(subset, pos);
                }
                else
                {
                    var isUnknown = keyword != "INCLUDE";
                    sections.Push(isUnknown);
                    unknown += isUnknown ? 1 : 0;
                }
            }
            else if (string.CompareOrdinal(subset, pos, "]]>", 0, 3) == 0)
            {
                pos += 3;
                if (sections.TryPop(out var wasUnknown) && wasUnknown)
                {
                    unknown--;
                }
            }
            else if (string.CompareOrdinal(subset, pos, "<!", 0, 2) == 0)
            {
                var keywordEnd = pos + 2;
                while (keywordEnd < subset.Length && char.IsAsciiLetterUpper(subset[keywordEnd]))
                {
                    keywordEnd++;
                }

                var keyword = subset[(pos + 2)..keywordEnd];
                var end = EndOfDeclaration(subset, keywordEnd);
                tokens.Clear();
                Tokenize(subset[keywordEnd..end], 0, tokens);
                switch (keyword)
                {
                    case "ENTITY" when unknown == 0:
                        this.AddEntity(tokens, baseUri);
                        break;
                    case "ATTLIST" when unknown == 0:
                        this.AddAttributes(tokens);
                        break;
                    case "ELEMENT":
                        this.AddElement(subset[keywordEnd..end].TrimEnd('>'), unknown != 0);
                        break;
                }

                pos = end;
            }
            else
            {
                pos++;
            }
        }
    }

    /// <summary>An entity declaration: <c>name SYSTEM "s" [NDATA n]</c>, <c>name PUBLIC "p" "s" [NDATA n]</c> or <c>name "value"</c>.</summary>
    private void AddEntity(List<string> tokens, string? baseUri)
    {
        // parameter entities (% name) are no unparsed entities and do not bind a general entity name; an external one is noted
        if (tokens.Count < 2 || tokens[0] == "%")
        {
            if (tokens.Count >= 4 && tokens[0] == "%" && (tokens[2] == "SYSTEM" || tokens[2] == "PUBLIC"))
            {
                this.externalParameterEntities.Add(tokens[1]);
            }

            return;
        }

        var name = tokens[0];

        // the first declaration of an entity is binding (XML 1.0 section 4.2), a parsed one too
        if (!this.entityNames.Add(name))
        {
            return;
        }

        string? publicId = null;
        string systemId;
        int next;
        if (tokens[1] == "SYSTEM" && tokens.Count >= 3)
        {
            systemId = Unquote(tokens[2]);
            next = 3;
        }
        else if (tokens[1] == "PUBLIC" && tokens.Count >= 4)
        {
            publicId = Unquote(tokens[2]);
            systemId = Unquote(tokens[3]);
            next = 4;
        }
        else
        {
            return;
        }

        if (next + 1 < tokens.Count && tokens[next] == "NDATA")
        {
            this.unparsedEntities.Add(new DtdUnparsedEntity(name, Resolve(systemId, baseUri), publicId));
        }
        else
        {
            this.externalParsedEntities.Add(name);
        }
    }

    /// <summary>An attribute list declaration: the element, then name, type (NOTATION with its group) and default of each attribute.</summary>
    private void AddAttributes(List<string> tokens)
    {
        if (tokens.Count == 0)
        {
            return;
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
                this.kinds.TryAdd((element, attribute), kind);
            }
        }
    }

    /// <summary>An element type declaration: whether it has element content (the first declaration counts).</summary>
    private void AddElement(string declaration, bool unknown)
    {
        declaration = declaration.Trim();
        var nameEnd = 0;
        while (nameEnd < declaration.Length && !char.IsWhiteSpace(declaration[nameEnd]) && declaration[nameEnd] != '(')
        {
            nameEnd++;
        }

        var name = declaration[..nameEnd];
        var spec = declaration[nameEnd..].Trim();

        // a parameter entity in the content specification, or a section that may be ignored, leaves it unknown: no element content
        var isElementContent = !unknown && spec.StartsWith('(') && !spec.Contains("#PCDATA", StringComparison.Ordinal) && !spec.Contains('%');
        if (name.Length != 0)
        {
            this.elementContent.TryAdd(name, isElementContent);
        }
    }

    /// <summary>
    /// Gets whether the DTD declares an element type with element content (children only, no <c>#PCDATA</c>, not <c>EMPTY</c> or
    /// <c>ANY</c>): whitespace in it is element content whitespace.
    /// </summary>
    /// <param name="element">The qualified name of the element.</param>
    /// <returns>Whether its content is element content.</returns>
    public bool IsElementContent(string element) => this.elementContent.Count != 0 && this.elementContent.GetValueOrDefault(element);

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
