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

    private readonly Dictionary<string, bool> elementContent = [];

    /// <summary>Gets the unparsed entities declared, in the order of their declarations (the first of a name is binding).</summary>
    public IReadOnlyList<DtdUnparsedEntity> UnparsedEntities => this.unparsedEntities;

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

    /// <summary>Reads the unparsed entity declarations of a subset: <c>&lt;!ENTITY name SYSTEM "s" NDATA n&gt;</c> or <c>PUBLIC "p" "s"</c>.</summary>
    private void AddEntities(string subset, string? baseUri)
    {
        var tokens = new List<string>();
        var pos = 0;
        while (true)
        {
            var start = IndexOfDeclaration(subset, "<!ENTITY", pos);
            if (start < 0)
            {
                break;
            }

            tokens.Clear();
            pos = Tokenize(subset, start + "<!ENTITY".Length, tokens);

            // parameter entities (% name) are no unparsed entities
            if (tokens.Count < 4 || tokens[0] == "%")
            {
                continue;
            }

            var name = tokens[0];
            string? publicId = null;
            string systemId;
            int next;
            if (tokens[1] == "SYSTEM")
            {
                systemId = Unquote(tokens[2]);
                next = 3;
            }
            else if (tokens[1] == "PUBLIC" && tokens.Count >= 5)
            {
                publicId = Unquote(tokens[2]);
                systemId = Unquote(tokens[3]);
                next = 4;
            }
            else
            {
                // an internal (parsed) entity; it still binds its name
                this.entityNames.Add(name);
                continue;
            }

            if (!this.entityNames.Add(name))
            {
                // the first declaration of an entity is binding (XML 1.0 section 4.2)
                continue;
            }

            if (next + 1 < tokens.Count && tokens[next] == "NDATA")
            {
                this.unparsedEntities.Add(new DtdUnparsedEntity(name, Resolve(systemId, baseUri), publicId));
            }
        }
    }

    private static string Unquote(string token) => token.Length >= 2 && token[0] is '"' or '\'' && token[^1] == token[0] ? token[1..^1] : token;

    /// <summary>The next declaration of a kind outside comments and processing instructions.</summary>
    private static int IndexOfDeclaration(string subset, string keyword, int pos)
    {
        while (true)
        {
            var start = subset.IndexOf(keyword, pos, StringComparison.Ordinal);
            if (start < 0)
            {
                return -1;
            }

            var comment = subset.LastIndexOf("<!--", start, StringComparison.Ordinal);
            if (comment >= 0 && subset.IndexOf("-->", comment, StringComparison.Ordinal) is var end && (end < 0 || end > start))
            {
                pos = end < 0 ? subset.Length : end + 3;
                continue;
            }

            return start;
        }
    }

    private void Add(string? subset, string? baseUri)
    {
        if (string.IsNullOrEmpty(subset))
        {
            return;
        }

        this.AddEntities(subset, baseUri);
        this.AddElements(subset);
        var tokens = new List<string>();
        var pos = 0;
        while (true)
        {
            var start = IndexOfDeclaration(subset, "<!ATTLIST", pos);
            if (start < 0)
            {
                break;
            }

            tokens.Clear();
            pos = Tokenize(subset, start + "<!ATTLIST".Length, tokens);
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
                    this.kinds.TryAdd((element, attribute), kind);
                }
            }
        }
    }

    /// <summary>
    /// Gets whether the DTD declares an element type with element content (children only, no <c>#PCDATA</c>, not <c>EMPTY</c> or
    /// <c>ANY</c>): whitespace in it is element content whitespace.
    /// </summary>
    /// <param name="element">The qualified name of the element.</param>
    /// <returns>Whether its content is element content.</returns>
    public bool IsElementContent(string element) => this.elementContent.Count != 0 && this.elementContent.GetValueOrDefault(element);

    /// <summary>Reads the element type declarations of a subset: whether each has element content (the first declaration counts).</summary>
    private void AddElements(string subset)
    {
        var pos = 0;
        while (true)
        {
            var start = IndexOfDeclaration(subset, "<!ELEMENT", pos);
            if (start < 0)
            {
                break;
            }

            var end = subset.IndexOf('>', start);
            if (end < 0)
            {
                break;
            }

            pos = end + 1;
            var declaration = subset[(start + "<!ELEMENT".Length)..end].Trim();
            var nameEnd = 0;
            while (nameEnd < declaration.Length && !char.IsWhiteSpace(declaration[nameEnd]) && declaration[nameEnd] != '(')
            {
                nameEnd++;
            }

            var name = declaration[..nameEnd];
            var spec = declaration[nameEnd..].Trim();

            // a parameter entity in the content specification leaves it unknown: no element content then
            var isElementContent = spec.StartsWith('(') && !spec.Contains("#PCDATA", StringComparison.Ordinal) && !spec.Contains('%');
            if (name.Length != 0)
            {
                this.elementContent.TryAdd(name, isElementContent);
            }
        }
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
