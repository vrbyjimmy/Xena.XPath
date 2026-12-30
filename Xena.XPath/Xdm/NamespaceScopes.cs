// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Xml;

namespace Xena.XPath.Xdm;

/// <summary>
/// The namespace declarations in scope while a document is read by names as written (an XML 1.1 document, see
/// <see cref="XdmParser"/>): Namespaces in XML 1.1, an empty URI undeclares a prefix. It also holds the placeholders of the control
/// characters of the document (<see cref="Xml11Text.ToXml10"/>).
/// </summary>
/// <param name="placeholders">The first placeholder of the control characters.</param>
/// <param name="maxCharacters">The most characters of text and attribute values the document may have: the reader of an XML 1.1
/// document expands entities beyond the limit of <see cref="XdmParser"/> (its wrapper does not pass the limit down), so the values
/// are counted here.</param>
internal sealed class NamespaceScopes(char placeholders, long maxCharacters)
{
    private readonly List<Dictionary<string, string>?> scopes = [];
    private long characters;

    /// <summary>Turns the placeholders of the control characters of a text or attribute value back.</summary>
    /// <param name="value">The value read.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XmlException">The values of the document are longer than allowed.</exception>
    public string Restore(string value)
    {
        this.characters += value.Length;
        if (this.characters > maxCharacters)
            throw new XmlException("The document expands to more than " + maxCharacters + " characters of text");
        return Xml11Text.Restore(value, placeholders);
    }

    /// <summary>Opens the scope of an element.</summary>
    public void Push() => this.scopes.Add(null);

    /// <summary>Closes the scope of an element.</summary>
    public void Pop() => this.scopes.RemoveAt(this.scopes.Count - 1);

    /// <summary>Declares (or, with the empty URI, undeclares) a prefix in the scope of the current element.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="uri">The URI.</param>
    public void Declare(string prefix, string uri)
    {
        if (prefix == "xmlns" || (prefix == "xml") != (uri == XdmConstants.NsXml) || (prefix.Length != 0 && uri == XdmConstants.NsXmlns))
        {
            throw new XmlException("The namespace declaration of the prefix '" + prefix + "' as '" + uri + "' is reserved.");
        }

        (this.scopes[^1] ??= [])[prefix] = uri;
    }

    /// <summary>Resolves a name as written to its namespace URI and local name.</summary>
    /// <param name="qualifiedName">The name as written (an element's, or an attribute's with a prefix).</param>
    /// <returns>The URI and the local name.</returns>
    public (string Uri, string LocalName) Resolve(string qualifiedName)
    {
        var colon = qualifiedName.IndexOf(':', StringComparison.Ordinal);
        if (colon != qualifiedName.LastIndexOf(':') || colon == 0 || colon == qualifiedName.Length - 1)
        {
            throw new XmlException("The name '" + qualifiedName + "' is no qualified name.");
        }

        var prefix = colon < 0 ? string.Empty : qualifiedName[..colon];
        var localName = colon < 0 ? qualifiedName : qualifiedName[(colon + 1)..];
        if (prefix == "xml")
        {
            return (XdmConstants.NsXml, localName);
        }

        for (var i = this.scopes.Count - 1; i >= 0; i--)
        {
            if (this.scopes[i] is { } scope && scope.TryGetValue(prefix, out var uri))
            {
                if (uri.Length == 0 && prefix.Length != 0)
                {
                    break;
                }

                return (uri, localName);
            }
        }

        return prefix.Length == 0 ? (string.Empty, localName) : throw new XmlException("The prefix '" + prefix + "' of '" + qualifiedName + "' is not declared.");
    }
}
