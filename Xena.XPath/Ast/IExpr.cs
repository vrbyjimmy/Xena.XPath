// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Ast;

/// <summary>
/// A parsed XPath 3.1 expression. All names are resolved to expanded names at
/// parse time against the static context, so evaluation never needs a prefix
/// map. Arrow expressions are desugared by the parser (<c>a =&gt; f(b)</c>
/// becomes the call <c>f(a, b)</c>, <c>a =&gt; $f(b)</c> a dynamic
/// call), so there is no arrow node. The "//" abbreviation is expanded to an
/// explicit <c>descendant-or-self::node()</c> step.
/// </summary>
public interface IExpr
{
    /// <summary>
    /// A string, integer, decimal or double literal. The sequence of the value is
    /// built once with the expression and returned by every evaluation; it does
    /// not take part in equality.
    /// </summary>
    public sealed record LiteralExpr(XdmAtomic Value, XdmSequence Sequence) : IExpr
    {
        /// <summary>Gets the singleton sequence of the value.</summary>
        public XdmSequence Sequence { get; } = Sequence.IsSingleton && ReferenceEquals(Sequence[0], Value)
            ? Sequence
            : throw new ArgumentException("The sequence of a literal must be the singleton sequence of its value");

        /// <summary>A literal with the singleton sequence of its value.</summary>
        public LiteralExpr(XdmAtomic value)
            : this(value, XdmSequence.Of(value))
        {
        }

        /// <summary>Gets whether the other literal is of the same value (the sequence takes no part).</summary>
        /// <param name="other">The other literal.</param>
        /// <returns>Whether equal.</returns>
        public bool Equals(LiteralExpr? other)
        {
            return other is not null && Value.Equals(other.Value);
        }

        public override int GetHashCode()
        {
            return Value.GetHashCode();
        }

        public override string ToString()
        {
            return "LiteralExpr[value=" + Value + "]";
        }
    }

    /// <summary>A variable reference <c>$name</c>.</summary>
    public sealed record VarRefExpr(XdmQName Name) : IExpr
    { }

    /// <summary>The context item expression <c>.</c></summary>
    public sealed record ContextItemExpr() : IExpr
    { }

    /// <summary>
    /// A static function call; an argument may be a PlaceholderExpr. The
    /// site caches the resolution of name and arity in the function library of the
    /// evaluation (see FunctionCallSite); it does not take part in
    /// equality.
    /// </summary>
    public sealed record FunctionCallExpr(XdmQName Name, List<IExpr> Args, FunctionCallSite Site) :
                                                    IExpr
    {
        /// <summary>A call with its own, empty resolution cache.</summary>
        public FunctionCallExpr(XdmQName name, List<IExpr> args)
            : this(name, args, new FunctionCallSite())
        {
        }
    }

    /// <summary>The argument placeholder <c>?</c> of a partial function application.</summary>
    public sealed record PlaceholderExpr() : IExpr
    { }

    /// <summary>
    /// A named function reference <c>name#arity</c>. The site caches the
    /// resolution of name and arity in the function library of the evaluation as
    /// for a static call (see FunctionCallSite); it does not take part in
    /// equality.
    /// </summary>
    public sealed record NamedFunctionRefExpr(XdmQName Name, int Arity, FunctionCallSite Site) : IExpr
    {
        /// <summary>A reference with its own, empty resolution cache.</summary>
        public NamedFunctionRefExpr(XdmQName name, int arity)
            : this(name, arity, new FunctionCallSite())
        {
        }
    }

    /// <summary>One parameter of an inline function.</summary>
    public sealed record Param(XdmQName Name, SeqType? Type)
    { }

    /// <summary>An inline function expression <c>function($a as T, ...) as R { body }</c>.</summary>
    public sealed record InlineFunctionExpr(List<Param> Params, SeqType? ReturnType, IExpr Body) : IExpr
    { }

    /// <summary>
    /// A dynamic function call <c>base(args)</c>; an argument may be a
    /// PlaceholderExpr.
    /// </summary>
    public sealed record DynamicCallExpr(IExpr Base, List<IExpr> Args) : IExpr
    { }

    /// <summary>
    /// The comma operator and parenthesised sequences; the empty sequence has no
    /// items.
    /// </summary>
    public sealed record SequenceExpr(List<IExpr> Items) : IExpr
    { }

    /// <summary>
    /// The logical operators <c>and</c>/<c>or</c> and the
    /// arithmetic operators, see EBinaryOp.
    /// </summary>
    public sealed record BinaryExpr(BinaryOp Op, IExpr Left, IExpr Right) : IExpr
    { }

    /// <summary>Unary minus (<c>negate</c>) or plus.</summary>
    public sealed record UnaryExpr(bool Negate, IExpr Operand) : IExpr
    { }

    /// <summary>A general, value or node comparison, see EComparisonOp.</summary>
    public sealed record ComparisonExpr(ComparisonOp Op, IExpr Left, IExpr Right) : IExpr
    { }

    /// <summary>
    /// The node tests of a union whose operands are all relative paths of one
    /// <c>attribute::</c> or <c>child::</c> step without predicates,
    /// such as <c>@*|*|comment()</c>. From one context node it selects the
    /// attributes that pass one of the attribute tests, followed by the children
    /// that pass one of the child tests: that is document order without
    /// duplicates, so the union can be evaluated in one scan of each axis.
    /// </summary>
    public sealed record StepUnion(List<NodeTest> AttributeTests, List<NodeTest> ChildTests)
    {
        private static StepExpr? GetSingleStep(IExpr expr)
        {
            if (!(expr is PathExpr path) ||
                path.Start != null ||
                path.Absolute ||
                path.Steps.Count != 1)
                return null;
            var step = path.Steps[0];
            if (step.Postfix != null ||
                step.Test == null ||
                step.Predicates.Count != 0 ||
                (step.Axis != Axis.Attribute && step.Axis != Axis.Child))
                return null;
            return step;
        }

        /// <summary>Add the tests of one union operand.</summary>
        private static bool AddOperand(IExpr expr, List<NodeTest> attributeTests, List<NodeTest> childTests)
        {
            if (expr is SetExpr set)
            {
                // The operand was built first, so its own plan is known
                if (set.StepUnion == null)
                    return false;
                attributeTests.AddRange(set.StepUnion.AttributeTests);
                childTests.AddRange(set.StepUnion.ChildTests);
                return true;
            }
            var step = GetSingleStep(expr);
            if (step == null)
                return false;
            if (step.Axis == Axis.Attribute)
                attributeTests.Add(step.Test!);
            else
                childTests.Add(step.Test!);
            return true;
        }


        internal static StepUnion? Of(SetExpr.SetOp op, IExpr left, IExpr right)
        {
            if (op != SetExpr.SetOp.Union)
                return null;
            List<NodeTest> attributeTests = new();
            List<NodeTest> childTests = new();
            if (!AddOperand(left, attributeTests, childTests) || !AddOperand(right, attributeTests, childTests))
                return null;
            return new StepUnion([.. attributeTests], [.. childTests]);
        }
    }

    /// <summary>
    /// <c>union</c>/<c>|</c>, <c>intersect</c> and
    /// <c>except</c>. <c>stepUnion</c> is derived from the operator
    /// and the operands (see StepUnion); an evaluator may use it in place
    /// of evaluating the operands.
    /// </summary>
    public sealed record SetExpr(SetExpr.SetOp Op, IExpr Left, IExpr Right, StepUnion? StepUnion) :
                                  IExpr
    {
        /// <summary>The set operators.</summary>
        public enum SetOp
        {
            /// <summary><c>union</c> or <c>|</c>.</summary>
            Union,
            /// <summary><c>intersect</c>.</summary>
            Intersect,
            /// <summary><c>except</c>.</summary>
            Except
        }

        /// <summary>A set expression with the step union derived from its operands.</summary>
        public SetExpr(SetOp op, IExpr left, IExpr right)
            : this(op, left, right, StepUnion.Of(op, left, right))
        {
        }
    }

    /// <summary>The range expression <c>from to to</c>.</summary>
    public sealed record RangeExpr(IExpr From, IExpr To) : IExpr
    { }

    /// <summary>
    /// The string concatenation operator <c>||</c> with two or more
    /// operands.
    /// </summary>
    public sealed record StringConcatExpr(List<IExpr> Parts) : IExpr
    { }

    /// <summary>
    /// A conditional expression
    /// <c>if (condition) then thenExpr else elseExpr</c>.
    /// </summary>
    public sealed record IfExpr(IExpr Condition, IExpr ThenExpr, IExpr ElseExpr) : IExpr
    { }

    /// <summary>One variable binding of for, let and quantified expressions.</summary>
    public sealed record Binding(XdmQName Name, SeqType? Type, IExpr Expr)
    { }

    /// <summary>A for expression <c>for $v in e, ... return body</c>.</summary>
    public sealed record ForExpr(List<Binding> Bindings, IExpr Body) : IExpr
    { }

    /// <summary>A let expression <c>let $v := e, ... return body</c>.</summary>
    public sealed record LetExpr(List<Binding> Bindings, IExpr Body) : IExpr
    { }

    /// <summary>A quantified expression <c>some</c> / <c>every</c>.</summary>
    public sealed record QuantifiedExpr(bool Every, List<Binding> Bindings, IExpr Satisfies) : IExpr
    { }

    /// <summary>
    /// A simple map expression <c>e1 ! e2 ! e3</c> with at least two
    /// steps.
    /// </summary>
    public sealed record SimpleMapExpr(List<IExpr> Steps) : IExpr
    { }

    /// <summary>
    /// One step of a path. Either an axis step (axis, test, predicates) or, when
    /// <c>postfix</c> is set, an arbitrary expression evaluated once per
    /// context item (<c>a/f(.)</c>, <c>a/$x</c>, <c>a/(b|c)</c>);
    /// then axis and test are <c>null</c> and the predicates apply to its
    /// result.
    /// </summary>
    public sealed record StepExpr(Axis? Axis, bool AxisExplicit, NodeTest? Test, List<IExpr> Predicates, IExpr? Postfix, StepExpr? Fused)
    {
        /// <summary>A step without a fused <c>descendant::</c> step.</summary>
        public StepExpr(Axis? axis, bool axisExplicit, NodeTest? test, List<IExpr> predicates, IExpr? postfix)
            : this(axis, axisExplicit, test, predicates, postfix, null)
        {
        }
    }

    /// <summary>
    /// A path. <c>start</c> is the expression a relative path hangs off (a
    /// primary expression with its predicates) or <c>null</c> for a pure
    /// location path. <c>absolute</c> marks a leading <c>/</c>; with
    /// no steps it is the root expression <c>/</c>.
    /// </summary>
    public sealed record PathExpr(IExpr? Start, bool Absolute, List<StepExpr> Steps) : IExpr
    { }

    /// <summary>A primary expression followed by predicates: <c>$x[1]</c>.</summary>
    public sealed record FilterExpr(IExpr Primary, List<IExpr> Predicates) : IExpr
    { }

    /// <summary>An instance of expression <c>operand instance of type</c>.</summary>
    public sealed record InstanceOfExpr(IExpr Operand, SeqType Type) : IExpr
    { }

    /// <summary>A treat expression <c>operand treat as type</c>.</summary>
    public sealed record TreatExpr(IExpr Operand, SeqType Type) : IExpr
    { }

    /// <summary>
    /// A <c>cast as</c> / <c>castable as</c> expression; the type is a
    /// SingleType (atomic with optional <c>?</c>).
    /// </summary>
    public sealed record CastExpr(IExpr Operand, SeqType Type, bool Castable) : IExpr
    { }

    /// <summary>A map constructor <c>map { k : v, ... }</c>.</summary>
    public sealed record MapConstructorExpr(List<IExpr> Keys, List<IExpr> Values) : IExpr
    { }

    /// <summary>
    /// An array constructor <c>[a, b]</c> (curly = false, one member per
    /// item) or <c>array { e }</c> (curly = true).
    /// </summary>
    public sealed record ArrayConstructorExpr(List<IExpr> Items, bool Curly) : IExpr
    { }

    /// <summary>
    /// The lookup operator. <c>base</c> is <c>null</c> for the unary
    /// form <c>?key</c>, <c>key</c> is <c>null</c> for the
    /// wildcard <c>?*</c>.
    /// </summary>
    public sealed record LookupExpr(IExpr? Base, IExpr? Key) : IExpr
    { }
}
