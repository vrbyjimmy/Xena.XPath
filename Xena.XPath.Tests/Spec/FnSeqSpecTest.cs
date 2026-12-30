// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>Port of go-xslt <c>internal/xpath/fn_seq_spec_test.go</c> (commit 04ccada).</summary>
[TestClass]
public sealed class FnSeqSpecTest
{
    /// <summary>
    /// The $at document of the F&amp;O 3.1 §14.2.3 fn:deep-equal examples, plus a few
    /// siblings for the node-kind cases.
    /// </summary>
    private static readonly string SqAttendees = "<doc><attendees><name last='Parker' first='Peter'/><name last='Barker' first='Bob'/><name last='Parker' first='Peter'/></attendees>" +
        "<e a=\"1\" b=\"2\"><c>t</c></e><e b=\"2\" a=\"1\"><c>t</c></e><e a=\"1\"><c>t</c></e><e a=\"1\" b=\"3\"><c>t</c></e>" +
        "<f xmlns=\"urn:x\"/><f/><g>text</g><g><h/></g><k A=\"x\"/><k A=\"X\"/>" +
        "<!--c1--><!--c1--><!--c2--><?p one?><?p one?><?q one?><?p two?></doc>";

    /// <summary>F&amp;O 3.1 §14.2.3 fn:deep-equal.</summary>
    [TestMethod]
    public void SeqSpecDeepEqual()
    {
        Run(SqAttendees,
            // The REC examples.
            Ok("let $at := //attendees return deep-equal($at, $at/*)", "false"), Ok("let $at := //attendees return deep-equal($at/name[1], $at/name[2])", "false"), Ok("let $at := //attendees return deep-equal($at/name[1], $at/name[3])", "true"), Ok("let $at := //attendees return deep-equal($at/name[1], 'Peter Parker')", "false"), Ok("deep-equal(map{1:'a', 2:'b'}, map{2:'b', 1:'a'})", "true"), Ok("deep-equal([1, 2, 3], [1, 2, 3])", "true"), Ok("deep-equal((1, 2, 3), [1, 2, 3])", "false"),
            // Notes: items of different kinds compare false, not an error.
            Ok("deep-equal(1, current-dateTime())", "false"), Ok("deep-equal(map{}, [])", "false"), Ok("deep-equal([], map{})", "false"), Ok("deep-equal(1, map{})", "false"), Ok("deep-equal(1, [1])", "false"), Ok("deep-equal(//e[1], 1)", "false"),
            // Atomic values: eq semantics, except that NaN is deep-equal to NaN.
            Ok("deep-equal(xs:double('NaN'), xs:float('NaN'))", "true"), Ok("deep-equal(1, 1.0)", "true"), Ok("deep-equal(xs:untypedAtomic('a'), 'a')", "true"), Ok("deep-equal(xs:double('NaN'), 1)", "false"),
            // Maps: same keys, values deep-equal; size matters.
            Ok("deep-equal(map{1:'a'}, map{1:'a', 2:'b'})", "false"), Ok("deep-equal(map{1:'a'}, map{2:'a'})", "false"), Ok("deep-equal(map{1:('a','b')}, map{1:('a','b')})", "true"), Ok("deep-equal(map{1:('a','b')}, map{1:('b','a')})", "false"),
            // Arrays: size and members in order.
            Ok("deep-equal([1, 2], [1, 2, 3])", "false"), Ok("deep-equal([1, 2], [2, 1])", "false"), Ok("deep-equal([(1,2), 3], [(1,2), 3])", "true"),
            // Element nodes: name, attributes (any order), children.
            Ok("deep-equal(//e[1], //e[2])", "true"), Ok("deep-equal(//e[1], //e[3])", "false"), Ok("deep-equal(//e[1], //e[4])", "false"), Ok("deep-equal(//f[1], //f[2])", "false"), Ok("deep-equal(//g[1], //g[2])", "false"), Ok("deep-equal(//e[1], //g[1])", "false"), Ok("deep-equal(//e[1]/c, //e[2]/c)", "true"),
            // Document nodes.
            Ok("deep-equal(/, /)", "true"), Ok("deep-equal(/, /doc)", "false"),
            // Attribute nodes: name and typed value.
            Ok("deep-equal(//e[1]/@a, //e[2]/@a)", "true"), Ok("deep-equal(//e[1]/@a, //e[1]/@b)", "false"), Ok("deep-equal(//e[1]/@b, //e[4]/@b)", "false"),
            // Text, comment and PI nodes as items of the sequences.
            Ok("deep-equal(//g[1]/text(), //c[1]/text())", "false"), Ok("deep-equal(//e[1]/c/text(), //e[2]/c/text())", "true"), Ok("deep-equal(/doc/comment()[1], /doc/comment()[2])", "true"), Ok("deep-equal(/doc/comment()[1], /doc/comment()[3])", "false"), Ok("deep-equal(/doc/processing-instruction()[1], /doc/processing-instruction()[2])", "true"), Ok("deep-equal(/doc/processing-instruction()[1], /doc/processing-instruction()[3])", "false"), Ok("deep-equal(/doc/processing-instruction()[1], /doc/processing-instruction()[4])", "false"), Ok("deep-equal(/doc/comment()[1], //c[1]/text())", "false"),
            // Nodes of different kinds.
            Ok("deep-equal(//e[1]/@a, //e[1]/c)", "false"),
            // The collation governs string comparisons, attribute values included.
            Ok("deep-equal('a', 'A', 'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive')", "true"), Ok("deep-equal('a', 'A', 'http://www.w3.org/2005/xpath-functions/collation/codepoint')", "false"), Ok("deep-equal(//k[1], //k[2])", "false"), Ok("deep-equal(//k[1], //k[2], 'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive')", "true"), Ok("deep-equal(('a', 1), ('A', 1), 'http://www.w3.org/2013/collation/UCA?strength=secondary')", "true")
);
        Run(SqAttendees,
            // FOTY0015: a function item (not a map or array) anywhere in the input.
            Err("deep-equal(abs#1, abs#1)", "FOTY0015"), Err("deep-equal(1, abs#1)", "FOTY0015"), Err("deep-equal([abs#1], [1])", "FOTY0015"), Err("deep-equal(map{1:abs#1}, map{1:1})", "FOTY0015"), Err("deep-equal(1, 1, 'http://example.com/no-such-collation')", "FOCH0002")
);
    }

    /// <summary>
    /// The REC's §14.2.3 rules compare element children as $i1/(*|text()) (or
    /// $i1/* for element-only content): comments and processing instructions
    /// among the children do not take part ("The contents of comments and
    /// processing instructions are significant only if these nodes appear directly
    /// as items in the two sequences being compared").
    /// </summary>
    [TestMethod]
    public void SeqSpecDeepEqualIgnoresCommentChildren()
    {
        Run("<r><a><b/><!--x--><b/></a><a><b/><b/></a><a><b/><?pi?><b/></a></r>", Ok("deep-equal(//a[1], //a[2])", "true"), Ok("deep-equal(//a[3], //a[2])", "true")
);
    }

    /// <summary>
    /// F&amp;O 3.1 §14.1: insert-before, remove, unordered, and the cardinality
    /// functions of §14.3.
    /// </summary>
    [TestMethod]
    public void SeqSpecPositionalAndCardinality()
    {
        Run("<r><p>2</p><q>x</q></r>",
            // §14.1.4 examples, $abc := ("a", "b", "c").
            Ok("string-join(insert-before((\"a\", \"b\", \"c\"), 0, \"z\"), \",\")", "z,a,b,c"), Ok("string-join(insert-before((\"a\", \"b\", \"c\"), 1, \"z\"), \",\")", "z,a,b,c"), Ok("string-join(insert-before((\"a\", \"b\", \"c\"), 2, \"z\"), \",\")", "a,z,b,c"), Ok("string-join(insert-before((\"a\", \"b\", \"c\"), 3, \"z\"), \",\")", "a,b,z,c"), Ok("string-join(insert-before((\"a\", \"b\", \"c\"), 4, \"z\"), \",\")", "a,b,c,z"), Ok("string-join(insert-before((), 3, (\"x\", \"y\")), \",\")", "x,y"), Ok("string-join(insert-before((\"a\", \"b\"), 2, ()), \",\")", "a,b"),
            // A node or untypedAtomic position is cast to xs:integer.
            Ok("string-join(insert-before((\"a\", \"b\", \"c\"), //p, \"z\"), \",\")", "a,z,b,c"), Ok("string-join(insert-before((\"a\", \"b\", \"c\"), xs:untypedAtomic('3'), \"z\"), \",\")", "a,b,z,c"),
            // Any integer subtype is acceptable.
            Ok("string-join(insert-before((\"a\", \"b\"), xs:byte(2), \"z\"), \",\")", "a,z,b"),
            // §14.1.5 examples.
            Ok("string-join(remove((\"a\", \"b\", \"c\"), 0), \",\")", "a,b,c"), Ok("string-join(remove((\"a\", \"b\", \"c\"), 1), \",\")", "b,c"), Ok("string-join(remove((\"a\", \"b\", \"c\"), 6), \",\")", "a,b,c"), Ok("count(remove((), 3))", "0"), Ok("string-join(remove((\"a\", \"b\", \"c\"), //p), \",\")", "a,c"), Ok("string-join(remove((\"a\", \"b\", \"c\"), xs:untypedAtomic('3')), \",\")", "a,b"),
            // §14.1.8 fn:unordered: some permutation of the input.
            Ok("count(unordered((1, 2, 3)))", "3"), Ok("sum(unordered((1, 2, 3)))", "6"),
            // §14.3.
            Ok("count(zero-or-one(()))", "0"), Ok("zero-or-one(4)", "4"), Ok("count(one-or-more((1, 2)))", "2"), Ok("exactly-one(//p)", "2")
);
        Run("<r><p>2</p><q>x</q></r>", Err("zero-or-one((1, 2))", "FORG0003"), Err("one-or-more(())", "FORG0004"), Err("exactly-one(())", "FORG0005"), Err("exactly-one((1, 2))", "FORG0005"),
            // $position as xs:integer: no decimal/double/string, exactly one.
            Err("insert-before((1), (), 2)", "XPTY0004"), Err("insert-before((1), (1, 2), 2)", "XPTY0004"), Err("insert-before((1), 1.0, 2)", "XPTY0004"), Err("insert-before((1), 1e0, 2)", "XPTY0004"), Err("insert-before((1), '1', 2)", "XPTY0004"), Err("remove((1), 1.0)", "XPTY0004"), Err("remove((1), \"1\")", "XPTY0004"), Err("remove((1), ())", "XPTY0004"),
            // A node whose value is not an integer: the cast fails.
            Err("remove((1), //q)", "FORG0001"), Err("insert-before((1), //q, 2)", "FORG0001"), Err("insert-before((1), xs:untypedAtomic('x'), 2)", "FORG0001")
);
    }
}
