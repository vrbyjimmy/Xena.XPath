// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm.Schema;

/// <summary>
/// A schema processor. The one behind <see cref="XdmSchemaSupport"/> is the native validator of the package Xena.Xsd,
/// loaded by name and only if its assembly can be loaded.
/// </summary>
public interface IXdmSchemaProvider
{
    /// <summary>Compile schema documents into a schema set.</summary>
    /// <param name="sources">The schema documents. May be empty for the built-in types only.</param>
    /// <returns>The compiled schema set.</returns>
    /// <exception cref="XdmSchemaException">The documents cannot be read or are not a valid schema.</exception>
    IXdmSchemaSet Compile(IReadOnlyList<XdmSchemaSource> sources);

    /// <summary>
    /// Compile schema documents and control what the processor reads on its own. The sources passed here are trusted
    /// and read as given (a source without text from its system ID). The documents they reference (<c>xs:include</c>,
    /// <c>xs:import</c>, <c>xs:redefine</c>, <c>xs:override</c>) are read from local files only if allowed, and never
    /// from the network. The default implementation fails closed: a provider that cannot restrict its reads refuses to
    /// compile non-empty sources without local file access.
    /// </summary>
    /// <param name="sources">The schema documents. May be empty for the built-in types only.</param>
    /// <param name="readReferencedFiles">
    /// <c>true</c> to read referenced documents from local files, <c>false</c> to read none (a reference then contributes
    /// nothing, as an unavailable location does).
    /// </param>
    /// <returns>The compiled schema set.</returns>
    /// <exception cref="XdmSchemaException">The documents cannot be read or are not a valid schema.</exception>
    IXdmSchemaSet Compile(IReadOnlyList<XdmSchemaSource> sources, bool readReferencedFiles)
    {
        if (!readReferencedFiles && sources.Count != 0)
        {
            throw new XdmSchemaException(
                "The schema processor " + this.GetType().Name + " cannot compile without reading referenced documents",
                new NotSupportedException());
        }

        return this.Compile(sources);
    }
}
