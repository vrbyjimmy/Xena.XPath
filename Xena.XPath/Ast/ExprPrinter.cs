// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Ast;

/// <summary>
/// Prints an expression tree back as XPath text, for the explanation of compiled expressions (see
/// explain()). The text has the meaning of the
/// tree, not the spelling of the source: abbreviations are used where the tree allows them
/// (<c>@a</c>, <c>//</c>, a child step without axis), operands that are not primary
/// expressions are put in parentheses, and names are written with their prefix if they have one,
/// otherwise as URI-qualified names. Only explain uses it; evaluation never prints an expression.
/// </summary>
public sealed class ExprPrinter
{
    /// <summary>The default maximum length of a printed expression.</summary>
    public const int DefaultMaxLength = 200;
    private const string Ellipsis = "...";
    // The expression tree comes from the parser, whose depth is limited, but the printer runs on the
    // caller's stack: deeper parts are elided
    private const int MaxDepth = 100;

    private readonly StringBuilder sb = new StringBuilder();
    private readonly int maxLength;

    private ExprPrinter(int maxLength)
    {
        this.maxLength = maxLength;
    }

    private bool IsFull()
    {
        return this.sb.Length > maxLength;
    }

    private ExprPrinter AppendImpl(string s)
    {
        this.sb.Append(s);
        return this;
    }

    private static string GetName(XdmQName name, bool function)
    {
        if (name.HasPrefix)
            return name.LexicalName;
        if (!name.HasNamespace)
            return name.LocalName;
        // Unprefixed function names are in the default function namespace
        if (function && XdmConstants.NsFn.Equals(name.NamespaceUri))
            return name.LocalName;
        return name.EQName;
    }

    private static string GetStringLiteral(string s)
    {
        return "'" + s.Replace("'", "''") + "'";
    }

    private void Literal(XdmAtomic value)
    {
        var type = value.Type;
        if (type == AtomicType.String)
            AppendImpl(GetStringLiteral(value.StringValue));
        else
            if (type == AtomicType.Integer)
                AppendImpl(value.Lexical);
            else
                if (type == AtomicType.Decimal)
                {
                    var lexical = value.Lexical;
                    // A decimal literal needs a dot, or it would be read as an integer
                    AppendImpl(lexical.IndexOf('.') >= 0 ? lexical : lexical + ".0");
                }
                else
                    AppendImpl(type.QualifiedName).AppendImpl("(").AppendImpl(GetStringLiteral(value.Lexical)).AppendImpl(")");
    }

    private static string GetNameTest(NodeTest test)
    {
        if (test.AnyName)
            return "*";
        var name = test.Name;
        if (test.AnyNamespace)
            return "*:" + (name == null ? "*" : name.LocalName);
        if (test.AnyLocalName)
        {
            if (name == null)
                return "*";
            return name.HasPrefix ? name.Prefix + ":*" : "Q{" + name.NamespaceUri + "}*";
        }
        return name == null ? "*" : GetName(name, false);
    }

    private void NodeTestImpl(NodeTest? test)
    {
        if (test == null)
        {
            AppendImpl("node()");
            return;
        }
        switch (test.Kind)
        {
            case NodeTestKind.Name:
                AppendImpl(GetNameTest(test));
                break;
            case NodeTestKind.AnyNode:
                AppendImpl("node()");
                break;
            case NodeTestKind.Text:
                AppendImpl("text()");
                break;
            case NodeTestKind.Comment:
                AppendImpl("comment()");
                break;
            case NodeTestKind.ProcessingInstruction:
                AppendImpl("processing-instruction(").AppendImpl(test.Name == null ? "" : test.Name.LocalName).AppendImpl(")");
                break;
            case NodeTestKind.Element:
            case NodeTestKind.Attribute:
                AppendImpl(test.Kind == NodeTestKind.Element ? "element(" : "attribute(");
                if (test.Name != null || test.AnyName || test.TypeName != null)
                {
                    AppendImpl(test.Name == null ? "*" : GetNameTest(test));
                    if (test.TypeName != null)
                    {
                        AppendImpl(", ").AppendImpl(GetName(test.TypeName, false));
                        if (test.Nillable)
                            AppendImpl("?");
                    }
                }
                AppendImpl(")");
                break;
            case NodeTestKind.Document:
                AppendImpl("document-node(");
                if (test.Inner != null)
                    NodeTestImpl(test.Inner);
                AppendImpl(")");
                break;
            case NodeTestKind.NamespaceNode:
                AppendImpl("namespace-node()");
                break;
            case NodeTestKind.SchemaElement:
                AppendImpl("schema-element(").AppendImpl(test.Name == null ? "" : GetName(test.Name, false)).AppendImpl(")");
                break;
            case NodeTestKind.SchemaAttribute:
                AppendImpl("schema-attribute(").AppendImpl(test.Name == null ? "" : GetName(test.Name, false)).AppendImpl(")");
                break;
            default:
                AppendImpl(test.Kind.ToString());
                break;
        }
    }

    private void ItemTypeImpl(ItemType? type)
    {
        if (type == null)
        {
            AppendImpl("item()");
            return;
        }
        if (type.SchemaType != null && type.SchemaType.Name != null)
        {
            AppendImpl(GetName(type.SchemaType.Name, false));
            return;
        }
        switch (type.Kind)
        {
            case ItemType.ItemKind.Atomic:
                AppendImpl(type.AtomicType == null ? "xs:anyAtomicType" : type.AtomicType.Value.QualifiedName);
                break;
            case ItemType.ItemKind.Node:
                NodeTestImpl(type.NodeTest);
                break;
            case ItemType.ItemKind.Function:
                if (type.Wildcard || type.ParamTypes == null)
                    AppendImpl("function(*)");
                else
                {
                    AppendImpl("function(");
                    var @params = type.ParamTypes;
                    for (var i = 0; i < @params.Count; ++i)
                    {
                        if (i > 0)
                            AppendImpl(", ");
                        SeqType(@params[i]);
                    }
                    AppendImpl(") as ");
                    SeqType(type.ReturnType);
                }
                break;
            case ItemType.ItemKind.Map:
                if (type.Wildcard || type.MapKeyType == null)
                    AppendImpl("map(*)");
                else
                {
                    AppendImpl("map(").AppendImpl(type.MapKeyType.Value.QualifiedName).AppendImpl(", ");
                    SeqType(type.ValueType);
                    AppendImpl(")");
                }
                break;
            case ItemType.ItemKind.Array:
                if (type.Wildcard || type.ValueType == null)
                    AppendImpl("array(*)");
                else
                {
                    AppendImpl("array(");
                    SeqType(type.ValueType);
                    AppendImpl(")");
                }
                break;
            default:
                AppendImpl("item()");
                break;
        }
    }

    private void SeqType(SeqType? type)
    {
        if (type == null)
        {
            AppendImpl("item()*");
            return;
        }
        if (type.Empty)
        {
            AppendImpl("empty-sequence()");
            return;
        }
        var itemType = type.ItemType;
        // An occurrence indicator after a function test needs parentheses around the test
        var parens = itemType != null &&
            itemType.Kind == ItemType.ItemKind.Function &&
            !itemType.Wildcard &&
            type.Occurrence != Occurrence.One;
        if (parens)
            AppendImpl("(");
        ItemTypeImpl(itemType);
        if (parens)
            AppendImpl(")");
        switch (type.Occurrence)
        {
            case Occurrence.ZeroOrOne:
                AppendImpl("?");
                break;
            case Occurrence.ZeroOrMore:
                AppendImpl("*");
                break;
            case Occurrence.OneOrMore:
                AppendImpl("+");
                break;
            default:
                break;
        }
    }

    private static string GetBinaryOp(BinaryOp op)
    {
        return (op) switch
        {
            BinaryOp.And => "and",
            BinaryOp.Or => "or",
            BinaryOp.Add => "+",
            BinaryOp.Subtract => "-",
            BinaryOp.Multiply => "*",
            BinaryOp.Divide => "div",
            BinaryOp.IntegerDivide => "idiv",
            BinaryOp.Modulo => "mod",
            _ => throw new InvalidOperationException(),
        };
    }


    public static string GetComparisonOp(ComparisonOp op)
    {
        return (op) switch
        {
            ComparisonOp.GeneralEq => "=",
            ComparisonOp.GeneralNe => "!=",
            ComparisonOp.GeneralLt => "<",
            ComparisonOp.GeneralLe => "<=",
            ComparisonOp.GeneralGt => ">",
            ComparisonOp.GeneralGe => ">=",
            ComparisonOp.ValueEq => "eq",
            ComparisonOp.ValueNe => "ne",
            ComparisonOp.ValueLt => "lt",
            ComparisonOp.ValueLe => "le",
            ComparisonOp.ValueGt => "gt",
            ComparisonOp.ValueGe => "ge",
            ComparisonOp.NodeIs => "is",
            ComparisonOp.NodePrecedes => "<<",
            ComparisonOp.NodeFollows => ">>",
            _ => throw new InvalidOperationException(),
        };
    }

    private static bool IsPrimaryLike(IExpr expr)
    {
        return expr is IExpr.LiteralExpr ||
            expr is IExpr.VarRefExpr ||
            expr is IExpr.ContextItemExpr ||
            expr is IExpr.FunctionCallExpr ||
            expr is IExpr.NamedFunctionRefExpr ||
            expr is IExpr.InlineFunctionExpr ||
            expr is IExpr.DynamicCallExpr ||
            expr is IExpr.SequenceExpr ||
            expr is IExpr.PathExpr ||
            expr is IExpr.FilterExpr ||
            expr is IExpr.MapConstructorExpr ||
            expr is IExpr.ArrayConstructorExpr ||
            expr is IExpr.LookupExpr ||
            expr is IExpr.PlaceholderExpr;
    }

    private void OperandImpl(IExpr expr, int depth)
    {
        if (IsPrimaryLike(expr))
            ExprImpl(expr, depth);
        else
        {
            AppendImpl("(");
            ExprImpl(expr, depth);
            AppendImpl(")");
        }
    }

    /// <summary>
    /// Print the operand of a postfix expression (the primary of a filter, the base of a lookup or a
    /// dynamic call) or a step: a path needs parentheses there too, since <c>(a/b)[1]</c> is
    /// not <c>a/b[1]</c>.
    /// </summary>
    private void PostfixOperand(IExpr expr, int depth)
    {
        if (expr is IExpr.PathExpr)
        {
            AppendImpl("(");
            ExprImpl(expr, depth);
            AppendImpl(")");
        }
        else
            OperandImpl(expr, depth);
    }

    private void List(List<IExpr> exprs, int depth)
    {
        for (var i = 0; i < exprs.Count && !IsFull(); ++i)
        {
            if (i > 0)
                AppendImpl(", ");
            ExprImpl(exprs[i], depth);
        }
    }

    private void PredicatesImpl(List<IExpr> predicates, int depth)
    {
        foreach (var predicate in predicates)
        {
            if (IsFull())
                return;
            AppendImpl("[");
            ExprImpl(predicate, depth);
            AppendImpl("]");
        }
    }

    private void BindingsImpl(List<IExpr.Binding> bindings, string assign, int depth)
    {
        for (var i = 0; i < bindings.Count && !IsFull(); ++i)
        {
            var binding = bindings[i];
            if (i > 0)
                AppendImpl(", ");
            AppendImpl("$").AppendImpl(GetName(binding.Name, false));
            if (binding.Type != null)
            {
                AppendImpl(" as ");
                SeqType(binding.Type);
            }
            AppendImpl(assign);
            ExprImpl(binding.Expr, depth);
        }
    }

    private static bool IsDescendantOrSelfNode(IExpr.StepExpr step)
    {
        return step.Axis == Axis.DescendantOrSelf &&
            step.Postfix == null &&
            step.Predicates.Count == 0 &&
            step.Test != null &&
            step.Test.Kind == NodeTestKind.AnyNode;
    }

    /// <summary>
    /// Print a step, abbreviated where the abbreviation means the same (the parser does not record
    /// whether it was written abbreviated): <c>@</c> for the attribute axis, no axis for the
    /// child axis, <c>..</c> for <c>parent::node()</c>, and nothing for
    /// <c>descendant-or-self::node()</c> between two steps (<c>//</c>).
    /// </summary>
    private void Step(IExpr.StepExpr step, bool inner, int depth)
    {
        if (step.Postfix != null)
            PostfixOperand(step.Postfix, depth);
        else
            if (!inner || !IsDescendantOrSelfNode(step))
            {
                var axis = step.Axis;
                if (axis == Axis.Attribute)
                    AppendImpl("@");
                else
                    if (axis == Axis.Parent && step.Test != null && step.Test.Kind == NodeTestKind.AnyNode)
                    {
                        AppendImpl("..");
                        PredicatesImpl(step.Predicates, depth);
                        return;
                    }
                    else
                        if (axis != null && axis != Axis.Child)
                            AppendImpl(axis.Value.Name).AppendImpl("::");
                NodeTestImpl(step.Test);
            }
        PredicatesImpl(step.Predicates, depth);
    }

    private void LookupKey(IExpr? key, int depth)
    {
        if (key == null)
            AppendImpl("*");
        else
            if (key is IExpr.LiteralExpr literal &&
            literal.Value.Type == AtomicType.String &&
            XmlNames.IsNCName(literal.Value.StringValue))
                AppendImpl(literal.Value.StringValue);
            else
                if (key is IExpr.LiteralExpr integerLiteral && integerLiteral.Value.Type == AtomicType.Integer)
                    AppendImpl(integerLiteral.Value.Lexical);
                else
                {
                    AppendImpl("(");
                    ExprImpl(key, depth);
                    AppendImpl(")");
                }
    }

    private void ExprImpl(IExpr expr, int parentDepth)
    {
        if (IsFull())
            return;
        var depth = parentDepth + 1;
        if (depth > MaxDepth)
        {
            AppendImpl(Ellipsis);
            return;
        }
        switch (expr)
        {
            case IExpr.LiteralExpr literal:
                Literal(literal.Value);
                break;
            case IExpr.VarRefExpr var:
                AppendImpl("$").AppendImpl(GetName(var.Name, false));
                break;
            case IExpr.ContextItemExpr ctx:
                AppendImpl(".");
                break;
            case IExpr.FunctionCallExpr call:
                {
                    AppendImpl(GetName(call.Name, true)).AppendImpl("(");
                    List(call.Args, depth);
                    AppendImpl(")");
                }
                break;
            case IExpr.PlaceholderExpr placeholder:
                AppendImpl("?");
                break;
            case IExpr.NamedFunctionRefExpr @ref:
                AppendImpl(GetName(@ref.Name, true)).AppendImpl("#")
                                                                                                                                                                                          .AppendImpl(Convert.ToString(@ref.Arity, CultureInfo.InvariantCulture));
                break;
            case IExpr.InlineFunctionExpr inline:
                {
                    AppendImpl("function(");
                    var @params = inline.Params;
                    for (var i = 0; i < @params.Count; ++i)
                    {
                        if (i > 0)
                            AppendImpl(", ");
                        AppendImpl("$").AppendImpl(GetName(@params[i].Name, false));
                        if (@params[i].Type != null)
                        {
                            AppendImpl(" as ");
                            SeqType(@params[i].Type);
                        }
                    }
                    AppendImpl(")");
                    if (inline.ReturnType != null)
                    {
                        AppendImpl(" as ");
                        SeqType(inline.ReturnType);
                    }
                    AppendImpl(" { ");
                    ExprImpl(inline.Body, depth);
                    AppendImpl(" }");
                }
                break;
            case IExpr.DynamicCallExpr dyn:
                {
                    PostfixOperand(dyn.Base, depth);
                    AppendImpl("(");
                    List(dyn.Args, depth);
                    AppendImpl(")");
                }
                break;
            case IExpr.SequenceExpr seq:
                {
                    AppendImpl("(");
                    List(seq.Items, depth);
                    AppendImpl(")");
                }
                break;
            case IExpr.BinaryExpr bin:
                {
                    OperandImpl(bin.Left, depth);
                    AppendImpl(" ").AppendImpl(GetBinaryOp(bin.Op)).AppendImpl(" ");
                    OperandImpl(bin.Right, depth);
                }
                break;
            case IExpr.UnaryExpr unary:
                {
                    AppendImpl(unary.Negate ? "-" : "+");
                    OperandImpl(unary.Operand, depth);
                }
                break;
            case IExpr.ComparisonExpr comp:
                {
                    OperandImpl(comp.Left, depth);
                    AppendImpl(" ").AppendImpl(GetComparisonOp(comp.Op)).AppendImpl(" ");
                    OperandImpl(comp.Right, depth);
                }
                break;
            case IExpr.SetExpr set:
                {
                    OperandImpl(set.Left, depth);
                    AppendImpl((set.Op) switch
                    {
                        IExpr.SetExpr.SetOp.Union => " | ",
                        IExpr.SetExpr.SetOp.Intersect => " intersect ",
                        IExpr.SetExpr.SetOp.Except => " except ",
                        _ => throw new InvalidOperationException()
                    });
                    OperandImpl(set.Right, depth);
                }
                break;
            case IExpr.RangeExpr range:
                {
                    OperandImpl(range.From, depth);
                    AppendImpl(" to ");
                    OperandImpl(range.To, depth);
                }
                break;
            case IExpr.StringConcatExpr concat:
                {
                    for (var i = 0; i < concat.Parts.Count && !IsFull(); ++i)
                    {
                        if (i > 0)
                            AppendImpl(" || ");
                        OperandImpl(concat.Parts[i], depth);
                    }
                }
                break;
            case IExpr.IfExpr @if:
                {
                    AppendImpl("if (");
                    ExprImpl(@if.Condition, depth);
                    AppendImpl(") then ");
                    OperandImpl(@if.ThenExpr, depth);
                    AppendImpl(" else ");
                    OperandImpl(@if.ElseExpr, depth);
                }
                break;
            case IExpr.ForExpr @for:
                {
                    AppendImpl("for ");
                    BindingsImpl(@for.Bindings, " in ", depth);
                    AppendImpl(" return ");
                    OperandImpl(@for.Body, depth);
                }
                break;
            case IExpr.LetExpr let:
                {
                    AppendImpl("let ");
                    BindingsImpl(let.Bindings, " := ", depth);
                    AppendImpl(" return ");
                    OperandImpl(let.Body, depth);
                }
                break;
            case IExpr.QuantifiedExpr quant:
                {
                    AppendImpl(quant.Every ? "every " : "some ");
                    BindingsImpl(quant.Bindings, " in ", depth);
                    AppendImpl(" satisfies ");
                    OperandImpl(quant.Satisfies, depth);
                }
                break;
            case IExpr.SimpleMapExpr map:
                {
                    for (var i = 0; i < map.Steps.Count && !IsFull(); ++i)
                    {
                        if (i > 0)
                            AppendImpl(" ! ");
                        OperandImpl(map.Steps[i], depth);
                    }
                }
                break;
            case IExpr.PathExpr path:
                {
                    if (path.Start != null)
                        PostfixOperand(path.Start, depth);
                    var steps = path.Steps;
                    if (path.Absolute)
                        AppendImpl("/");
                    for (var i = 0; i < steps.Count && !IsFull(); ++i)
                    {
                        if (i > 0 || path.Start != null)
                            AppendImpl("/");
                        // A step before this one: the start expression, the root or an earlier step
                        var afterStep = i > 0 || path.Start != null || path.Absolute;
                        Step(steps[i], afterStep && i + 1 < steps.Count, depth);
                    }
                }
                break;
            case IExpr.FilterExpr filter:
                {
                    PostfixOperand(filter.Primary, depth);
                    PredicatesImpl(filter.Predicates, depth);
                }
                break;
            case IExpr.InstanceOfExpr instance:
                {
                    OperandImpl(instance.Operand, depth);
                    AppendImpl(" instance of ");
                    SeqType(instance.Type);
                }
                break;
            case IExpr.TreatExpr treat:
                {
                    OperandImpl(treat.Operand, depth);
                    AppendImpl(" treat as ");
                    SeqType(treat.Type);
                }
                break;
            case IExpr.CastExpr cast:
                {
                    OperandImpl(cast.Operand, depth);
                    AppendImpl(cast.Castable ? " castable as " : " cast as ");
                    SeqType(cast.Type);
                }
                break;
            case IExpr.MapConstructorExpr mapCons:
                {
                    AppendImpl("map { ");
                    for (var i = 0; i < mapCons.Keys.Count && !IsFull(); ++i)
                    {
                        if (i > 0)
                            AppendImpl(", ");
                        OperandImpl(mapCons.Keys[i], depth);
                        AppendImpl(" : ");
                        OperandImpl(mapCons.Values[i], depth);
                    }
                    AppendImpl(" }");
                }
                break;
            case IExpr.ArrayConstructorExpr array:
                {
                    AppendImpl(array.Curly ? "array { " : "[");
                    List(array.Items, depth);
                    AppendImpl(array.Curly ? " }" : "]");
                }
                break;
            case IExpr.LookupExpr lookup:
                {
                    if (lookup.Base != null)
                        PostfixOperand(lookup.Base, depth);
                    AppendImpl("?");
                    LookupKey(lookup.Key, depth);
                }
                break;
            default:
                AppendImpl(expr.GetType().Name);
                break;
        }
    }

    /// <summary>Print an expression as XPath text.</summary>
    public static string GetAsString(IExpr expr, int maxLength)
    {
        var printer = new ExprPrinter(maxLength);
        printer.ExprImpl(expr, 0);
        var sb = printer.sb;
        if (sb.Length > maxLength)
        {
            sb.Length = maxLength;
            sb.Append(Ellipsis);
        }
        return sb.ToString();
    }

    /// <summary>Print an expression as XPath text, cut off after.DEFAULT_MAX_LENGTH characters.</summary>
    public static string GetAsString(IExpr expr)
    {
        return GetAsString(expr, DefaultMaxLength);
    }

    /// <summary>Print a sequence type as XPath text (<c>xs:string?</c>, <c>element(a)*</c>).</summary>
    public static string GetAsString(SeqType? type)
    {
        var printer = new ExprPrinter(int.MaxValue);
        printer.SeqType(type);
        return printer.sb.ToString();
    }

    /// <summary>Print a node test as XPath text (<c>a</c>, <c>*:b</c>, <c>text()</c>).</summary>
    public static string GetAsString(NodeTest? test)
    {
        var printer = new ExprPrinter(int.MaxValue);
        printer.NodeTestImpl(test);
        return printer.sb.ToString();
    }
}
