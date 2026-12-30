// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Value;

namespace Xena.XPath.Fn;

/// <summary>
/// The XSLT processor behind <c>fn:transform</c> (F&amp;O 3.1 section
/// 16.3.2). The XPath engine cannot depend on an XSLT engine, so the
/// implementation is found with java.util.ServiceLoader: a module that
/// provides one lists its class in
/// <c>META-INF/services/ITransformHandler</c>. When
/// no implementation is on the class path, <c>fn:transform</c> is not
/// part of the function library at all, so <c>function-available</c>
/// and <c>function-lookup</c> report it as unavailable.
/// Implementations must be thread-safe and have a public no-argument
/// constructor.
/// </summary>
public interface ITransformHandler
{
    /// <summary>Run the transformation the options describe.</summary>
    XdmMap Transform(DynamicContext ctx, XdmMap options);
}
