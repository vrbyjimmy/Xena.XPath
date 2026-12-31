// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Runtime.CompilerServices;
using Xena.XPath;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath.Context;

/// <summary>
/// The dynamic context of an evaluation: the focus (context item, position,
/// size), variable bindings and run-wide settings. Focus and variable changes
/// create a derived context that shares the run-wide settings
/// (<see cref="WithFocus"/>, <see cref="WithVariable"/>, <see cref="WithLazyVariable"/>),
/// so a context is never modified while another evaluation reads it. The
/// run-wide part (current date/time, resolver, interrupt, document cache) is
/// shared by reference.
/// </summary>
public sealed class DynamicContext
{
    /// <summary>Shared by all contexts derived from one root context.</summary>
    private sealed class RunState
    {
        internal DateTimeOffset currentDateTime = DateTimeOffset.Now;

        internal RunState()
        {
            this.implicitTimezoneMinutes = (int)this.currentDateTime.Offset.TotalMinutes;
        }

        internal int implicitTimezoneMinutes;
        internal IResourceResolver? resolver = null;
        internal System.Xml.XmlResolver? parseXmlEntityResolver = null;
        internal Func<bool>? interrupt = null;
        internal Dictionary<string, object> cache = new();
        internal int callDepth = 0;
        internal long steps = 0;
        internal long maxSteps = UnlimitedSteps;
        internal object? host = null;
        internal OrderedDictionary<string, string> environmentVariables = new();
        internal string defaultLanguage = StandardLanguage;
        internal Func<DynamicContext, XdmQName, XdmSequence>? globalVariableResolver = null;
        internal Dictionary<object, object>? memo = null;
        internal IXdmItem? loopFocus = null;
    }

    /// <summary>The token of a variable that is not bound locally (see <c>GetVariableToken</c>).</summary>
    private static readonly object NotLocalToken = new object();

    /// <summary>The default language unless set otherwise.</summary>
    public const string StandardLanguage = "en";

    /// <summary>Maximum depth of nested function calls before XPDY0130 is raised.</summary>
    public const int MaxCallDepth = 10_000;

    /// <summary>The value of <c>SetMaxSteps</c> for "no step limit", the default.</summary>
    public static readonly long UnlimitedSteps = long.MaxValue;

    private readonly StaticContext @static;
    private readonly RunState run;
    private readonly IXdmItem? item;
    private readonly IXdmItem? currentItem;
    private readonly int position;
    private readonly int size;
    private readonly object? hostState;
    // Persistent linked list of bindings, innermost first
    private readonly VarBinding? vars;
    // The variables of the host body bound by slot, or the frame of the variables the expression
    // itself binds, which links to the host frame (one field, to keep the context small); null for
    // none
    private readonly VariableFrame? frame;

    /// <summary>
    /// A variable bound to a value or, if <c>lazy</c> is not
    /// <c>null</c>, to a value computed on first use.
    /// </summary>
    private sealed record VarBinding(XdmQName Name, XdmSequence? Value, LazyValue? Lazy, VarBinding Next)
    { }

    /// <summary>
    /// The memoising thunk of a lazily bound variable: evaluated on first use,
    /// then the value is kept. A failure is kept as well and raised again on
    /// every later use, so that every reference sees the same outcome.
    /// </summary>
    private sealed class LazyValue
    {
        private Func<XdmSequence>? supplier;
        private XdmSequence? value;
        private Exception? failure;

        internal LazyValue(Func<XdmSequence>? supplier)
        {
            this.supplier = supplier;
        }


        internal XdmSequence Get()
        {
            if (this.value != null)
                return this.value;
            if (this.failure != null)
                throw this.failure;
            var supplier = this.supplier;
            if (supplier == null)
                throw new InvalidOperationException("A lazily bound variable depends on its own value");
            // Released before the evaluation: the supplier (and the context it holds)
            // is no longer needed afterwards, and a re-entry is detected
            this.supplier = null;
            try
            {
                var value = supplier();
                ArgumentNullException.ThrowIfNull(value);
                this.value = value;
                return value;
            }
            catch (Exception ex) when (Fail(ex))
            {
                // Not reached: the filter keeps the failure and lets it pass (see VariableFrame.AbstractLazyValue)
                throw;
            }
        }

        private bool Fail(Exception ex)
        {
            this.failure = ex;
            return false;
        }
    }

    private DynamicContext(StaticContext @static, RunState run, IXdmItem? item, IXdmItem? currentItem, int position, int size, object? hostState, VarBinding? vars, VariableFrame? frame)
    {
        this.@static = @static;
        this.run = run;
        this.item = item;
        this.currentItem = currentItem;
        this.position = position;
        this.size = size;
        this.hostState = hostState;
        this.vars = vars;
        this.frame = frame;
    }

    /// <summary>Create a root context without focus.</summary>
    public DynamicContext(StaticContext @static)
        : this(@static ?? throw new ArgumentNullException(nameof(@static)), new RunState(), null, null, 0, 0, null, null, null)
    {
    }

    /// <summary>Get the static context of this dynamic context.</summary>
    public StaticContext StaticContext => this.@static;

    /// <summary>Get the context item.</summary>
    public IXdmItem? ContextItem => this.item;

    /// <summary>Get the context position.</summary>
    public int Position => this.position;

    /// <summary>Get the context size.</summary>
    public int Size => this.size;

    /// <summary>Create a derived context with another focus.</summary>
    public DynamicContext WithFocus(IXdmItem? item, int position, int size)
    {
        return new DynamicContext(this.@static, this.run, item, this.currentItem, position, size, this.hostState, this.vars, this.frame);
    }

    /// <summary>
    /// Create a derived context whose context item and XSLT current item are both the given item, at
    /// position 1 of 1, as a pattern predicate is evaluated for a candidate. Equivalent to
    /// <c>withCurrentItem (aItem).withFocus (aItem, 1, 1)</c> with one context instead of two.
    /// </summary>
    public DynamicContext WithFocusAndCurrentItem(IXdmItem item)
    {
        return new DynamicContext(this.@static, this.run, item, item, 1, 1, this.hostState, this.vars, this.frame);
    }

    /// <summary>Create a derived context with one more variable binding.</summary>
    public DynamicContext WithVariable(XdmQName name, XdmSequence value)
    {
        return new DynamicContext(this.@static, this.run, this.item, this.currentItem, this.position, this.size, this.hostState, new VarBinding(name, value, null, this.vars!), this.frame);
    }

    /// <summary>
    /// Bind a variable whose value is computed when it is first used, and only
    /// then: a variable that is never used is never evaluated, so a dynamic error
    /// in its value is not raised (XPath 3.1 section 2.3.4 leaves the order of
    /// evaluation open). The value is computed once; later uses, also from
    /// derived contexts, get the same value (or the same error).
    /// </summary>
    public DynamicContext WithLazyVariable(XdmQName name, Func<XdmSequence> supplier)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(supplier);
        return new DynamicContext(this.@static, this.run, this.item, this.currentItem, this.position, this.size, this.hostState, new VarBinding(name, null, new LazyValue(supplier), this.vars!), this.frame);
    }

    /// <summary>Create a context without focus, current item and variables.</summary>
    public DynamicContext WithoutFocusAndVariables()
    {
        return new DynamicContext(this.@static, this.run, null, null, 0, 0, this.hostState, null, null);
    }

    /// <summary>Get the frame of the variables the host binds by slot.</summary>
    public VariableFrame? Frame
    {
        get
        {
            var frame = this.frame;
            return frame != null && frame.IsLocal ? frame.HostFrame : frame;
        }
    }

    /// <summary>Create a derived context with another frame of host variables.</summary>
    public DynamicContext WithFrame(VariableFrame? frame)
    {
        if (frame != null && frame.IsLocal)
        {
            throw new ArgumentException("A frame of an expression's own variables" + " must not be set");
        }
        return new DynamicContext(this.@static, this.run, this.item, this.currentItem, this.position, this.size, this.hostState, this.vars, frame);
    }

    /// <summary>Get the frame of the variables the expression binds itself.</summary>
    public VariableFrame? LocalFrame
    {
        get
        {
            var frame = this.frame;
            return frame != null && frame.IsLocal ? frame : null;
        }
    }

    /// <summary>
    /// Create a derived context with a new frame for the variables the expression
    /// binds itself.
    /// </summary>
    public DynamicContext WithNewLocalFrame(VariableFrameLayout layout)
    {
        return new DynamicContext(this.@static, this.run, this.item, this.currentItem, this.position, this.size, this.hostState, this.vars, VariableFrame.CreateLocal(layout, Frame));
    }

    /// <summary>
    /// Derive a context that evaluates an expression compiled with another static
    /// context (XSLT: every stylesheet element has its own namespaces) while
    /// keeping focus, current item, variables and the run-wide state.
    /// </summary>
    public DynamicContext WithStaticContext(StaticContext @static)
    {
        ArgumentNullException.ThrowIfNull(@static);
        // Optimisation: no new context for a static context with the same run-time fields (XSLT: the
        // expressions of a stylesheet differ mostly in their declared variables only)
        if (this.@static.IsRunTimeEquivalent(@static))
            return this;
        return new DynamicContext(@static, this.run, this.item, this.currentItem, this.position, this.size, this.hostState, this.vars, this.frame);
    }

    /// <summary>Get the XSLT current item.</summary>
    public IXdmItem? CurrentItem => this.currentItem;

    /// <summary>Create a derived context with another XSLT current item.</summary>
    public DynamicContext WithCurrentItem(IXdmItem? currentItem)
    {
        return new DynamicContext(this.@static, this.run, this.item, currentItem, this.position, this.size, this.hostState, this.vars, this.frame);
    }

    /// <summary>Get the per-context state of the host.</summary>
    public object? HostState => this.hostState;

    /// <summary>Create a derived context with another host state.</summary>
    public DynamicContext WithHostState(object? hostState)
    {
        return new DynamicContext(this.@static, this.run, this.item, this.currentItem, this.position, this.size, hostState, this.vars, this.frame);
    }

    /// <summary>
    /// Derive the context of the body of a call made by the host (XSLT: a template or a stylesheet
    /// function) in one step. It equals
    /// <c>withoutFocusAndVariables ().withFocus (aItem, nPosition, nSize).withCurrentItem (aItem).withHostState (aHostState).withFrame (aFrame)</c>
    /// without the four intermediate contexts.
    /// </summary>
    public DynamicContext ForHostCall(IXdmItem? item, int position, int size, object? hostState, VariableFrame? frame)
    {
        if (frame != null && frame.IsLocal)
        {
            throw new ArgumentException("A frame of an expression's own variables" + " must not be set");
        }
        return new DynamicContext(this.@static, this.run, item, item, position, size, hostState, null, frame);
    }

    /// <summary>Get the run-wide host object.</summary>
    public object? Host => this.run.host;

    /// <summary>
    /// Set the run-wide host object; it is visible in every context of the
    /// run, including those derived before this call.
    /// </summary>
    public void SetHost(object? host)
    {
        this.run.host = host!;
    }

    /// <summary>
    /// Get the value of a variable: the bindings of this context are searched
    /// first, then the run-wide resolver of global variables is asked.
    /// </summary>
    public XdmSequence? GetVariable(XdmQName name)
    {
        for (var cur = this.vars; cur != null; cur = cur.Next)
            if (cur.Name.Equals(name))
                return cur.Lazy != null ? cur.Lazy.Get() : cur.Value;
        var resolver = this.run.globalVariableResolver;
        return resolver == null ? null : resolver(this, name);
    }

    /// <summary>
    /// Set the run-wide resolver for variables that are not bound in a context
    /// (XSLT global variables and parameters, evaluated on first use). It is
    /// asked after the local bindings, so a local binding shadows it.
    /// </summary>
    public void SetGlobalVariableResolver(Func<XdmQName, XdmSequence>? resolver)
    {
        this.run.globalVariableResolver = resolver == null ? null : (ctx, name) => resolver(name)!;
    }

    /// <summary>
    /// Like <c>SetGlobalVariableResolver</c>, but the resolver also
    /// receives the context in which the variable is referenced (e.g. to find
    /// the XSLT package of the referencing expression from its static context).
    /// </summary>
    public void SetContextGlobalVariableResolver(Func<DynamicContext, XdmQName, XdmSequence>? resolver)
    {
        this.run.globalVariableResolver = resolver!;
    }

    /// <summary>Get the current date and time of the run.</summary>
    public DateTimeOffset CurrentDateTime => this.run.currentDateTime;

    /// <summary>
    /// Fix the value <c>fn:current-dateTime</c> returns. The implicit
    /// timezone is set to the offset of that value as well.
    /// </summary>
    public void SetCurrentDateTime(DateTimeOffset value)
    {
        this.run.currentDateTime = value;
        this.run.implicitTimezoneMinutes = (int)value.Offset.TotalMinutes;
    }

    /// <summary>Get the implicit timezone of the run.</summary>
    public int ImplicitTimezoneMinutes => this.run.implicitTimezoneMinutes;

    /// <summary>Set the implicit timezone of the run.</summary>
    public void SetImplicitTimezoneMinutes(int minutes)
    {
        this.run.implicitTimezoneMinutes = minutes;
    }

    /// <summary>Get the resource resolver of the run.</summary>
    public IResourceResolver ResourceResolver
    {
        get
        {
            var ret = this.run.resolver;
            return ret ?? NullResourceResolver.Instance;
        }
    }

    /// <summary>Set the resource resolver of the run.</summary>
    public void SetResourceResolver(IResourceResolver? resolver)
    {
        this.run.resolver = resolver!;
    }

    /// <summary>
    /// Gets the entity resolver of <c>fn:parse-xml</c>, <c>null</c> if it reads no external DTD subset and no external entities
    /// (the default).
    /// </summary>
    public System.Xml.XmlResolver? ParseXmlEntityResolver => this.run.parseXmlEntityResolver;

    /// <summary>
    /// Sets the run-wide entity resolver of <c>fn:parse-xml</c>. Whether a parsed string's external DTD subset and external
    /// entities are read is implementation-defined (F&amp;O 3.1 section 14.7.1). Without a resolver (the default) none is read.
    /// With one, they are read only through it, their system IDs resolved against the static base URI; what it does not open
    /// fails the call with FODC0006. <c>fn:parse-xml-fragment</c> allows no entity references besides the predefined ones and
    /// never uses it.
    /// </summary>
    /// <param name="entityResolver">The resolver; <c>null</c> to read no external DTD subset and no external entities.</param>
    public void SetParseXmlEntityResolver(System.Xml.XmlResolver? entityResolver)
    {
        this.run.parseXmlEntityResolver = entityResolver;
    }

    /// <summary>Set the interrupt hook of the run.</summary>
    public void SetInterrupt(Func<bool>? interrupt)
    {
        this.run.interrupt = interrupt!;
    }

    /// <summary>Get the step limit of the run.</summary>
    public long MaxSteps => this.run.maxSteps;

    /// <summary>
    /// Limit the steps of the run, shared by every context derived from this one.
    /// A step is one call of <c>CheckInterrupt</c> (an iteration of a loop of
    /// the evaluator or of a higher-order function) or of <c>EnterCall</c> (a
    /// function call), so the limit bounds the work of an expression that loops or
    /// recurses without end. The step that exceeds the limit fails with XPDY0130.
    /// An XSLT transformation has its own step limit
    /// (<c>XsltTransformRequest.setMaxSteps</c>) and leaves this one
    /// unlimited.
    /// </summary>
    public void SetMaxSteps(long maxSteps)
    {
        this.run.maxSteps = maxSteps;
    }

    /// <summary>Get the number of steps counted in the run so far.</summary>
    public long StepCount => this.run.steps;

    /// <summary>Count one step of the run.</summary>
    private void CountStep()
    {
        var run = this.run;
        if (++run.steps > run.maxSteps)
            throw new XPathException("XPDY0130", "The step limit of " + run.maxSteps + " was exceeded");
    }

    /// <summary>
    /// Called by the evaluator in loops and calls. Counts one step (see
    /// <c>SetMaxSteps</c>).
    /// </summary>
    public void CheckInterrupt()
    {
        CountStep();
        if (this.run.interrupt != null && this.run.interrupt())
            throw new XPathException("FOER0000", "Evaluation was cancelled");
    }

    /// <summary>Enter a function call. Counts one step (see <c>SetMaxSteps</c>).</summary>
    public void EnterCall()
    {
        CountStep();
        // The .NET stack can not be caught when it overflows, so the call is refused before that
        // (the JVM's StackOverflowError of phoxtrot)
        if (this.run.callDepth >= MaxCallDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new XPathException("XPDY0130", "Function call nesting is too deep");
        this.run.callDepth++;
    }

    /// <summary>Leave a function call entered with <c>EnterCall</c>.</summary>
    public void LeaveCall()
    {
        this.run.callDepth--;
    }

    /// <summary>Get the environment variables exposed to the expression.</summary>
    public OrderedDictionary<string, string> EnvironmentVariables => new(this.run.environmentVariables);

    /// <summary>Set the environment variables exposed to the expression.</summary>
    public void SetEnvironmentVariables(Dictionary<string, string>? variables)
    {
        this.run.environmentVariables = variables == null ? new()
                                                                                                                : new(variables);
    }

    /// <summary>Get the default language of the run.</summary>
    public string DefaultLanguage => this.run.defaultLanguage;

    /// <summary>Set the default language of the run.</summary>
    public void SetDefaultLanguage(string language)
    {
        ArgumentException.ThrowIfNullOrEmpty(language);
        this.run.defaultLanguage = language;
    }

    /// <summary>Get the per-run cache of the functions.</summary>
    public Dictionary<string, object> RunCache => this.run.cache;

    /// <summary>
    /// An identity token for the binding of a variable in this context, for
    /// memoising evaluations that depend on the variable (see
    /// <c>RunMemo</c>): two contexts of one run give the same token for a
    /// name exactly if they see the same local binding, which always has the same
    /// value. All variables that are not bound locally (global variables of the
    /// run, or unknown ones) share one token.
    /// </summary>
    public object GetVariableToken(XdmQName name)
    {
        for (var cur = this.vars; cur != null; cur = cur.Next)
            if (cur.Name.Equals(name))
                return cur;
        return NotLocalToken;
    }

    /// <summary>Get the per-run memo of the evaluator.</summary>
    public Dictionary<object, object> RunMemo
    {
        get
        {
            var ret = this.run.memo;
            if (ret == null)
            {
                ret = new(ReferenceEqualityComparer.Instance);
                this.run.memo = ret;
            }
            return ret;
        }
    }

    /// <summary>Get the context item of the innermost loop expression.</summary>
    public IXdmItem? LoopFocus => this.run.loopFocus;

    /// <summary>
    /// Set the context item of the innermost loop being evaluated, for the
    /// evaluator. The caller restores the previous value when the loop ends.
    /// </summary>
    public IXdmItem? SetLoopFocus(IXdmItem? item)
    {
        var ret = this.run.loopFocus;
        this.run.loopFocus = item!;
        return ret;
    }

    /// <summary>The resolver of a run that has none: it resolves nothing.</summary>
    private sealed class NullResourceResolver : IResourceResolver
    {
        public static readonly NullResourceResolver Instance = new();

        public IXdmNode? ResolveDocument(ResourceUri uri) => null;

        public string? ResolveText(ResourceUri uri, string? encoding) => null;
    }
}
