// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>The names of the axes and whether they are reverse (the members of phoxtrot EAxis).</summary>
public static class Axes
{
    private static readonly string[] Names =
    [
        "child", "descendant", "attribute", "self", "descendant-or-self", "following-sibling", "following", "namespace", "parent",
        "ancestor", "preceding-sibling", "preceding", "ancestor-or-self",
    ];

    extension(Axis axis)
    {
        /// <summary>Gets the name of the axis as written in XPath.</summary>
        public string Name => Names[(int)axis];

        /// <summary>Gets whether a reverse axis.</summary>
        public bool IsReverse => axis is Axis.Parent or Axis.Ancestor or Axis.PrecedingSibling or Axis.Preceding or Axis.AncestorOrSelf;
    }

    extension(Axis)
    {
        /// <summary>Gets the axis of a name.</summary>
        /// <param name="name">The name.</param>
        /// <returns>The axis, <c>null</c> if none.</returns>
        public static Axis? GetFromName(string? name)
        {
            var index = Array.IndexOf(Names, name);

            return index < 0 ? null : (Axis)index;
        }
    }
}
