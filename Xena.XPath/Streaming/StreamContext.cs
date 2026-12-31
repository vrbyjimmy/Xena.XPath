// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Runtime.CompilerServices;
using Xena.XPath.Xdm;

namespace Xena.XPath.Streaming;

/// <summary>
/// What the containing construct knows about the focus at the point an
/// expression is evaluated, plus the hooks the XSLT layer supplies to the
/// expression-level streamability analysis (XPathStreamability).
/// <para/>
/// This is a mutable value object: the XSLT layer derives the context of an
/// inner construct with .getClone() and the setters. A clone shares the
/// "definite" flag (SetDefiniteFlag) with the original,
/// so every rule that fires anywhere in one walk reports to the same flag.
/// <para/>
/// Several properties are <code>null</code> when the caller did not supply
/// them; the analysis then takes the fail-closed answer the specification gives
/// for an unknown situation (see the individual setters). Not thread-safe.
/// </summary>
public sealed class StreamContext
{
    private Posture contextPosture;
    private bool contextDocument;
    private bool documentElementAncestor;
    private bool contextChildless;
    private Posture? currentPosture;
    private bool currentChildless;
    // Both sets are copy-on-write: never modified once assigned, so clones may share them
    private HashSet<XdmQName> streamingParams;
    private HashSet<XdmQName> mapArrayVariables;
    private bool streamingParamRepeatable;
    private Posture? streamingParamPosture;
    private Sweep streamingParamSweep;
    private bool inHigherOrder;
    private bool focusReset;
    private AccumulatorRulePhase accumulatorPhase;
    private bool accumulatorAfterConsumed;
    private Posture? groupPosture;
    private StreamFunctionResolver? functionResolver;
    private StrongBox<bool>? definite;

    /// <summary>Create a stream context with the passed context posture.</summary>
    public StreamContext(Posture contextPosture)
    {
        this.contextPosture = contextPosture;
        this.streamingParams = new();
        this.mapArrayVariables = new();
        this.streamingParamSweep = Sweep.Motionless;
        this.accumulatorPhase = AccumulatorRulePhase.None;
    }

    /// <summary>
    /// Copy constructor for .getClone(). The streaming parameter and
    /// map/array variable sets are shared, which is safe because every change
    /// replaces the set instead of modifying it; the function resolver and the
    /// "definite" flag are shared on purpose, so that a verdict reached on the
    /// copy reaches the caller of the original.
    /// </summary>
    private StreamContext(StreamContext other)
    {
        this.contextPosture = other.contextPosture;
        this.contextDocument = other.contextDocument;
        this.documentElementAncestor = other.documentElementAncestor;
        this.contextChildless = other.contextChildless;
        this.currentPosture = other.currentPosture;
        this.currentChildless = other.currentChildless;
        this.streamingParams = other.streamingParams;
        this.mapArrayVariables = other.mapArrayVariables;
        this.streamingParamRepeatable = other.streamingParamRepeatable;
        this.streamingParamPosture = other.streamingParamPosture;
        this.streamingParamSweep = other.streamingParamSweep;
        this.inHigherOrder = other.inHigherOrder;
        this.focusReset = other.focusReset;
        this.accumulatorPhase = other.accumulatorPhase;
        this.accumulatorAfterConsumed = other.accumulatorAfterConsumed;
        this.groupPosture = other.groupPosture;
        this.functionResolver = other.functionResolver;
        this.definite = other.definite;
    }

    /// <summary>Get the posture of the context item.</summary>
    public Posture ContextPosture => this.contextPosture;

    /// <summary>Set the posture of the context item.</summary>
    public StreamContext SetContextPosture(Posture contextPosture)
    {
        this.contextPosture = contextPosture;
        return this;
    }

    /// <summary>Check whether the context item is statically known to be a document node.</summary>
    public bool IsContextDocument => this.contextDocument;

    /// <summary>
    /// The analysis has no type inferencer, and section 19.8.9.18 makes a leading
    /// <code>/</code> collapse to the context item only when that is statically a
    /// document node; without this flag every absolute path fails closed.
    /// </summary>
    public StreamContext SetContextDocument(bool contextDocument)
    {
        this.contextDocument = contextDocument;
        return this;
    }

    /// <summary>
    /// Check whether a leading <code>/</code> is taken as the document element on
    /// the ancestor-or-self axis.
    /// </summary>
    public bool IsDocumentElementAncestor => this.documentElementAncestor;

    /// <summary>
    /// No rule of the specification, for hosts outside XSLT that know a streamed
    /// context node is never a document node: the document element is then an
    /// ancestor-or-self of every streamed node, so <code>/x</code> is analysed
    /// as <code>ancestor-or-self::x</code> (climbing) instead of a child step
    /// from a climbing root (roaming). Its name and attributes are motionless,
    /// anything below it stays free-ranging. Off by default; the XSLT layer never
    /// sets it.
    /// </summary>
    public StreamContext SetDocumentElementAncestor(bool documentElementAncestor)
    {
        this.documentElementAncestor = documentElementAncestor;
        return this;
    }

    /// <summary>Check whether the context item cannot have children.</summary>
    public bool IsContextChildless => this.contextChildless;

    /// <summary>
    /// Stands in for the static context item type section 19.8.1 needs to
    /// downgrade absorption to inspection: an attribute, text, comment or
    /// processing instruction node has no children. This is what makes the
    /// motionless pattern <code>text()[starts-with(., '$')]</code> of the
    /// specification come out motionless.
    /// </summary>
    public StreamContext SetContextChildless(bool contextChildless)
    {
        this.contextChildless = contextChildless;
        return this;
    }

    /// <summary>Get the posture of the item <code>fn:current()</code> returns.</summary>
    public Posture? CurrentPosture => this.currentPosture;

    /// <summary>
    /// <code>fn:current()</code> denotes the context item of the instruction whose
    /// attribute holds the expression, which is not the context item the
    /// expression itself walks once a predicate or a path step has moved the
    /// focus. Its posture is not always striding: inside
    /// <code>xsl:for-each select="1 to 5"</code> it is a grounded integer, so
    /// <code>(20 to 21)[. gt current()]</code> is motionless.
    /// </summary>
    public StreamContext SetCurrentPosture(Posture? currentPosture)
    {
        this.currentPosture = currentPosture;
        return this;
    }

    /// <summary>
    /// Check whether the node <code>fn:current()</code> returns cannot have
    /// children.
    /// </summary>
    public bool IsCurrentChildless => this.currentChildless;

    /// <summary>
    /// The counterpart of .setContextChildless(boolean) for the node
    /// <code>fn:current()</code> returns - in a pattern the node the whole
    /// pattern matches, which is not the context item once a predicate sits on a
    /// non-final step. It makes <code>text()[$x = current()]</code> motionless.
    /// </summary>
    public StreamContext SetCurrentChildless(bool currentChildless)
    {
        this.currentChildless = currentChildless;
        return this;
    }

    /// <summary>Check whether a variable is bound to a streaming parameter.</summary>
    public bool IsStreamingParam(XdmQName? name)
    {
        return name != null && this.streamingParams.Contains(name);
    }

    /// <summary>Check whether a streaming parameter is registered.</summary>
    public bool HasStreamingParams => (this.streamingParams.Count != 0);

    /// <summary>Get the variables bound to a streaming parameter.</summary>
    public HashSet<XdmQName> AllStreamingParams => new HashSet<XdmQName>(this.streamingParams);

    /// <summary>
    /// Register the variables bound to the streaming parameter of a
    /// declared-streamable stylesheet function (section 19.8.8.12). A reference to
    /// one is not grounded; its posture and sweep are
    /// .setStreamingParamPosture(EPosture) and
    /// .setStreamingParamSweep(ESweep).
    /// </summary>
    public StreamContext SetStreamingParams(ICollection<XdmQName> names)
    {
        this.streamingParams = new(names);
        return this;
    }

    /// <summary>Register a variable bound to a streaming parameter.</summary>
    public StreamContext AddStreamingParam(XdmQName name)
    {
        HashSet<XdmQName> @new = new HashSet<XdmQName>(this.streamingParams);
        @new.Add(name);
        this.streamingParams = @new;
        return this;
    }

    /// <summary>Check whether a variable is statically known to hold a map or an array.</summary>
    public bool IsMapArrayVariable(XdmQName? name)
    {
        return name != null && this.mapArrayVariables.Contains(name);
    }

    /// <summary>Get the variables statically known to hold a map or an array.</summary>
    public HashSet<XdmQName> AllMapArrayVariables => new HashSet<XdmQName>(this.mapArrayVariables);

    /// <summary>
    /// Register the variables whose declared type makes them statically known to
    /// hold a map or an array. Section 19.8.8.11 turns on exactly that knowledge:
    /// the arguments of a dynamic call on such a variable are absorbed rather than
    /// navigated. The set only ever makes the analysis more precise, never more
    /// permissive than the Recommendation.
    /// </summary>
    public StreamContext SetMapArrayVariables(ICollection<XdmQName> names)
    {
        this.mapArrayVariables = new(names);
        return this;
    }

    /// <summary>Register a variable statically known to hold a map or an array.</summary>
    public StreamContext AddMapArrayVariable(XdmQName name)
    {
        HashSet<XdmQName> @new = new HashSet<XdmQName>(this.mapArrayVariables);
        @new.Add(name);
        this.mapArrayVariables = @new;
        return this;
    }

    /// <summary>
    /// Check whether a reference to the streaming parameter is permitted inside a
    /// higher-order operand.
    /// </summary>
    public bool IsStreamingParamRepeatable => this.streamingParamRepeatable;

    /// <summary>
    /// The category of the function still permits a reference to the streaming
    /// parameter inside a higher-order operand (one evaluated repeatedly). This is
    /// the "singular" test of the 2015 draft of section 19.8.8.11, which the
    /// Recommendation dropped once the per-category reference rules covered the
    /// same ground; it is kept because it only ever rejects more.
    /// </summary>
    public StreamContext SetStreamingParamRepeatable(bool streamingParamRepeatable)
    {
        this.streamingParamRepeatable = streamingParamRepeatable;
        return this;
    }

    /// <summary>Get the posture of a reference to the streaming parameter.</summary>
    public Posture? StreamingParamPosture => this.streamingParamPosture;

    /// <summary>
    /// The posture the "Rules for references to the streaming parameter" of
    /// section 19.8.5 give such a reference: striding for every category but
    /// ascent, which gives climbing. No category gives grounded, so
    /// <code>null</code> (the default) and grounded both mean "registered without
    /// saying what its references are", and a reference then fails closed.
    /// </summary>
    public StreamContext SetStreamingParamPosture(Posture? streamingParamPosture)
    {
        this.streamingParamPosture = streamingParamPosture;
        return this;
    }

    /// <summary>Get the sweep of a reference to the streaming parameter.</summary>
    public Sweep StreamingParamSweep => this.streamingParamSweep;

    /// <summary>
    /// The sweep the same rules give the reference: motionless (the default)
    /// everywhere except in an absorbing function whose streaming parameter
    /// permits more than one node, where reaching the second and later nodes means
    /// advancing the stream.
    /// </summary>
    public StreamContext SetStreamingParamSweep(Sweep streamingParamSweep)
    {
        this.streamingParamSweep = streamingParamSweep;
        return this;
    }

    /// <summary>Check whether the walk is inside a higher-order operand.</summary>
    public bool IsInHigherOrder => this.inHigherOrder;

    /// <summary>
    /// The context marked as being inside a higher-order operand - one the
    /// containing construct may evaluate more than once. The "singular" test of
    /// section 19.8.8.11 turns on it, so the XSLT layer must apply it wherever it
    /// classifies a body the same way.
    /// </summary>
    public StreamContext AsInHigherOrder
    {
        get
        {
            if (this.inHigherOrder)
                return this;
            StreamContext ret = Clone;
            ret.inHigherOrder = true;
            return ret;
        }
    }

    /// <summary>Internal: copy the higher-order state of another context.</summary>
    internal void SetInHigherOrder(bool inHigherOrder)
    {
        this.inHigherOrder = inHigherOrder;
    }

    /// <summary>
    /// Check whether the focus was re-established by an inner focus-setting
    /// container.
    /// </summary>
    public bool IsFocusReset => this.focusReset;

    /// <summary>
    /// The focus was re-established by an inner focus-setting container (a
    /// predicate, a simple-map step, a postfix path step) rather than by the
    /// containing instruction. Section 19.8.9.1 makes
    /// <code>accumulator-after</code> free-ranging exactly then.
    /// </summary>
    public StreamContext SetFocusReset(bool focusReset)
    {
        this.focusReset = focusReset;
        return this;
    }

    /// <summary>Get the accumulator rule phase of the construct.</summary>
    public AccumulatorRulePhase AccumulatorPhase => this.accumulatorPhase;

    /// <summary>
    /// Section 19.8.9.1 makes <code>accumulator-after</code> free-ranging in a
    /// <code>phase="start"</code> rule and motionless in a <code>phase="end"</code>
    /// one.
    /// </summary>
    public StreamContext SetAccumulatorPhase(AccumulatorRulePhase accumulatorPhase)
    {
        this.accumulatorPhase = accumulatorPhase;
        return this;
    }

    /// <summary>
    /// Check whether a preceding instruction of the same sequence constructor
    /// already consumed the stream.
    /// </summary>
    public bool IsAccumulatorAfterConsumed => this.accumulatorAfterConsumed;

    /// <summary>
    /// A preceding instruction of the same sequence constructor already consumed
    /// the stream, which the last clauses of section 19.8.9.1 make
    /// <code>accumulator-after</code> motionless.
    /// </summary>
    public StreamContext SetAccumulatorAfterConsumed(bool accumulatorAfterConsumed)
    {
        this.accumulatorAfterConsumed = accumulatorAfterConsumed;
        return this;
    }

    /// <summary>
    /// Get the posture of the select expression of the containing
    /// <code>xsl:for-each-group</code>.
    /// </summary>
    public Posture? GroupPosture => this.groupPosture;

    /// <summary>
    /// The posture of the select expression of the containing
    /// <code>xsl:for-each-group</code>, which section 19.8.9.4 hands to a
    /// <code>current-group()</code> call. <code>null</code> (the default) means
    /// there is no containing <code>xsl:for-each-group</code>, and
    /// <code>current-group()</code> is then roaming and free-ranging.
    /// </summary>
    public StreamContext SetGroupPosture(Posture? groupPosture)
    {
        this.groupPosture = groupPosture;
        return this;
    }

    /// <summary>Get the stylesheet function resolver.</summary>
    public StreamFunctionResolver? FunctionResolver => this.functionResolver;

    /// <summary>
    /// Resolves calls to stylesheet functions (section 19.8.5). Without a
    /// resolver, or for a name it does not know, a call is unclassifiable and
    /// fails closed exactly as an extension function does.
    /// </summary>
    public StreamContext SetFunctionResolver(StreamFunctionResolver? functionResolver)
    {
        this.functionResolver = functionResolver;
        return this;
    }

    /// <summary>Get the flag that receives "definite" verdicts.</summary>
    public StrongBox<bool>? DefiniteFlag => this.definite;

    /// <summary>
    /// Install a channel back to the caller that answers one question about a
    /// walk that came out non-streamable: was that verdict reached by a rule, or
    /// merely not disproved? The classification itself is identical either way.
    /// It matters only to a caller deciding whether to report the verdict as
    /// XTSE3430: "the Recommendation says this construct is roaming and
    /// free-ranging" is a statement about the stylesheet, while "this analysis is
    /// incomplete here" is a statement about this engine, and only the first
    /// justifies rejecting a stylesheet the user asked to stream.
    /// <para/>
    /// The flag is only ever set to <code>true</code> (see
    /// .markDefinite()); the caller resets it before a walk and consults it
    /// only when the walk came out non-streamable.
    /// </summary>
    public StreamContext SetDefiniteFlag(StrongBox<bool>? definite)
    {
        this.definite = definite;
        return this;
    }

    /// <summary>
    /// Record that a rule stated unconditionally by the Recommendation - not a
    /// fail-closed default - produced a non-streamable verdict. Deliberately
    /// one-way: several rules can fire in one walk, and a later recovery (the
    /// scanning-expression reassessment of section 19.8.8.8, say) does not unset
    /// it. That is safe because the flag says "a definite rule fired", never "the
    /// body is non-streamable", and the caller combines both. A no-op without a
    /// flag.
    /// </summary>
    public void MarkDefinite()
    {
        if (this.definite != null)
            this.definite.Value = true;
    }


    public StreamContext Clone => new StreamContext(this);
}
