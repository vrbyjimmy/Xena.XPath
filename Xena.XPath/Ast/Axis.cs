// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>The XPath axes.</summary>
public enum Axis
{
    /// <summary>The <c>child</c> axis.</summary>
    Child,
    /// <summary>The <c>descendant</c> axis.</summary>
    Descendant,
    /// <summary>The <c>attribute</c> axis.</summary>
    Attribute,
    /// <summary>The <c>self</c> axis.</summary>
    Self,
    /// <summary>The <c>descendant-or-self</c> axis.</summary>
    DescendantOrSelf,
    /// <summary>The <c>following-sibling</c> axis.</summary>
    FollowingSibling,
    /// <summary>The <c>following</c> axis.</summary>
    Following,
    /// <summary>The <c>namespace</c> axis.</summary>
    Namespace,
    /// <summary>The <c>parent</c> axis.</summary>
    Parent,
    /// <summary>The <c>ancestor</c> axis.</summary>
    Ancestor,
    /// <summary>The <c>preceding-sibling</c> axis.</summary>
    PrecedingSibling,
    /// <summary>The <c>preceding</c> axis.</summary>
    Preceding,
    /// <summary>The <c>ancestor-or-self</c> axis.</summary>
    AncestorOrSelf,
}
