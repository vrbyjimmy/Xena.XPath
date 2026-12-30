// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Xdm;
using static Xena.XPath.Ast.IExpr;

namespace Xena.XPath.Parser;

/// <summary>
/// A narrow, purely structural static-emptiness check for axis steps, the part
/// of XPath 3.1's optional Static Typing Feature that this engine implements: a
/// step whose static type is provably <c>empty-sequence()</c> raises
/// XPST0005. It is a port of go-xslt's <c>static_axes.go</c>.
/// <para/>
/// An axis step can sometimes be proven to select nothing from the axis and
/// node-test shape of the preceding steps alone, without schema or data: the
/// attribute axis never selects anything from a document node,
/// <c>self::foo</c> never matches a node a previous step pinned to a
/// different element name, and so on. Every axis not reasoned about below
/// (ancestor, ancestor-or-self, following, preceding, the sibling axes,
/// namespace) and every name test with a wildcard or a prefix degrades to
/// "unknown", which never claims emptiness. The goal is zero false positives.
/// <para/>
/// The check is only applied when
/// isStaticTyping() is set:
/// outside the feature the same construct evaluates to an empty sequence.
/// </summary>
sealed class XPathStaticAxes
{
    /// <summary>The coarse node kind a step may produce.</summary>
    private enum StepKind
    {
        /// <summary>Unknown; never proves emptiness.</summary>
        Any,
        Document,
        Element,
        Attribute,
        Text,
        Comment,
        Pi,
        Namespace
    }

    /// <summary>What is statically known about the nodes a step may produce.</summary>
    private sealed record Shape(StepKind Kind, XdmQName? Name, bool Parentless)
    {
        internal static readonly Shape Unknown = new Shape(StepKind.Any, null, false);
        internal static readonly Shape UnknownParentless = new Shape(StepKind.Any, null, true);
    }

    private static readonly XPathStaticAxes Instance = new XPathStaticAxes();

    private XPathStaticAxes()
    { }

    /// <summary>
    /// The principal node kind for name tests: attribute names on the attribute
    /// axis, namespace names on the namespace axis, element names elsewhere.
    /// </summary>
    private static StepKind PrincipalKind(Axis axis)
    {
        if (axis == Axis.Attribute)
            return StepKind.Attribute;
        if (axis == Axis.Namespace)
            return StepKind.Namespace;
        return StepKind.Element;
    }

    /// <summary>Only document and element nodes can have children.</summary>
    private static bool HasChildrenKind(StepKind kind)
    {
        return kind == StepKind.Document || kind == StepKind.Element;
    }

    private static bool IsKindCompatible(StepKind a, StepKind b)
    {
        return a == StepKind.Any || b == StepKind.Any || a == b;
    }

    private static bool IsNameCompatible(XdmQName? testName, XdmQName? inName)
    {
        return testName == null || inName == null || testName.Equals(inName);
    }

    /// <summary>
    /// The kind and name a step's own axis and node test target, independent of
    /// its input. Schema tests and anything without a safe answer are
    /// EStepKind.ANY; element and attribute kind tests fix the kind, not
    /// the name.
    /// </summary>
    private static Shape TestShapeOf(Axis axis, NodeTest test)
    {
        switch (test.Kind)
        {
            case NodeTestKind.Name:
                {
                    var name = test.Name;
                    var known = !test.AnyName &&
                        !test.AnyNamespace &&
                        !test.AnyLocalName &&
                        name != null &&
                        !name.HasPrefix &&
                        name.LocalName.Length != 0;
                    return new Shape(PrincipalKind(axis), known ? name : null, false);
                }
            case NodeTestKind.Text: return new Shape(StepKind.Text, null, false);
            case NodeTestKind.Comment: return new Shape(StepKind.Comment, null, false);
            case NodeTestKind.ProcessingInstruction: return new Shape(StepKind.Pi, null, false);
            case NodeTestKind.Element: return new Shape(StepKind.Element, null, false);
            case NodeTestKind.Attribute: return new Shape(StepKind.Attribute, null, false);
            case NodeTestKind.Document: return new Shape(StepKind.Document, null, false);
            case NodeTestKind.NamespaceNode: return new Shape(StepKind.Namespace, null, false);
            case NodeTestKind.AnyNode:
            case NodeTestKind.SchemaElement:
            case NodeTestKind.SchemaAttribute: return Shape.Unknown;
        }
        throw new System.Diagnostics.UnreachableException();
    }

    /// <summary>
    /// The shape one axis step produces from its input, or <c>null</c> if
    /// the step is provably empty by structure alone. An imprecise answer
    /// degrades to EStepKind.ANY, which is always safe.
    /// </summary>
    private static Shape? StepResult(Axis axis, NodeTest test, Shape @in)
    {
        var testShape = TestShapeOf(axis, test);
        var testKind = testShape.Kind;
        var testName = testShape.Name;
        switch (axis)
        {
            case Axis.Self:
                {
                    if (@in.Kind == StepKind.Any)
                        return new Shape(testKind, testName, @in.Parentless);
                    if (!IsKindCompatible(testKind, @in.Kind))
                        return null;
                    if (!IsNameCompatible(testName, @in.Name))
                        return null;
                    return new Shape(@in.Kind, testName != null ? testName : @in.Name, @in.Parentless);
                }
            case Axis.Child:
            case Axis.Descendant:
                if (@in.Kind != StepKind.Any && !HasChildrenKind(@in.Kind))
                    return null;
                return new Shape(testKind, testName, false);
            case Axis.DescendantOrSelf:
                {
                    var selfOK = @in.Kind == StepKind.Any ||
                        (IsKindCompatible(testKind, @in.Kind) &&
                        IsNameCompatible(testName, @in.Name));
                    var descOK = @in.Kind == StepKind.Any || HasChildrenKind(@in.Kind);
                    if (!selfOK && !descOK)
                        return null;
                    if (selfOK && !descOK)
                        return new Shape(@in.Kind, testName != null ? testName : @in.Name, @in.Parentless);
                    return new Shape(testKind, testName, false);
                }
            case Axis.Parent:
                if (@in.Kind == StepKind.Document || @in.Parentless)
                    return null;
                return new Shape(testKind, testName, false);
            case Axis.Attribute:
                if (@in.Kind != StepKind.Any && @in.Kind != StepKind.Element)
                    return null;
                return new Shape(StepKind.Attribute, testName, false);
            default:
                // The other axes are deliberately not reasoned about
                return Shape.Unknown;
        }
    }

    private static bool IsParentlessConstructor(IExpr? expr)
    {
        return expr is IExpr.FunctionCallExpr call &&
            call.Name.IsSameName(XdmConstants.NsFn, "parse-xml-fragment");
    }

    /// <summary>
    /// Check the own step chain of a path (not its nested predicates and postfix
    /// expressions, which the caller visits separately).
    /// </summary>
    private static void CheckPath(IExpr.PathExpr path)
    {
        var cur = Shape.Unknown;
        if (path.Start == null && path.Absolute)
        {
            // A rooted path starts at exactly the document node
            cur = new Shape(StepKind.Document, null, false);
        }
        else
            if (IsParentlessConstructor(path.Start))
                cur = Shape.UnknownParentless;

        foreach (var step in path.Steps)
        {
            if (step.Postfix != null)
            {
                // A postfix step is opaque, except a call of fn:parse-xml-fragment
                cur = IsParentlessConstructor(step.Postfix) ? Shape.UnknownParentless : Shape.Unknown;
                continue;
            }
            var axis = step.Axis;
            var test = step.Test;
            if (axis == null || test == null)
            {
                cur = Shape.Unknown;
                continue;
            }
            var @out = StepResult(axis.Value, test, cur);
            if (@out == null)
                throw XPathException.Of("XPST0005", "The " + axis.Value.Name + ":: axis can never select anything here");
            cur = @out;
        }
    }

    /// <summary>
    /// Add the binding expressions of a for, let or quantified expression to the
    /// target list, in source order.
    /// </summary>
    private static void AddBindings(List<IExpr> target, List<IExpr.Binding> bindings)
    {
        foreach (var binding in bindings)
            target.Add(binding.Expr);
    }

    /// <summary>The direct sub-expressions of an expression, in source order.</summary>
    private static List<IExpr> Children(IExpr expr)
    {
        List<IExpr> ret = new();
        switch (expr)
        {
            case IExpr.LiteralExpr e:
                { }
                break;
            case IExpr.VarRefExpr e:
                { }
                break;
            case IExpr.ContextItemExpr e:
                { }
                break;
            case IExpr.PlaceholderExpr e:
                { }
                break;
            case IExpr.NamedFunctionRefExpr e:
                { }
                break;
            case IExpr.FunctionCallExpr e:
                ret.AddRange(e.Args);
                break;
            case IExpr.InlineFunctionExpr e:
                ret.Add(e.Body);
                break;
            case IExpr.DynamicCallExpr e:
                {
                    ret.Add(e.Base);
                    ret.AddRange(e.Args);
                }
                break;
            case IExpr.SequenceExpr e:
                ret.AddRange(e.Items);
                break;
            case IExpr.BinaryExpr e:
                {
                    ret.Add(e.Left);
                    ret.Add(e.Right);
                }
                break;
            case IExpr.UnaryExpr e:
                ret.Add(e.Operand);
                break;
            case IExpr.ComparisonExpr e:
                {
                    ret.Add(e.Left);
                    ret.Add(e.Right);
                }
                break;
            case IExpr.SetExpr e:
                {
                    ret.Add(e.Left);
                    ret.Add(e.Right);
                }
                break;
            case IExpr.RangeExpr e:
                {
                    ret.Add(e.From);
                    ret.Add(e.To);
                }
                break;
            case IExpr.StringConcatExpr e:
                ret.AddRange(e.Parts);
                break;
            case IExpr.IfExpr e:
                {
                    ret.Add(e.Condition);
                    ret.Add(e.ThenExpr);
                    ret.Add(e.ElseExpr);
                }
                break;
            case IExpr.ForExpr e:
                {
                    AddBindings(ret, e.Bindings);
                    ret.Add(e.Body);
                }
                break;
            case IExpr.LetExpr e:
                {
                    AddBindings(ret, e.Bindings);
                    ret.Add(e.Body);
                }
                break;
            case IExpr.QuantifiedExpr e:
                {
                    AddBindings(ret, e.Bindings);
                    ret.Add(e.Satisfies);
                }
                break;
            case IExpr.SimpleMapExpr e:
                ret.AddRange(e.Steps);
                break;
            case IExpr.PathExpr e:
                {
                    if (e.Start != null)
                        ret.Add(e.Start);
                    foreach (var step in e.Steps)
                    {
                        ret.AddRange(step.Predicates);
                        if (step.Postfix != null)
                            ret.Add(step.Postfix);
                    }
                }
                break;
            case IExpr.FilterExpr e:
                {
                    ret.Add(e.Primary);
                    ret.AddRange(e.Predicates);
                }
                break;
            case IExpr.InstanceOfExpr e:
                ret.Add(e.Operand);
                break;
            case IExpr.TreatExpr e:
                ret.Add(e.Operand);
                break;
            case IExpr.CastExpr e:
                ret.Add(e.Operand);
                break;
            case IExpr.MapConstructorExpr e:
                {
                    for (var i = 0; i < e.Keys.Count; ++i)
                    {
                        ret.Add(e.Keys[i]);
                        if (i < e.Values.Count)
                            ret.Add(e.Values[i]);
                    }
                }
                break;
            case IExpr.ArrayConstructorExpr e:
                ret.AddRange(e.Items);
                break;
            case IExpr.LookupExpr e:
                {
                    if (e.Base != null)
                        ret.Add(e.Base);
                    if (e.Key != null)
                        ret.Add(e.Key);
                }
                break;
        }
        return ret;
    }

    /// <summary>
    /// Walk the whole expression tree (iteratively, in source order) and raise
    /// XPST0005 for the first path whose own step chain provably selects nothing.
    /// </summary>
    internal static void CheckStaticEmptyPaths(IExpr root)
    {
        Deque<IExpr> stack = new();
        stack.Push(root);
        while (stack.Count != 0)
        {
            var expr = stack.Pop();
            if (expr is IExpr.PathExpr path)
                CheckPath(path);
            var children = Children(expr);
            for (var i = children.Count - 1; i >= 0; --i)
                stack.Push(children[i]);
        }
    }
}
