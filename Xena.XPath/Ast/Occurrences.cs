// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>What an occurrence indicator accepts (the methods of phoxtrot EOccurrence).</summary>
public static class Occurrences
{
    extension(Occurrence occurrence)
    {
        /// <summary>Gets whether the indicator accepts the empty sequence.</summary>
        /// <returns>Whether it does.</returns>
        public bool AllowsEmpty() => occurrence is Occurrence.ZeroOrOne or Occurrence.ZeroOrMore;

        /// <summary>Gets whether the indicator accepts more than one item.</summary>
        /// <returns>Whether it does.</returns>
        public bool AllowsMany() => occurrence is Occurrence.ZeroOrMore or Occurrence.OneOrMore;
    }
}
