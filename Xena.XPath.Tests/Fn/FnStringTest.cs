// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Text;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnString.</summary>
[TestClass]
public sealed class FnStringTest
{
    private static XdmSequence EvalImpl(string expr, StaticContext @static)
    {
        var compiled = XPathCompiler.Compile(expr, @static);
        return compiled.Evaluate(compiled.CreateDynamicContext());
    }


    internal static string EvalExpr(string expr)
    {
        var sb = new StringBuilder();
        var first = true;
        foreach (var item in EvalImpl(expr, new StaticContext()))
        {
            if (first)
                first = false;
            else
                sb.Append('|');
            sb.Append(Atomizer.GetStringValue(item));
        }
        return sb.ToString();
    }

    internal static void AssertError(string code, string expr)
    {
        try
        {
            EvalImpl(expr, new StaticContext());
            Assert.Fail("Expected " + code + " for " + expr);
        }
        catch (XPathException ex)
        {
            Assert.AreEqual(code, ex.Code, expr);
        }
    }

    [TestMethod]
    public void TestCodepoints()
    {
        Assert.AreEqual("Hello", EvalExpr("codepoints-to-string((72, 101, 108, 108, 111))"));
        Assert.AreEqual("", EvalExpr("codepoints-to-string(())"));
        Assert.AreEqual("𐀀", EvalExpr("codepoints-to-string(65536)"));
        Assert.AreEqual("97|65536|98", EvalExpr("string-to-codepoints('a' || codepoints-to-string(65536) || 'b')"));
        Assert.AreEqual("", EvalExpr("string-to-codepoints('')"));
        AssertError("FOCH0001", "codepoints-to-string(0)");
        AssertError("FOCH0001", "codepoints-to-string(55296)");
        AssertError("FOCH0001", "codepoints-to-string(1114112)");
    }

    [TestMethod]
    public void TestCompare()
    {
        Assert.AreEqual("-1", EvalExpr("compare('abc', 'abd')"));
        Assert.AreEqual("0", EvalExpr("compare('abc', 'abc')"));
        Assert.AreEqual("1", EvalExpr("compare('b', 'a')"));
        Assert.AreEqual("", EvalExpr("compare((), 'a')"));
        // Code point order, not UTF-16 order
        Assert.AreEqual("1", EvalExpr("compare(codepoints-to-string(65536), codepoints-to-string(65000))"));
        Assert.AreEqual("0", EvalExpr("compare('ABC', 'abc', 'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive')"));
        Assert.AreEqual("true", EvalExpr("codepoint-equal('a', 'a')"));
        Assert.AreEqual("", EvalExpr("codepoint-equal('a', ())"));
        AssertError("FOCH0002", "compare('a', 'b', 'http://example.org/unknown')");
    }

    [TestMethod]
    public void TestConcatJoin()
    {
        Assert.AreEqual("ab1true", EvalExpr("concat('a', 'b', 1, true())"));
        Assert.AreEqual("a", EvalExpr("concat('a', ())"));
        Assert.AreEqual("", EvalExpr("concat((), ())"));
        Assert.AreEqual("1.5xy", EvalExpr("concat((), 1.5, 'x', (), xs:untypedAtomic('y'))"));
        Assert.AreEqual("a-b-c", EvalExpr("string-join(('a', 'b', 'c'), '-')"));
        Assert.AreEqual("abc", EvalExpr("string-join(('a', 'b', 'c'))"));
        Assert.AreEqual("1 2", EvalExpr("string-join((1, 2), ' ')"));
        Assert.AreEqual("", EvalExpr("string-join((), '-')"));
    }

    [TestMethod]
    public void TestSubstring()
    {
        Assert.AreEqual(" car", EvalExpr("substring('motor car', 6)"));
        Assert.AreEqual("ada", EvalExpr("substring('metadata', 4, 3)"));
        Assert.AreEqual("234", EvalExpr("substring('12345', 1.5, 2.6)"));
        Assert.AreEqual("12", EvalExpr("substring('12345', 0, 3)"));
        Assert.AreEqual("", EvalExpr("substring('12345', 5, -3)"));
        Assert.AreEqual("1", EvalExpr("substring('12345', -3, 5)"));
        Assert.AreEqual("", EvalExpr("substring('12345', 0 div 0e0, 3)"));
        Assert.AreEqual("", EvalExpr("substring('12345', 1, 0 div 0e0)"));
        Assert.AreEqual("12345", EvalExpr("substring('12345', -42, 1 div 0e0)"));
        Assert.AreEqual("", EvalExpr("substring('12345', -1 div 0e0, 1 div 0e0)"));
        Assert.AreEqual("", EvalExpr("substring((), 1, 3)"));
        // Positions count code points
        Assert.AreEqual("b", EvalExpr("substring('a' || codepoints-to-string(65536) || 'b', 3)"));
    }

    [TestMethod]
    public void TestLengthAndSpace()
    {
        Assert.AreEqual("3", EvalExpr("string-length('a' || codepoints-to-string(65536) || 'b')"));
        Assert.AreEqual("0", EvalExpr("string-length(())"));
        Assert.AreEqual("a b c", EvalExpr("normalize-space('  a \t\n b   c ')"));
        Assert.AreEqual("", EvalExpr("normalize-space(())"));
        Assert.AreEqual(" a", EvalExpr("normalize-space(' a ')"));
        AssertError("XPDY0002", "string-length()");
    }

    /// <summary>The algorithm of normalize-space before its fast paths, as reference.</summary>
    private static string NormalizeSpaceReference(string s)
    {
        var sb = new StringBuilder();
        var pendingSpace = false;
        for (var i = 0; i < s.Length; ++i)
        {
            var c = s[i];
            if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                pendingSpace = sb.Length > 0;
            else
            {
                if (pendingSpace)
                {
                    sb.Append(' ');
                    pendingSpace = false;
                }
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    [TestMethod]
    public void TestNormalizeSpaceFastPaths()
    {
        foreach (var s in new string[] { "", " ", "  ", "a", "a b", "ab cd e", "\u00e9 \u00e8" })
        {
            var norm = FnString.NormalizeSpace(s);
            Assert.AreEqual(NormalizeSpaceReference(s), norm);
            if (s.Equals(norm))
                Assert.AreSame(s, norm);
        }
        Assert.AreEqual("a b", FnString.NormalizeSpace(" a b "));
        Assert.AreEqual("a b", FnString.NormalizeSpace("a  b"));
        Assert.AreEqual("a b", FnString.NormalizeSpace("a\tb"));
        Assert.AreEqual("a b c", FnString.NormalizeSpace("a b\n\rc  "));
        Assert.AreEqual("ab c", FnString.NormalizeSpace("\r\nab \tc"));
        // Every string of up to 6 characters from a small alphabet
        char[] alphabet = { 'a', ' ', '\t', '\n', '\r', '\u00e9' };
        for (var len = 0; len <= 6; ++len)
        {
            var count = 1;
            for (var i = 0; i < len; ++i)
                count *= alphabet.Length;
            for (var code = 0; code < count; ++code)
            {
                var chars = new char[len];
                var n = code;
                for (var i = 0; i < len; ++i)
                {
                    chars[i] = alphabet[n % alphabet.Length];
                    n /= alphabet.Length;
                }
                var s = new string(chars);
                Assert.AreEqual(NormalizeSpaceReference(s), FnString.NormalizeSpace(s), s);
            }
        }
    }

    [TestMethod]
    public void TestNormalizeUnicode()
    {
        Assert.AreEqual("é", EvalExpr("normalize-unicode('é')"));
        Assert.AreEqual("é", EvalExpr("normalize-unicode('é', 'NFD')"));
        Assert.AreEqual("é", EvalExpr("normalize-unicode('é', ' nfd ')"));
        Assert.AreEqual("fi", EvalExpr("normalize-unicode('ﬁ', 'NFKC')"));
        Assert.AreEqual("é", EvalExpr("normalize-unicode('é', '')"));
        Assert.AreEqual(" ́", EvalExpr("normalize-unicode('́', 'FULLY-NORMALIZED')"));
        Assert.AreEqual(" া", EvalExpr("normalize-unicode('া', 'FULLY-NORMALIZED')"));
        Assert.AreEqual("blah", EvalExpr("normalize-unicode('blah', 'FULLY-NORMALIZED')"));
        AssertError("FOCH0003", "normalize-unicode('a', 'NFX')");
    }

    [TestMethod]
    public void TestCase()
    {
        Assert.AreEqual("ABC!D", EvalExpr("upper-case('abC!d')"));
        Assert.AreEqual("abc!d", EvalExpr("lower-case('ABc!D')"));
        Assert.AreEqual("STRASSE", EvalExpr("upper-case('straße')"));
        Assert.AreEqual("i̇", EvalExpr("lower-case('İ')"));
        // No final sigma rule
        Assert.AreEqual("σσ", EvalExpr("lower-case('ΣΣ')"));
        Assert.AreEqual("", EvalExpr("upper-case(())"));
        // The ASCII prefix that stays, then other characters
        Assert.AreEqual("ABC", EvalExpr("upper-case('ABC')"));
        Assert.AreEqual("abc", EvalExpr("lower-case('abc')"));
        Assert.AreEqual("ABC-\u00c9X", EvalExpr("upper-case('ABC-\u00e9x')"));
        Assert.AreEqual("abc-\u00e9x", EvalExpr("lower-case('abc-\u00c9X')"));
        Assert.AreEqual("A" + new string(char.ConvertFromUtf32(0x10428)).ToUpperInvariant(), EvalExpr("upper-case('A' || codepoints-to-string(66600))"));
    }

    [TestMethod]
    public void TestTranslate()
    {
        Assert.AreEqual("BAr", EvalExpr("translate('bar', 'abc', 'ABC')"));
        Assert.AreEqual("AAA", EvalExpr("translate('--aaa--', 'abc-', 'ABC')"));
        Assert.AreEqual("ABdAB", EvalExpr("translate('abcdabc', 'abc', 'AB')"));
        Assert.AreEqual("x", EvalExpr("translate(codepoints-to-string(65536), codepoints-to-string(65536), 'x')"));
    }

    [TestMethod]
    public void TestSubstringMatching()
    {
        Assert.AreEqual("true", EvalExpr("contains('tattoo', 't')"));
        Assert.AreEqual("false", EvalExpr("contains('tattoo', 'ttt')"));
        Assert.AreEqual("true", EvalExpr("contains('', ())"));
        Assert.AreEqual("true", EvalExpr("starts-with('tattoo', 'tat')"));
        Assert.AreEqual("true", EvalExpr("ends-with('tattoo', 'too')"));
        Assert.AreEqual("t", EvalExpr("substring-before('tattoo', 'attoo')"));
        Assert.AreEqual("", EvalExpr("substring-before('tattoo', 'xyz')"));
        Assert.AreEqual("too", EvalExpr("substring-after('tattoo', 'tat')"));
        Assert.AreEqual("tattoo", EvalExpr("substring-after('tattoo', '')"));
        var html = "'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive'";
        Assert.AreEqual("true", EvalExpr("contains('ABC', 'b', " + html + ")"));
        Assert.AreEqual("false", EvalExpr("contains('Á', 'á', " + html + ")"));
        Assert.AreEqual("C", EvalExpr("substring-after('ABC', 'b', " + html + ")"));
        // Relative collation URI resolved against the static base URI
        var @static = new StaticContext().SetBaseUri("http://www.w3.org/2005/xpath-functions/");
        Assert.AreEqual("a", Atomizer.GetStringValue(EvalImpl("substring-before('abc', 'b', 'collation/codepoint')", @static)[0]));
    }

    [TestMethod]
    public void TestUcaSubstringMatching()
    {
        var shifted = "'http://www.w3.org/2013/collation/UCA?alternate=shifted'";
        Assert.AreEqual("true", EvalExpr("contains('abcdefghi', '-d-e-f-', " + shifted + ")"));
        Assert.AreEqual("abc--", EvalExpr("substring-before('abc--d-e-fghi', '--d-e-', " + shifted + ")"));
        var primary = "'http://www.w3.org/2013/collation/UCA?strength=primary'";
        Assert.AreEqual("true", EvalExpr("starts-with('École', 'ec', " + primary + ")"));
        Assert.AreEqual("true", EvalExpr("ends-with('café', 'E', " + primary + ")"));
    }

    [TestMethod]
    public void TestContainsToken()
    {
        Assert.AreEqual("true", EvalExpr("contains-token('red green blue ', 'red')"));
        Assert.AreEqual("true", EvalExpr("contains-token(('red', 'green', 'blue'), ' red ')"));
        Assert.AreEqual("false", EvalExpr("contains-token('red, green, blue', 'red')"));
        Assert.AreEqual("false", EvalExpr("contains-token('red green', '')"));
        Assert.AreEqual("false", EvalExpr("contains-token('red green', 'red')"));
        Assert.AreEqual("true", EvalExpr("contains-token('red green blue', 'RED', 'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive')"));
    }

    [TestMethod]
    public void TestCollationKey()
    {
        var html = "'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive'";
        Assert.AreEqual("true", EvalExpr("collation-key('ABC', " + html + ") eq collation-key('abc', " + html + ")"));
        Assert.AreEqual("false", EvalExpr("collation-key('ABC') eq collation-key('abc')"));
        var primary = "'http://www.w3.org/2013/collation/UCA?strength=primary'";
        Assert.AreEqual("true", EvalExpr("collation-key('a', " + primary + ") eq collation-key('A', " + primary + ")"));
        Assert.AreEqual("false", EvalExpr("collation-key('abc123', " + primary + ") eq collation-key('ABC 123', " + primary + ")"));
        AssertError("FOCH0002", "collation-key('a', 'http://example.org/unknown')");
    }
}
