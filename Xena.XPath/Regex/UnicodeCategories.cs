// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;

namespace Xena.XPath.Regex;

/// <summary>
/// The Unicode general categories of the <c>\p{..}</c> regular expression escapes, pinned to Unicode 15.0 by a table of runs
/// (<c>Resources/unicode-15-categories.txt</c>, the table of phoxtrot), so that a regular expression matches the same on every
/// runtime. The regular expressions are built from these categories (<see cref="CodePointSet"/>); the differences to the categories
/// of the running .NET are kept for <see cref="ContainsDifference"/>.
/// </summary>
internal static class UnicodeCategories
{
    private const string Resource = "Xena.XPath.Regex.unicode-15-categories.txt";

    /// <summary>The general category names of XSD regular expressions.</summary>
    private static readonly HashSet<string> Names =
    [
        "L", "Lu", "Ll", "Lt", "Lm", "Lo", "M", "Mn", "Mc", "Me", "N", "Nd", "Nl", "No", "P", "Pc", "Pd", "Ps", "Pe", "Pi", "Pf", "Po",
        "Z", "Zs", "Zl", "Zp", "S", "Sm", "Sc", "Sk", "So", "C", "Cc", "Cf", "Co", "Cn",
    ];

    /// <summary>The two-letter names of the categories of .NET, by <see cref="UnicodeCategory"/>.</summary>
    private static readonly string[] CategoryNames =
    [
        "Lu", "Ll", "Lt", "Lm", "Lo", "Mn", "Mc", "Me", "Nd", "Nl", "No", "Zs", "Zl", "Zp", "Cc", "Cf", "Cs", "Co", "Pc", "Pd", "Ps", "Pe",
        "Pi", "Pf", "Po", "Sm", "Sc", "Sk", "So", "Cn",
    ];

    private static readonly Lazy<Table> Pinned = new(Load);

    /// <summary>Gets the number of code points whose category in the running .NET differs from Unicode 15.0.</summary>
    internal static int DifferenceCount => Pinned.Value.Differences.Length;

    /// <summary>Gets the class expression of a category.</summary>
    /// <param name="name">The category.</param>
    /// <param name="negated">Whether its complement.</param>
    /// <returns>The built-in expression of the category.</returns>
    internal static string GetClassExpression(string name, bool negated)
    {
        if (!Names.Contains(name))
        {
            throw new ArgumentException("Unknown general category '" + name + "'");
        }

        return GetBuiltInExpression(name, negated);
    }

    /// <summary>Gets the built-in class expression of a category.</summary>
    /// <param name="name">The category.</param>
    /// <param name="negated">Whether its complement.</param>
    /// <returns>The expression.</returns>
    internal static string GetBuiltInExpression(string name, bool negated) => (negated ? "\\P{" : "\\p{") + name + "}";

    /// <summary>Gets whether a string has a code point whose category in the running .NET differs from Unicode 15.0.</summary>
    /// <param name="input">The string.</param>
    /// <returns>Whether it has one.</returns>
    internal static bool ContainsDifference(string input)
    {
        var differences = Pinned.Value.Differences;
        if (differences.Length == 0)
        {
            return false;
        }

        var first = differences[0];
        var i = 0;
        while (i < input.Length)
        {
            var c = input[i];

            // Fast path: a char below the first difference that starts no surrogate pair (all of ASCII)
            if (c < first && !char.IsHighSurrogate(c))
            {
                i++;
                continue;
            }

            var codePoint = char.IsHighSurrogate(c) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1])
                ? char.ConvertToUtf32(c, input[i + 1])
                : c;
            if (codePoint >= first && Array.BinarySearch(differences, codePoint) >= 0)
            {
                return true;
            }

            i += codePoint > 0xFFFF ? 2 : 1;
        }

        return false;
    }

    /// <summary>Gets whether a name is a general category of XSD.</summary>
    /// <param name="name">The name.</param>
    /// <returns>Whether it is.</returns>
    internal static bool IsCategory(string name) => Names.Contains(name);

    /// <summary>Gets the two-letter Unicode 15.0 category of a code point.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>The category.</returns>
    internal static string GetCategory(int c)
    {
        var table = Pinned.Value;
        var index = Array.BinarySearch(table.RunStarts, c);
        if (index < 0)
        {
            index = ~index - 1;
        }

        return table.RunCategories[index];
    }

    /// <summary>Gets the two-letter category of a code point in the running .NET.</summary>
    /// <param name="c">The code point.</param>
    /// <returns>The category.</returns>
    internal static string GetRuntimeCategory(int c) => CategoryNames[(int)CharUnicodeInfo.GetUnicodeCategory(c)];

    private static Table Load()
    {
        var starts = new List<int>(4096);
        var categories = new List<string>(4096);
        using (var stream = typeof(UnicodeCategories).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("Resource '" + Resource + "' is missing"))
        using (var reader = new StreamReader(stream, System.Text.Encoding.ASCII))
        {
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                var space = line.IndexOf(' ', StringComparison.Ordinal);
                starts.Add(int.Parse(line.AsSpan(0, space), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                categories.Add(line[(space + 1)..]);
            }
        }

        var runStarts = starts.ToArray();
        var runCategories = categories.ToArray();
        var differences = new List<int>();
        var run = 0;
        for (var c = 0; c <= 0x10FFFF; ++c)
        {
            while (run + 1 < runStarts.Length && runStarts[run + 1] <= c)
            {
                run++;
            }

            if (!runCategories[run].Equals(GetRuntimeCategory(c), StringComparison.Ordinal))
            {
                differences.Add(c);
            }
        }

        return new Table(runStarts, runCategories, differences.ToArray());
    }

    private sealed record Table(int[] RunStarts, string[] RunCategories, int[] Differences);
}
