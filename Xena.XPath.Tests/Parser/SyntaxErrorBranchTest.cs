// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using static Xena.XPath.Tests.XPathTestEval;

namespace Xena.XPath.Tests.Parser;

/// <summary>Test of syntax errors the parser reports: unknown axes and kind tests, a type name missing, a primary expression missing.</summary>
[TestClass]
public sealed class SyntaxErrorBranchTest
{
    [TestMethod]
    [DataRow("foo::a")]
    [DataRow("1 cast as 2")]
    [DataRow("1 cast as 'x'")]
    [DataRow("1 instance of 'x'")]
    [DataRow("a/b/,")]
    [DataRow("1 + ]")]
    [DataRow("(1, 2) [")]
    [DataRow("$")]
    [DataRow("$1")]
    [DataRow("1 ! )")]
    [DataRow("a[1]/attribute::")]
    [DataRow("1 instance of element(1)")]
    [DataRow("1 instance of function(")]
    [DataRow("1 treat as map(1, 2)")]
    [DataRow("map{} ? -")]
    public void TestASyntaxError(string expr)
    {
        AssertError("XPST0003", expr);
    }
}
