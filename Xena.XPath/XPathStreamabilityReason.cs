// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath;

/// <summary>
/// Why an expression or pattern is not motionless: the innermost construct that has the verdict of the whole on its
/// own (see XPathStreamabilityAnalyzer). It is a hint for the author, without position in the expression text.
/// </summary>
public sealed record XPathStreamabilityReason(StreamabilityConstruct Construct, string Name)
{
    public override string ToString()
    {
        return Construct + " " + Name;
    }
}
