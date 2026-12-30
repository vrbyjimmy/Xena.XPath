// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// Dependency filtering, a port of Go's <c>specApplies</c> and
/// <c>skipReason</c>. The engine is a real XPath 3.1 processor; the
/// category-level exclusions are a <c>spec</c> dependency its identity
/// does not satisfy (XQuery only, or an exact older version whose behaviour
/// 3.0/3.1 changed), a <c>unicode-normalization-form</c> dependency
/// on <c>FULLY-NORMALIZED</c> with <c>satisfied="false"</c>, and
/// the feature <c>fn-load-xquery-module</c> (loading XQuery library
/// modules needs an XQuery processor, so the feature is not claimed), the
/// feature <c>remote_http</c> (the harness runs offline), and
/// the absence (<c>satisfied="false"</c>) of a claimed
/// <c>fn:transform</c> feature (such a case only applies to a processor
/// without XSLT 3.0).
/// Every other dependency (feature, xml-version, xsd-version,
/// default-language, limits, unicode-version, ...) is left to run, so a gap is
/// scored as a fail, not hidden behind a skip. Some of them configure the run
/// instead (see QT3CaseRunner).
/// </summary>
public sealed class QT3Dependencies
{
    /// <summary>
    /// The language identities of the processor, family to version. Like Go, XT
    /// (XSLT 3.0) is included because the engine is meant to embed an XSLT 3.0
    /// processor; XQ is absent, so XQuery-only cases never apply.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> EngineSpecVersions = new Dictionary<string, int> { ["XP"] = 31, ["XT"] = 30 };

    /// <summary>Skip reason for an inapplicable spec dependency.</summary>
    public const string SkipSpecInapplicable = "spec-inapplicable";

    /// <summary>
    /// The XQuery feature the engine does not claim: <c>fn:load-xquery-module</c>
    /// raises FOQM0006, as F&amp;O 3.1 specifies for a processor without XQuery.
    /// </summary>
    public const string FeatureLoadXqueryModule = "fn-load-xquery-module";

    /// <summary>
    /// The feature the harness does not claim: it runs offline, so resources
    /// cannot be read over HTTP.
    /// </summary>
    public const string FeatureRemoteHttp = "remote_http";

    /// <summary>
    /// The features of a schema-aware processor: the port has no XSD processor,
    /// so no schema is imported and no source is validated.
    /// </summary>
    public static readonly IReadOnlySet<string> SchemaFeatures = new HashSet<string> { "schemaImport", "schemaValidation" };

    /// <summary>
    /// The <c>fn:transform</c> features: the port has no XSLT processor (phoxtrot claims them with
    /// phoxtrot-xslt on the class path of its harness), so <c>fn:transform</c> is not available.
    /// </summary>
    public static readonly IReadOnlySet<string> TransformFeatures = new HashSet<string> { "fn-transform-XSLT", "fn-transform-XSLT30" };

    /// <summary>A parsed spec token like <c>XP31+</c>.</summary>
    public sealed record SpecToken(string Family, int Version, bool Open)
    {}

    private static readonly QT3Dependencies Instance = new QT3Dependencies();

    private QT3Dependencies()
    {}

    /// <summary>
    /// Split a spec token into its family (everything before the first digit),
    /// its version (the digits after it) and the trailing "+". A token with a
    /// non-digit after the first digit, e.g. <c>XP3x</c>, gets version 0;
    /// a token without digits gets the whole text as family and version 0.
    /// </summary>
    public static SpecToken ParseSpecToken(string token)
    {
        var open = token.EndsWith("+", StringComparison.Ordinal);
        var rest = open ? token[0..^1] : token;
        var i = 0;
        while (i < rest.Length && (rest[i] < '0' || rest[i] > '9'))
            i++;
        var family = rest[0..i];
        var version = 0;
        for (var j = i; j < rest.Length; ++j)
        {
            var c = rest[j];
            if (c < '0' || c > '9')
                return new SpecToken(family, 0, open);
            version = version * 10 + (c - '0');
        }
        return new SpecToken(family, version, open);
    }

    /// <summary>
    /// Decide whether a <c>spec</c> dependency admits the engine:
    /// <c>XP31+</c> or <c>XT30+</c> admit it, <c>XP30</c>
    /// (exactly 3.0) or <c>XQ31+</c> do not. Tokens of a family not in
    /// .ENGINE_SPEC_VERSIONS are ignored; an empty value admits nothing.
    /// </summary>
    public static bool IsSpecApplicable(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
            return false;
        foreach (var tokenText in trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var token = ParseSpecToken(tokenText);
            int? have = EngineSpecVersions.GetValueOrDefault(token.Family);
            if (have == null)
                continue;
            var haveCount = have.Value;
            if (token.Open && haveCount >= token.Version)
                return true;
            if (!token.Open && haveCount == token.Version)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Find the first dependency that excludes the case: a satisfied
    /// <c>spec</c> dependency that does not admit the engine
    /// (.SKIP_SPEC_INAPPLICABLE), or
    /// <c>unicode-normalization-form FULLY-NORMALIZED</c> with
    /// <c>satisfied="false"</c>
    /// (<c>norm-form-not:FULLY-NORMALIZED</c>), or a satisfied
    /// .FEATURE_LOAD_XQUERY_MODULE, .FEATURE_REMOTE_HTTP, schema (<see cref="SchemaFeatures"/>) or
    /// <c>fn:transform</c> (<see cref="TransformFeatures"/>) dependency
    /// (<c>feature-not-claimed:</c> plus the feature; with
    /// <c>satisfied="false"</c> the case runs). A <c>spec</c>
    /// dependency with <c>satisfied="false"</c> never excludes. Each
    /// dependency of the list is checked on its own, so a case excluded by the
    /// test set's spec cannot be re-admitted by its own.
    /// </summary>
    public static string? GetSkipReason(List<QT3Dependency> deps)
    {
        foreach (var dep in deps)
        {
            if ("spec".Equals(dep.Type) && dep.IsSatisfied && !IsSpecApplicable(dep.Value))
                return SkipSpecInapplicable;
            // satisfied="false" for FULLY-NORMALIZED asks for a processor that does
            // NOT implement the form - a lesser processor than this one
            if ("unicode-normalization-form".Equals(dep.Type) &&
                !dep.IsSatisfied &&
                "FULLY-NORMALIZED".Equals(dep.Value))
                return "norm-form-not:" + dep.Value;
            if ("feature".Equals(dep.Type) &&
                dep.IsSatisfied &&
                (FeatureLoadXqueryModule.Equals(dep.Value) || FeatureRemoteHttp.Equals(dep.Value) ||
                    SchemaFeatures.Contains(dep.Value) || TransformFeatures.Contains(dep.Value)))
                return "feature-not-claimed:" + dep.Value;
        }
        return null;
    }

    /// <summary>
    /// Find what of the environment excludes the case: a source to be validated (<c>validation="strict"</c> or
    /// <c>"lax"</c>) needs a schema-aware processor, as FOTS has it, whether or not the case names the
    /// <c>schemaValidation</c> feature (<c>K2-DataFunc-6</c>, <c>fn-element-with-id-1</c>).
    /// </summary>
    public static string? GetEnvironmentSkipReason(QT3Environment env)
    {
        foreach (var source in env.AllSources)
            if ("strict".Equals(source.Validation) || "lax".Equals(source.Validation))
                return "feature-not-claimed:schemaValidation";
        return null;
    }
}
