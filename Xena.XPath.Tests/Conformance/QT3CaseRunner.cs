// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;
using System.Text;

namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// Runs one test case against the engine, a port of Go's <c>runCase</c>
/// plus its panic guard: binds the environment, evaluates the test expression
/// and checks the first assertion. Any Throwable that is not an
/// XPathException counts as a failure ("crash:" + class name) and never
/// aborts the run.
/// <para/>
/// A source with <c>validation="strict"</c> (or <c>lax</c>, run
/// strict) is validated against the environment's schemas with the schema
/// processor of the run (see QT3SchemaCache and
/// QT3ResourceResolver.getSourceDocument). Unless that is the JDK
/// validator, the compiled schemas are also the in-scope schema definitions
/// of the test expression and of the assertions.
/// <para/>
/// A case (or its test set) with the dependency <c>feature staticTyping</c>
/// opts in to the engine's narrow part of the optional Static Typing Feature,
/// for the test expression only, like Go's <c>ParseStaticTyping</c>.
/// </summary>
public sealed class QT3CaseRunner
{
    /// <summary>The outcome of one case plus a short description of what was got.</summary>
    public sealed record CaseResult(QT3Outcome Outcome, string Got)
    {}

    private const string UndefinedBaseUri = "#UNDEFINED";
    private const int MaxGotLen = 200;
    private static readonly XdmQName ParamVar = new XdmQName("qt3-param");

    private readonly DateTimeOffset now;
    private readonly bool strictErrorCodes;

    /// <summary>Constructor without strict error codes.</summary>
    public QT3CaseRunner(DateTimeOffset now)
        : this(now, false)
    {
    }

    /// <summary>Create a case runner with the given strictness of error codes.</summary>
    public QT3CaseRunner(DateTimeOffset now, bool strictErrorCodes)
    {
        this.now = now;
        this.strictErrorCodes = strictErrorCodes;
    }

    /// <summary>
    /// Resolve a lexical variable name like <c>x</c> or
    /// <c>test:x</c>.
    /// </summary>
    private static XdmQName VarName(string lexical, string boundUri, QT3EngineEvaluator eval)
    {
        var colon = lexical.IndexOf(':');
        if (colon <= 0)
            return new XdmQName(lexical);
        var prefix = lexical[0..colon];
        var uri = boundUri;
        if (uri.Length == 0)
        {
            var envUri = eval.GetNamespaceUri(prefix);
            uri = envUri == null ? "" : envUri;
        }
        return new XdmQName(uri, lexical[(colon + 1)..], prefix);
    }

    /// <summary>
    /// Determine the static base URI of the test expression: an explicit
    /// <c>static-base-uri</c> of the environment
    /// (<c>#UNDEFINED</c> means none), else the file URI of the (last)
    /// source with role "." and a file, else the directory of the file the
    /// environment comes from, with a trailing slash.
    /// </summary>
    private static string? GetBaseUri(QT3Environment env)
    {
        var @explicit = env.StaticBaseUri;
        if (@explicit != null && @explicit.Length != 0)
            return UndefinedBaseUri.Equals(@explicit) ? null : @explicit;
        string? ret = null;
        foreach (var src in env.AllSources)
            if (".".Equals(src.Role) && src.File.Length != 0)
                ret = QT3ResourceResolver.GetFileUri(QT3ResourceResolver.GetAbsolutePath(env.BaseDir, src.File));
        if (ret == null)
        {
            // Neither an explicit static base URI nor a "." source: the directory of
            // the file the environment comes from, like Go
            ret = new Uri(Path.GetFullPath(env.BaseDir)).AbsoluteUri;
            if (!ret.EndsWith("/", StringComparison.Ordinal))
                ret += "/";
        }
        return ret;
    }

    private static bool HasDependency(List<QT3Dependency> deps, string type, string value)
    {
        foreach (var dep in deps)
            if (type.Equals(dep.Type) && value.Equals(dep.Value) && dep.IsSatisfied)
                return true;
        return false;
    }


    private static string? GetDependencyValue(List<QT3Dependency> deps, string type)
    {
        string? ret = null;
        foreach (var dep in deps)
            if (type.Equals(dep.Type) && dep.IsSatisfied)
                ret = dep.Value.Trim();
        return ret;
    }

    /// <summary>
    /// Resolve the name of a decimal format: a prefix binds from the element's
    /// own namespace declarations first, then from the environment's ones.
    /// </summary>
    private static XdmQName DecimalFormatName(string name, OrderedDictionary<string, string> attrs, QT3Environment env)
    {
        var colon = name.IndexOf(':');
        if (colon < 0)
            return new XdmQName(name);
        var prefix = name[0..colon];
        var uri = attrs.GetValueOrDefault("xmlns:" + prefix);
        if (uri == null)
            foreach (var ns in env.AllNamespaces)
                if (ns.Prefix.Equals(prefix))
                    uri = ns.Uri;
        return new XdmQName(uri == null ? "" : uri, name[(colon + 1)..], prefix);
    }

    private static int FirstCodePoint(string? value, int @default)
    {
        return value == null || value.Length == 0 ? @default : value.CodePointAt(0);
    }

    /// <summary>
    /// Pass the environment's decimal formats to the evaluator: the unnamed one
    /// replaces the default format, named ones are added.
    /// </summary>
    private static void ApplyDecimalFormats(QT3Environment env, QT3EngineEvaluator eval)
    {
        foreach (var df in env.AllDecimalFormats)
        {
            var attrs = df.Attributes;
            var @default = FormatDecimalFormat.Default;
            var builder = FormatDecimalFormat.NewBuilder();
            builder.DecimalSeparator(FirstCodePoint(attrs.GetValueOrDefault("decimal-separator"), @default.DecimalSeparator));
            builder.GroupingSeparator(FirstCodePoint(attrs.GetValueOrDefault("grouping-separator"), @default.GroupingSeparator));
            builder.ExponentSeparator(FirstCodePoint(attrs.GetValueOrDefault("exponent-separator"), @default.ExponentSeparator));
            builder.Percent(FirstCodePoint(attrs.GetValueOrDefault("percent"), @default.Percent));
            builder.PerMille(FirstCodePoint(attrs.GetValueOrDefault("per-mille"), @default.PerMille));
            builder.ZeroDigit(FirstCodePoint(attrs.GetValueOrDefault("zero-digit"), @default.ZeroDigit));
            builder.Digit(FirstCodePoint(attrs.GetValueOrDefault("digit"), @default.Digit));
            builder.PatternSeparator(FirstCodePoint(attrs.GetValueOrDefault("pattern-separator"), @default.PatternSeparator));
            builder.MinusSign(FirstCodePoint(attrs.GetValueOrDefault("minus-sign"), @default.MinusSign));
            var infinity = attrs.GetValueOrDefault("infinity");
            if (infinity != null)
                builder.Infinity(infinity);
            var naN = attrs.GetValueOrDefault("NaN");
            if (naN != null)
                builder.Nan(naN);
            var name = attrs.GetValueOrDefault("name");
            if (name == null || name.Length == 0)
                eval.SetDefaultDecimalFormat(builder.Build());
            else
                eval.AddDecimalFormat(DecimalFormatName(name.Trim(), attrs, env), builder.Build());
        }
    }


    private static string DescribeError(XPathException ex)
    {
        var msg = ex.Message;
        return "error " + (msg == null ? ex.Code : msg);
    }

    /// <summary>
    /// Evaluate the value of an environment <c>param</c> and bind it.
    /// FOTS says that the variable is declared (in XQuery terms) with the
    /// <c>as</c> type; the value must then match that sequence type
    /// (XQuery 3.1 section 4.16: SequenceType matching, no conversion), which
    /// is checked with <c>instance of</c>. Under static typing the
    /// <c>as</c> type is the static type of the variable, not the type of
    /// its value. <c>declared</c> only
    /// says whether an XQuery prolog declares the variable itself and has no
    /// meaning for XPath; the variable is always bound.
    /// </summary>
    private static string? BindParam(QT3Environment.Param param, QT3EngineEvaluator eval)
    {
        XdmSequence value;
        try
        {
            value = eval.Evaluate(param.Select, []);
        }
        catch (XPathException ex)
        {
            return "param $" + param.Name + " select failed: " + ex.Message;
        }
        var @as = global::Xena.XPath.Numerics.JavaText.Strip(param.As);
        SeqType? declaredType = null;
        if (@as.Length != 0)
        {
            bool? matches;
            try
            {
                matches = QT3AssertionChecker.GetEffectiveBooleanValue(eval.Evaluate("$qt3-param instance of " + @as, new Dictionary<XdmQName, XdmSequence> { [ParamVar] = value }));
                // The declared type is the static type of the variable
                declaredType = eval.ParseSequenceType(@as);
            }
            catch (XPathException ex)
            {
                return "param $" + param.Name + " as '" + @as + "' cannot be checked: " + ex.Message;
            }
            if (matches == null || !matches.Value)
                return "param $" + param.Name + " does not match as '" + @as + "'";
        }
        eval.SetVariable(VarName(param.Name, param.NamespaceUri, eval), value, declaredType);
        return null;
    }

    /// <summary>
    /// Run one case without the crash guard. Steps:
    /// <ol>
    /// <li>Fail with <c>harness:no-assertion</c> if the case has no
    /// assertion; take the expression from the <c>file</c> of
    /// <c>test</c> if given (relative to the set directory; unreadable:
    /// fail with <c>harness:test-file</c>).</li>
    /// <li>Configure the evaluator of the test: namespaces (an empty prefix sets
    /// the default element namespace), static base URI, the default collation,
    /// XPath 1.0 compatibility for <c>feature xpath-1.0-compatibility</c>,
    /// decimal formats, the XML and XSD versions of the last
    /// <c>xml-version</c>/<c>xsd-version</c> dependency, the default
    /// language of a <c>default-language</c> dependency, the
    /// QT3ResourceResolver and the environment's schema set.</li>
    /// <li>Bind the sources: role "." becomes the context item, "$name" a
    /// variable; a source that cannot be loaded is left out silently, so an
    /// expression reading it raises the error itself.</li>
    /// <li>Without a "." source, evaluate <c>context-item select</c>; a
    /// single item becomes the context item, an error or any other result
    /// leaves no focus.</li>
    /// <li>Evaluate every <c>param</c> with a <c>select</c> in
    /// order (a param can use the earlier ones), check it against its
    /// <c>as</c> and bind it (see ._bindParam); one that raises an
    /// error or does not match fails the case with
    /// <c>harness:param</c>.</li>
    /// <li>Turn on static typing for <c>feature staticTyping</c> and
    /// evaluate the test expression, keeping either its result or its
    /// XPathException.</li>
    /// <li>Check the assertion with a second evaluator that has the prefixed
    /// namespaces, the versions, the schema set and the variables, but no
    /// default element namespace, focus, base URI, resolver, collation or
    /// decimal formats, and with the strict error code setting of the
    /// runner.</li>
    /// </ol>
    /// </summary>
    private CaseResult RunImpl(QT3TestCase @case, List<QT3Dependency> allDeps, QT3Environment env, string setDir, QT3DocumentCache docs)
    {
        var assertion = @case.Result;
        if (assertion == null)
            return new CaseResult(QT3Outcome.FailInconclusive("harness:no-assertion"), "");

        var expr = @case.TestExpr;
        if (@case.TestFile.Length != 0)
        {
            try
            {
                expr = File.ReadAllText(Path.Combine(setDir, @case.TestFile), Encoding.UTF8);
            }
            catch (IOException ex)
            {
                return new CaseResult(QT3Outcome.FailInconclusive("harness:test-file"), ex.Message == null ? "" : ex.Message);
            }
        }

        var eval = new QT3EngineEvaluator(this.now);
        var assertEval = new QT3EngineEvaluator(this.now);
        foreach (var ns in env.AllNamespaces)
        {
            if (ns.Prefix.Length == 0)
                eval.SetDefaultElementNamespace(ns.Uri);
            else
            {
                eval.DeclareNamespace(ns.Prefix, ns.Uri);
                assertEval.DeclareNamespace(ns.Prefix, ns.Uri);
            }
        }
        eval.SetBaseUri(GetBaseUri(env));
        foreach (var coll in env.AllCollations)
            if (coll.IsDefault)
                eval.SetDefaultCollation(coll.Uri);
        eval.SetXPath10Compatibility(HasDependency(allDeps, "feature", "xpath-1.0-compatibility"));
        ApplyDecimalFormats(env, eval);
        // The case runs under its own xml-version/xsd-version dependency (like
        // Go); the assertions are evaluated under the same versions
        var xmlVersion = GetDependencyValue(allDeps, "xml-version") switch
        {
            "1.0" => XmlVersion.V10,
            "1.1" => XmlVersion.V11,
            _ => (XmlVersion?)null,
        };
        var xsdVersion = GetDependencyValue(allDeps, "xsd-version") switch
        {
            "1.0" => XsdVersion.V10,
            "1.1" => XsdVersion.V11,
            _ => (XsdVersion?)null,
        };
        eval.SetXmlVersion(xmlVersion).SetXsdVersion(xsdVersion);
        assertEval.SetXmlVersion(xmlVersion).SetXsdVersion(xsdVersion);
        // A host configuration the catalog asks for (default-language-006)
        eval.SetDefaultLanguage(GetDependencyValue(allDeps, "default-language"));

        var resolver = new QT3ResourceResolver(env, docs);
        eval.SetResourceResolver(resolver);
        eval.SetParseXmlEntityResolver(QT3EntityResolver.Instance);

        foreach (var src in env.AllSources)
        {
            // A deliberately malformed source is not loaded; reading it is the
            // engine's job (FODC0002)
            var doc = resolver.GetSourceDocument(src);
            if (doc == null)
                continue;
            if (".".Equals(src.Role))
                eval.SetContextItem(doc);
            else
                if (src.Role.StartsWith("$", StringComparison.Ordinal))
                    eval.SetVariable(VarName(src.Role[1..], "", eval), XdmSequence.Of(doc));
        }

        var contextItemSelect = env.ContextItemSelect;
        if (eval.ContextItem == null && contextItemSelect != null && contextItemSelect.Length != 0)
        {
            try
            {
                var item = eval.Evaluate(contextItemSelect, []);
                if (item.IsSingleton)
                    eval.SetContextItem(item.First);
            }
            catch (XPathException)
            {
                // No focus then
            }
        }

        foreach (var param in env.AllParams)
        {
            if (param.Select.Length == 0)
                continue;
            var paramProblem = BindParam(param, eval);
            if (paramProblem != null)
                return new CaseResult(QT3Outcome.FailInconclusive("harness:param"), paramProblem);
        }

        // Only the test expression itself, not the environment or the assertions
        eval.SetStaticTyping(HasDependency(allDeps, "feature", "staticTyping"));

        XdmSequence? result = null;
        XPathException? error = null;
        try
        {
            result = eval.Evaluate(expr, []);
        }
        catch (XPathException ex)
        {
            error = ex;
        }

        // Assertions see the namespaces and variables, but no focus, base URI or
        // resolver (like Go's assertion context)
        foreach (var entry in eval.AllVariables)
            assertEval.SetVariable(entry.Key, entry.Value);
        var checker = new QT3AssertionChecker(assertEval, setDir, this.strictErrorCodes);
        var outcome = checker.Check(assertion, result, error);
        var got = error != null ? DescribeError(error) : QT3XmlSerializer.Describe(result!, MaxGotLen);
        return new CaseResult(outcome, got);
    }

    /// <summary>
    /// Run one test case. Never throws: any Throwable (including
    /// errors such as StackOverflowError) becomes a fail with the reason
    /// <c>crash:</c> plus the simple class name.
    /// </summary>
    public CaseResult Run(QT3TestCase @case, List<QT3Dependency> allDeps, QT3Environment env, string setDir, QT3DocumentCache docs)
    {
        try
        {
            return RunImpl(@case, allDeps, env, setDir, docs);
        }
        catch (Exception t)
        {
            // Includes errors like StackOverflowError: a crash fails the case only
            return new CaseResult(QT3Outcome.Fail("crash:" + t.GetType().Name), "crash " + t.GetType().Name + ": " + t.Message);
        }
    }
}
