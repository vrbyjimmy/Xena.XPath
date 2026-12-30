// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Value;

namespace Xena.XPath.Fn;

/// <summary>
/// A function implemented by .NET code (phoxtrot XPathFunction, a functional interface of Java): it gets the evaluated arguments, already
/// converted to the declared parameter types, and returns the result. A host function is taken as not deterministic and not run
/// independent, the defaults of phoxtrot.
/// </summary>
/// <param name="ctx">The dynamic context of the call.</param>
/// <param name="args">The arguments.</param>
/// <returns>The result.</returns>
public delegate XdmSequence XPathFunction(DynamicContext ctx, List<XdmSequence> args);
