// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Parser;

namespace Xena.XPath.Tests.Parser;

/// <summary>Test class for StaticContext): AST shapes.</summary>
[TestClass]
public sealed class XPathParserTest
{
    private static void Check(string? expected, string expr)
    {
        Assert.AreEqual(expected, ParserTestHelper.Parse(expr), expr);
    }

    private static IExpr ParseImpl(string expr)
    {
        return XPathParser.Parse(expr, ParserTestHelper.CreateContext());
    }

    [TestMethod]
    public void TestLiterals()
    {
        var @int = (IExpr.LiteralExpr)ParseImpl("42");
        Assert.AreEqual(AtomicType.Integer, @int.Value.Type);
        Assert.AreEqual(new BigInteger(42), @int.Value.Value);

        var big = (IExpr.LiteralExpr)ParseImpl("123456789012345678901234567890");
        Assert.AreEqual(BigInteger.Parse("123456789012345678901234567890", CultureInfo.InvariantCulture), big.Value.Value);

        var dec = (IExpr.LiteralExpr)ParseImpl("1.50");
        Assert.AreEqual(AtomicType.Decimal, dec.Value.Type);
        Assert.AreEqual(BigDecimal.Parse("1.50"), dec.Value.Value);

        Assert.AreEqual(AtomicType.Decimal, ((IExpr.LiteralExpr)ParseImpl(".5")).Value.Type);
        Assert.AreEqual(AtomicType.Decimal, ((IExpr.LiteralExpr)ParseImpl("5.")).Value.Type);

        var dbl = (IExpr.LiteralExpr)ParseImpl("1.5e3");
        Assert.AreEqual(AtomicType.Double, dbl.Value.Type);
        Assert.AreEqual(1500d, dbl.Value.Value);
        Assert.AreEqual(AtomicType.Double, ((IExpr.LiteralExpr)ParseImpl("1E-2")).Value.Type);
        Assert.AreEqual(AtomicType.Double, ((IExpr.LiteralExpr)ParseImpl(".5e+1")).Value.Type);

        var str = (IExpr.LiteralExpr)ParseImpl("'it''s'");
        Assert.AreEqual(AtomicType.String, str.Value.Type);
        Assert.AreEqual("it's", str.Value.StringValue);
        Assert.AreEqual("say \"hi\"", ((IExpr.LiteralExpr)ParseImpl("\"say \"\"hi\"\"\"")).Value.StringValue);
        Assert.AreEqual("", ((IExpr.LiteralExpr)ParseImpl("''")).Value.StringValue);
        // No entity references in XPath
        Assert.AreEqual("&amp;", ((IExpr.LiteralExpr)ParseImpl("'&amp;'")).Value.StringValue);
    }

    [TestMethod]
    public void TestCommentsAndWhitespace()
    {
        Check("(add 1 2)", "1 (: comment :) + 2");
        Check("(add 1 2)", "1(: outer (: nested :) still :)+2");
        Check("(add 1 2)", "\t1\r\n+\n2 ");
        Check("(seq)", "( (: empty :) )");
    }

    [TestMethod]
    public void TestPrimaries()
    {
        Check(".", ".");
        Check("(seq)", "()");
        Check("1", "(1)");
        Check("(seq 1 2 3)", "(1, 2, 3)");
        Check("(seq 1 2)", "1, 2");
        Check("$v", "$v");
        Check("$v", "$ v");
        Check("$Q{urn:p}pv", "$p:pv");
        Check("$Q{urn:p}pv", "$Q{urn:p}pv");
        Check("$v", "$Q{}v");
        Check("(fn:true)", "true()");
        Check("(fn:count $v)", "count($v)");
        Check("(fn:count $v)", "fn:count($v)");
        Check("(fn:count $v)", "Q{http://www.w3.org/2005/xpath-functions}count($v)");
        Check("(fn:count $v)", "Q{  http://www.w3.org/2005/xpath-functions }count($v)");
        Check("(xs:integer '1')", "xs:integer('1')");
        Check("(math:pi)", "math:pi()");
        Check("(map:get $m 'a')", "map:get($m, 'a')");
    }

    [TestMethod]
    public void TestFunctionReferencesAndPartialApplication()
    {
        Check("fn:abs#1", "abs#1");
        Check("fn:string-join#2", "fn:string-join#2");
        Check("xs:integer#1", "xs:integer#1");
        Check("(fn:substring ? 1 ?)", "substring(?, 1, ?)");
        Check("(fn:concat 'a' ?)", "concat('a', ?)");
        Check("(dyn (fn:concat 'a' ?) 'b')", "(concat('a', ?))('b')");
        Check("(dyn $f ?)", "$f(?)");
        Check("(dyn (dyn $f 1) 2)", "$f(1)(2)");
        // A '?' not followed by ',' or ')' is a unary lookup
        Check("(fn:count (ulookup 'a'))", "count(?a)");
        // fn:concat is variadic
        Check("(fn:concat 1 2 3 4 5)", "concat(1, 2, 3, 4, 5)");
    }

    [TestMethod]
    public void TestInlineFunctions()
    {
        Check("(function () 1)", "function () { 1 }");
        Check("(function () (seq))", "function () { }");
        Check("(function () (seq))", "function () { (: nothing :) }");
        Check("(function ($a, $b) (add $a $b))", "function($a, $b) { $a + $b }");
        Check("(function ($a as xs:integer) as xs:string* (fn:string $a))", "function($a as xs:integer) as xs:string* { string($a) }");
        Check("(function ($x) (function ($y) (add $x $y)))", "function($x) { function($y) { $x + $y } }");
        // Inline function bodies see the variables of the enclosing expression
        Check("(for ($i in (to 1 3)) (function () $i))", "for $i in 1 to 3 return function() { $i }");
        Check("(fn:for-each (seq 1 2 3) (function ($x) (multiply $x 10)))", "for-each((1,2,3), function($x) { $x * 10 })");
        Check("(function ($Q{urn:p}a) $Q{urn:p}a)", "function($p:a) { $p:a }");
    }

    [TestMethod]
    public void TestArithmeticPrecedence()
    {
        Check("(add 2 (multiply 3 4))", "2 + 3 * 4");
        Check("(multiply (add 2 3) 4)", "(2 + 3) * 4");
        Check("(subtract (subtract 1 2) 3)", "1 - 2 - 3");
        Check("(divide (multiply 6 2) 3)", "6 * 2 div 3");
        Check("(add (integer_divide 5 2) (modulo 7 3))", "5 idiv 2 + 7 mod 3");
        Check("(add (neg 3) 5)", "-3 + 5");
        Check("(neg 3)", "--- 3");
        Check("(plus 3)", "-- 3");
        Check("(plus 3)", "+3");
        Check("(subtract $v 1)", "$v - 1");
        Check("(subtract $v (neg 1))", "$v - -1");
        // "a-b" is one name
        Check("(path child::a-b)", "a-b");
        Check("(subtract (path child::a) (path child::b))", "a - b");
    }

    [TestMethod]
    public void TestLogicalAndComparison()
    {
        Check("(or (and 1 2) 3)", "1 and 2 or 3");
        Check("(or 1 (and 2 3))", "1 or 2 and 3");
        Check("(and (general_eq 'a' 'a') (general_ne 'b' 'c'))", "'a' = 'a' and 'b' != 'c'");
        Check("(value_eq 1 1)", "1 eq 1");
        Check("(value_ne 1 1)", "1 ne 1");
        Check("(value_lt 1 1)", "1 lt 1");
        Check("(value_le 1 1)", "1 le 1");
        Check("(value_gt 1 1)", "1 gt 1");
        Check("(value_ge 1 1)", "1 ge 1");
        Check("(general_lt 1 2)", "1 < 2");
        Check("(general_le 1 2)", "1 <= 2");
        Check("(general_gt 1 2)", "1 > 2");
        Check("(general_ge 1 2)", "1 >= 2");
        Check("(node_is $v $v)", "$v is $v");
        Check("(node_precedes $v $v)", "$v << $v");
        Check("(node_follows $v $v)", "$v >> $v");
        Check("(general_gt (add 1 2) (multiply 3 4))", "1 + 2 > 3 * 4");
        Check("(general_eq (to 1 3) 2)", "1 to 3 = 2");
        Check("(general_eq (concat 'a' 'b') 'ab')", "'a' || 'b' = 'ab'");
    }

    [TestMethod]
    public void TestStringConcatAndRange()
    {
        Check("(concat 'a' 'b' 'c')", "'a' || 'b' || 'c'");
        Check("(concat 1 '-' 2)", "1 || '-' || 2");
        Check("(concat (concat 'a' 'b') 'c')", "('a' || 'b') || 'c'");
        Check("(concat 'a' (to 1 2))", "'a' || 1 to 2");
        Check("(to 1 (add 2 3))", "1 to 2 + 3");
        Check("(to 1 5)", "1 to 5");
    }

    [TestMethod]
    public void TestSetOperators()
    {
        Check("(union (path child::a) (path child::b))", "a | b");
        Check("(union (path child::a) (path child::b))", "a union b");
        Check("(union (path child::a) (intersect (path child::b) (path child::c)))", "a | b intersect c");
        Check("(except (intersect (path child::a) (path child::b)) (path child::c))", "a intersect b except c");
        Check("(multiply (union (path child::a) (path child::b)) 2)", "(a | b) * 2");
        Check("(add 1 (union $v $v))", "1 + $v | $v");
    }

    [TestMethod]
    public void TestKeywordsAsNames()
    {
        // Operator keywords are names where an operand is expected
        Check("(path child::div)", "div");
        Check("(divide (path child::div) (path child::div))", "div div div");
        Check("(and (path child::and) (path child::or))", "and and or");
        Check("(multiply (path child::*) (path child::*))", "* * *");
        Check("(path child::return)", "return");
        Check("(path child::if)", "if");
        Check("(path child::for)", "for");
        Check("(path child::union child::except)", "union/except");
        Check("(path / child::div)", "/div");
        Check("(path child::a child::instance)", "a/instance");
        Check("(path child::element)", "element");
        Check("(path child::text)", "text");
        Check("(path child::map)", "map");
        Check("(path child::function)", "function");
        Check("(path child::to)", "to");
        Check("(to (path child::to) (path child::to))", "to to to");
        Check("(path attribute::div)", "@div");
        Check("(path child::eq)", "eq");
    }

    [TestMethod]
    public void TestConditionalsAndBindings()
    {
        Check("(if (value_eq 1 1) 'y' 'n')", "if (1 eq 1) then 'y' else 'n'");
        Check("(if (seq 1 2) 1 (if 2 3 4))", "if (1, 2) then 1 else if (2) then 3 else 4");
        Check("(for ($x in (to 1 4)) (multiply $x $x))", "for $x in 1 to 4 return $x * $x");
        Check("(for ($x in (seq 1 2)) ($y in $x) (add $x $y))", "for $x in (1,2), $y in $x return $x + $y");
        Check("(let ($a := 5) (multiply $a 2))", "let $a := 5 return $a * 2");
        Check("(let ($a := 1) ($b := $a) $b)", "let $a := 1, $b := $a return $b");
        Check("(some ($x in (seq 1 2 3)) (general_eq $x 2))", "some $x in (1,2,3) satisfies $x = 2");
        Check("(every ($x in (seq 2 4)) ($y in $x) (general_eq (modulo $y 2) 0))", "every $x in (2,4), $y in $x satisfies $y mod 2 = 0");
        Check("(for ($Q{urn:p}x in 1) $Q{urn:p}x)", "for $p:x in 1 return $p:x");
        // ExprSingle has lower precedence than the comma
        Check("(seq (for ($x in 1) $x) 2)", "for $x in 1 return $x, 2");
        Check("(for ($in in 1) $in)", "for $in in 1 return $in");
        Check("(let ($x := 1) (add $x 1))", "let $x:=1 return $x+1");
    }

    [TestMethod]
    public void TestTypeOperators()
    {
        Check("(instance 'x' xs:string)", "'x' instance of xs:string");
        Check("(instance (seq 1 2 3) xs:integer+)", "(1,2,3) instance of xs:integer+");
        Check("(instance (seq) empty-sequence())", "() instance of empty-sequence()");
        Check("(treat 3 xs:integer)", "3 treat as xs:integer");
        Check("(cast '5' xs:integer)", "'5' cast as xs:integer");
        Check("(cast '5' xs:integer?)", "'5' cast as xs:integer?");
        Check("(castable '5' xs:integer)", "'5' castable as xs:integer");
        Check("(cast 'a b' list:xs:NMTOKEN)", "'a b' cast as xs:NMTOKENS");
        Check("(castable 'a' list:xs:IDREF?)", "'a' castable as xs:IDREFS?");
        Check("(cast 'a' list:xs:ENTITY)", "'a' cast as xs:ENTITIES");
        Check("(cast 1 xs:numeric)", "1 cast as xs:numeric");
        Check("(castable 1 xs:error)", "1 castable as xs:error");
        // The occurrence indicator binds to the SequenceType
        Check("(subtract (treat 4 item()+) 5)", "4 treat as item() + - 5");
        Check("(multiply (treat 3 xs:integer?) 3)", "3 treat as xs:integer ? * 3");
        // Nesting order: instance of < treat < castable < cast < arrow < unary
        Check("(instance (treat (castable (cast (neg 1) xs:string) xs:integer) xs:boolean) xs:boolean)", "-1 cast as xs:string castable as xs:integer treat as xs:boolean instance of xs:boolean");
        Check("(and (instance 1 xs:integer) (instance 2 xs:integer))", "1 instance of xs:integer and 2 instance of xs:integer");
        Check("(general_eq (cast 1 xs:string) '1')", "1 cast as xs:string = '1'");
        Check("(instance 1 xs:integer)", "1 instance of Q{http://www.w3.org/2001/XMLSchema}integer");
    }

    [TestMethod]
    public void TestArrow()
    {
        Check("(fn:upper-case 'hello')", "'hello' => upper-case()");
        Check("(fn:count (seq 1 2 3))", "(1,2,3) => count()");
        Check("(fn:string-join (fn:reverse (seq 1 2)) ',')", "(1, 2) => reverse() => string-join(',')");
        Check("(dyn $f 1 2)", "1 => $f(2)");
        Check("(dyn (function ($a) $a) 1)", "1 => (function($a) { $a })()");
        Check("(fn:abs (neg 1))", "-1 => abs()");
        Check("(fn:sum (map! (seq 1 2) (multiply . 2)))", "(1,2) ! (. * 2) => sum()");
        Check("(cast (fn:abs 1) xs:string)", "1 => abs() cast as xs:string");
        Check("(fn:substring 'abc' ? 2)", "'abc' => substring(?, 2)");
        Check("(fn:count 1)", "1 => Q{http://www.w3.org/2005/xpath-functions}count()");
    }

    [TestMethod]
    public void TestSimpleMap()
    {
        Check("(map! (seq 1 2 3) (multiply . 2))", "(1,2,3) ! (. * 2)");
        Check("(map! (path child::a) (path child::b) (fn:string))", "a ! b ! string()");
        Check("(map! (path / child::a) (path attribute::id))", "/a ! @id");
        Check("(general_ne 1 2)", "1 != 2");
        Check("(neg (map! 1 2))", "-1 ! 2");
    }

    [TestMethod]
    public void TestPaths()
    {
        Check("(path /)", "/");
        Check("(path / child::a)", "/a");
        Check("(path / child::catalog child::book)", "/catalog/book");
        Check("(path / descendant-or-self::node() child::title)", "//title");
        Check("(path child::a descendant-or-self::node() child::b)", "a//b");
        Check("(path child::a)", "a");
        Check("(path child::a child::b child::c)", "a/b/c");
        Check("(path attribute::id)", "@id");
        Check("(path child::a attribute::id)", "a/@id");
        Check("(path parent::node())", "..");
        Check("(path parent::node() child::a)", "../a");
        Check("(path parent::node()[(path attribute::x)])", "..[@x]");
        Check("(path . child::a)", "./a");
        Check("(path child::a {.})", "a/.");
        Check("(path child::a {(filter .[1])})", "a/.[1]");
        Check("(path / child::*)", "/*");
        Check("(path child::*:local)", "*:local");
        Check("(path child::Q{urn:p}*)", "p:*");
        Check("(path child::Q{urn:x}*)", "Q{urn:x}*");
        Check("(path child::Q{urn:x}a)", "Q{urn:x}a");
        Check("(path child::Q{urn:p}a)", "p:a");
        Check("(path child::book[(general_gt (path child::price) 50)] child::title)", "book[price > 50]/title");
        Check("(path child::a[1][2])", "a[1][2]");
        Check("(path / child::r child::a[(fn:position)])", "/r/a[position()]");
        Check("(path (path /) child::r)", "(/)/r");
        // "union" after a leading slash is a name test (leading-lone-slash rule)
        Check("(path / child::union child::a)", "/ union /a");
    }

    [TestMethod]
    public void TestPathPostfixSteps()
    {
        Check("(path / child::r child::v {(xs:decimal .)})", "/r/v/xs:decimal(.)");
        Check("(path child::a {$v})", "a/$v");
        Check("(path child::a {(union (path child::b) (path child::c))})", "a/(b|c)");
        Check("(path child::a {(filter (union (path child::b) (path child::c))[1])})", "a/(b|c)[1]");
        Check("(path $v child::a)", "$v/a");
        Check("(path (filter $v[1]) child::a)", "$v[1]/a");
        Check("(path (fn:root) descendant-or-self::node() child::x)", "root()//x");
        Check("(path / {42})", "/42");
        Check("(path / {(array (path child::bid) (path child::bid))})", "/[bid, bid]");
        Check("(path child::a {'lit'})", "a/'lit'");
        Check("(path child::a {fn:abs#1})", "a/abs#1");
        Check("(path child::a {(lookup $m 'k')})", "a/$m?k");
    }

    [TestMethod]
    public void TestAxes()
    {
        foreach (var e in Enum.GetValues<Axis>())
        {
            var path = (IExpr.PathExpr)ParseImpl(e.Name + "::x");
            var step = path.Steps[0];
            Assert.AreEqual(e, step.Axis);
            Assert.IsTrue(step.AxisExplicit);
            Assert.AreEqual(NodeTestKind.Name, step.Test!.Kind);
            // Principal node kind: element, except attribute and namespace
            Assert.AreEqual("x", step.Test.Name!.LocalName, e.Name);
        }
        Check("(path parent::*)", "parent::*");
        Check("(path ancestor-or-self::*)", "ancestor-or-self :: *");
        Check("(path child::a following-sibling::b[1])", "a/following-sibling::b[1]");

        var @default = (IExpr.PathExpr)ParseImpl("a");
        Assert.IsFalse(@default.Steps[0].AxisExplicit);
        Assert.IsTrue(((IExpr.PathExpr)ParseImpl("@a")).Steps[0].AxisExplicit);
        Assert.IsTrue(((IExpr.PathExpr)ParseImpl("..")).Steps[0].AxisExplicit);
    }

    [TestMethod]
    public void TestKindTests()
    {
        Check("(path child::node())", "node()");
        Check("(path child::text())", "text()");
        Check("(path child::comment())", "comment()");
        Check("(path child::processing-instruction())", "processing-instruction()");
        Check("(path child::processing-instruction(pi))", "processing-instruction(pi)");
        Check("(path child::processing-instruction(pi))", "processing-instruction('  pi ')");
        Check("(path child::element())", "element()");
        Check("(path child::element())", "element(*)");
        Check("(path child::element(a))", "element(a)");
        Check("(path child::element(a,xs:string))", "element(a, xs:string)");
        Check("(path child::element(a,xs:anyType?))", "element(a, xs:anyType?)");
        Check("(path child::element(*,xs:untyped))", "element(*, xs:untyped)");
        // Abbreviated axis for attribute tests and namespace-node()
        Check("(path attribute::attribute())", "attribute()");
        Check("(path attribute::attribute(a,xs:integer))", "attribute(a, xs:integer)");
        Check("(path child::a attribute::attribute(b))", "a/attribute(b)");
        Check("(path namespace::namespace-node())", "namespace-node()");
        Check("(path / child::* namespace::namespace-node())", "/*/namespace-node()");
        Check("(path child::document-node())", "document-node()");
        Check("(path child::document-node(element(a)))", "document-node(element(a))");
        Check("(path child::document-node(element()))", "document-node(element(*))");
        Check("(path self::element(a))", "self::element(a)");
        Check("(path attribute::node())", "@node()");
    }

    [TestMethod]
    public void TestNameResolution()
    {
        var ctx = ParserTestHelper.CreateContext();
        ctx.SetDefaultElementNamespace("urn:elem");
        ctx.SetDefaultFunctionNamespace(XdmConstants.NsFn);

        // Elements use the default element namespace, attributes do not
        var path = (IExpr.PathExpr)XPathParser.Parse("a/@b/namespace::c/attribute::d/self::e", ctx);
        Assert.AreEqual(new XdmQName("urn:elem", "a"), path.Steps[0].Test!.Name);
        Assert.AreEqual(new XdmQName("", "b"), path.Steps[1].Test!.Name);
        Assert.AreEqual(new XdmQName("", "c"), path.Steps[2].Test!.Name);
        Assert.AreEqual(new XdmQName("", "d"), path.Steps[3].Test!.Name);
        Assert.AreEqual(new XdmQName("urn:elem", "e"), path.Steps[4].Test!.Name);

        path = (IExpr.PathExpr)XPathParser.Parse("element(x)/attribute(y)/p:z", ctx);
        Assert.AreEqual(new XdmQName("urn:elem", "x"), path.Steps[0].Test!.Name);
        Assert.AreEqual(new XdmQName("", "y"), path.Steps[1].Test!.Name);
        Assert.AreEqual(new XdmQName("urn:p", "z"), path.Steps[2].Test!.Name);
        Assert.AreEqual("p", path.Steps[2].Test!.Name!.Prefix);

        // Q{} is no namespace even with a default element namespace
        path = (IExpr.PathExpr)XPathParser.Parse("Q{}a", ctx);
        Assert.AreEqual(new XdmQName("", "a"), path.Steps[0].Test!.Name);

        // Variables are never in the default element namespace
        var var = (IExpr.VarRefExpr)XPathParser.Parse("$v", ctx);
        Assert.AreEqual(new XdmQName("", "v"), var.Name);

        // Default function namespace
        var ctx2 = ParserTestHelper.CreateContext();
        ctx2.SetDefaultFunctionNamespace(XdmConstants.NsXs);
        var call = (IExpr.FunctionCallExpr)XPathParser.Parse("integer('1')", ctx2);
        Assert.AreEqual(new XdmQName(XdmConstants.NsXs, "integer"), call.Name);

        // Unprefixed type names use the default element/type namespace
        var ctx3 = ParserTestHelper.CreateContext();
        ctx3.SetDefaultElementNamespace(XdmConstants.NsXs);
        var inst = (IExpr.InstanceOfExpr)XPathParser.Parse("1 instance of integer", ctx3);
        Assert.AreEqual(AtomicType.Integer, inst.Type.ItemType!.AtomicType);
        var cast = (IExpr.CastExpr)XPathParser.Parse("1 cast as string", ctx3);
        Assert.AreEqual(AtomicType.String, cast.Type.ItemType!.AtomicType);
    }

    [TestMethod]
    public void TestWildcardNames()
    {
        var local = ((IExpr.PathExpr)ParseImpl("*:a")).Steps[0];
        Assert.IsTrue(local.Test!.AnyNamespace);
        Assert.IsFalse(local.Test.AnyName);
        Assert.AreEqual("a", local.Test.Name!.LocalName);

        var prefix = ((IExpr.PathExpr)ParseImpl("p:*")).Steps[0];
        Assert.IsTrue(prefix.Test!.AnyLocalName);
        Assert.AreEqual("urn:p", prefix.Test.Name!.NamespaceUri);

        var any = ((IExpr.PathExpr)ParseImpl("@*")).Steps[0];
        Assert.IsTrue(any.Test!.AnyName);
        Assert.IsNull(any.Test.Name);

        var noNs = ((IExpr.PathExpr)ParseImpl("Q{}*")).Steps[0];
        Assert.IsTrue(noNs.Test!.AnyLocalName);
        Assert.AreEqual("", noNs.Test.Name!.NamespaceUri);
        Check("(except (path self::Q{urn:p}*) (path self::Q{urn:p}output))", "self::p:* except self::p:output");
    }

    [TestMethod]
    public void TestMapsAndArrays()
    {
        Check("(mapc)", "map {}");
        Check("(mapc ('a' 1) ('b' 2))", "map { 'a': 1, 'b': 2 }");
        Check("(mapc (1 'x'))", "map{1:'x'}");
        Check("(mapc ((path child::a) (path child::b)))", "map{a :b}");
        Check("(mapc ((path child::Q{urn:p}b) 1))", "map{p:b : 1}");
        Check("(mapc ('k' (mapc ('n' 1))))", "map{'k': map{'n': 1}}");
        Check("(array)", "[]");
        Check("(array 1 (seq 2 3))", "[1, (2, 3)]");
        Check("(array{})", "array {}");
        Check("(array{} (seq 1 2))", "array { 1, 2 }");
        Check("(array{} (to 1 4))", "array { 1 to 4 }");
    }

    [TestMethod]
    public void TestLookup()
    {
        Check("(lookup (mapc ('a' 1)) 'a')", "map { 'a': 1 }?a");
        Check("(lookup (array 10 20) 2)", "[10, 20]?2");
        Check("(lookup $m *)", "$m?*");
        Check("(lookup $m (seq 'a' 'b'))", "$m?('a', 'b')");
        Check("(lookup $m (seq))", "$m?()");
        Check("(lookup $m 'a-b')", "$m?a-b");
        Check("(lookup (lookup $m 'a') 'b')", "$m?a?b");
        Check("(lookup (filter (lookup $m 'a')[1]) 'b')", "$m?a[1]?b");
        Check("(dyn (lookup $m 'f') 1)", "$m?f(1)");
        Check("(lookup $m 'a')", "$m ? a");
        Check("(ulookup 'a')", "?a");
        Check("(ulookup 1)", "?1");
        Check("(ulookup *)", "?*");
        Check("(map! $m (ulookup 'x'))", "$m ! ?x");
        Check("(filter $v[(ulookup 'a')])", "$v[?a]");
        Check("(lookup $m (fn:true))", "$m?(true())");
    }

    [TestMethod]
    public void TestFilterExpressions()
    {
        Check("(filter $v[1])", "$v[1]");
        Check("(filter $v[1][2])", "$v[1][2]");
        Check("(filter (seq 1 2 3)[(general_gt . 1)])", "(1,2,3)[. > 1]");
        Check("(filter (to 1 5)[(general_gt . 3)])", "(1 to 5)[. > 3]");
        Check("(filter .[1])", ".[1]");
        Check("(filter (dyn (filter $f[1]) 2)[3])", "$f[1](2)[3]");
    }

    [TestMethod]
    public void TestSequenceTypeSyntaxInExpressions()
    {
        Check("(instance $v item()*)", "$v instance of item()*");
        Check("(instance $v node()?)", "$v instance of node()?");
        Check("(instance $v element(a)+)", "$v instance of element(a)+");
        Check("(instance $v function(*))", "$v instance of function(*)");
        Check("(instance $v (function(xs:string,item()*) as xs:boolean))", "$v instance of function(xs:string, item()*) as xs:boolean");
        Check("(instance $v (function() as item()*))", "$v instance of function() as item()*");
        Check("(instance $v map(*))", "$v instance of map(*)");
        Check("(instance $v map(xs:string,xs:integer*))", "$v instance of map(xs:string, xs:integer*)");
        Check("(instance $v array(*))", "$v instance of array(*)");
        Check("(instance $v array(xs:integer))", "$v instance of array(xs:integer)");
        Check("(instance $v xs:integer*)", "$v instance of (xs:integer)*");
        Check("(instance $v document-node(element(a)))", "$v instance of document-node(element(a))");
    }

    [TestMethod]
    public void TestGoReferenceExpressions()
    {
        // Expressions from go-xslt's xpath tests must all parse
        string[] exprs = { "count(/catalog/book)",
            "/catalog/book[1]/title",
            "/catalog/book[@id='b2']/title",
            "//title",
            "sum(//price)",
            "count(//book[@cat='go'])",
            "string-length('hello')",
            "substring('hello', 2, 3)",
            "translate('bar','abc','ABC')",
            "not(1 = 2)",
            "(1 + 1) instance of xs:integer",
            "(1 div 2) instance of xs:decimal",
            "(1.0e0) instance of xs:double",
            "/r/a << /r/b",
            "count((/r/a | /r/b) intersect /r/b)",
            "count(/r/* except /r/b)",
            "string-join(for-each(('a','b','c'), upper-case#1), '')",
            "sum(/r/v/xs:decimal(.))",
            "string-join(/r/v/upper-case(string(.)), ',')",
            "count(/r/v/number(.))",
            "name(parent::*)",
            "count(ancestor-or-self::*)",
            "not(ancestor::nope)",
            "count(distinct-values((1,2,2,3,3,3)))",
            "subsequence((10,20,30,40), 2, 2) => string-join(',')",
            "fold-left((1,2,3,4), 0, function($a, $b) { $a + $b })",
            "string-join(sort((3,1,2)), ',')",
            "count(array { 1 to 4 } ? *)",
            "array:get(['p','q'], 2)",
            "map:size(map { 'a':1, 'b':2 })" };
        foreach (var s in exprs)
            ParseImpl(s);
    }
}
