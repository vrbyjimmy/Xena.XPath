// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>
/// A qualified name: namespace URI, local name and prefix (phoxtrot XdmQName). Two names are equal when their namespace URIs and local
/// names are, whatever their prefixes.
/// </summary>
public sealed class XdmQName : IEquatable<XdmQName>
{
    /// <summary>Initializes a new instance of the <see cref="XdmQName"/> class, checking its components.</summary>
    /// <param name="namespaceUri">The namespace URI, the empty string for no namespace.</param>
    /// <param name="localName">The local part, never empty.</param>
    /// <param name="prefix">The prefix, the empty string for none.</param>
    public XdmQName(string namespaceUri, string localName, string prefix)
    {
        ArgumentNullException.ThrowIfNull(namespaceUri);
        ArgumentException.ThrowIfNullOrEmpty(localName);
        ArgumentNullException.ThrowIfNull(prefix);
        this.NamespaceUri = namespaceUri;
        this.LocalName = localName;
        this.Prefix = prefix;
    }

    /// <summary>Initializes a new instance of the <see cref="XdmQName"/> class without prefix.</summary>
    /// <param name="namespaceUri">The namespace URI, the empty string for no namespace.</param>
    /// <param name="localName">The local part, never empty.</param>
    public XdmQName(string namespaceUri, string localName)
        : this(namespaceUri, localName, string.Empty)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="XdmQName"/> class in no namespace.</summary>
    /// <param name="localName">The local part, never empty.</param>
    public XdmQName(string localName)
        : this(string.Empty, localName, string.Empty)
    {
    }

    /// <summary>Gets the namespace URI, the empty string for no namespace.</summary>
    public string NamespaceUri { get; }

    /// <summary>Gets the local part.</summary>
    public string LocalName { get; }

    /// <summary>Gets the prefix, the empty string for none.</summary>
    public string Prefix { get; }

    /// <summary>
    /// Gets this name with the canonical instances of its strings (<see cref="string.Intern"/>), so that
    /// a name test of an expression and a name of the same strings are decided by identity first. Only
    /// the names of compiled expressions are interned, never those of parsed documents, whose strings
    /// would stay in the pool of the process.
    /// </summary>
    public XdmQName Interned
    {
        get
        {
            var namespaceUri = string.Intern(this.NamespaceUri);
            var localName = string.Intern(this.LocalName);
            var prefix = string.Intern(this.Prefix);
            return ReferenceEquals(namespaceUri, this.NamespaceUri) && ReferenceEquals(localName, this.LocalName) && ReferenceEquals(prefix, this.Prefix)
                ? this
                : new XdmQName(namespaceUri, localName, prefix);
        }
    }

    /// <summary>Gets a value indicating whether the name is in a namespace.</summary>
    public bool HasNamespace => this.NamespaceUri.Length > 0;

    /// <summary>Gets a value indicating whether the name has a prefix.</summary>
    public bool HasPrefix => this.Prefix.Length > 0;

    /// <summary>Gets the name as written in a source document: <c>prefix:local</c> or just <c>local</c>.</summary>
    public string LexicalName => this.Prefix.Length == 0 ? this.LocalName : this.Prefix + ":" + this.LocalName;

    /// <summary>Gets the name in EQName notation <c>Q{uri}local</c> (XPath 3.1 section 3.1.2), just the local part in no namespace.</summary>
    public string EQName => this.NamespaceUri.Length == 0 ? this.LocalName : "Q{" + this.NamespaceUri + "}" + this.LocalName;

    /// <summary>Gets the name in Clark notation <c>{uri}local</c>, just the local part in no namespace.</summary>
    public string ClarkName => this.NamespaceUri.Length == 0 ? this.LocalName : "{" + this.NamespaceUri + "}" + this.LocalName;

    /// <summary>Compares the expanded name, ignoring the prefix.</summary>
    /// <param name="namespaceUri">The namespace URI; <c>null</c> is no namespace.</param>
    /// <param name="localName">The local part; <c>null</c> never matches.</param>
    /// <returns>Whether namespace URI and local part are equal.</returns>
    public bool IsSameName(string? namespaceUri, string? localName)
    {
        return string.Equals(this.NamespaceUri, namespaceUri ?? string.Empty, StringComparison.Ordinal) && string.Equals(this.LocalName, localName, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public bool Equals(XdmQName? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
               && string.Equals(this.LocalName, other.LocalName, StringComparison.Ordinal)
               && string.Equals(this.NamespaceUri, other.NamespaceUri, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return this.Equals(obj as XdmQName);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(StringComparer.Ordinal.GetHashCode(this.NamespaceUri), StringComparer.Ordinal.GetHashCode(this.LocalName));
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return this.EQName;
    }
}
