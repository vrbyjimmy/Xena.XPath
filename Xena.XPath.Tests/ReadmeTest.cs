using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Ops;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests;

/// <summary>The examples of README.md: change both together.</summary>
[TestClass]
public sealed class ReadmeTest
{
    private const string Orders = "<orders><order id='1'><total>40</total></order><order id='2'><total>120</total></order></orders>";

    private static string Text(XdmSequence result) => string.Join(" ", result.Select(Atomizer.GetStringValue));

    [TestMethod]
    public void TheQuickStartWorks()
    {
        var document = XdmParser.Parse(Orders);
        var xpath = XPathCompiler.Compile("/orders/order[total > 100]/@id", new StaticContext());
        var result = xpath.Evaluate(xpath.CreateDynamicContext().WithFocus(document, 1, 1));

        Assert.AreEqual("2", Text(result));
    }

    [TestMethod]
    [DataRow("(1 to 5) => sum()", "15")]
    [DataRow("map { 'a': 1, 'b': 2 }?b", "2")]
    [DataRow("array { 'x', 'y', 'z' }?2", "y")]
    [DataRow("for-each(1 to 3, function($n) { $n * $n })", "1 4 9")]
    [DataRow("let $n := 'world' return 'Hello ' || $n", "Hello world")]
    [DataRow("parse-json('{\"items\":[10,20]}')?items?*", "10 20")]
    [DataRow("format-date(xs:date('2026-12-31'), '[D]. [M]. [Y]')", "31. 12. 2026")]
    public void TheExpressionsOfTheTableGiveTheirResults(string expression, string expected)
    {
        var xpath = XPathCompiler.Compile(expression, new StaticContext());

        Assert.AreEqual(expected, Text(xpath.Evaluate(xpath.CreateDynamicContext())));
    }

    [TestMethod]
    public void NamespacesAndVariablesAreDeclaredOnTheStaticContext()
    {
        var minimum = new XdmQName("minimum");
        var context = new StaticContext().DeclareNamespace("o", "urn:orders").DeclareVariable(minimum);
        var xpath = XPathCompiler.Compile("exists(//o:order[@total >= $minimum])", context);
        var document = XdmParser.Parse("<orders xmlns='urn:orders'><order total='120'/></orders>");
        var matches = xpath.EvaluateEffectiveBooleanValue(xpath.CreateDynamicContext()
            .WithFocus(document, 1, 1)
            .WithVariable(minimum, XdmSequence.Of(XdmAtomic.Integer(100))));

        Assert.IsTrue(matches);
    }

    [TestMethod]
    public void AFunctionOfTheHostIsCalled()
    {
        var library = FunctionLibrary.CreateDefault().Register("urn:my", "shout", "(xs:string) as xs:string",
            (context, arguments) => XdmSequence.Of(XdmAtomic.String(Atomizer.GetStringValue(arguments[0].First).ToUpperInvariant())));
        var context = new StaticContext().SetFunctionLibrary(library).DeclareNamespace("my", "urn:my");
        var xpath = XPathCompiler.Compile("my:shout('hello')", context);

        Assert.AreEqual("HELLO", Text(xpath.Evaluate(xpath.CreateDynamicContext())));
    }

    [TestMethod]
    public void AnErrorSaysItsCodeAndPosition()
    {
        var error = Assert.ThrowsExactly<XPathException>(() => XPathCompiler.Compile("1 +", new StaticContext()));

        Assert.AreEqual("XPST0003", error.Code);
        Assert.IsTrue(error.HasExpressionPosition);
    }
}
