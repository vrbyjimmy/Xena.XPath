// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>
/// A SequenceType: an item type with an occurrence indicator, or
/// <c>empty-sequence()</c>.
/// </summary>
public sealed record SeqType(bool Empty, ItemType? ItemType, Occurrence Occurrence, bool ListCast)
{
    /// <summary><c>item()*</c></summary>
    public static readonly SeqType Any = new SeqType(false, ItemType.Item, Occurrence.ZeroOrMore, false);
    /// <summary><c>empty-sequence()</c>, with the occurrence <c>?</c>.</summary>
    public static readonly SeqType EmptySequence = new SeqType(true, null, Occurrence.ZeroOrOne, false);

    /// <summary>Create a sequence type from an item type and an occurrence indicator.</summary>
    public static SeqType Of(ItemType itemType, Occurrence occurrence)
    {
        return new SeqType(false, itemType, occurrence, false);
    }
}
