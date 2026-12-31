// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Xml;

namespace Xena.XPath.Xdm;

/// <summary>A reader that gives the names and values of another one with the substitutes of <see cref="FifthEditionNames"/> turned back.</summary>
internal sealed class RestoringXmlReader(XmlReader inner, FifthEditionNames names) : XmlReader, IXmlLineInfo
{
    public override int AttributeCount => inner.AttributeCount;

    public override string BaseURI => inner.BaseURI;

    public override bool CanResolveEntity => inner.CanResolveEntity;

    public override int Depth => inner.Depth;

    public override bool EOF => inner.EOF;

    public override bool IsEmptyElement => inner.IsEmptyElement;

    public override string LocalName => names.Restore(inner.LocalName);

    public override string Name => names.Restore(inner.Name);

    public override string NamespaceURI => names.Restore(inner.NamespaceURI);

    public override XmlNameTable NameTable => inner.NameTable;

    public override XmlNodeType NodeType => inner.NodeType;

    public override string Prefix => names.Restore(inner.Prefix);

    public override ReadState ReadState => inner.ReadState;

    public override string Value => names.Restore(inner.Value);

    public int LineNumber => inner is IXmlLineInfo info ? info.LineNumber : 0;

    public int LinePosition => inner is IXmlLineInfo info ? info.LinePosition : 0;

    public override string GetAttribute(int i) => names.Restore(inner.GetAttribute(i));

    public override string? GetAttribute(string name) => inner.GetAttribute(names.Substitute(name)) is { } value ? names.Restore(value) : null;

    public override string? GetAttribute(string name, string? namespaceURI) =>
        inner.GetAttribute(names.Substitute(name), namespaceURI == null ? null : names.Substitute(namespaceURI)) is { } value ? names.Restore(value) : null;

    public bool HasLineInfo() => inner is IXmlLineInfo info && info.HasLineInfo();

    public override string? LookupNamespace(string prefix) => inner.LookupNamespace(names.Substitute(prefix)) is { } uri ? names.Restore(uri) : null;

    public override bool MoveToAttribute(string name) => inner.MoveToAttribute(names.Substitute(name));

    public override bool MoveToAttribute(string name, string? ns) => inner.MoveToAttribute(names.Substitute(name), ns == null ? null : names.Substitute(ns));

    public override bool MoveToElement() => inner.MoveToElement();

    public override bool MoveToFirstAttribute() => inner.MoveToFirstAttribute();

    public override bool MoveToNextAttribute() => inner.MoveToNextAttribute();

    public override bool Read() => inner.Read();

    public override bool ReadAttributeValue() => inner.ReadAttributeValue();

    public override void ResolveEntity() => inner.ResolveEntity();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
