// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Context;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Tests.Spec;

/// <summary>The environment of the cases of a specification test (phoxtrot SpecTestHelper.Env).</summary>
public sealed class SpecEnv
{
    /// <summary>Gets the XML of the context document.</summary>
    internal string Source { get; private set; } = "<r/>";

    /// <summary>Gets the context item, instead of the document.</summary>
    internal IXdmItem? ContextItem { get; private set; }

    /// <summary>Gets a value indicating whether the cases have no context item.</summary>
    internal bool HasNoContext { get; private set; }

    /// <summary>Gets the namespaces declared in the static context.</summary>
    internal List<KeyValuePair<string, string>> Namespaces { get; } = [];

    /// <summary>Gets the variables declared and bound.</summary>
    internal List<KeyValuePair<XdmQName, XdmSequence>> Variables { get; } = [];

    /// <summary>Gets the setup of the static context.</summary>
    internal Action<StaticContext>? StaticSetupAction { get; private set; }

    /// <summary>Gets the setup of the dynamic context.</summary>
    internal Func<DynamicContext, DynamicContext>? DynamicSetupFunc { get; private set; }

    /// <summary>Sets the XML of the context document.</summary>
    /// <param name="source">The XML.</param>
    /// <returns>This.</returns>
    public SpecEnv Src(string source)
    {
        this.Source = source;
        return this;
    }

    /// <summary>Sets the context item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>This.</returns>
    public SpecEnv WithContextItem(IXdmItem item)
    {
        this.ContextItem = item;
        return this;
    }

    /// <summary>Evaluates without a context item.</summary>
    /// <returns>This.</returns>
    public SpecEnv NoContext()
    {
        this.HasNoContext = true;
        return this;
    }

    /// <summary>Declares a namespace.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace URI.</param>
    /// <returns>This.</returns>
    public SpecEnv Ns(string prefix, string uri)
    {
        this.Namespaces.RemoveAll(x => x.Key == prefix);
        this.Namespaces.Add(new(prefix, uri));
        return this;
    }

    /// <summary>Declares and binds a variable.</summary>
    /// <param name="localName">The local name of the variable.</param>
    /// <param name="value">Its value.</param>
    /// <returns>This.</returns>
    public SpecEnv Var(string localName, XdmSequence value)
    {
        var name = new XdmQName(localName);
        this.Variables.RemoveAll(x => x.Key.Equals(name));
        this.Variables.Add(new(name, value));
        return this;
    }

    /// <summary>Sets the setup of the static context.</summary>
    /// <param name="setup">The setup.</param>
    /// <returns>This.</returns>
    public SpecEnv StaticSetup(Action<StaticContext> setup)
    {
        this.StaticSetupAction = setup;
        return this;
    }

    /// <summary>Sets the setup of the dynamic context.</summary>
    /// <param name="setup">The setup.</param>
    /// <returns>This.</returns>
    public SpecEnv DynamicSetup(Func<DynamicContext, DynamicContext> setup)
    {
        this.DynamicSetupFunc = setup;
        return this;
    }
}
