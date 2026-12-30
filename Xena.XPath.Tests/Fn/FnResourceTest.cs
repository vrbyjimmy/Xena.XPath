// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Fn.FnNodeTestHelper;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>Test class for class FnResource.</summary>
[TestClass]
public sealed class FnResourceTest
{
    private const string Base = "http://example.org/dir/";

    private sealed class TestResolver : IResourceResolver
    {
        internal readonly Dictionary<string, IXdmNode> docs = [];
        internal readonly Dictionary<string, string> texts = [];
        internal int docCalls;
        internal int textCalls;

        public IXdmNode? ResolveDocument(ResourceUri uri)
        {
            this.docCalls++;
            var ret = this.docs.GetValueOrDefault(uri.AbsoluteUri);
            // A fresh tree per call: stability must come from the run cache
            return ret == null ? null : Parse("<copy/>");
        }

        public string? ResolveText(ResourceUri uri, string? encoding)
        {
            this.textCalls++;
            // Another text per call: stability must come from the run cache
            if (uri.AbsoluteUri.Equals(Base + "changing.txt", StringComparison.Ordinal))
                return "call " + this.textCalls;
            return this.texts.GetValueOrDefault(uri.AbsoluteUri);
        }

        public IReadOnlyList<IXdmItem>? ResolveCollection(ResourceUri uri)
        {
            if (uri.AbsoluteUri.Length == 0 || uri.AbsoluteUri.Equals(Base + "col", StringComparison.Ordinal))
            {
                var doc = Parse("<c/>");
                doc.DocumentUri = Base + "c.xml";
                return [doc];
            }
            return null;
        }
    }

    private static TestResolver CreateResolver()
    {
        var ret = new TestResolver();
        ret.docs[Base + "a.xml"] = Parse("<a/>");
        ret.texts[Base + "t.txt"] = "line1\r\nline2\rline3\n\nline5\n";
        ret.texts[Base + "bad.txt"] = "a\u0001b";
        return ret;
    }

    private static XdmSequence EvalImpl(string expr, string? baseUri, IResourceResolver resolver, Action<DynamicContext>? customizer)
    {
        return FnNodeTestHelper.EvalExpr(expr, baseUri, null, ctx =>
        {
            ctx.SetResourceResolver(resolver);
            if (customizer != null)
                customizer(ctx);
        });
    }

    private static string StrImpl(string expr)
    {
        return FnNodeTestHelper.Str(EvalImpl(expr, Base, CreateResolver(), null));
    }

    private static void AssertErrorImpl(string code, string expr, string? @base)
    {
        FnNodeTestHelper.AssertError(code, () => EvalImpl(expr, @base, CreateResolver(), null));
    }

    [TestMethod]
    public void TestDoc()
    {
        var resolver = CreateResolver();
        var seq = EvalImpl("doc('a.xml') is doc('" + Base + "a.xml')", Base, resolver, null);
        Assert.AreEqual("true", FnNodeTestHelper.Str(seq));
        Assert.AreEqual(1, resolver.docCalls);
        Assert.IsTrue(EvalImpl("doc(())", Base, resolver, null).IsEmpty);
        AssertErrorImpl("FODC0002", "doc('missing.xml')", Base);
        AssertErrorImpl("FODC0005", "doc(':/')", Base);
        AssertErrorImpl("FODC0005", "doc('%gg')", Base);
        AssertErrorImpl("FODC0002", "doc('a.xml')", null);
        Assert.AreEqual("true false false false", StrImpl("doc-available('a.xml'), doc-available('x.xml'), doc-available(':/'), doc-available(())"));
    }

    [TestMethod]
    public void TestUnparsedText()
    {
        Assert.AreEqual("line1\r\nline2\rline3\n\nline5\n", StrImpl("unparsed-text('t.txt')"));
        Assert.AreEqual("line1|line2|line3||line5", string.Join("|", EvalImpl("unparsed-text-lines('t.txt')", Base, CreateResolver(), null).Select(FnAccessor.GetStringValue)));
        Assert.IsTrue(EvalImpl("unparsed-text(())", Base, CreateResolver(), null).IsEmpty);
        Assert.IsTrue(EvalImpl("unparsed-text-lines(())", Base, CreateResolver(), null).IsEmpty);
        AssertErrorImpl("FOUT1170", "unparsed-text('missing.txt')", Base);
        AssertErrorImpl("FOUT1170", "unparsed-text('t.txt#frag')", Base);
        AssertErrorImpl("FOUT1170", "unparsed-text('t.txt')", null);
        AssertErrorImpl("FOUT1170", "unparsed-text('http://example.org/%gg')", Base);
        AssertErrorImpl("FOUT1190", "unparsed-text('t.txt', '123')", Base);
        AssertErrorImpl("FOUT1190", "unparsed-text('t.txt', 'no-such-charset')", Base);
        AssertErrorImpl("FOUT1190", "unparsed-text('bad.txt')", Base);
        Assert.AreEqual("true true false false false", StrImpl("unparsed-text-available('t.txt'), unparsed-text-available('t.txt', 'utf-8'), " +
            "unparsed-text-available('t.txt', '123'), unparsed-text-available('bad.txt'), unparsed-text-available(())"));
    }

    [TestMethod]
    public void TestUnparsedTextStable()
    {
        // F&O 3.1 section 14.6.1: the same URI gives the same text within one run
        var resolver = CreateResolver();
        var seq = EvalImpl("let $t := unparsed-text('changing.txt') return " +
            "every $i in 1 to 5 satisfies unparsed-text('" + Base + "changing.txt') eq $t", Base, resolver, null);
        Assert.AreEqual("true", FnNodeTestHelper.Str(seq));
        Assert.AreEqual(1, resolver.textCalls);
    }

    [TestMethod]
    public void TestCollections()
    {
        Assert.AreEqual("c", FnNodeTestHelper.Str(EvalImpl("collection()/*/local-name()", Base, CreateResolver(), null)));
        Assert.AreEqual("true", FnNodeTestHelper.Str(EvalImpl("collection('col') is collection('col')", Base, CreateResolver(), null)));
        Assert.AreEqual(Base + "c.xml", StrImpl("uri-collection('col')"));
        Assert.AreEqual(Base + "c.xml", StrImpl("uri-collection(())"));
        AssertErrorImpl("FODC0002", "collection('other')", Base);
        AssertErrorImpl("FODC0002", "uri-collection('other')", Base);
        AssertErrorImpl("FODC0004", "collection('%gg')", Base);
        FnNodeTestHelper.AssertError("FODC0002", () => FnNodeTestHelper.EvalExpr("collection()"));
    }

    [TestMethod]
    public void TestEnvironmentVariables()
    {
        Assert.IsTrue(EvalImpl("available-environment-variables()", Base, CreateResolver(), null).IsEmpty);
        Assert.IsTrue(EvalImpl("environment-variable('PATH')", Base, CreateResolver(), null).IsEmpty);
        Action<DynamicContext> env = ctx =>
        {
            Dictionary<string, string> vars = new();
            vars["FOO"] = "bar";
            ctx.SetEnvironmentVariables(vars);
        };
        Assert.AreEqual("FOO", FnNodeTestHelper.Str(EvalImpl("available-environment-variables()", Base, CreateResolver(), env)));
        Assert.AreEqual("bar", FnNodeTestHelper.Str(EvalImpl("environment-variable('FOO')", Base, CreateResolver(), env)));
        AssertErrorImpl("XPTY0004", "environment-variable(())", Base);
    }
}
