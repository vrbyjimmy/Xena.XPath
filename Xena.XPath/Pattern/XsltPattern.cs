// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Pattern;

/// <summary>
/// A compiled XSLT 3.0 pattern (XSLT 3.0 section 5.5): a predicate pattern
/// (<c>.[...]</c>), a type pattern, or a path pattern with unions,
/// intersections and excepts. Implementations are immutable and thread-safe.
/// </summary>
public interface XsltPattern
{
    /// <summary>Get the source text of this pattern.</summary>
    string Source { get; }

    /// <summary>Check if an item matches this pattern.</summary>
    bool Matches(IXdmItem item, DynamicContext ctx);

    /// <summary>
    /// A test on the item alone, without evaluating anything: <c>false</c> means that
    /// <see cref="Matches"/> is <c>false</c> for the item with every
    /// context. <c>true</c> decides nothing.
    /// </summary>
    bool CanMatch(IXdmItem item)
    {
        return true;
    }

    /// <summary>Check if <see cref="Matches"/> includes the test of <see cref="CanMatch"/>.</summary>
    bool IsCanMatchTestedByMatches => false;

    /// <summary>
    /// The names the nodes this pattern matches must have: if every alternative of the pattern (the
    /// operands of top-level unions) is a path whose last step tests an exact element or attribute
    /// name (no wildcard, no kind test, not the namespace axis), every matching node is an element
    /// or attribute with one of these names. A parenthesised union with predicates that are never
    /// read as a position counts as the union of its paths. A host may then take the candidate nodes from a name
    /// index and test only those with <see cref="Matches"/>.
    /// </summary>
    PatternFinalNames? FinalNames => null;

    /// <summary>
    /// The kinds of the nodes this pattern can match: every item it matches is a node of one of these
    /// kinds, so a host may skip the pattern for any other item (a rule index by node kind).
    /// </summary>
    HashSet<XdmNodeKind>? NodeKinds => null;

    /// <summary>
    /// Check whether the pattern is decided by the node kind alone: every alternative is a single
    /// relative step on the child or attribute axis without predicates whose node test accepts every
    /// node of the kinds the step can select (<c>*</c>, <c>node()</c>, <c>text()</c>,
    /// <c>comment()</c>, <c>processing-instruction()</c> without a name, <c>@*</c>,
    /// <c>element()</c> and <c>attribute()</c> without name and type), as in
    /// <c>@*|node()</c>. A host may then answer <see cref="Matches"/> from
    /// <see cref="NodeKinds"/> without matching.
    /// </summary>
    bool IsMatchedByNodeKind => false;

    /// <summary>
    /// The names the parent of a node this pattern matches must have: if every alternative of the
    /// pattern is a path whose last step takes the child or attribute axis (without parentheses) and
    /// whose step before it is a child step with an exact element name test (<c>a/b/*</c>,
    /// <c>a/@*</c>), every matching node is a child or attribute of an element with one of
    /// these names. A host may then test the pattern only for nodes with such a parent.
    /// </summary>
    List<XdmQName>? ParentNames => null;

    /// <summary>Get the default priority of this pattern.</summary>
    double DefaultPriority { get; }

    /// <summary>Get the top-level union alternatives of this pattern.</summary>
    List<XsltPattern> Alternatives { get; }

    /// <summary>
    /// Explain how the pattern is matched: add a <c>pattern</c> node with the source and
    /// default priority to the parent. This implementation knows nothing about the matcher and says
    /// so (<c>matcher="general"</c>).
    /// </summary>
    ExplainNode Explain(ExplainNode parent)
    {
        var ret = parent.AddChild("pattern");
        ret.SetAttribute("source", Source);
        ret.SetAttribute("default-priority", AtomicLexical.FormatDouble(DefaultPriority));
        ret.SetAttribute("matcher", "general");
        return ret;
    }
}
