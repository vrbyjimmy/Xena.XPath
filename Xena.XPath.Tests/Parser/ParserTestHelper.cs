// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Ast.IExpr;
using Xena.XPath.Parser;

using ItemKind = Xena.XPath.Ast.ItemType.ItemKind;

namespace Xena.XPath.Tests.Parser;

/// <summary>
/// Test helpers: a static context with a small function library and a compact
/// S-expression printer for the AST.
/// </summary>
sealed class ParserTestHelper
{
    private static readonly ParserTestHelper Instance = new ParserTestHelper();

    private ParserTestHelper()
    { }

    internal static string Signature(int arity)
    {
        var sb = new StringBuilder("(");
        for (var i = 0; i < arity; ++i)
        {
            if (i > 0)
                sb.Append(", ");
            sb.Append("item()*");
        }
        return sb.Append(") as item()*").ToString();
    }

    internal static void Register(FunctionLibrary lib, string ns, string local, params int[] arities)
    {
        foreach (var n in arities)
            lib.Register(ns, local, Signature(n), (ctx, args) => XdmSequence.Empty);
    }

    internal static FunctionLibrary CreateLibrary()
    {
        var ret = new FunctionLibrary();
        var fn = XdmConstants.NsFn;
        Register(ret, fn, "true", 0);
        Register(ret, fn, "false", 0);
        Register(ret, fn, "count", 1);
        Register(ret, fn, "concat", 2);
        Register(ret, fn, "string-join", 1, 2);
        Register(ret, fn, "upper-case", 1);
        Register(ret, fn, "abs", 1);
        Register(ret, fn, "position", 0);
        Register(ret, fn, "last", 0);
        Register(ret, fn, "not", 1);
        Register(ret, fn, "string", 0, 1);
        Register(ret, fn, "sum", 1, 2);
        Register(ret, fn, "for-each", 2);
        Register(ret, fn, "filter", 2);
        Register(ret, fn, "fold-left", 3);
        Register(ret, fn, "name", 0, 1);
        Register(ret, fn, "exists", 1);
        Register(ret, fn, "empty", 1);
        Register(ret, fn, "substring", 2, 3);
        Register(ret, fn, "root", 0, 1);
        Register(ret, fn, "data", 0, 1);
        Register(ret, fn, "boolean", 1);
        Register(ret, fn, "number", 0, 1);
        Register(ret, fn, "reverse", 1);
        Register(ret, fn, "contains", 2, 3);
        Register(ret, fn, "string-length", 0, 1);
        Register(ret, fn, "subsequence", 2, 3);
        Register(ret, fn, "distinct-values", 1, 2);
        Register(ret, fn, "translate", 3);
        Register(ret, fn, "sort", 1, 2, 3);
        Register(ret, XdmConstants.NsXs, "integer", 1);
        Register(ret, XdmConstants.NsXs, "decimal", 1);
        Register(ret, XdmConstants.NsXs, "string", 1);
        Register(ret, FunctionLibrary.NsMap, "get", 2);
        Register(ret, FunctionLibrary.NsMap, "size", 1);
        Register(ret, FunctionLibrary.NsArray, "size", 1);
        Register(ret, FunctionLibrary.NsArray, "get", 2);
        Register(ret, FunctionLibrary.NsMath, "pi", 0);
        return ret;
    }

    internal static StaticContext CreateContext()
    {
        var ret = new StaticContext();
        ret.SetFunctionLibrary(CreateLibrary());
        ret.DeclareNamespace("p", "urn:p");
        ret.DeclareVariable(new XdmQName("v"));
        ret.DeclareVariable(new XdmQName("f"));
        ret.DeclareVariable(new XdmQName("m"));
        ret.DeclareVariable(new XdmQName("urn:p", "pv"));
        return ret;
    }

    internal static string Name(XdmQName? name)
    {
        if (name == null)
            return "null";
        var ns = name.NamespaceUri;
        string prefix;
        if (ns.Equals(XdmConstants.NsFn))
            prefix = "fn";
        else
            if (ns.Equals(XdmConstants.NsXs))
                prefix = "xs";
            else
                if (ns.Equals(FunctionLibrary.NsMap))
                    prefix = "map";
                else
                    if (ns.Equals(FunctionLibrary.NsArray))
                        prefix = "array";
                    else
                        if (ns.Equals(FunctionLibrary.NsMath))
                            prefix = "math";
                        else
                            return name.EQName;
        return prefix + ":" + name.LocalName;
    }

    private static string Literal(XdmAtomic value)
    {
        return (value.Type) switch
        {
            AtomicType.String => "'" + value.StringValue + "'",
            AtomicType.Integer => value.BigIntegerValue.ToString(CultureInfo.InvariantCulture),
            AtomicType.Decimal => value.BigDecimalValue.ToPlainString() + "dec",
            AtomicType.Double => Convert.ToString(value.Value, CultureInfo.InvariantCulture) + "dbl",
            _ => value.Type.ToString(),
        };
    }

    internal static string NodeTest(NodeTest test)
    {
        var kind = test.Kind;
        switch (kind)
        {
            case NodeTestKind.Name:
                if (test.AnyName)
                    return "*";
                if (test.AnyNamespace)
                    return "*:" + test.Name!.LocalName;
                if (test.AnyLocalName)
                    return "Q{" + test.Name!.NamespaceUri + "}*";
                return Name(test.Name);
            case NodeTestKind.AnyNode:
                return "node()";
            case NodeTestKind.Text:
                return "text()";
            case NodeTestKind.Comment:
                return "comment()";
            case NodeTestKind.NamespaceNode:
                return "namespace-node()";
            case NodeTestKind.ProcessingInstruction:
                return "processing-instruction(" + (test.Name == null ? "" : test.Name.LocalName) + ")";
            case NodeTestKind.Element:
            case NodeTestKind.Attribute:
                {
                    var sb = new StringBuilder(kind == NodeTestKind.Element ? "element(" : "attribute(");
                    if (test.AnyName)
                    {
                        if (test.TypeName != null)
                            sb.Append('*');
                    }
                    else
                        sb.Append(Name(test.Name));
                    if (test.TypeName != null)
                        sb.Append(',').Append(Name(test.TypeName)).Append(test.Nillable ? "?" : "");
                    return sb.Append(')').ToString();
                }
            case NodeTestKind.Document:
                return "document-node(" + (test.Inner == null ? "" : NodeTest(test.Inner)) + ")";
            default:
                return kind.ToString();
        }
    }

    internal static string ItemType(ItemType type)
    {
        return (type.Kind) switch
        {
            ItemKind.Item => "item()",
            ItemKind.Atomic => "xs:" + type.AtomicType!.Value.LocalName,
            ItemKind.Node => NodeTest(type.NodeTest!),
            ItemKind.Function => type.Wildcard ? "function(*)"
            : "function(" +
            string.Join(",", type.ParamTypes!.Select(SeqType)) +
            ") as " +
            SeqType(type.ReturnType!),
            ItemKind.Map => type.Wildcard ? "map(*)"
            : "map(xs:" + type.MapKeyType!.Value.LocalName + "," + SeqType(type.ValueType!) + ")",
            ItemKind.Array => type.Wildcard ? "array(*)" : "array(" + SeqType(type.ValueType!) + ")",
            _ => throw new InvalidOperationException(type.Kind.ToString()),
        };
    }

    internal static string SeqType(SeqType type)
    {
        if (type.Empty)
            return "empty-sequence()";
        var occ = (type.Occurrence) switch
        {
            Occurrence.One => "",
            Occurrence.ZeroOrOne => "?",
            Occurrence.ZeroOrMore => "*",
            Occurrence.OneOrMore => "+",
            _ => throw new InvalidOperationException(),
        };
        var item = ItemType(type.ItemType!);
        return (type.ListCast ? "list:" : "") +
            (type.ItemType!.Kind == ItemKind.Function && !type.ItemType.Wildcard ? "(" + item + ")"
            : item) +
            occ;
    }

    private static string List(List<IExpr> list)
    {
        var sb = new StringBuilder();
        foreach (var e in list)
            sb.Append(' ').Append(Print(e));
        return sb.ToString();
    }

    private static string Preds(List<IExpr> list)
    {
        var sb = new StringBuilder();
        foreach (var e in list)
            sb.Append('[').Append(Print(e)).Append(']');
        return sb.ToString();
    }

    private static string BindingsImpl(List<Binding> list, string sep)
    {
        var sb = new StringBuilder();
        foreach (var b in list)
            sb.Append(" ($").Append(Name(b.Name)).Append(sep).Append(Print(b.Expr)).Append(')');
        return sb.ToString();
    }

    internal static string Step(StepExpr step)
    {
        if (step.Postfix != null)
            return "{" + Print(step.Postfix) + "}" + Preds(step.Predicates);
        return step.Axis!.Value.Name + "::" + NodeTest(step.Test!) + Preds(step.Predicates);
    }

    private static string Lower(Enum e)
    {
        return JavaText.EnumName(e).ToLowerInvariant();
    }


    internal static string Print(IExpr? expr)
    {
        if (expr == null)
            return "*";
        switch (expr)
        {
            case IExpr.LiteralExpr e: return Literal(e.Value);
            case IExpr.VarRefExpr e: return "$" + Name(e.Name);
            case IExpr.ContextItemExpr e: return ".";
            case IExpr.FunctionCallExpr e: return "(" + Name(e.Name) + List(e.Args) + ")";
            case IExpr.PlaceholderExpr e: return "?";
            case IExpr.NamedFunctionRefExpr e: return Name(e.Name) + "#" + e.Arity;
            case IExpr.InlineFunctionExpr e:
                {
                    var sb = new StringBuilder("(function (");
                    var first = true;
                    foreach (var p in e.Params)
                    {
                        if (!first)
                            sb.Append(", ");
                        first = false;
                        sb.Append('$').Append(Name(p.Name));
                        if (p.Type != null)
                            sb.Append(" as ").Append(SeqType(p.Type));
                    }
                    sb.Append(')');
                    if (e.ReturnType != null)
                        sb.Append(" as ").Append(SeqType(e.ReturnType));
                    return sb.Append(' ').Append(Print(e.Body)).Append(')').ToString();
                }
            case IExpr.DynamicCallExpr e: return "(dyn " + Print(e.Base) + List(e.Args) + ")";
            case IExpr.SequenceExpr e: return "(seq" + List(e.Items) + ")";
            case IExpr.BinaryExpr e: return "(" + Lower(e.Op) + " " + Print(e.Left) + " " + Print(e.Right) + ")";
            case IExpr.UnaryExpr e: return "(" + (e.Negate ? "neg " : "plus ") + Print(e.Operand) + ")";
            case IExpr.ComparisonExpr e:
                return "(" +
                                                                                      Lower(e.Op) +
                                                                                          " " +
                                                                                          Print(e.Left) +
                                                                                          " " +
                                                                                          Print(e.Right) +
                                                                                          ")";
            case IExpr.SetExpr e: return "(" + Lower(e.Op) + " " + Print(e.Left) + " " + Print(e.Right) + ")";
            case IExpr.RangeExpr e: return "(to " + Print(e.From) + " " + Print(e.To) + ")";
            case IExpr.StringConcatExpr e: return "(concat" + List(e.Parts) + ")";
            case IExpr.IfExpr e:
                return "(if " +
                                                                      Print(e.Condition) +
                                                                          " " +
                                                                          Print(e.ThenExpr) +
                                                                          " " +
                                                                          Print(e.ElseExpr) +
                                                                          ")";
            case IExpr.ForExpr e: return "(for" + BindingsImpl(e.Bindings, " in ") + " " + Print(e.Body) + ")";
            case IExpr.LetExpr e: return "(let" + BindingsImpl(e.Bindings, " := ") + " " + Print(e.Body) + ")";
            case IExpr.QuantifiedExpr e:
                return "(" +
                                                                                      (e.Every ? "every" : "some") +
                                                                                          BindingsImpl(e.Bindings, " in ") +
                                                                                          " " +
                                                                                          Print(e.Satisfies) +
                                                                                          ")";
            case IExpr.SimpleMapExpr e: return "(map!" + List(e.Steps) + ")";
            case IExpr.PathExpr e:
                {
                    var sb = new StringBuilder("(path");
                    if (e.Absolute)
                        sb.Append(" /");
                    if (e.Start != null)
                        sb.Append(" ").Append(Print(e.Start));
                    foreach (var s in e.Steps)
                        sb.Append(' ').Append(Step(s));
                    return sb.Append(')').ToString();
                }
            case IExpr.FilterExpr e: return "(filter " + Print(e.Primary) + Preds(e.Predicates) + ")";
            case IExpr.InstanceOfExpr e: return "(instance " + Print(e.Operand) + " " + SeqType(e.Type) + ")";
            case IExpr.TreatExpr e: return "(treat " + Print(e.Operand) + " " + SeqType(e.Type) + ")";
            case IExpr.CastExpr e:
                return "(" +
                                                                          (e.Castable ? "castable " : "cast ") +
                                                                              Print(e.Operand) +
                                                                              " " +
                                                                              SeqType(e.Type) +
                                                                              ")";
            case IExpr.MapConstructorExpr e:
                {
                    var sb = new StringBuilder("(mapc");
                    for (var i = 0; i < e.Keys.Count; ++i)
                        sb.Append(" (").Append(Print(e.Keys[i])).Append(' ').Append(Print(e.Values[i])).Append(')');
                    return sb.Append(')').ToString();
                }
            case IExpr.ArrayConstructorExpr e: return "(" + (e.Curly ? "array{}" : "array") + List(e.Items) + ")";
            case IExpr.LookupExpr e:
                return e.Base == null ? "(ulookup " + Print(e.Key) + ")"
                                                                                                                  : "(lookup " + Print(e.Base) + " " + Print(e.Key) + ")";
        }
        throw new System.Diagnostics.UnreachableException();
    }

    /// <summary>Parse with the default test context and print.</summary>
    internal static string Parse(string expr)
    {
        return Print(XPathParser.Parse(expr, CreateContext()));
    }
}
