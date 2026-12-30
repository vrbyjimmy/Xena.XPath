// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Xdm;

/// <summary>A text node (phoxtrot XdmTextNode): text appended while the tree is built is joined when first read.</summary>
public sealed class XdmTextNode : XdmValueNode
{
    private static readonly Lock PendingTextLock = new();

    /// <summary>Initializes a new instance of the <see cref="XdmTextNode"/> class.</summary>
    /// <param name="value">The text.</param>
    internal XdmTextNode(string value)
        : base(value)
    {
    }

    /// <inheritdoc/>
    public override XdmNodeKind Kind => XdmNodeKind.Text;

    /// <inheritdoc/>
    public override string Value
    {
        get
        {
            if (this.RawValue is string value)
            {
                return value;
            }

            lock (PendingTextLock)
            {
                if (this.RawValue is string current)
                {
                    return current;
                }

                var joined = this.RawValue.ToString()!;

                this.RawValue = joined;
                return joined;
            }
        }
    }

    /// <inheritdoc/>
    public override int Line => this.Parent?.Line ?? this.OwnLine();

    /// <inheritdoc/>
    public override int Column => this.Parent?.Column ?? this.OwnColumn();

    /// <summary>Appends text to the node while the tree is built.</summary>
    /// <param name="text">The text.</param>
    public void AppendValue(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length == 0)
        {
            return;
        }

        if (this.RawValue is StringBuilder pending)
        {
            pending.Append(text);
        }
        else
        {
            this.RawValue = new StringBuilder((string)this.RawValue).Append(text);
        }
    }

    /// <inheritdoc/>
    public override void SetValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        lock (PendingTextLock)
        {
            base.SetValue(value);
        }
    }
}
