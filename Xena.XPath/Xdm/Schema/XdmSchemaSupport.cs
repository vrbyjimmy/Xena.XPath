// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm.Schema;

/// <summary>
/// Entry point to schema processing (the schema component model and validation of XDM trees), which is the basis of
/// schema-awareness. It is backed by the native validator (<c>Xena.Xsd.XsdSchemaProvider</c> of the optional package
/// Xena.Xsd), loaded by name only if its assembly can be loaded. Without it <see cref="IsAvailable"/> is <c>false</c>.
/// </summary>
public static class XdmSchemaSupport
{
    private const string NativeProviderType = "Xena.Xsd.XsdSchemaProvider, Xena.Xsd";

    private static readonly IXdmSchemaProvider? Provider = LoadNativeProvider();

    /// <summary>Gets a value indicating whether a schema processor is available.</summary>
    public static bool IsAvailable => Provider != null;

    /// <summary>Gets the name of the type of the schema processor, <c>null</c> if none is available.</summary>
    public static string? ProviderName => Provider?.GetType().Name;

    /// <summary>
    /// Compile schema documents into a schema set. The documents they reference are read from local files; for schema
    /// documents you do not trust, use <see cref="Compile(IReadOnlyList{XdmSchemaSource}, bool)"/> with <c>false</c>.
    /// </summary>
    /// <param name="sources">The schema documents. May be empty for the built-in types only.</param>
    /// <returns>The compiled schema set.</returns>
    /// <exception cref="XdmSchemaException">The documents cannot be read or are not a valid schema.</exception>
    /// <exception cref="InvalidOperationException">No schema processor is available.</exception>
    public static IXdmSchemaSet Compile(IReadOnlyList<XdmSchemaSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return GetProvider().Compile(sources);
    }

    /// <summary>Compile schema documents and control what the processor reads on its own (see <see cref="IXdmSchemaProvider"/>).</summary>
    /// <param name="sources">The schema documents. May be empty for the built-in types only.</param>
    /// <param name="readReferencedFiles"><c>true</c> to read referenced documents from local files, <c>false</c> to read none.</param>
    /// <returns>The compiled schema set.</returns>
    /// <exception cref="XdmSchemaException">The documents cannot be read or are not a valid schema.</exception>
    /// <exception cref="InvalidOperationException">No schema processor is available.</exception>
    public static IXdmSchemaSet Compile(IReadOnlyList<XdmSchemaSource> sources, bool readReferencedFiles)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return GetProvider().Compile(sources, readReferencedFiles);
    }

    /// <summary>Gets the schema set of the built-in types only.</summary>
    /// <returns>The schema set.</returns>
    /// <exception cref="InvalidOperationException">No schema processor is available.</exception>
    public static IXdmSchemaSet GetBuiltinSchemaSet()
    {
        try
        {
            return GetProvider().Compile([]);
        }
        catch (XdmSchemaException ex)
        {
            throw new InvalidOperationException("Failed to create the built-in schema set", ex);
        }
    }

    private static IXdmSchemaProvider GetProvider() =>
        Provider ?? throw new InvalidOperationException("Schema processing needs the native validator (the package Xena.Xsd)");

    private static IXdmSchemaProvider? LoadNativeProvider()
    {
        try
        {
            var type = Type.GetType(NativeProviderType, throwOnError: false);
            return type == null ? null : Activator.CreateInstance(type) as IXdmSchemaProvider;
        }
        catch (Exception ex) when (ex is IOException or BadImageFormatException or TypeLoadException or MissingMethodException
                                       or System.Reflection.TargetInvocationException or MemberAccessException)
        {
            return null;
        }
    }
}
