// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>A processing instruction node (phoxtrot XdmProcessingInstructionNode): its name is its target.</summary>
public class XdmProcessingInstructionNode : XdmValueNode
{
    private readonly XdmQName name;

    /// <summary>Initializes a new instance of the <see cref="XdmProcessingInstructionNode"/> class.</summary>
    /// <param name="name">The target.</param>
    /// <param name="data">The data.</param>
    internal XdmProcessingInstructionNode(XdmQName name, string data)
        : base(data)
    {
        this.name = name;
    }

    /// <inheritdoc/>
    public override XdmNodeKind Kind => XdmNodeKind.ProcessingInstruction;

    /// <inheritdoc/>
    public override XdmQName Name => this.name;

    /// <summary>A processing instruction that keeps its location in its own fields.</summary>
    internal sealed class Located : XdmProcessingInstructionNode
    {
        private int line;
        private int column;

        /// <summary>Initializes a new instance of the <see cref="Located"/> class.</summary>
        /// <param name="name">The target.</param>
        /// <param name="data">The data.</param>
        /// <param name="line">The line.</param>
        /// <param name="column">The column.</param>
        internal Located(XdmQName name, string data, int line, int column)
            : base(name, data)
        {
            this.line = line;
            this.column = column;
        }

        /// <inheritdoc/>
        public override int Line => this.line;

        /// <inheritdoc/>
        public override int Column => this.column;

        /// <inheritdoc/>
        public override void SetLocation(int line, int column)
        {
            this.line = line;
            this.column = column;
        }
    }
}
