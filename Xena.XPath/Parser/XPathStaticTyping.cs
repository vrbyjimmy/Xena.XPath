// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Parser;

/// <summary>
/// Type inference and type checks of XPath 3.1's optional Static Typing Feature
/// (section 4.1). With the feature, a processor must raise a type error during
/// static analysis "if the inferred static type of an expression is not subsumed
/// by the required type of the context where the expression is used" (section
/// 2.2.3.1); the inference rules are implementation-dependent in XPath 3.1.
/// <para/>
/// The inferred type of an expression (StaticType) keeps a short list of
/// alternative item types and an occurrence, so that the branches of an
/// <c>if</c> keep their own types. Every expression kind gets a type; a
/// construct that is not reasoned about gets <c>item()*</c>, which is
/// pessimistic, as the feature requires. The checks are the required types of
/// the arguments of static function calls after the function conversion rules
/// (section 3.1.5.2): atomisation where an atomic type is required, the
/// conversion of <c>xs:untypedAtomic</c>, numeric and URI promotion,
/// function coercion checked on the parameter and return types (an inline
/// function contributes the return type inferred from its body), and the
/// subtype judgement of section 2.5.6 otherwise.
/// The zero-argument forms that take the context item as their argument
/// (<c>fn:has-children()</c> and others) check it against the parameter
/// of the one-argument form.
/// <para/>
/// The context item has the static type the static context declares
/// (<c>StaticContext.SetContextItemStaticType</c>), else
/// <c>item()</c>; a variable the type it was declared with
/// (SeqType)), else
/// <c>item()*</c>. A node atomises to
/// <c>xs:untypedAtomic</c> unless the static context has in-scope schema
/// definitions or the node test names a type; then to
/// <c>xs:anyAtomicType</c>. The traversal follows the nesting of the AST,
/// which the parser limits to XPathParserImpl.MAX_DEPTH levels, and
/// runs inside the parser's stack guard.
/// </summary>
sealed class XPathStaticTyping
{
    /// <summary>
    /// The occurrence "more than one". Occurrences are kept as a minimum (0 or 1)
    /// and a maximum (0, 1 or this).
    /// </summary>
    private const int Many = 2;

    /// <summary>
    /// At most this many alternatives are kept; beyond that they collapse into
    /// their common supertype.
    /// </summary>
    private const int MaxAlternatives = 8;

    /// <summary>
    /// The functions whose zero-argument form is the one-argument form applied to
    /// the context item (F&amp;O 3.1), by local name in the <c>fn</c>
    /// namespace.
    /// </summary>
    private static readonly HashSet<string> ContextArgumentFunctions = ["base-uri",
        "data",
        "document-uri",
        "generate-id",
        "has-children",
        "local-name",
        "name",
        "namespace-uri",
        "nilled",
        "node-name",
        "number",
        "path",
        "root",
        "string"];

    /// <summary>
    /// An inferred static type: alternative item types and an occurrence. No
    /// alternatives and a maximum of 0 is <c>empty-sequence()</c>.
    /// </summary>
    internal sealed record StaticType(List<ItemType> Items, int Min, int Max)
    {
        internal static readonly StaticType Empty = new StaticType([], 0, 0);
        internal static readonly StaticType Any = new StaticType([ItemType.Item], 0, Many);


        internal static StaticType One(ItemType item)
        {
            return new StaticType([item], 1, 1);
        }


        internal static StaticType Of(SeqType type)
        {
            if (type.Empty)
                return Empty;
            var occ = type.Occurrence;
            return new StaticType([type.ItemType!], occ.AllowsEmpty() ? 0 : 1, occ.AllowsMany() ? Many : 1);
        }

        internal bool IsEmpty => Max == 0;


        internal StaticType WithOccurrence(int min, int max)
        {
            if (max == 0 || Items.Count == 0)
                return Empty;
            return new StaticType(Items, min, max);
        }

        public override string ToString()
        {
            if (IsEmpty)
                return "empty-sequence()";
            var sb = new StringBuilder();
            if (Items.Count > 1)
                sb.Append('(');
            for (var i = 0; i < Items.Count; ++i)
            {
                if (i > 0)
                    sb.Append(" | ");
                sb.Append(SequenceTypeMatcher.GetItemTypeAsString(Items[i]));
            }
            if (Items.Count > 1)
                sb.Append(')');
            if (Min == 0 && Max == 1)
                sb.Append('?');
            else
                if (Min == 0)
                    sb.Append('*');
                else
                    if (Max == Many)
                        sb.Append('+');
            return sb.ToString();
        }
    }

    /// <summary>The variables bound in the expression and the static type of the focus.</summary>
    private sealed record Scope(Dictionary<XdmQName, StaticType> Variables, StaticType? Focus)
    {
        internal Scope WithFocus(StaticType focus)
        {
            return new Scope(Variables, focus);
        }

        internal Scope WithVariable(XdmQName name, StaticType type)
        {
            Dictionary<XdmQName, StaticType> vars = new(Variables);
            vars[name] = type;
            return new Scope(vars, Focus);
        }
    }

    private static readonly ItemType Boolean = ItemType.Atomic(AtomicType.Boolean);
    private static readonly ItemType String = ItemType.Atomic(AtomicType.String);
    private static readonly ItemType Integer = ItemType.Atomic(AtomicType.Integer);
    private static readonly SeqType IntegerOptional = SeqType.Of(Integer, Occurrence.ZeroOrOne);
    private static readonly ItemType AnyAtomic = ItemType.Atomic(AtomicType.AnyAtomicType);
    private static readonly ItemType UntypedAtomic = ItemType.Atomic(AtomicType.UntypedAtomic);
    private static readonly ItemType AnyNode = ItemType.Node(NodeTest.AnyNode);
    private static readonly ItemType AnyFunction = new ItemType(ItemType.ItemKind.Function, null, null, true, null, null, null, null);
    private static readonly ItemType AnyMap = new ItemType(ItemType.ItemKind.Map, null, null, true, null, null, null, null);
    private static readonly ItemType AnyArray = new ItemType(ItemType.ItemKind.Array, null, null, true, null, null, null, null);

    private readonly StaticContext staticCtx;
    private readonly FunctionLibrary functions;

    private XPathStaticTyping(StaticContext staticCtx)
    {
        this.staticCtx = staticCtx;
        this.functions = staticCtx.FunctionLibrary;
    }


    private static AtomicType GetCommonAtomicType(AtomicType a, AtomicType b)
    {
        for (AtomicType? e = a; e != null; e = e.Value.Parent)
            if (b.IsDerivedFrom(e.Value))
                return e.Value;
        if (a.IsNumeric && b.IsNumeric)
            return AtomicType.Numeric;
        return AtomicType.AnyAtomicType;
    }


    private static ItemType GetCommonItemType(List<ItemType> items)
    {
        if (items.Count == 1)
            return items[0];
        ItemType.ItemKind? kind = null;
        foreach (var item in items)
            if (kind == null)
                kind = item.Kind;
            else
                if (kind != item.Kind)
                    return ItemType.Item;
        switch (kind)
        {
            case ItemType.ItemKind.Atomic:
                {
                    AtomicType? common = null;
                    foreach (var item in items)
                    {
                        if (item.SchemaType != null)
                            return AnyAtomic;
                        common = common == null ? item.AtomicType : GetCommonAtomicType(common.Value, item.AtomicType!.Value);
                    }
                    return ItemType.Atomic(common!.Value);
                }
            case ItemType.ItemKind.Node:
                return AnyNode;
            case ItemType.ItemKind.Function:
                return AnyFunction;
            case ItemType.ItemKind.Map:
                return AnyMap;
            case ItemType.ItemKind.Array:
                return AnyArray;
            default:
                return ItemType.Item;
        }
    }


    internal static SeqType ToSeqType(StaticType type)
    {
        if (type.IsEmpty)
            return SeqType.EmptySequence;
        Occurrence occ;
        if (type.Min == 0)
            occ = type.Max == 1 ? Occurrence.ZeroOrOne : Occurrence.ZeroOrMore;
        else
            occ = type.Max == 1 ? Occurrence.One : Occurrence.OneOrMore;
        return SeqType.Of(GetCommonItemType(type.Items), occ);
    }

    /// <summary>
    /// Add an alternative to a list, leaving out an alternative that another one
    /// subsumes, and collapsing the list into its common supertype once it grows
    /// beyond.MAX_ALTERNATIVES.
    /// </summary>
    private static void AddAlternative(List<ItemType> target, ItemType item)
    {
        foreach (var existing in target)
            if (SequenceTypeMatcher.IsItemSubtype(item, existing))
                return;
        target.RemoveAll(existing => SequenceTypeMatcher.IsItemSubtype(existing, item));
        target.Add(item);
        if (target.Count > MaxAlternatives)
        {
            var common = GetCommonItemType(new(target));
            target.Clear();
            target.Add(common);
        }
    }

    private static List<ItemType> MergeItems(List<ItemType> a, List<ItemType> b)
    {
        // Common case: the same alternatives, nothing to merge
        if (a.Equals(b) || b.Count == 0)
            return a;
        if (a.Count == 0)
            return b;
        List<ItemType> ret = new(a);
        foreach (var item in b)
            AddAlternative(ret, item);
        return [.. ret];
    }


    internal static StaticType Union(StaticType a, StaticType b)
    {
        return new StaticType(MergeItems(a.Items, b.Items), Math.Min(a.Min, b.Min), Math.Max(a.Max, b.Max));
    }


    internal static StaticType Concat(StaticType a, StaticType b)
    {
        if (a.IsEmpty)
            return b;
        if (b.IsEmpty)
            return a;
        return new StaticType(MergeItems(a.Items, b.Items), Math.Min(1, a.Min + b.Min), Math.Min(Many, a.Max + b.Max));
    }


    internal static StaticType Repeat(StaticType outer, StaticType inner)
    {
        if (outer.IsEmpty || inner.IsEmpty)
            return StaticType.Empty;
        return inner.WithOccurrence(outer.Min * inner.Min, Math.Min(Many, outer.Max * inner.Max));
    }


    private static StaticType EachItem(StaticType type)
    {
        return type.IsEmpty ? StaticType.Empty : new StaticType(type.Items, 1, 1);
    }

    /// <summary>Whether a value of a user-defined simple type may be several values: a list, or a union with a list among its members.</summary>
    private static bool HasListValues(IXdmTypeDefinition type)
    {
        if (type.Variety == XdmSimpleVariety.List)
            return true;
        return type.Variety == XdmSimpleVariety.Union && type.MemberTypes.Any(HasListValues);
    }

    /// <summary>
    /// The result of atomising a value of the given type (XPath 3.1 section
    /// 2.4.2).
    /// </summary>
    private StaticType? Atomize(StaticType type)
    {
        List<ItemType> items = new();
        var min = type.Min;
        var max = type.Max;
        foreach (var item in type.Items)
            switch (item.Kind)
            {
                case ItemType.ItemKind.Atomic:
                    AddAlternative(items, item);
                    break;
                case ItemType.ItemKind.Node:
                    {
                        var test = item.NodeTest;
                        var kind = test!.Kind;
                        if (kind == NodeTestKind.Comment ||
                            kind == NodeTestKind.ProcessingInstruction ||
                            kind == NodeTestKind.NamespaceNode)
                            AddAlternative(items, String);
                        else
                            if (test.TypeName != null ||
                            kind == NodeTestKind.SchemaElement ||
                            kind == NodeTestKind.SchemaAttribute ||
                            this.staticCtx.SchemaSet != null)
                            {
                                // A typed node may atomise to anything, also to several values
                                AddAlternative(items, AnyAtomic);
                                min = 0;
                                max = Many;
                            }
                            else
                                AddAlternative(items, UntypedAtomic);
                        break;
                    }
                case ItemType.ItemKind.Function:
                case ItemType.ItemKind.Map:
                    return null;
                default:
                    // item() and arrays: any number of atomic values
                    AddAlternative(items, AnyAtomic);
                    min = 0;
                    max = Many;
                    break;
            }
        if (items.Count == 0 || max == 0)
            return StaticType.Empty;
        return new StaticType([.. items], min, max);
    }

    /// <summary>
    /// The function conversion rules (XPath 3.1 section 3.1.5.2) for one atomic
    /// alternative against a required atomic type.
    /// </summary>
    private static bool IsAtomicAccepted(ItemType atomic, ItemType required)
    {
        if (SequenceTypeMatcher.IsItemSubtype(atomic, required))
            return true;
        var actual = atomic.AtomicType;
        var requiredType = required.AtomicType;
        // xs:untypedAtomic is cast to the required type
        if (actual == AtomicType.UntypedAtomic)
            return true;
        // A user-defined type is required exactly; a value of one promotes by its built-in base
        if (required.SchemaType != null)
            return false;
        // Numeric and URI promotion (XPath 3.1 section B.1)
        if (requiredType == AtomicType.Double)
            return actual!.Value.IsDerivedFrom(AtomicType.Float) || actual.Value.IsDerivedFrom(AtomicType.Decimal);
        if (requiredType == AtomicType.Float)
            return actual!.Value.IsDerivedFrom(AtomicType.Decimal);
        if (requiredType == AtomicType.String)
            return actual!.Value.IsDerivedFrom(AtomicType.AnyUri);
        return false;
    }

    /// <summary>
    /// Whether every value of the inferred type is accepted by the function
    /// conversion rules for the required type (XPath 3.1 section 3.1.5.2).
    /// </summary>
    private bool IsAccepted(StaticType actual, SeqType required)
    {
        if (required.Empty)
            return actual.IsEmpty;
        var reqItem = required.ItemType;
        var reqOcc = required.Occurrence;
        var converted = actual;
        var atomic = reqItem!.Kind == ItemType.ItemKind.Atomic;
        if (atomic)
        {
            converted = Atomize(actual);
            if (converted == null)
                return false;
        }
        if (converted.Min == 0 && !reqOcc.AllowsEmpty() && !converted.IsEmpty)
            return false;
        if (converted.IsEmpty)
            return reqOcc.AllowsEmpty();
        if (converted.Max == Many && !reqOcc.AllowsMany())
            return false;
        foreach (var item in converted.Items)
        {
            bool accepted;
            if (atomic)
                accepted = IsAtomicAccepted(item, reqItem);
            else
                if (item.Kind == ItemType.ItemKind.Function && reqItem.Kind == ItemType.ItemKind.Function)
                    accepted = IsFunctionAccepted(item, reqItem);
                else
                    accepted = SequenceTypeMatcher.IsItemSubtype(item, reqItem);
            if (!accepted)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Function coercion (XPath 3.1 section 3.1.5.3) for a function item against
    /// a required function type: the coerced function converts the arguments it
    /// receives (values of the required parameter types) to the parameter types
    /// of the supplied function, and its result to the required return type,
    /// with the function conversion rules. It is accepted statically if both
    /// conversions are.
    /// </summary>
    private bool IsFunctionAccepted(ItemType supplied, ItemType required)
    {
        if (required.Wildcard || required.ReturnType == null)
            return true;
        // Pessimistic: a function of unknown signature
        if (supplied.Wildcard || supplied.ReturnType == null)
            return false;
        var paramsS = supplied.ParamTypes == null ? [] : supplied.ParamTypes;
        var paramsR = required.ParamTypes == null ? [] : required.ParamTypes;
        if (paramsS.Count != paramsR.Count)
            return false;
        for (var i = 0; i < paramsS.Count; ++i)
            if (!IsAccepted(StaticType.Of(paramsR[i]), paramsS[i]))
                return false;
        return IsAccepted(StaticType.Of(supplied.ReturnType), required.ReturnType);
    }

    private void CheckArgument(XdmQName function, int index, StaticType actual, SeqType required)
    {
        if (!IsAccepted(actual, required))
            throw XPathException.Of("XPTY0004", "The inferred static type " +
                actual +
                " of argument " +
                (index + 1) +
                " of " +
                function.EQName +
                " is not subsumed by the required type " +
                SequenceTypeMatcher.GetAsString(required));
    }


    private static XPathException TypeError(string code, StaticType actual, string what)
    {
        return XPathException.Of(code, "The inferred static type " + actual + " of " + what);
    }

    private static bool IsNodes(StaticType type)
    {
        foreach (var item in type.Items)
            if (item.Kind != ItemType.ItemKind.Node)
                return false;
        return true;
    }

    private static bool IsArithmeticAtomic(ItemType atomic, bool unary)
    {
        if (atomic.SchemaType != null)
            return true;
        var e = atomic.AtomicType;
        if (e == AtomicType.AnyAtomicType || e == AtomicType.UntypedAtomic || e == AtomicType.Numeric || e!.Value.IsNumeric)
            return true;
        if (unary)
            return false;
        return e.Value.IsDurationFamily ||
            e.Value.IsDerivedFrom(AtomicType.DateTime) ||
            e == AtomicType.Date ||
            e == AtomicType.Time;
    }

    /// <summary>
    /// The operand of an arithmetic operator is atomised and must be at most one
    /// value of a type the operator mapping has an entry for (XPath 3.1 section
    /// 3.5).
    /// </summary>
    private void CheckArithmeticOperand(StaticType operand, bool unary)
    {
        var atomized = Atomize(operand);
        if (atomized == null || atomized.Max == Many)
            throw TypeError("XPTY0004", operand, "an arithmetic operand allows more than one atomic value");
        foreach (var item in atomized.Items)
            if (!IsArithmeticAtomic(item, unary))
                throw TypeError("XPTY0004", operand, "an arithmetic operand is not numeric, date, time or duration");
    }

    /// <summary>
    /// The operands of a value comparison are atomised and must be at most one
    /// value, the operands of a node comparison at most one node (XPath 3.1
    /// sections 3.7.1 and 3.7.3).
    /// </summary>
    private void CheckComparisonOperand(IExpr.ComparisonExpr comparison, StaticType operand)
    {
        if (comparison.Op.IsValue)
        {
            var atomized = Atomize(operand);
            if (atomized == null || atomized.Max == Many)
                throw TypeError("XPTY0004", operand, "a value comparison operand allows more than one atomic value");
        }
        else
            if (comparison.Op.IsNode && (!IsNodes(operand) || operand.Max == Many))
                throw TypeError("XPTY0004", operand, "a node comparison operand is not node()?");
    }

    /// <summary>
    /// The operand of <c>cast as</c> is atomised and must be one value, or
    /// none if the target type has the occurrence <c>?</c> (XPath 3.1
    /// section 3.14.2).
    /// </summary>
    private void CheckCastOperand(IExpr.CastExpr cast, StaticType operand)
    {
        var atomized = Atomize(operand);
        if (atomized == null || atomized.Max == Many)
            throw TypeError("XPTY0004", operand, "the cast operand allows more than one atomic value");
        if (atomized.Min == 0 && !cast.Type.Occurrence.AllowsEmpty())
            throw TypeError("XPTY0004", operand, "the cast operand allows the empty sequence");
    }

    private static ItemType GetFunctionType(List<SeqType> @params, SeqType @return)
    {
        return new ItemType(ItemType.ItemKind.Function, null, null, false, [.. @params], @return, null, null);
    }


    private static ItemType GetStepItemType(Axis axis, NodeTest test)
    {
        switch (test.Kind)
        {
            case NodeTestKind.Name:
                if (axis == Axis.Attribute)
                    return ItemType.Node(NodeTest.OfKind(NodeTestKind.Attribute));
                if (axis == Axis.Namespace)
                    return ItemType.Node(NodeTest.OfKind(NodeTestKind.NamespaceNode));
                return ItemType.Node(NodeTest.OfKind(NodeTestKind.Element));
            case NodeTestKind.AnyNode:
                if (axis == Axis.Attribute)
                    return ItemType.Node(NodeTest.OfKind(NodeTestKind.Attribute));
                return AnyNode;
            default:
                return ItemType.Node(test);
        }
    }


    private AtomicType? GetNumericOperandType(StaticType operand)
    {
        var atomized = Atomize(operand);
        if (atomized == null || atomized.IsEmpty)
            return null;
        AtomicType? ret = null;
        foreach (var item in atomized.Items)
        {
            if (item.SchemaType != null)
                return null;
            var e = item.AtomicType;
            // xs:untypedAtomic is cast to xs:double for arithmetic
            if (e == AtomicType.UntypedAtomic)
                e = AtomicType.Double;
            if (!e!.Value.IsNumeric)
                return null;
            ret = ret == null ? e : GetCommonAtomicType(ret.Value, e.Value);
        }
        return ret;
    }

    /// <summary>
    /// The result type of an arithmetic operator (XPath 3.1 section 3.5 and
    /// appendix B.2): for numeric operands the promoted type, for anything else
    /// <c>xs:anyAtomicType</c>.
    /// </summary>
    private StaticType InferArithmetic(IExpr.BinaryExpr expr, StaticType left, StaticType right)
    {
        var min = Math.Min(left.Min, right.Min);
        var leftType = GetNumericOperandType(left);
        var rightType = GetNumericOperandType(right);
        if (leftType == null || rightType == null)
            return new StaticType([AnyAtomic], 0, 1);
        AtomicType result;
        if (expr.Op == BinaryOp.IntegerDivide)
            result = AtomicType.Integer;
        else
            if (leftType.Value.IsDerivedFrom(AtomicType.Double) || rightType.Value.IsDerivedFrom(AtomicType.Double))
                result = AtomicType.Double;
            else
                if (leftType.Value.IsDerivedFrom(AtomicType.Float) || rightType.Value.IsDerivedFrom(AtomicType.Float))
                    result = AtomicType.Float;
                else
                    if (leftType == AtomicType.Numeric || rightType == AtomicType.Numeric)
                        result = AtomicType.Numeric;
                    else
                        if (expr.Op == BinaryOp.Divide ||
                        !leftType.Value.IsIntegerFamily ||
                        !rightType.Value.IsIntegerFamily)
                            result = AtomicType.Decimal;
                        else
                            result = AtomicType.Integer;
        return new StaticType([ItemType.Atomic(result)], min, 1);
    }


    private StaticType InferVariable(XdmQName name, Scope scope)
    {
        var ret = scope.Variables.GetValueOrDefault(name);
        if (ret != null)
            return ret;
        var declared = this.staticCtx.GetVariableType(name);
        return declared != null ? StaticType.Of(declared) : StaticType.Any;
    }


    private StaticType GetFocus(Scope scope)
    {
        if (scope.Focus != null)
            return scope.Focus;
        var declared = this.staticCtx.ContextItemStaticType;
        return StaticType.One(declared != null ? declared : ItemType.Item);
    }

    /// <summary>
    /// Infer the arguments of a static function call, check them against the
    /// parameter types and return the result type: the declared return type, or
    /// for a partial application the function type of the remaining parameters.
    /// </summary>
    private StaticType InferFunctionCall(IExpr.FunctionCallExpr call, Scope scope)
    {
        var args = call.Args;
        var def = this.functions.GetFunction(call.Name, args.Count);
        var @params = def != null ? def.ParamTypes : null;
        var paramsKnown = @params != null && @params.Count == args.Count;
        List<SeqType> remaining = new();
        for (var i = 0; i < args.Count; ++i)
        {
            var arg = args[i];
            if (arg is IExpr.PlaceholderExpr)
            {
                remaining.Add(paramsKnown ? @params![i] : SeqType.Any);
                continue;
            }
            var argType = Infer(arg, scope);
            if (paramsKnown && !this.staticCtx.IsXPath10Compatibility)
                CheckArgument(call.Name, i, argType, @params![i]);
        }
        // The zero-argument forms that take the context item as their argument
        if (args.Count == 0 &&
            XdmConstants.NsFn.Equals(call.Name.NamespaceUri) &&
            ContextArgumentFunctions.Contains(call.Name.LocalName))
        {
            var oneArg = this.functions.GetFunction(call.Name, 1);
            if (oneArg != null && oneArg.ParamTypes.Count == 1)
                CheckArgument(call.Name, 0, GetFocus(scope), oneArg.ParamTypes[0]);
        }
        var @return = def != null ? def.ReturnType : SeqType.Any;
        if (remaining.Count > 0)
            return StaticType.One(GetFunctionType(remaining, @return));
        return StaticType.Of(@return);
    }


    private StaticType InferNamedFunctionRef(IExpr.NamedFunctionRefExpr @ref)
    {
        var def = this.functions.GetFunction(@ref.Name, @ref.Arity);
        if (def == null || def.ParamTypes.Count != @ref.Arity)
            return StaticType.One(AnyFunction);
        return StaticType.One(GetFunctionType(def.ParamTypes, def.ReturnType));
    }


    private StaticType InferInlineFunction(IExpr.InlineFunctionExpr func, Scope scope)
    {
        List<SeqType> @params = new();
        var bodyScope = new Scope(scope.Variables, StaticType.One(ItemType.Item));
        foreach (var param in func.Params)
        {
            var type = param.Type != null ? param.Type : SeqType.Any;
            @params.Add(type);
            bodyScope = bodyScope.WithVariable(param.Name, StaticType.Of(type));
        }
        var body = Infer(func.Body, bodyScope);
        if (func.ReturnType != null && !IsAccepted(body, func.ReturnType))
            throw TypeError("XPTY0004", body, "the function body is not subsumed by the declared return type " +
                SequenceTypeMatcher.GetAsString(func.ReturnType));
        var @return = func.ReturnType != null ? func.ReturnType : ToSeqType(body);
        return StaticType.One(GetFunctionType(@params, @return));
    }


    private StaticType InferDynamicCall(IExpr.DynamicCallExpr call, Scope scope)
    {
        var @base = Infer(call.Base, scope);
        // The base must be exactly one function, map or array
        if (@base.Min == 0 || @base.Max == Many)
            throw TypeError("XPTY0004", @base, "the function of a dynamic call is not exactly one item");
        foreach (var baseItem in @base.Items)
            if (baseItem.Kind != ItemType.ItemKind.Function &&
                baseItem.Kind != ItemType.ItemKind.Map &&
                baseItem.Kind != ItemType.ItemKind.Array)
                throw TypeError("XPTY0004", @base, "the function of a dynamic call is not function(*)");
        var item = @base.Items.Count == 1 ? @base.Items[0] : null;
        // Every alternative of a known signature must take this many arguments
        foreach (var baseItem in @base.Items)
            if (baseItem.Kind == ItemType.ItemKind.Function &&
                !baseItem.Wildcard &&
                baseItem.ParamTypes != null &&
                baseItem.ParamTypes.Count != call.Args.Count)
                throw TypeError("XPTY0004", @base, "the function of a dynamic call does not take " + call.Args.Count + " arguments");
        var @params = item != null &&
            item.Kind == ItemType.ItemKind.Function &&
            !item.Wildcard &&
            item.ParamTypes != null &&
            item.ParamTypes.Count == call.Args.Count ? item.ParamTypes : null;
        var partial = false;
        for (var i = 0; i < call.Args.Count; ++i)
        {
            var arg = call.Args[i];
            if (arg is IExpr.PlaceholderExpr)
                partial = true;
            else
            {
                var argType = Infer(arg, scope);
                if (@params != null && !IsAccepted(argType, @params[i]))
                    throw TypeError("XPTY0004", argType, "argument " +
                        (i + 1) +
                        " of a dynamic call is not subsumed by the required type " +
                        SequenceTypeMatcher.GetAsString(@params[i]));
            }
        }
        if (partial)
            return StaticType.One(AnyFunction);
        if (item == null)
            return StaticType.Any;
        switch (item.Kind)
        {
            case ItemType.ItemKind.Function:
                return item.Wildcard || item.ReturnType == null ? StaticType.Any : StaticType.Of(item.ReturnType);
            case ItemType.ItemKind.Map:
                // An absent key gives the empty sequence
                if (item.Wildcard || item.ValueType == null)
                    return StaticType.Any;
                var value = StaticType.Of(item.ValueType);
                return value.WithOccurrence(0, value.Max);
            case ItemType.ItemKind.Array:
                return item.Wildcard || item.ValueType == null ? StaticType.Any : StaticType.Of(item.ValueType);
            default:
                return StaticType.Any;
        }
    }

    /// <summary>
    /// Infer the predicates of a step or filter expression with the item type of
    /// the filtered sequence as focus. A filtered sequence may lose all items; a
    /// numeric literal predicate keeps at most one.
    /// </summary>
    private StaticType InferPredicates(StaticType input, List<IExpr> predicates, Scope scope)
    {
        if (predicates.Count == 0)
            return input;
        var predScope = scope.WithFocus(EachItem(input));
        var max = input.Max;
        foreach (var pred in predicates)
        {
            Infer(pred, predScope);
            if (pred is IExpr.LiteralExpr literal && literal.Value.Type.IsNumeric)
                max = Math.Min(max, 1);
        }
        return input.WithOccurrence(0, max);
    }


    private StaticType InferPath(IExpr.PathExpr path, Scope scope)
    {
        StaticType current;
        // Whether the input of the next step is the context item (XPTY0020) or the
        // result of an expression (XPTY0019)
        var fromContext = false;
        if (path.Start != null)
            current = Infer(path.Start, scope);
        else
        {
            var focus = GetFocus(scope);
            if (path.Absolute)
            {
                if (!IsNodes(focus))
                    throw TypeError("XPTY0020", focus, "the context item of a path from the root is not a node");
                current = StaticType.One(ItemType.Node(NodeTest.OfKind(NodeTestKind.Document)));
            }
            else
            {
                current = focus;
                fromContext = true;
            }
        }
        foreach (var step in path.Steps)
        {
            if (fromContext)
            {
                // Only an axis step needs a node as context item
                if (step.Postfix == null && !IsNodes(current))
                    throw TypeError("XPTY0020", current, "the context item of an axis step is not a node");
                fromContext = false;
            }
            else
                if (!IsNodes(current))
                    throw TypeError("XPTY0019", current, "the left-hand side of / is not a sequence of nodes");
            var stepScope = scope.WithFocus(EachItem(current));
            StaticType stepType;
            if (step.Postfix != null)
                stepType = Infer(step.Postfix, stepScope);
            else
                stepType = new StaticType([GetStepItemType(step.Axis!.Value, step.Test!)], 0, Many);
            stepType = InferPredicates(stepType, step.Predicates, scope);
            current = Repeat(current, stepType);
        }
        return current;
    }

    /// <summary>
    /// Bind the variables of <c>for</c>, <c>let</c> or a quantified
    /// expression one after the other and infer the body.
    /// </summary>
    private StaticType InferBindings(List<IExpr.Binding> bindings, IExpr body, bool eachItem, Scope scope)
    {
        var inner = scope;
        var outer = StaticType.One(ItemType.Item);
        foreach (var binding in bindings)
        {
            var seq = Infer(binding.Expr, inner);
            if (eachItem)
            {
                outer = Repeat(outer, seq.WithOccurrence(seq.Min, seq.Max));
                inner = inner.WithVariable(binding.Name, EachItem(seq));
            }
            else
                inner = inner.WithVariable(binding.Name, seq);
        }
        var bodyType = Infer(body, inner);
        return eachItem ? Repeat(outer, bodyType) : bodyType;
    }

    /// <summary>
    /// Infer the static type of an expression and check the required types of the
    /// function calls in it; Scope) adds the check of the
    /// empty type.
    /// </summary>
    private StaticType InferExpr(IExpr expr, Scope scope)
    {
        switch (expr)
        {
            case IExpr.LiteralExpr literal:
                return StaticType.One(ItemType.Atomic(literal.Value.Type));
            case IExpr.VarRefExpr var:
                return InferVariable(var.Name, scope);
            case IExpr.ContextItemExpr context:
                return GetFocus(scope);
            case IExpr.FunctionCallExpr call:
                return InferFunctionCall(call, scope);
            case IExpr.PlaceholderExpr placeholder:
                return StaticType.Any;
            case IExpr.NamedFunctionRefExpr @ref:
                return InferNamedFunctionRef(@ref);
            case IExpr.InlineFunctionExpr func:
                return InferInlineFunction(func, scope);
            case IExpr.DynamicCallExpr call:
                return InferDynamicCall(call, scope);
            case IExpr.SequenceExpr seq:
                {
                    var ret = StaticType.Empty;
                    foreach (var item in seq.Items)
                        ret = Concat(ret, Infer(item, scope));
                    return ret;
                }
            case IExpr.BinaryExpr binary:
                {
                    var left = Infer(binary.Left, scope);
                    var right = Infer(binary.Right, scope);
                    if (binary.Op == BinaryOp.And || binary.Op == BinaryOp.Or)
                        return StaticType.One(Boolean);
                    CheckArithmeticOperand(left, false);
                    CheckArithmeticOperand(right, false);
                    return InferArithmetic(binary, left, right);
                }
            case IExpr.UnaryExpr unary:
                {
                    var operand = Infer(unary.Operand, scope);
                    CheckArithmeticOperand(operand, true);
                    var typeType = GetNumericOperandType(operand);
                    return new StaticType([typeType != null ? ItemType.Atomic(typeType.Value) : AnyAtomic], 0, 1);
                }
            case IExpr.ComparisonExpr comparison:
                {
                    var left = Infer(comparison.Left, scope);
                    var right = Infer(comparison.Right, scope);
                    CheckComparisonOperand(comparison, left);
                    CheckComparisonOperand(comparison, right);
                    // A general comparison is always true or false, the others are empty
                    // for an empty operand
                    if (comparison.Op.IsGeneral || (left.Min == 1 && right.Min == 1))
                        return StaticType.One(Boolean);
                    return new StaticType([Boolean], 0, 1);
                }
            case IExpr.SetExpr set:
                {
                    var left = Infer(set.Left, scope);
                    var right = Infer(set.Right, scope);
                    var nodes = set.Op == IExpr.SetExpr.SetOp.Union ? Concat(left, right) : left;
                    return nodes.WithOccurrence(0, Many);
                }
            case IExpr.RangeExpr range:
                {
                    foreach (var operand in new IExpr[] { range.From, range.To })
                    {
                        var type = Infer(operand, scope);
                        if (!IsAccepted(type, IntegerOptional))
                            throw TypeError("XPTY0004", type, "a range operand is not subsumed by xs:integer?");
                    }
                    return new StaticType([Integer], 0, Many);
                }
            case IExpr.StringConcatExpr concat:
                foreach (var part in concat.Parts)
                    Infer(part, scope);
                return StaticType.One(String);
            case IExpr.IfExpr @if:
                Infer(@if.Condition, scope);
                return Union(Infer(@if.ThenExpr, scope), Infer(@if.ElseExpr, scope));
            case IExpr.ForExpr @for:
                return InferBindings(@for.Bindings, @for.Body, true, scope);
            case IExpr.LetExpr let:
                return InferBindings(let.Bindings, let.Body, false, scope);
            case IExpr.QuantifiedExpr quantified:
                InferBindings(quantified.Bindings, quantified.Satisfies, true, scope);
                return StaticType.One(Boolean);
            case IExpr.SimpleMapExpr map:
                {
                    StaticType? ret = null;
                    foreach (var step in map.Steps)
                        ret = ret == null ? Infer(step, scope) : Repeat(ret, Infer(step, scope.WithFocus(EachItem(ret))));
                    return ret!;
                }
            case IExpr.PathExpr path:
                return InferPath(path, scope);
            case IExpr.FilterExpr filter:
                return InferPredicates(Infer(filter.Primary, scope), filter.Predicates, scope);
            case IExpr.InstanceOfExpr instance:
                Infer(instance.Operand, scope);
                return StaticType.One(Boolean);
            case IExpr.TreatExpr treat:
                Infer(treat.Operand, scope);
                return StaticType.Of(treat.Type);
            case IExpr.CastExpr cast:
                {
                    var operand = Infer(cast.Operand, scope);
                    if (cast.Castable)
                        return StaticType.One(Boolean);
                    CheckCastOperand(cast, operand);
                    // A cast to a list type gives a value of each token
                    if (cast.Type.ListCast || (cast.Type.ItemType?.SchemaType is { } schemaType && HasListValues(schemaType)))
                        return new StaticType([AnyAtomic], 0, Many);
                    return StaticType.Of(cast.Type);
                }
            case IExpr.MapConstructorExpr mapCtor:
                foreach (var key in mapCtor.Keys)
                    Infer(key, scope);
                foreach (var value in mapCtor.Values)
                    Infer(value, scope);
                return StaticType.One(AnyMap);
            case IExpr.ArrayConstructorExpr arrayCtor:
                foreach (var item in arrayCtor.Items)
                    Infer(item, scope);
                return StaticType.One(AnyArray);
            case IExpr.LookupExpr lookup:
                {
                    var @base = lookup.Base != null ? Infer(lookup.Base, scope) : GetFocus(scope);
                    foreach (var item in @base.Items)
                        if (item.Kind != ItemType.ItemKind.Map && item.Kind != ItemType.ItemKind.Array)
                            throw TypeError("XPTY0004", @base, "the left-hand side of a lookup is not a map or an array");
                    if (lookup.Key != null)
                        Infer(lookup.Key, scope);
                    return StaticType.Any;
                }
        }
        throw new System.Diagnostics.UnreachableException();
    }

    private static bool IsExemptFromEmpty(IExpr expr)
    {
        if (expr is IExpr.SequenceExpr seq)
        {
            foreach (var item in seq.Items)
                if (!IsExemptFromEmpty(item))
                    return false;
            return true;
        }
        return expr is IExpr.FunctionCallExpr call &&
            call.Args.Count == 1 &&
            XdmConstants.NsFn.Equals(call.Name.NamespaceUri) &&
            "data".Equals(call.Name.LocalName) &&
            call.Args[0] is IExpr.SequenceExpr arg &&
            arg.Items.Count == 0;
    }

    /// <summary>Infer the static type of an expression and check it.</summary>
    private StaticType Infer(IExpr expr, Scope scope)
    {
        var ret = InferExpr(expr, scope);
        if (ret.IsEmpty && !IsExemptFromEmpty(expr))
            throw XPathException.Of("XPST0005", "The inferred static type of the expression is empty-sequence()");
        return ret;
    }

    /// <summary>
    /// Infer the static type of a parsed expression and check the required types
    /// of the static function calls in it.
    /// </summary>
    internal static StaticType CheckTypes(IExpr root, StaticContext staticCtx)
    {
        return new XPathStaticTyping(staticCtx).Infer(root, new Scope(new(), null));
    }
}
