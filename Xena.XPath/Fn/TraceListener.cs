// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;

namespace Xena.XPath.Fn;

/// <summary>Called for every value traced with <c>fn:trace</c> (phoxtrot FnError.ITraceListener).</summary>
/// <param name="value">The traced value.</param>
/// <param name="label">The label, <c>null</c> if none.</param>
public delegate void TraceListener(XdmSequence value, string? label);
