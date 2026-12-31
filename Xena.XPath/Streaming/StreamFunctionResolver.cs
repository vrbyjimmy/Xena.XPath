// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Streaming;

/// <summary>
/// Resolves a call to a stylesheet function for the streamability analysis
/// (XSLT 3.0 section 19.8.5). The XSLT layer implements it over the compiled
/// stylesheet. A name it does not know yields <code>null</code>, and the call
/// then fails closed exactly as an extension function does.
/// </summary>
public delegate StreamFunctionSignature? StreamFunctionResolver(XdmQName name, int arity);
