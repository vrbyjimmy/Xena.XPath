// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>
/// Receives the XPath 3.0 and 3.1 constructs that the XPath 2.0 language check of a static context
/// finds (see <see cref="Context.StaticContext.SetXPath20WarningListener"/>; phoxtrot
/// IXPathLanguageWarningListener). It is called on the thread that parses, after the expression was
/// parsed without error, once per construct in the order of the text. An exception thrown by the
/// listener ends the compilation.
/// </summary>
/// <param name="warning">One construct.</param>
public delegate void XPathLanguageWarningListener(XPathLanguageWarning warning);
