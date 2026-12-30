// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using static Xena.XPath.Tests.Spec.SpecTestHelper;

namespace Xena.XPath.Tests.Spec;

/// <summary>
/// Port of go-xslt's <c>fn_analyze_string_test.go</c>: fn:analyze-string
/// (F&amp;O 3.1 §5.6.6).
/// </summary>
[TestClass]
public sealed class FnAnalyzeStringSpecTest
{
    private const string NsFn = "http://www.w3.org/2005/xpath-functions";

    /// <summary>
    /// Render an fn:analyze-string result compactly: an element as its local name
    /// (plus @nr for fn:group) with its children in brackets, a text node as its
    /// text.
    /// </summary>
    private static string Render(IXdmNode node)
    {
        // Iterative, with an explicit stack of pending output
        var sb = new StringBuilder();
        List<object> stack = new();
        stack.Add(node);
        while (stack.Count != 0)
        {
            var top = stack.RemoveLast();
            if (top is string text)
            {
                sb.Append(text);
                continue;
            }
            var cur = (IXdmNode)top;
            if (cur.IsText)
            {
                sb.Append(cur.Value);
                continue;
            }
            sb.Append(cur.Name!.LocalName);
            var nr = cur.GetAttribute("", "nr");
            if (nr != null)
                sb.Append(nr.Value);
            sb.Append('[');
            stack.Add("]");
            for (var i = cur.ChildCount - 1; i >= 0; --i)
                stack.Add(cur.GetChildAtIndex(i));
        }
        return sb.ToString();
    }

    private static readonly string[][] Cases = [ [ "analyze-string(\"The cat sat on the mat.\", \"\\w+\")",
        "analyze-string-result[match[The]non-match[ ]match[cat]non-match[ ]match[sat]non-match[ ]match[on]non-match[ ]match[the]non-match[ ]match[mat]non-match[.]]" ],
                                                                                            [ "analyze-string(\"2008-12-03\", \"^(\\d+)\\-(\\d+)\\-(\\d+)$\")",
                                                                                                "analyze-string-result[match[group1[2008]-group2[12]-group3[03]]]" ],
                                                                                            [ "analyze-string(\"A1,C15,,D24, X50,\", \"([A-Z])([0-9]+)\")",
                                                                                                "analyze-string-result[match[group1[A]group2[1]]non-match[,]match[group1[C]group2[15]]non-match[,,]match[group1[D]group2[24]]non-match[, ]match[group1[X]group2[50]]non-match[,]]" ],
                                                                                            // Nested groups nest in the result, numbered
                                                                                            // by opening parenthesis.
                                                                                            [ "analyze-string(\"abc\", \"(a(b))c\")",
                                                                                                "analyze-string-result[match[group1[agroup2[b]]c]]" ],
                                                                                            // (?:...) does not capture; parentheses in a
                                                                                            // class or escaped do not either.
                                                                                            [ "analyze-string(\"ab\", \"(?:a)(b)\")",
                                                                                                "analyze-string-result[match[agroup1[b]]]" ],
                                                                                            [ "analyze-string(\"(a\", \"[(](a)\")",
                                                                                                "analyze-string-result[match[(group1[a]]]" ],
                                                                                            [ "analyze-string(\"(a\", \"\\((a)\")",
                                                                                                "analyze-string-result[match[(group1[a]]]" ],
                                                                                            // A group that does not participate is
                                                                                            // omitted.
                                                                                            [ "analyze-string(\"b\", \"(a)|(b)\")",
                                                                                                "analyze-string-result[match[group2[b]]]" ],
                                                                                            // A repeated group reports its last iteration
                                                                                            // only.
                                                                                            [ "analyze-string(\"aab\", \"(a)+b\")",
                                                                                                "analyze-string-result[match[agroup1[a]b]]" ],
                                                                                            // q flag: the pattern is literal, so nothing
                                                                                            // is a group.
                                                                                            [ "analyze-string(\"x(a)\", \"(a)\", \"q\")",
                                                                                                "analyze-string-result[non-match[x]match[(a)]]" ],
                                                                                            [ "analyze-string(\"xAx\", \"a\", \"i\")",
                                                                                                "analyze-string-result[non-match[x]match[A]non-match[x]]" ],
                                                                                            [ "analyze-string(\"xyz\", \"a\")",
                                                                                                "analyze-string-result[non-match[xyz]]" ],
                                                                                            [ "analyze-string((), \"a\")", "analyze-string-result[]" ],
                                                                                            [ "analyze-string(\"\", \"a\")", "analyze-string-result[]" ] ];

    /// <summary>
    /// The REC's three examples plus nested, non-capturing, non-participating
    /// and repeated groups.
    /// </summary>
    [TestMethod]
    public void TestAnalyzeString()
    {
        List<string> errors = new();
        foreach (var @case in Cases)
        {
            XdmSequence result;
            try
            {
                result = SpecTestHelper.EvalExpr(@case[0]);
            }
            catch (XPathException ex)
            {
                errors.Add(@case[0] + ": " + ex.Message);
                continue;
            }
            if (result.Count != 1 || !(result[0] is IXdmNode))
            {
                errors.Add(@case[0] + ": " + result.Count + " items, want 1 node");
                continue;
            }
            var got = Render((IXdmNode)result[0]);
            if (!got.Equals(@case[1]))
                errors.Add(@case[0] + " =\n   " + got + "\n  want\n   " + @case[1]);
        }
        if (errors.Count != 0)
            Assert.Fail(errors.Count + " of " + Cases.Length + " cases failed:\n  " + string.Join("\n  ", errors));

        FnCoreTestHelper.CoreRun(Env(), Ok("namespace-uri(analyze-string(\"a\", \"a\"))", NsFn), Ok("namespace-uri(analyze-string(\"a\", \"a\")/*)", NsFn), Ok("analyze-string(\"a\", \"(a)\")//@nr/string()", "1"), Err("analyze-string(\"abc\", \"a?\")", "FORX0003"), Err("analyze-string(\"abc\", \"(\")", "FORX0002"), Err("analyze-string(\"abc\", \"a\", \"k\")", "FORX0001"));
    }
}
