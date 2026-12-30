// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Tests;

/// <summary>The texts Java gives values in the expectations of the phoxtrot tests.</summary>
internal static class JavaText
{
    /// <summary>The name of a Java enum constant (<c>GeneralGt</c> becomes <c>GENERAL_GT</c>).</summary>
    internal static string EnumName(Enum value)
    {
        var name = value.ToString();
        var sb = new StringBuilder();
        for (var i = 0; i < name.Length; ++i)
        {
            if (i > 0 && char.IsUpper(name[i]) && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1])))
                sb.Append('_');
            sb.Append(char.ToUpperInvariant(name[i]));
        }
        return sb.ToString();
    }

    /// <summary>A list as Java's <c>AbstractCollection.toString</c> writes it: <c>[a, b]</c>.</summary>
    internal static string List<T>(IEnumerable<T> items) => "[" + string.Join(", ", items) + "]";
}
