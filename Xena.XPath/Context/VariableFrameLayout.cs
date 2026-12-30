// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Xdm;

namespace Xena.XPath.Context;

/// <summary>
/// The slots of the variables of one body of a host language (for XSLT: the local variables and
/// parameters of a template, function or other construct whose variables start from no local
/// variable). Every declaration gets its own slot, so a slot is never shared by two variables in
/// scope at the same time, and the value of a variable evaluated later (lazily) never overwrites
/// another one. Filled while the host compiles the body and only read afterwards; a compiled
/// artefact that holds it is handed over safely before it is shared.
/// </summary>
public sealed class VariableFrameLayout
{
    private int size;

    /// <summary>Create a new layout without slots.</summary>
    public VariableFrameLayout()
    { }

    /// <summary>Allocate the slot of one more variable declaration.</summary>
    public VariableSlot AllocateSlot(XdmQName name)
    {
        return new VariableSlot(this, this.size++, name);
    }

    /// <summary>Get the number of slots of this layout.</summary>
    public int Size => this.size;

    public override string ToString()
    {
        return "VariableFrameLayout[" + this.size + "]";
    }
}
