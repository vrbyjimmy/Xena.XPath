// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>The kind of construct an XPathStreamabilityReason names.</summary>
public enum StreamabilityConstruct
{
    /// <summary>An axis step, named as <code>axis::test</code>.</summary>
    AxisStep,
    /// <summary>The root of the tree (<code>/</code>).</summary>
    Root,
    /// <summary>A static function call or a named function reference, named as <code>name#arity</code>.</summary>
    Function,
    /// <summary>A variable reference, named as <code>$name</code>.</summary>
    Variable,
    /// <summary>A predicate that depends on the position (<code>position()</code>, <code>last()</code>, a number).</summary>
    PositionalPredicate,
    /// <summary>Any other expression, named by its kind (for example <code>for</code> or <code>operator +</code>).</summary>
    Expression
}
