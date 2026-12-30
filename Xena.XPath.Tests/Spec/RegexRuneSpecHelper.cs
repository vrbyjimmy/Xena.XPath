// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;
using Xena.XPath.Regex;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>rxRunRunes</c>: a pattern compiled through the
/// XPath regular expression entry point, matched (unanchored) against a
/// one-character input.
/// </summary>
sealed class RegexRuneSpecHelper
{
    /// <summary>One pattern, one code point, and whether the pattern matches it.</summary>
    internal sealed record RuneCase(string Pattern, int Cp, bool Want)
    { }

    private static readonly RegexRuneSpecHelper Instance = new RegexRuneSpecHelper();

    private RegexRuneSpecHelper()
    { }

    internal static RuneCase R(string pattern, int cp, bool want)
    {
        return new RuneCase(pattern, cp, want);
    }

    internal static bool Find(string pattern, string flags, string input)
    {
        return XPathRegex.Compile(pattern, flags).Pattern.IsMatch(input);
    }

    internal static void RunRunes(params RuneCase[] cases)
    {
        List<string> errors = new();
        foreach (var @case in cases)
        {
            try
            {
                var got = Find(@case.Pattern, "", new string(char.ConvertFromUtf32(@case.Cp)));
                if (got != @case.Want)
                    errors.Add(@case.Pattern +
                        " matches U+" +
                        @case.Cp.ToString("X4", System.Globalization.CultureInfo.InvariantCulture) +
                        " = " +
                        got +
                        ", want " +
                        @case.Want);
            }
            catch (XPathException ex)
            {
                errors.Add(@case.Pattern + ": unexpected error " + ex.Code + ": " + ex.Message);
            }
        }
        if (errors.Count != 0)
            Assert.Fail(errors.Count + " of " + cases.Length + " cases failed:\n  " + string.Join("\n  ", errors));
    }
}
