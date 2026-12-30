// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>The binary operators of logic and arithmetic (phoxtrot EBinaryOp).</summary>
public enum BinaryOp
{
    /// <summary>and.</summary>
    And,

    /// <summary>or.</summary>
    Or,

    /// <summary>+.</summary>
    Add,

    /// <summary>-.</summary>
    Subtract,

    /// <summary>*.</summary>
    Multiply,

    /// <summary>div.</summary>
    Divide,

    /// <summary>idiv.</summary>
    IntegerDivide,

    /// <summary>mod.</summary>
    Modulo,
}
