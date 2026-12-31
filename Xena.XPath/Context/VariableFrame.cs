// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath;
using Xena.XPath.Value;

namespace Xena.XPath.Context;

/// <summary>
/// The variables of one activation of a body (a template or function call, an iteration of a loop
/// whose body declares the first variable) by slot, see VariableFrameLayout. Unlike the
/// bindings of a DynamicContext, a frame is changed in place: binding a variable writes its
/// slot and creates no new context. This is safe because every declaration has its own slot and a
/// reference can only see declarations whose binding has run before it; a slot is written again
/// only by the next execution of the same declaration (the next iteration of a loop), when the
/// previous binding is out of scope. Whatever keeps a context beyond the scope of its variables (an
/// inline function item) keeps a snapshot instead. A lazily bound value is
/// evaluated with the frame it is read from, so that it sees the same variables through a snapshot
/// as through the frame itself.
/// <para/>
/// A frame belongs to one evaluation thread, like the dynamic context.
/// </summary>
public sealed class VariableFrame
{
    /// <summary>
    /// A value computed when the variable is first read, and only then; computed once (also when
    /// read through a snapshot), a failure is kept as well and raised again on every later read, so
    /// that every reference sees the same outcome.
    /// </summary>
    public abstract class AbstractLazyValue
    {
        private const int StateOpen = 0;
        private const int StateRunning = 1;
        private const int StateDone = 2;

        private int state = StateOpen;
        private XdmSequence? value;
        private Exception? failure;

        /// <summary>Default constructor for subclasses.</summary>
        public AbstractLazyValue()
        { }

        /// <summary>Compute the value. Called at most once.</summary>
        protected abstract XdmSequence Compute(VariableFrame holder);

        /// <summary>
        /// Called once after the computation, also after a failed one: a subclass releases what it
        /// only needed for the computation (the context of the declaration), so that a kept value
        /// holds nothing else alive. This implementation does nothing.
        /// </summary>
        protected virtual void OnComputed()
        { }


        internal XdmSequence Get(VariableFrame holder)
        {
            if (this.state == StateDone)
            {
                if (this.failure != null)
                    throw this.failure;
                return this.value!;
            }
            if (this.state == StateRunning)
                throw new InvalidOperationException("A lazily bound variable depends on its own value");
            this.state = StateRunning;
            try
            {
                var value = Compute(holder);
                ArgumentNullException.ThrowIfNull(value);
                this.value = value;
                return value;
            }
            catch (Exception ex) when (Fail(ex))
            {
                // Not reached: the filter keeps the failure and lets it pass. Caught and thrown again here, it would be
                // thrown on top of the stack of the first throw, at every level of a deep chain of variables
                throw;
            }
            finally
            {
                this.state = StateDone;
                OnComputed();
            }
        }

        private bool Fail(Exception ex)
        {
            this.failure = ex;
            return false;
        }
    }

    private readonly VariableFrameLayout layout;
    // XdmSequence or AbstractLazyValue; null for a slot not bound yet
    private readonly object[] values;
    // true for a frame of the variables an expression binds itself
    private readonly bool local;
    // For a local frame: the frame of the host variables around it; null for none
    private readonly VariableFrame? hostFrame;

    private VariableFrame(VariableFrameLayout layout, object[] values, bool local, VariableFrame? hostFrame)
    {
        this.layout = layout;
        this.values = values;
        this.local = local;
        this.hostFrame = hostFrame;
    }

    /// <summary>Create a frame of host variables.</summary>
    public VariableFrame(VariableFrameLayout layout)
        : this(layout, new object[layout.Size], false, null)
    {
    }


    internal static VariableFrame CreateLocal(VariableFrameLayout layout, VariableFrame? hostFrame)
    {
        return new VariableFrame(layout, new object[layout.Size], true, hostFrame);
    }

    /// <summary>
    /// Check whether this frame holds the variables of an expression or of the
    /// host.
    /// </summary>
    public bool IsLocal => this.local;


    internal VariableFrame? HostFrame => this.hostFrame;

    /// <summary>Get the layout of this frame.</summary>
    public VariableFrameLayout Layout => this.layout;

    /// <summary>Bind a slot to a value.</summary>
    public void Set(VariableSlot slot, XdmSequence value)
    {
        this.values[slot.Index] = value;
    }

    /// <summary>Bind a slot to a value computed on first read.</summary>
    public void SetLazy(VariableSlot slot, AbstractLazyValue value)
    {
        this.values[slot.Index] = value;
    }

    /// <summary>Get the value of a slot.</summary>
    public XdmSequence Get(int index)
    {
        var value = this.values[index];
        if (value is XdmSequence seq)
            return seq;
        if (value is AbstractLazyValue lazy)
            return lazy.Get(this);
        throw XPathException.NoContext("No value is bound to the variable in slot " + index);
    }

    /// <summary>Get the identity token of the binding of a slot.</summary>
    public object? GetToken(int index)
    {
        return this.values[index];
    }

    /// <summary>Create a snapshot of this frame.</summary>
    public VariableFrame Snapshot => new VariableFrame(this.layout, [.. this.values], this.local, this.hostFrame);

    public override string ToString()
    {
        return "VariableFrame[" + this.values.Length + "]";
    }
}
