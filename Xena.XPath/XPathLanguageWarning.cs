// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>
/// An XPath 3.0 or 3.1 construct, or a function that is not in the XPath 2.0 function library, found
/// while an expression is parsed with the XPath 2.0 language check of the static context (see
/// SetXPath20WarningListener).
/// </summary>
public sealed record XPathLanguageWarning(string ErrorCode, string Construct, string Expression, int Offset, int Line, int Column)
{
    public string Message => Construct + " is not XPath 2.0 (line " + Line + ", column " + Column + ")";
}
