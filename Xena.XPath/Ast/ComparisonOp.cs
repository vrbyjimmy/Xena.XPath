// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>The comparison operators: general, value and node comparisons (phoxtrot EComparisonOp).</summary>
public enum ComparisonOp
{
    /// <summary>=.</summary>
    GeneralEq,

    /// <summary>!=.</summary>
    GeneralNe,

    /// <summary>&lt;.</summary>
    GeneralLt,

    /// <summary>&lt;=.</summary>
    GeneralLe,

    /// <summary>&gt;.</summary>
    GeneralGt,

    /// <summary>&gt;=.</summary>
    GeneralGe,

    /// <summary>eq.</summary>
    ValueEq,

    /// <summary>ne.</summary>
    ValueNe,

    /// <summary>lt.</summary>
    ValueLt,

    /// <summary>le.</summary>
    ValueLe,

    /// <summary>gt.</summary>
    ValueGt,

    /// <summary>ge.</summary>
    ValueGe,

    /// <summary>is.</summary>
    NodeIs,

    /// <summary>&lt;&lt;.</summary>
    NodePrecedes,

    /// <summary>&gt;&gt;.</summary>
    NodeFollows,
}
