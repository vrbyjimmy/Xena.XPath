// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Collation;

/// <summary>
/// A collation as F&amp;O 3.1 section 5.3 defines it. Besides comparison and
/// collation keys it supports the substring matching of F&amp;O 3.1 section
/// 5.3.1 (fn:contains, fn:starts-with, fn:ends-with, fn:substring-before,
/// fn:substring-after): the default implementations match on collation units
/// by comparing candidate substrings, so characters the collation ignores are
/// neither part of a match nor an obstacle to it.
/// </summary>
public interface ICollation
{
    /// <summary>Get the URI of this collation.</summary>
    string Uri { get; }

    /// <summary>Compare two strings under this collation.</summary>
    int Compare(string left, string right);

    /// <summary>Get the collation key of a string.</summary>
    object GetCollationKey(string value);

    /// <summary>Get the collation key of a string as bytes.</summary>
    byte[] GetCollationKeyBytes(string value)
    {
        return CollationSupport.GetCodepointBytes(value);
    }

    /// <summary>Find the first match of a substring under this collation.</summary>
    int[]? FindSubstring(string value, string search)
    {
        return CollationSupport.FindSubstring(this, value, search, false);
    }

    /// <summary>Check whether a string starts with a prefix under this collation.</summary>
    bool StartsWith(string value, string prefix)
    {
        return CollationSupport.StartsWith(this, value, prefix, false);
    }

    /// <summary>Check whether a string ends with a suffix under this collation.</summary>
    bool EndsWith(string value, string suffix)
    {
        return CollationSupport.EndsWith(this, value, suffix, false);
    }
}
