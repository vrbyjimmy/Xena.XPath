[![License: Apache 2.0](https://img.shields.io/badge/license-Apache--2.0-blue)](https://www.apache.org/licenses/LICENSE-2.0) [![NuGet: Xena.XPath](https://img.shields.io/nuget/v/Xena.XPath?label=Xena.XPath)](https://www.nuget.org/packages/Xena.XPath)

# Xena.XPath

**A native C# implementation of the W3C XPath 3.1 specification.**

.NET's built-in `System.Xml.XPath` stops at XPath 1.0. Xena.XPath brings the language of today: sequences, maps, arrays, the arrow operator, inline and higher-order functions, JSON, regular expressions, date and number formatting, and the XPath 3.1 function library. It is pure managed code with no dependencies besides .NET.

---

## Key features

*   **XPath 3.1 language:** `for`, `let`, `some`/`every`, maps, arrays, lookups (`?key`), the arrow operator (`=>`), string concatenation (`||`), the simple map operator (`!`), named function references and inline functions.
*   **Function library:** the `fn`, `math`, `map` and `array` functions of XPath and XQuery Functions and Operators 3.1.
*   **Checked against the W3C suite:** the QT3 conformance suite is part of the tests, see [Conformance](#conformance).
*   **Compile once, evaluate many times:** a `CompiledXPath` is immutable and can be used from several threads, each with its own `DynamicContext`.
*   **Extensible:** your own functions, variables, namespaces, decimal formats and resource resolver, and a choice of the default collation (codepoint, HTML ASCII case-insensitive, UCA).
*   **No external access by default:** nothing external is loaded unless you set a resolver. For expressions you do not trust, set `SetMaxSteps` and `SetInterrupt` on the `DynamicContext`: both are off by default, and they bound the work, not the memory.
*   **XSLT match patterns** and **serialization** (XML, HTML, XHTML, text, JSON, adaptive).
*   **Explain:** `CompiledXPath.Explain()` shows how an expression was compiled.

---

## Installation

Xena.XPath needs .NET 11.

```bash
dotnet add package Xena.XPath --version 1.4.0
```

## Quick start

```csharp
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Xdm;

var document = XdmParser.Parse(
    "<orders><order id='1'><total>40</total></order><order id='2'><total>120</total></order></orders>");

var xpath = XPathCompiler.Compile("/orders/order[total > 100]/@id", new StaticContext());
var result = xpath.Evaluate(xpath.CreateDynamicContext().WithFocus(document, 1, 1));

foreach (var item in result)
{
    Console.WriteLine(Atomizer.GetStringValue(item)); // 2
}
```

`XdmParser.Parse` takes a string, a `Stream`, an `XmlReader` or an `XDocument`. It reads nothing external unless given a resolver (`entityResolver`, or `dtdResolver` with an `XmlReader`); with one it also takes the ID attribute types and unparsed entities of the external DTD subset. An expression that needs no document is evaluated without a focus: `xpath.Evaluate(xpath.CreateDynamicContext())`.

### What .NET's XPath 1.0 cannot do

| Expression | Result |
| :--- | :--- |
| `(1 to 5) => sum()` | `15` |
| `map { 'a': 1, 'b': 2 }?b` | `2` |
| `array { 'x', 'y', 'z' }?2` | `y` |
| `for-each(1 to 3, function($n) { $n * $n })` | `1 4 9` |
| `let $n := 'world' return 'Hello ' \|\| $n` | `Hello world` |
| `parse-json('{"items":[10,20]}')?items?*` | `10 20` |
| `format-date(xs:date('2026-12-31'), '[D]. [M]. [Y]')` | `31. 12. 2026` |

### Namespaces and variables

Declare them on the `StaticContext`, and give the values to the `DynamicContext`:

```csharp
var minimum = new XdmQName("minimum");
var context = new StaticContext().DeclareNamespace("o", "urn:orders").DeclareVariable(minimum);
var xpath = XPathCompiler.Compile("exists(//o:order[@total >= $minimum])", context);

var document = XdmParser.Parse("<orders xmlns='urn:orders'><order total='120'/></orders>");
var matches = xpath.EvaluateEffectiveBooleanValue(xpath.CreateDynamicContext()
    .WithFocus(document, 1, 1)
    .WithVariable(minimum, XdmSequence.Of(XdmAtomic.Integer(100)))); // true
```

Do not change a `StaticContext` after an expression was compiled with it.

### Your own functions

(`FunctionLibrary` is in `Xena.XPath.Fn`, `XdmSequence` and `XdmAtomic` are in `Xena.XPath.Value`.)

```csharp
var library = FunctionLibrary.CreateDefault().Register("urn:my", "shout", "(xs:string) as xs:string",
    (context, arguments) => XdmSequence.Of(XdmAtomic.String(
        Atomizer.GetStringValue(arguments[0].First).ToUpperInvariant())));

var context = new StaticContext().SetFunctionLibrary(library).DeclareNamespace("my", "urn:my");
var xpath = XPathCompiler.Compile("my:shout('hello')", context); // HELLO
```

A host function is called in every evaluation. When the function is a method of an object that implements `IXPathFunctionTraits`, it can say more of itself: `IsDeterministic` (the same arguments give the same result, so a call may be memoised within an evaluation), `IsRunIndependent` (the result does not depend on the evaluation either, so a call of constant arguments is kept for all evaluations of the compiled expression with the same implicit timezone and default language) and `ExplainKind` (the name that `Explain()` shows for it).

### Errors

Every error of an expression is an `XPathException` with the code of the specification (`Code`, for example `XPST0003` for a syntax error) and, where it is known, the position in the expression (`ExpressionLine`, `ExpressionColumn`). `XdmParser.Parse` throws `System.Xml.XmlException` for XML that is not well-formed.

---

## Schema-awareness

The engine validates no document itself. A schema processor plugs in: it compiles schema documents into an `IXdmSchemaSet` (given to the `StaticContext`), implements `IXdmSchemaProvider`, and annotates the nodes it validates by setting `IXdmNode.SchemaType` on elements and attributes, which the typed value, `instance of`, `element(N, T)` and the other kind tests then follow. [Xena.Xsd](https://github.com/vrbyjimmy/Xena.Xsd), the XML Schema 1.0 and 1.1 validator, is that processor; `XdmSchemaSupport` finds it by name when its assembly is present.

## Streaming

Two building blocks let an XSLT processor (or your own code) work through documents larger than memory:

*   `XdmStreamReader` reads a document as a series of events (`Enter` and `Exit` of an element, a `Leaf` for text, a comment or a processing instruction) and builds only the open branch of the tree. A node that is done can be dropped (`Drop`), an element skipped with its subtree (`SkipSubtree`), and the nodes keep their document order, base URIs, ID attributes and unparsed entities as `XdmParser` makes them. A document that needs an external parsed entity, an external DTD subset or XML 1.1 throws `XdmStreamUnsupportedException`, so the caller can fall back to `XdmParser`.
*   `XPathStreamabilityAnalyzer` decides the posture and sweep of an expression over a streamed context item by the rules of XSLT 3.0 section 19 (`Motionless`, `Consuming` or `FreeRanging`), with the construct and the reason of a refusal.

```csharp
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Xdm;

using var reader = XdmStreamReader.OpenFile("big.xml");
var count = 0;
XdmStreamReader.Event e;
while ((e = reader.Next()) != XdmStreamReader.Event.End)
{
    if (e == XdmStreamReader.Event.Exit && reader.Node.Name?.LocalName == "Invoice")
    {
        count++;
        reader.Drop(reader.Node);   // keep memory flat
    }
}

var verdict = new XPathStreamabilityAnalyzer().Analyze("sum(Line/Amount)", new StaticContext()).Verdict;
// StreamabilityVerdict.Consuming
```

## Conformance

The tests run the [W3C QT3 test suite](https://github.com/w3c/qt3tests) at a fixed commit: **22,087 cases pass, none fails, 9,734 are skipped**. In 9 of the passing cases the engine raises an error, as expected, but with another error code than the suite lists. The skipped cases are for XQuery only, for older versions of XPath only, or need an optional feature the engine does not have:

*   no schema validation or schema import in the engine itself (a schema processor plugs in, see [Schema-awareness](#schema-awareness)),
*   no XSLT processor, so `fn:transform` raises `FOXT0004` unless the host provides one,
*   no XQuery processor for `fn:load-xquery-module`, and no HTTP access in the tests.

The list is in [qt3-accepted-failures.md](https://github.com/vrbyjimmy/Xena.XPath/blob/main/Xena.XPath.Tests/Conformance/qt3-accepted-failures.md).

## Building

```bash
dotnet build -c Release
dotnet test -c Release
```

The Release build also creates the NuGet package in `Xena.XPath/bin/Release`. The first test run downloads the QT3 suite (about 80 MB) into the local cache folder; set `QT3_DIR` to use your own copy.

## Origin and license

Xena.XPath is licensed under the [Apache License 2.0](https://github.com/vrbyjimmy/Xena.XPath/blob/main/LICENSE).

It is a .NET port of [phoxtrot](https://github.com/phax/phoxtrot) by Philip Helger, which is itself largely a Java port of [go-xslt](https://github.com/tim-riep/go-xslt) by Tim Riep. Thank you both. The full notices are in [NOTICE](https://github.com/vrbyjimmy/Xena.XPath/blob/main/NOTICE).
