// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Ast;
using Xena.XPath.Xdm;

namespace Xena.XPath.Streaming;

/// <summary>
/// The burst analysis of an expression: can it be evaluated on a buffered copy of the subtree of the context node that
/// keeps the context node's place in the document (as after <code>copy-of (.)</code> in a streamed run)? Unlike the
/// posture and sweep analysis of XSLT 3.0 section 19 (XPathStreamability) this is no rule of the specification,
/// but the question a validator asks that buffers one element at a time:
/// <ul>
/// <li>The context node, its attributes and every node below it can be read in any way: any number of reads, any
/// downward axis, the sibling axes below the context node, predicates, variables.</li>
/// <li>The ancestors of the context node and their attributes are available as in streaming: name, attributes and
/// further ancestors, but neither their string value nor their other children. The root (<code>/</code>) is one of
/// them, and its child element, the document element, too (the context node is assumed to be no document node).</li>
/// <li>Everything else of the document is not available: <code>fn:root</code>, other children of the root and any
/// descendant step from it (<code>//</code>), downward or sideways steps from an ancestor, the sibling,
/// <code>preceding</code> and <code>following</code> axes from the context node, <code>preceding</code>/
/// <code>following</code> from anywhere, <code>fn:id</code>, <code>fn:idref</code>, <code>fn:element-with-id</code> and
/// <code>fn:key</code> without a third argument within the subtree.</li>
/// <li>Variables declared as subtree variables hold nodes of the subtree; variables declared as external node variables
/// hold nodes outside it, which may be compared and atomised but not navigated from; any other variable is a grounded
/// value (atomic values or nodes of other documents), as are the results of <code>fn:doc</code>,
/// <code>fn:document</code> and <code>fn:collection</code>.</li>
/// <li>The result of the expression must not contain ancestors, as the host may atomise it.</li>
/// </ul>
/// The analysis tracks for every expression which of these regions its nodes can come from, and fails closed: an
/// unknown function, a node passed where a function may navigate from it, or a function item that may return nodes is
/// not burst. Function calls are classified with the usages of section 19.8.9 (absorption reads the subtree,
/// inspection only properties, transmission passes the nodes on, navigation fails for any node of the document).
/// <para/>
/// The walk is recursive, at most XPathStreamability.MAX_DEPTH expressions deep; a deeper expression is not
/// burst.
/// </summary>
public sealed class XPathBurstAnalysis
{
    /// <summary>
    /// The construct that leaves the subtree: an axis step (<code>step</code> set), or an expression - an absolute path
    /// for the root, a function call, a variable reference, an inline function. Both are <code>null</code> if the
    /// expression is nested too deeply to be analysed.
    /// </summary>
    public sealed record BurstFailure(IExpr? Expression, IExpr.StepExpr? Step)
    {}

    /// <summary>The context node.</summary>
    private const int Self = 1;
    /// <summary>The nodes strictly below the context node, and the attributes and namespaces of the subtree.</summary>
    private const int Below = 2;
    /// <summary>The ancestors of the context node.</summary>
    private const int Ancestor = 4;
    /// <summary>The attributes and namespaces of the ancestors.</summary>
    private const int AncestorAttr = 8;
    /// <summary>Nodes outside the subtree from an external node variable.</summary>
    private const int External = 16;
    /// <summary>The root of the document (<code>/</code>), an ancestor whose child element is one too.</summary>
    private const int Root = 32;
    private static readonly int Subtree = Self | Below;
    /// <summary>The regions whose introduction is no failure itself, so a later failure names where they came from.</summary>
    private static readonly int Sourced = Ancestor | AncestorAttr | External | Root;

    /// <summary>
    /// The regions the nodes of a value can come from (0 for values without nodes of the document) and the construct
    /// that introduced the first of the .SOURCED ones.
    /// </summary>
    private sealed record Region(int Flags, BurstFailure? Source)
    {
        internal static readonly Region None = new Region(0, null);

        internal bool IsNone => Flags == 0;

        internal Region GetUnion(Region other)
        {
            if (other.Flags == 0)
                return this;
            if (Flags == 0)
                return other;
            return new Region(Flags | other.Flags, Source != null ? Source : other.Source);
        }
    }

    /// <summary>What a local variable binding shadowed, to restore it when the binding goes out of scope.</summary>
    private sealed record Shadowed(XdmQName Name, Region? Previous, bool Bound)
    {}

    /// <summary>Thrown at the first construct that is not burst.</summary>
    private sealed class BurstFailureException : Exception
    {
        internal readonly BurstFailure failure;

        internal BurstFailureException(BurstFailure failure)
            : base("Not burst")
        {
            this.failure = failure;
        }
    }

    private readonly HashSet<XdmQName> subtreeVariables;
    private readonly HashSet<XdmQName> externalVariables;
    private readonly StreamFunctionResolver? resolver;
    /// <summary>The local variables in scope; NONE shadows a declared variable of the same name.</summary>
    private readonly Dictionary<XdmQName, Region> locals = new();
    private int depth;

    private XPathBurstAnalysis(HashSet<XdmQName> subtreeVariables, HashSet<XdmQName> externalVariables, StreamFunctionResolver? resolver)
    {
        this.subtreeVariables = subtreeVariables;
        this.externalVariables = externalVariables;
        this.resolver = resolver;
    }

    private static BurstFailureException Fail(IExpr expr)
    {
        return new BurstFailureException(new BurstFailure(expr, null));
    }


    private static BurstFailureException FailFrom(Region region, int badFlags, BurstFailure fallback)
    {
        if ((badFlags & Sourced) != 0 && region.Source != null)
            return new BurstFailureException(region.Source);
        return new BurstFailureException(fallback);
    }

    /// <summary>Apply an operand usage to a value.</summary>
    private static Region Use(Region region, StreamUsage usage, IExpr construct)
    {
        int bad = (usage) switch
        {
            StreamUsage.Inspection or StreamUsage.Transmission => 0,
            // The string value of an ancestor needs its whole subtree
            StreamUsage.Absorption => region.Flags & (Ancestor | Root),
            // A node of the document may be navigated from in any direction
            StreamUsage.Navigation => region.Flags,
            _ => throw new InvalidOperationException("Unknown value"),
        };
        if (bad != 0)
            throw FailFrom(region, bad, new BurstFailure(construct, null));
        return usage == StreamUsage.Transmission ? region : Region.None;
    }

    private static int GetAxisFlags(int from, IExpr.StepExpr step)
    {
        int ret = 0;
        if ((from & Self) != 0)
        {
            int n = (step.Axis) switch
            {
                Axis.Self => Self,
                    Axis.Child or Axis.Descendant or Axis.Attribute or Axis.Namespace => Below,
                    Axis.DescendantOrSelf => Subtree,
                    Axis.Parent or Axis.Ancestor => Ancestor,
                    Axis.AncestorOrSelf => Self | Ancestor,
                    Axis.FollowingSibling or Axis.PrecedingSibling or Axis.Following or Axis.Preceding => -1,
                _ => throw new InvalidOperationException("Unknown value"),
            };
            if (n < 0)
                return -1;
            ret |= n;
        }
        if ((from & Below) != 0)
        {
            int n = (step.Axis) switch
            {
                // The siblings of a node strictly below the context node are children of a node of the subtree
                Axis.Self or Axis.Child or Axis.Descendant or Axis.Attribute or Axis.Namespace or Axis.DescendantOrSelf or Axis.FollowingSibling or Axis.PrecedingSibling => Below,
                    Axis.Parent => Subtree,
                    Axis.Ancestor or Axis.AncestorOrSelf => Subtree | Ancestor,
                    Axis.Following or Axis.Preceding => -1,
                _ => throw new InvalidOperationException("Unknown value"),
            };
            if (n < 0)
                return -1;
            ret |= n;
        }
        if ((from & Ancestor) != 0)
        {
            int n = (step.Axis) switch
            {
                Axis.Self or Axis.Parent or Axis.Ancestor or Axis.AncestorOrSelf => Ancestor,
                    Axis.Attribute or Axis.Namespace => AncestorAttr,
                    Axis.Child or Axis.Descendant or Axis.DescendantOrSelf or Axis.FollowingSibling or Axis.PrecedingSibling or Axis.Following or Axis.Preceding => -1,
                _ => throw new InvalidOperationException("Unknown value"),
            };
            if (n < 0)
                return -1;
            ret |= n;
        }
        if ((from & AncestorAttr) != 0)
        {
            int n = (step.Axis) switch
            {
                Axis.Self or Axis.DescendantOrSelf => AncestorAttr,
                    Axis.Parent or Axis.Ancestor => Ancestor,
                    Axis.AncestorOrSelf => Ancestor | AncestorAttr,
                // An attribute has no children, attributes or siblings
                Axis.Child or Axis.Descendant or Axis.Attribute or Axis.Namespace or Axis.FollowingSibling or Axis.PrecedingSibling => 0,
                    Axis.Following or Axis.Preceding => -1,
                _ => throw new InvalidOperationException("Unknown value"),
            };
            if (n < 0)
                return -1;
            ret |= n;
        }
        if ((from & Root) != 0)
        {
            int n = (step.Axis) switch
            {
                Axis.Self or Axis.AncestorOrSelf => Root,
                // The document element, an ancestor-or-self of the context node; a comment or processing instruction after it
                // has not been read
                Axis.Child => step.Test != null &&
                    (step.Test.Kind == NodeTestKind.Name ||
                    step.Test.Kind == NodeTestKind.Element) ? Ancestor : -1,
                // A document node has no parent, attributes or siblings
                Axis.Parent or Axis.Ancestor or Axis.Attribute or Axis.Namespace or Axis.FollowingSibling or Axis.PrecedingSibling => 0,
                    Axis.Descendant or Axis.DescendantOrSelf or Axis.Following or Axis.Preceding => -1,
                _ => throw new InvalidOperationException("Unknown value"),
            };
            if (n < 0)
                return -1;
            ret |= n;
        }
        if ((from & External) != 0)
        {
            // An external node may be compared, but not navigated from
            if (step.Axis != Axis.Self)
                return -1;
            ret |= External;
        }
        return ret;
    }

    private static Region AxisStep(Region from, IExpr.StepExpr step)
    {
        int flags = GetAxisFlags(from.Flags, step);
        if (flags < 0)
        {
            // Name the construct that brought in an ancestor or external node, unless the step fails from the subtree
            int withoutSourced = GetAxisFlags(from.Flags & ~Sourced, step);
            throw FailFrom(from, withoutSourced < 0 ? 0 : Sourced, new BurstFailure(null, step));
        }
        var source = from.Source;
        if (source == null && (flags & Sourced) != 0)
            source = new BurstFailure(null, step);
        return new Region(flags, (flags & Sourced) != 0 ? source : null);
    }

    private void PredicatesImpl(List<IExpr> predicates, Region context)
    {
        // A predicate is a position or an effective boolean value: an inspection
        foreach (var predicate in predicates)
            ExprImpl(predicate, context);
    }

    private Region Path(IExpr. PathExpr path, Region context)
    {
        Region cur;
        if (path.Start != null)
            cur = ExprImpl(path.Start, context);
        else
            if (path.Absolute)
            {
                // The root of the document of the context node
                cur = new Region(Root, new BurstFailure(path, null));
            }
            else
                cur = context;
        foreach (var step in path.Steps)
        {
            if (step.Postfix != null)
                cur = ExprImpl(step.Postfix, cur);
            else
                cur = AxisStep(cur, step);
            PredicatesImpl(step.Predicates, cur);
        }
        return cur;
    }

    /// <summary>Bind a local variable and remember what it shadowed.</summary>
    private void BindOne(XdmQName name, Region region, List<Shadowed> shadowed)
    {
        shadowed.Add(new Shadowed(name, this.locals.GetValueOrDefault(name), this.locals.ContainsKey(name)));
        this.locals[name] = region;
    }

    /// <summary>Bind the variables of a for, let or quantified expression one after the other and remember what they shadowed.</summary>
    private void Bind(List<IExpr.Binding> bindings, Region context, List<Shadowed> shadowed)
    {
        foreach (var binding in bindings)
        {
            BindOne(binding.Name, ExprImpl(binding.Expr, context), shadowed);
        }
    }

    private void Unbind(List<Shadowed> shadowed)
    {
        for (int i = shadowed.Count - 1; i >= 0; --i)
        {
            Shadowed entry = shadowed[i];
            if (entry.Bound)
                this.locals[entry.Name] = entry.Previous!;
            else
                this.locals.Remove(entry.Name);
        }
    }

    private Region Variable(IExpr. VarRefExpr @ref)
    {
        XdmQName name = @ref.Name;
        if (this.locals.TryGetValue(name, out var local))
            return local;
        if (this.subtreeVariables.Contains(name))
            return new Region(Subtree, null);
        if (this.externalVariables.Contains(name))
            return new Region(External, new BurstFailure(@ref, null));
        return Region.None;
    }

    /// <summary>
    /// A call of a function declared with a streamability category (XSLT 3.0 section 19.8.5): the category says what the
    /// function does with its first argument, the other arguments have their type-determined usage.
    /// </summary>
    private Region DeclaredCall(IExpr. FunctionCallExpr call, StreamFunctionSignature sig, Region context)
    {
        List<IExpr> args = call.Args;
        Region ret = Region.None;
        for (int i = 0; i < args.Count; ++i)
        {
            Region arg = ExprImpl(args[i], context);
            if (i > 0 || sig.Category == StreamFunctionCategory.Unclassified)
            {
                Use(arg, sig.GetUsage(i), call);
                continue;
            }
            switch (sig.Category)
            {
                case StreamFunctionCategory.Absorbing : Use(arg, StreamUsage.Absorption, call);
break;
                case StreamFunctionCategory.Inspection : Use(arg, StreamUsage.Inspection, call);
break;
                case StreamFunctionCategory.Filter : ret = arg;
break;
                case StreamFunctionCategory.ShallowDescent:
case StreamFunctionCategory.DeepDescent :
                {
                    int bad = arg.Flags & (Ancestor | External | Root);
                    if (bad != 0)
                        throw FailFrom(arg, bad, new BurstFailure(call, null));
                    // The descendants of an attribute are none
                    if ((arg.Flags & Subtree) != 0)
                        ret = new Region(Below, null);
                }
break;
                case StreamFunctionCategory.Ascent :
                {
                    if ((arg.Flags & External) != 0)
                        throw FailFrom(arg, External, new BurstFailure(call, null));
                    int flags = 0;
                    if ((arg.Flags & Below) != 0)
                        flags |= Subtree | Ancestor;
                    if ((arg.Flags & (Self | Ancestor | AncestorAttr | Root)) != 0)
                        flags |= Ancestor;
                    if (flags != 0)
                        ret = new Region(flags, arg.Source != null ? arg.Source : new BurstFailure(call, null));
                }
break;
                default : throw Fail(call);
            }
        }
        return ret;
    }

    /// <summary>Static function calls.</summary>
    private Region FunctionCall(IExpr. FunctionCallExpr call, Region context)
    {
        XdmQName name = call.Name;
        List<IExpr> written = call.Args;
        int arity = written.Count;

        if (this.resolver != null && !XdmConstants.NsFn.Equals(name.NamespaceUri))
        {
            var sig = this.resolver(name, arity);
            if (sig != null)
                return DeclaredCall(call, sig, context);
        }

        bool partial = false;
        foreach (var arg in written)
            if (arg is IExpr.PlaceholderExpr)
                partial = true;
        if (partial)
        {
            // A partial application returns a function item: its captured focus and arguments must hold no nodes of the
            // document, as the result of its later call is not tracked
            if (XPathStreamability.IsFocusDependent(name, arity) && !context.IsNone)
                throw Fail(call);
            foreach (var arg in written)
                if (!(arg is IExpr.PlaceholderExpr))
                    Use(ExprImpl(arg, context), StreamUsage.Navigation, call);
            return Region.None;
        }

        var nameText = XPathStreamability.GetBuiltinName(name);
        if (nameText == null)
        {
            // Fail closed: an unknown function may do anything with a node of the document
            throw Fail(call);
        }

        switch (nameText)
        {
            case "fn:key":
            {
                // Only the form with a third argument within the subtree searches the subtree; the others search the whole
                // document
                if (arity != 3)
                    throw Fail(call);
                Use(ExprImpl(written[0], context), StreamUsage.Absorption, call);
                Use(ExprImpl(written[1], context), StreamUsage.Absorption, call);
                Region top = ExprImpl(written[2], context);
                int bad = top.Flags & ~Subtree;
                if (bad != 0)
                    throw FailFrom(top, bad, new BurstFailure(call, null));
                return top.IsNone ? Region.None : new Region(Subtree, null);
            }
            case "fn:id":
            case "fn:idref":
            case "fn:element-with-id":
            case "fn:root":
            {
                // They reach the whole document of their node argument, which must be another document
                List<IExpr> rootArgs = XPathStreamability.GetArgumentsWithDefault(nameText, written);
                if ((rootArgs.Count == 0))
                    throw Fail(call);
                for (int i = 0; i < rootArgs.Count - 1; ++i)
                    Use(ExprImpl(rootArgs[i], context), StreamUsage.Absorption, call);
                if (!ExprImpl(rootArgs[rootArgs.Count - 1], context).IsNone)
                    throw Fail(call);
                return Region.None;
            }
            case "fn:position":
            case "fn:last":
            case "fn:current-grouping-key":
            case "fn:current-merge-key":
                // Numbers and atomic values of the focus or the host
                if (arity == 0)
                    return Region.None;
                break;
            case "fn:current":
                // The context item of the outermost expression
                return new Region(Self, null);
            case "fn:unparsed-entity-uri":
            case "fn:unparsed-entity-public-id":
                // The short form reads the unparsed entities of the document, which the DTD declares before the context node
                if (arity == 1)
                {
                    Use(ExprImpl(written[0], context), StreamUsage.Absorption, call);
                    return Region.None;
                }
                break;
            case "fn:current-group":
            case "fn:current-merge-group":
            case "fn:accumulator-before":
            case "fn:accumulator-after":
                // Values the host computes from the streamed document: fail closed
                throw Fail(call);
            case "fn:function-lookup":
                // May return a focus-dependent function bound to the context
                if (!context.IsNone)
                    throw Fail(call);
                break;
            case "fn:reverse":
            case "fn:outermost":
            case "fn:innermost":
                // They return a subset of their argument, in another order: transmission
                if (arity == 1)
                    return Use(ExprImpl(written[0], context), StreamUsage.Transmission, call);
                break;
            case "fn:normalize-space":
                // The short form reads the string value of the context item
                if (arity == 0)
                {
                    Use(context, StreamUsage.Absorption, call);
                    return Region.None;
                }
                break;
            default:
                break;
        }

        List<IExpr> args = XPathStreamability.GetArgumentsWithDefault(nameText, written);
        var usages = XPathStreamability.GetFunctionUsages(nameText, args.Count);
        if (usages == null)
        {
            // Fail closed: a function outside the catalogue may do anything with a node of the document
            throw Fail(call);
        }
        Region ret = Region.None;
        for (int i = 0; i < args.Count; ++i)
            ret = ret.GetUnion(Use(ExprImpl(args[i], context), usages[i], call));
        return ret;
    }

    private Region ExprUnbounded(IExpr expr, Region context)
    {
          switch (expr)
        {
            case IExpr.LiteralExpr e : return Region.None;
            case IExpr.ContextItemExpr e : return context;
            case IExpr.VarRefExpr e : return Variable(e);
            case IExpr.SequenceExpr e :
            {
                Region ret = Region.None;
                foreach (var item in e.Items)
                    ret = ret.GetUnion(ExprImpl(item, context));
                return ret;
            }
            case IExpr.RangeExpr e :
            {
                Use(ExprImpl(e.From, context), StreamUsage.Absorption, e);
                Use(ExprImpl(e.To, context), StreamUsage.Absorption, e);
                return Region.None;
            }
            case IExpr.BinaryExpr e :
            {
                StreamUsage usage = e.Op == BinaryOp.And || e.Op == BinaryOp.Or ? StreamUsage.Inspection
                    : StreamUsage.Absorption;
                Use(ExprImpl(e.Left, context), usage, e);
                Use(ExprImpl(e.Right, context), usage, e);
                return Region.None;
            }
            case IExpr.UnaryExpr e : return Use(ExprImpl(e.Operand, context), StreamUsage.Absorption, e);
            case IExpr.ComparisonExpr e :
            {
                StreamUsage usage = e.Op .IsNode ? StreamUsage.Inspection : StreamUsage.Absorption;
                Use(ExprImpl(e.Left, context), usage, e);
                Use(ExprImpl(e.Right, context), usage, e);
                return Region.None;
            }
            case IExpr.StringConcatExpr e :
            {
                foreach (var part in e.Parts)
                    Use(ExprImpl(part, context), StreamUsage.Absorption, e);
                return Region.None;
            }
            case IExpr.SetExpr e :
            {
                Region left = ExprImpl(e.Left, context);
                Region right = ExprImpl(e.Right, context);
                // intersect and except can only remove nodes from the left operand
                return e.Op == IExpr.SetExpr.SetOp.Union ? left.GetUnion(right) : left;
            }
            case IExpr.InstanceOfExpr e : return Use(ExprImpl(e.Operand, context), XPathStreamability.IsDocElementTest(e.Type) ? StreamUsage.Absorption
                                                                                                                                                                                                  : StreamUsage.Inspection, e);
            case IExpr.TreatExpr e :
            {
                Region operand = ExprImpl(e.Operand, context);
                if (XPathStreamability.IsDocElementTest(e.Type))
                    Use(operand, StreamUsage.Absorption, e);
                return operand;
            }
            case IExpr.CastExpr e : return Use(ExprImpl(e.Operand, context), StreamUsage.Absorption, e);
            case IExpr.IfExpr e :
            {
                ExprImpl(e.Condition, context);
                return ExprImpl(e.ThenExpr, context).GetUnion(ExprImpl(e.ElseExpr, context));
            }
            case IExpr.ForExpr e :
            {
                List<Shadowed> shadowed = new();
                try
                {
                    Bind(e.Bindings, context, shadowed);
                    return ExprImpl(e.Body, context);
                }
                finally
                {
                    Unbind(shadowed);
                }
            }
            case IExpr.LetExpr e :
            {
                List<Shadowed> shadowed = new();
                try
                {
                    Bind(e.Bindings, context, shadowed);
                    return ExprImpl(e.Body, context);
                }
                finally
                {
                    Unbind(shadowed);
                }
            }
            case IExpr.QuantifiedExpr e :
            {
                List<Shadowed> shadowed = new();
                try
                {
                    Bind(e.Bindings, context, shadowed);
                    ExprImpl(e.Satisfies, context);
                    return Region.None;
                }
                finally
                {
                    Unbind(shadowed);
                }
            }
            case IExpr.PathExpr e : return Path(e, context);
            case IExpr.FilterExpr e :
            {
                Region @base = ExprImpl(e.Primary, context);
                PredicatesImpl(e.Predicates, @base);
                return @base;
            }
            case IExpr.SimpleMapExpr e :
            {
                Region cur = context;
                foreach (var step in e.Steps)
                    cur = ExprImpl(step, cur);
                return cur;
            }
            case IExpr.FunctionCallExpr e : return FunctionCall(e, context);
            case IExpr.DynamicCallExpr e :
            {
                // The function is not known, so an argument may be navigated from
                ExprImpl(e.Base, context);
                foreach (var arg in e.Args)
                    if (!(arg is IExpr.PlaceholderExpr))
                        Use(ExprImpl(arg, context), StreamUsage.Navigation, e);
                return Region.None;
            }
            case IExpr.NamedFunctionRefExpr e :
            {
                // A focus-dependent function item is bound to the context of its creation
                if (XPathStreamability.IsFocusDependent(e.Name, e.Arity) && !context.IsNone)
                    throw Fail(e);
                return Region.None;
            }
            case IExpr.InlineFunctionExpr e :
            {
                // The body has no focus and parameters without nodes of the document (every call passes its arguments with
                // navigation); the nodes it returns would not be tracked through the call
                List<Shadowed> shadowed = new();
                try
                {
                    foreach (var param in e.Params)
                        BindOne(param.Name, Region.None, shadowed);
                    if (!ExprImpl(e.Body, Region.None).IsNone)
                        throw Fail(e);
                    return Region.None;
                }
                finally
                {
                    Unbind(shadowed);
                }
            }
            case IExpr.MapConstructorExpr e :
            {
                foreach (var key in e.Keys)
                    Use(ExprImpl(key, context), StreamUsage.Absorption, e);
                // A map entry that held nodes of the document would carry them past the analysis
                foreach (var value in e.Values)
                    Use(ExprImpl(value, context), StreamUsage.Navigation, e);
                return Region.None;
            }
            case IExpr.ArrayConstructorExpr e :
            {
                foreach (var item in e.Items)
                    Use(ExprImpl(item, context), StreamUsage.Navigation, e);
                return Region.None;
            }
            case IExpr.LookupExpr e :
            {
                if (e.Base != null)
                    ExprImpl(e.Base, context);
                if (e.Key != null)
                    Use(ExprImpl(e.Key, context), StreamUsage.Absorption, e);
                return Region.None;
            }
            case IExpr.PlaceholderExpr : return Region.None;
            // An expression kind this walk does not know: fail closed
            default : throw Fail(expr);
        }
    }

    /// <summary>The walk, at most XPathStreamability.MAX_DEPTH levels deep.</summary>
    private Region ExprImpl(IExpr expr, Region context)
    {
        if (this.depth >= XPathStreamability.MaxDepth)
            throw new BurstFailureException(new BurstFailure(null, null));
        this.depth++;
        try
        {
            return ExprUnbounded(expr, context);
        }
        finally
        {
            this.depth--;
        }
    }

    private static BurstFailure? GetBurstFailure(IExpr expr, HashSet<XdmQName> subtreeVariables, HashSet<XdmQName> externalVariables, StreamFunctionResolver? resolver, StreamUsage resultUsage)
    {
        HashSet<XdmQName> subtree = new(subtreeVariables);
        HashSet<XdmQName> external = new(externalVariables);
        try
        {
            XPathBurstAnalysis analysis = new XPathBurstAnalysis(subtree, external, resolver);
            Use(analysis.ExprImpl(expr, new Region(Self, null)), resultUsage, expr);
            return null;
        }
        catch (BurstFailureException ex)
        {
            return ex.failure;
        }
        catch (InsufficientExecutionStackException)
        {
            // Nested deeper than the stack of this thread allows: fail closed
            return new BurstFailure(null, null);
        }
    }

    /// <summary>Find the first construct of an expression that leaves the buffered subtree of the context node.</summary>
    public static BurstFailure? GetBurstFailure(IExpr expr, HashSet<XdmQName> subtreeVariables, HashSet<XdmQName> externalVariables, StreamFunctionResolver? resolver)
    {
        // The host may atomise the result
        return GetBurstFailure(expr, subtreeVariables, externalVariables, resolver, StreamUsage.Absorption);
    }

    /// <summary>
    /// Find the first construct of a non-positional pattern predicate that leaves the buffered subtree of the node it is
    /// evaluated for (the context node). Its value is only used as effective boolean value, so it may return ancestors.
    /// Whether the predicate is positional is for the caller to check.
    /// </summary>
    public static BurstFailure? GetPredicateBurstFailure(IExpr predicate, HashSet<XdmQName> subtreeVariables, HashSet<XdmQName> externalVariables, StreamFunctionResolver? resolver)
    {
        return GetBurstFailure(predicate, subtreeVariables, externalVariables, resolver, StreamUsage.Inspection);
    }
}
