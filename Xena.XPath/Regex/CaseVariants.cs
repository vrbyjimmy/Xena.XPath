// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;
namespace Xena.XPath.Regex;

/// <summary>
/// The case variants of a character for the 'i' flag of the XPath regular
/// expression functions (F&amp;O 3.1 section 5.6.2): two characters match
/// case-insensitively if they have the same simple case folding. The folding is
/// derived from the JDK case mappings as <c>lower(upper(c))</c>, with the
/// Turkic dotted and dotless i excluded (Unicode simple case folding leaves
/// both alone). Characters that are not assigned in Unicode 15.0 have no case
/// variants, so that a newer JDK does not add any.
/// </summary>
sealed class CaseVariants
{
    private static readonly int[] None = new int[0];

    private static readonly CaseVariants Instance = new CaseVariants();

    private CaseVariants()
    { }

    /// <summary>
    /// Lazily initialised table of the case variant classes, built on first use
    /// of <c>CaseVariants.GetVariants</c>.
    /// </summary>
    private sealed class Holder
    {
        // For every code point with case variants: all members of its class
        internal static readonly Dictionary<int, int[]> Variants = Build();

        private static int Fold(int c)
        {
            if (c == 0x130 || c == 0x131)
                return c;
            if (c >= 0xD800 && c <= 0xDFFF)
                return c;
            var folded = JavaCharacter.ToString(c).ToUpperInvariant().ToLowerInvariant();
            var ret = Arith.CodePointAt(folded, 0);
            return Arith.CharCount(ret) == folded.Length ? ret : c;
        }

        /// <summary>
        /// Group all code points by their folding: every code point whose folding
        /// differs from itself joins the class of its folding, if neither is
        /// unassigned (<c>Cn</c>) in UnicodeCategories. Runs once
        /// over all code points, on first use of <c>Variants</c>.
        /// </summary>
        private static Dictionary<int, int[]> Build()
        {
            var classes = new Dictionary<int, int[]>();
            for (var c = 0; c <= JavaCharacter.MaxCodePoint; ++c)
            {
                var fold = Fold(c);
                // Only characters of Unicode 15.0, the version of UnicodeCategories,
                // so that the result does not depend on the JDK
                if (fold != c && !"Cn".Equals(UnicodeCategories.GetCategory(c)) &&
                    !"Cn".Equals(UnicodeCategories.GetCategory(fold)))
                {
                    var old = classes.GetValueOrDefault(fold);
                    int[] @new;
                    if (old == null)
                        @new = new int[] { fold, c };
                    else
                    {
                        @new = Arith.CopyOf(old, old.Length + 1);
                        @new[old.Length] = c;
                    }
                    classes[fold] = @new;
                }
            }
            var ret = new Dictionary<int, int[]>();
            foreach (var @class in classes.Values)
                foreach (var c in @class)
                    ret[c] = @class;
            return ret;
        }
    }


    internal static int[] GetVariants(int c)
    {
        return Holder.Variants.GetValueOrDefault(c) ?? None;
    }
}
