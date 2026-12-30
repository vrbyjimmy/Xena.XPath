// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Ast;

/// <summary>What kind of comparison an operator is (the methods of phoxtrot EComparisonOp).</summary>
public static class ComparisonOps
{
    extension(ComparisonOp op)
    {
        /// <summary>Gets whether a general comparison.</summary>
        public bool IsGeneral => op <= ComparisonOp.GeneralGe;

        /// <summary>Gets whether a value comparison.</summary>
        public bool IsValue => op is >= ComparisonOp.ValueEq and <= ComparisonOp.ValueGe;

        /// <summary>Gets whether a node comparison.</summary>
        public bool IsNode => op >= ComparisonOp.NodeIs;
    }
}
