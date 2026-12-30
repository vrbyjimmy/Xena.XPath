// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>A node with a raw value and no children: attribute, text, comment, processing instruction, namespace (phoxtrot AbstractXdmValueNode).</summary>
public abstract class XdmValueNode : XdmNode
{
    private object rawValue;

    /// <summary>Initializes a new instance of the <see cref="XdmValueNode"/> class.</summary>
    /// <param name="value">The value.</param>
    private protected XdmValueNode(string value)
    {
        this.rawValue = value;
    }

    /// <inheritdoc/>
    public override string Value => (string)this.rawValue;

    /// <inheritdoc/>
    public sealed override string StringValue => this.Value;

    /// <summary>Gets or sets the raw value: a string, or the text still being appended to (text nodes).</summary>
    internal object RawValue
    {
        get => this.rawValue;
        set => this.rawValue = value;
    }

    /// <inheritdoc/>
    public override void SetValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        this.rawValue = value;
    }
}
