// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>Kind of a node test / KindTest.</summary>
public enum NodeTestKind
{
    /// <summary>A name test on the principal node kind of the axis, possibly with wildcards.</summary>
    Name,
    /// <summary><c>node()</c></summary>
    AnyNode,
    /// <summary><c>text()</c></summary>
    Text,
    /// <summary><c>comment()</c></summary>
    Comment,
    /// <summary><c>processing-instruction()</c> with optional target</summary>
    ProcessingInstruction,
    /// <summary><c>element()</c>, <c>element(name)</c>, <c>element(name, type)</c></summary>
    Element,
    /// <summary><c>attribute()</c>, <c>attribute(name)</c>, <c>attribute(name, type)</c></summary>
    Attribute,
    /// <summary><c>document-node()</c> with optional inner element test</summary>
    Document,
    /// <summary><c>namespace-node()</c></summary>
    NamespaceNode,
    /// <summary><c>schema-element(name)</c>; never matches without a schema</summary>
    SchemaElement,
    /// <summary><c>schema-attribute(name)</c>; never matches without a schema</summary>
    SchemaAttribute
}
