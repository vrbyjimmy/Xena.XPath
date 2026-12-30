// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>A comment node (phoxtrot XdmCommentNode).</summary>
public class XdmCommentNode : XdmValueNode
{
    /// <summary>Initializes a new instance of the <see cref="XdmCommentNode"/> class.</summary>
    /// <param name="value">The text.</param>
    internal XdmCommentNode(string value)
        : base(value)
    {
    }

    /// <inheritdoc/>
    public override XdmNodeKind Kind => XdmNodeKind.Comment;

    /// <summary>A comment that keeps its location in its own fields.</summary>
    internal sealed class Located : XdmCommentNode
    {
        private int line;
        private int column;

        /// <summary>Initializes a new instance of the <see cref="Located"/> class.</summary>
        /// <param name="value">The text.</param>
        /// <param name="line">The line.</param>
        /// <param name="column">The column.</param>
        internal Located(string value, int line, int column)
            : base(value)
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
