// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Context;

/// <summary>
/// The slot of one variable declaration in a VariableFrameLayout. A static context that
/// declares a variable with a slot (<c>StaticContext.DeclareFrameVariable</c>) lets
/// the compiled references read it from the VariableFrame of the dynamic context instead of
/// looking it up by name.
/// </summary>
public sealed record VariableSlot(VariableFrameLayout Layout, int Index, XdmQName Name)
{
    public override string ToString()
    {
        return "VariableSlot[$" + Name.EQName + "@" + Index + "]";
    }
}
