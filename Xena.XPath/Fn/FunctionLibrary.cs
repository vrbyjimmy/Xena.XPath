// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Parser;
using Xena.XPath.Xdm;

namespace Xena.XPath.Fn;

/// <summary>
/// A set of functions, looked up by expanded name and arity. A function is registered once per arity
/// with its signature in the notation of the F&amp;O 3.1 specification, e.g.
/// <c>"(xs:string?, xs:double, xs:double) as xs:string"</c> (parameter names are left out).
/// The signature is parsed lazily with the standard prefixes (xs, fn, map, array, math), and the
/// evaluator applies the function conversion rules from it.
/// </summary>
public sealed class FunctionLibrary
{
    /// <summary>The namespace of the <c>math:</c> functions.</summary>
    public const string NsMath = "http://www.w3.org/2005/xpath-functions/math";
    /// <summary>The namespace of the <c>map:</c> functions.</summary>
    public const string NsMap = "http://www.w3.org/2005/xpath-functions/map";
    /// <summary>The namespace of the <c>array:</c> functions.</summary>
    public const string NsArray = "http://www.w3.org/2005/xpath-functions/array";

    /// <summary>A registered function with its parsed signature.</summary>
    public sealed class FunctionDef
    {
        private readonly XdmQName name;
        private readonly string signature;
        private readonly XPathFunction impl;
        private readonly bool focusDependent;
        internal volatile XPathFunction? dynamicCallImpl;
        private volatile List<SeqType>? paramTypes;
        private volatile SeqType? returnType;


        private static string SignatureText(List<SeqType>? paramTypes, SeqType returnType)
        {
            var sb = new StringBuilder("(");
            for (var i = 0; i < paramTypes!.Count; ++i)
            {
                if (i > 0)
                    sb.Append(", ");
                sb.Append(SequenceTypeMatcher.GetAsString(paramTypes[i]));
            }
            return sb.Append(") as ").Append(SequenceTypeMatcher.GetAsString(returnType)).ToString();
        }

        /// <summary>
        /// Create a definition from a signature text, which is parsed only when the types are first
        /// needed.
        /// </summary>
        internal FunctionDef(XdmQName name, string signature, XPathFunction impl, bool focusDependent)
        {
            this.name = name;
            this.signature = signature;
            this.impl = impl;
            this.focusDependent = focusDependent;
        }

        /// <summary>
        /// Create a definition from already parsed types. The signature text is built from them for
        /// <c>Signature</c>; it is never parsed again.
        /// </summary>
        internal FunctionDef(XdmQName name, List<SeqType> paramTypes, SeqType returnType, XPathFunction impl, bool focusDependent)
            : this(name, SignatureText(paramTypes, returnType), impl, focusDependent)
        {
            this.paramTypes = new(paramTypes);
            this.returnType = returnType;
        }

        /// <summary>
        /// Parse the signature text into the parameter and return types on first use, with a fresh
        /// StaticContext (so only the standard prefixes are known). Concurrent first calls may
        /// parse twice, with the same result.
        /// </summary>
        private void Parse()
        {
            if (this.returnType == null)
            {
                var sig = XPathParser.ParseFunctionSignature(this.signature, new StaticContext());
                this.paramTypes = sig.ParamTypes;
                this.returnType = sig.ReturnType;
            }
        }

        /// <summary>Get the expanded name of the function.</summary>
        public XdmQName Name => this.name;

        /// <summary>Get the arity of the function.</summary>
        public int Arity => ParamTypes.Count;

        /// <summary>Get the parameter types of the function.</summary>
        public List<SeqType> ParamTypes
        {
            get
            {
                Parse();
                return this.paramTypes!;
            }
        }

        /// <summary>Get the return type of the function.</summary>
        public SeqType ReturnType
        {
            get
            {
                Parse();
                return this.returnType!;
            }
        }

        /// <summary>Get the implementation used for a static function call.</summary>
        public XPathFunction Impl => this.impl;

        /// <summary>Get the implementation used for a dynamic function call.</summary>
        public XPathFunction DynamicCallImpl
        {
            get
            {
                var ret = this.dynamicCallImpl;
                return ret != null ? ret : this.impl;
            }
        }

        /// <summary>Check if the function depends on the focus.</summary>
        public bool IsFocusDependent => this.focusDependent;

        /// <summary>Get the signature text of the function.</summary>
        public string Signature => this.signature;
    }

    private static readonly ReadWriteLock DefaultLock = new ReadWriteLock();
    private static volatile FunctionLibrary? @default;

    private readonly ReadWriteLock rWLock = new ReadWriteLock();
    private Dictionary<string, FunctionDef> map = new();
    // Variadic functions (fn:concat): name key to the registration data
    private Dictionary<string, object[]> variadic = new();
    // A library created by createChild: functions not found here are looked up
    // in the parent, unless hidden here
    private readonly FunctionLibrary? parent;
    private readonly HashSet<string> hidden = new();
    // What fn:function-lookup finds instead of the static binding; a null value
    // means it finds nothing
    private Dictionary<string, FunctionDef> lookup = new();
    // Incremented under the write lock by every change of the registrations of
    // this library (not by the on-demand functions of a variadic registration,
    // which do not change any lookup result)
    private long modCount;
    // Set by freeze (and for the shared default library): every registration, hiding or lookup change
    // is refused.
    // Only set under the write lock, after the parent was frozen
    private volatile bool frozen;

    /// <summary>
    /// Create an empty library without parent. Use <c>CreateDefault</c> for one with the built-in
    /// functions.
    /// </summary>
    public FunctionLibrary()
        : this(null)
    {
    }

    private FunctionLibrary(FunctionLibrary? parent)
    {
        this.parent = parent;
    }

    /// <summary>
    /// Refuse a change of the registrations of a frozen library (see <c>Freeze</c>), such as the
    /// shared default library (see <c>Default</c>) or the library of a compiled stylesheet.
    /// Called under the write lock.
    /// </summary>
    private void CheckWritable()
    {
        if (this.frozen)
            throw new InvalidOperationException("The function library is frozen; register into a child library (createChild) instead");
    }


    private static string Key(string namespaceUri, string localName, int arity)
    {
        return "{" + namespaceUri + "}" + localName + "#" + arity;
    }

    /// <summary>
    /// Count the parameters of a signature text: the commas at nesting depth zero inside the outer
    /// parentheses, plus one if the parentheses contain anything other than whitespace. Nested
    /// parentheses such as in <c>map(*)</c> or <c>function(item()) as item()</c> are
    /// skipped.
    /// </summary>
    private static int CountParams(string signature)
    {
        // Count top-level commas inside the outer parameter parentheses
        var open = signature.IndexOf('(');
        var depth = 0;
        var commaCount = 0;
        var any = false;
        for (var i = open + 1; i < signature.Length; ++i)
        {
            var c = signature[i];
            if (c == '(')
                depth++;
            else
                if (c == ')')
                {
                    if (depth == 0)
                        break;
                    depth--;
                }
                else
                    if (c == ',' && depth == 0)
                        commaCount++;
                    else
                        if (!JavaCharacter.IsWhitespace(c))
                            any = true;
        }
        return any ? commaCount + 1 : 0;
    }

    /// <summary>
    /// Create the definition completely, including the optional implementation for dynamic calls, and
    /// only then put it into the map under the write lock, so no other thread and no
    /// <c>Freeze</c> can see it half set up.
    /// </summary>
    private void RegisterImpl(string namespaceUri, string localName, string signature, XPathFunction impl, bool focusDependent, XPathFunction? dynamicCallImpl)
    {
        ArgumentNullException.ThrowIfNull(namespaceUri);
        ArgumentException.ThrowIfNullOrEmpty(localName);
        ArgumentException.ThrowIfNullOrEmpty(signature);
        ArgumentNullException.ThrowIfNull(impl);
        var arity = CountParams(signature);
        var name = new XdmQName(namespaceUri, localName);
        var def = new FunctionDef(name, signature, impl, focusDependent);
        def.dynamicCallImpl = dynamicCallImpl!;
        this.rWLock.WriteLocked(() =>
        {
            CheckWritable();
            this.map[Key(namespaceUri, localName, arity)] = def;
            this.modCount++;
        });
    }

    /// <summary>Register a function.</summary>
    public FunctionLibrary Register(string namespaceUri, string localName, string signature, XPathFunction impl)
    {
        return Register(namespaceUri, localName, signature, impl, false);
    }

    /// <summary>Register a function that depends on the focus.</summary>
    public FunctionLibrary Register(string namespaceUri, string localName, string signature, XPathFunction impl, bool focusDependent)
    {
        RegisterImpl(namespaceUri, localName, signature, impl, focusDependent, null);
        return this;
    }

    /// <summary>
    /// Register a function with a separate implementation for dynamic function calls (calls through a
    /// function item, e.g. <c>current-group#0</c>).
    /// </summary>
    public FunctionLibrary Register(string namespaceUri, string localName, string signature, XPathFunction impl, bool focusDependent, XPathFunction dynamicCallImpl)
    {
        ArgumentNullException.ThrowIfNull(dynamicCallImpl);
        RegisterImpl(namespaceUri, localName, signature, impl, focusDependent, dynamicCallImpl);
        return this;
    }

    /// <summary>
    /// Register an extension function by its name and its signature as types,
    /// the typed counterpart of XPathFunction): the
    /// implementation does not read the focus, and the arguments are converted
    /// as XPathFunction describes. Replaces a function with the same name
    /// and arity.
    /// <para/>
    /// Example: <c>register (new XdmQName ("urn:ext", "twice"),
    /// List.of (SeqType.of (ItemType.atomic (EAtomicType.DOUBLE), EOccurrence.ONE)),
    /// SeqType.of (ItemType.atomic (EAtomicType.DOUBLE), EOccurrence.ONE),
    /// (aCtx, aArgs) -&gt; ...)</c>.
    /// </summary>
    public FunctionLibrary Register(XdmQName name, List<SeqType> paramTypes, SeqType returnType, XPathFunction impl)
    {
        return RegisterParsed(name, paramTypes, returnType, impl, false);
    }

    /// <summary>
    /// Register a function whose signature is already parsed, e.g. an XSLT stylesheet function whose
    /// types use the namespaces of the stylesheet. Replaces a function with the same name and arity.
    /// </summary>
    public FunctionLibrary RegisterParsed(XdmQName name, List<SeqType> paramTypes, SeqType returnType, XPathFunction impl, bool focusDependent)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(paramTypes);
        ArgumentNullException.ThrowIfNull(returnType);
        ArgumentNullException.ThrowIfNull(impl);
        var def = new FunctionDef(name, paramTypes, returnType, impl, focusDependent);
        this.rWLock.WriteLocked(() =>
        {
            CheckWritable();
            this.map[Key(name.NamespaceUri, name.LocalName, paramTypes.Count)] = def;
            this.modCount++;
        });
        return this;
    }

    /// <summary>
    /// Register a function that accepts any number of arguments from a minimum on, all of the same
    /// type (only <c>fn:concat</c> in F&amp;O 3.1). A FunctionDef per requested arity is
    /// created on demand.
    /// </summary>
    public FunctionLibrary RegisterVariadic(string namespaceUri, string localName, int minArity, string paramType, string returnType, XPathFunction impl)
    {
        ArgumentNullException.ThrowIfNull(namespaceUri);
        ArgumentException.ThrowIfNullOrEmpty(localName);
        ArgumentOutOfRangeException.ThrowIfNegative(minArity);
        ArgumentException.ThrowIfNullOrEmpty(paramType);
        ArgumentException.ThrowIfNullOrEmpty(returnType);
        ArgumentNullException.ThrowIfNull(impl);
        object[] data = { (minArity), paramType, returnType, impl };
        this.rWLock.WriteLocked(() =>
        {
            CheckWritable();
            this.variadic["{" + namespaceUri + "}" + localName] = data;
            this.modCount++;
        });
        return this;
    }

    private bool HasOwnVariadic(string variadicKey)
    {
        return this.rWLock.ReadLockedBoolean(() => this.variadic.ContainsKey(variadicKey));
    }

    /// <summary>
    /// The function of a variadic registration of this library itself (not of a parent) for one arity.
    /// It is created on the first request and kept with the other functions of this library.
    /// </summary>
    private FunctionDef? GetOwnVariadic(XdmQName name, int arity, string key)
    {
        var var = this.rWLock.ReadLockedGet(() => this.variadic.GetValueOrDefault("{" +
            name.NamespaceUri +
            "}" +
            name.LocalName));
        if (var == null || arity < ((int?)var[0]).Value)
            return null;
        var sb = new StringBuilder("(");
        for (var i = 0; i < arity; ++i)
        {
            if (i > 0)
                sb.Append(", ");
            sb.Append((string)var[1]);
        }
        sb.Append(") as ").Append((string)var[2]);
        var @new = new FunctionDef(name, sb.ToString(), (XPathFunction)var[3], false);
        return this.rWLock.WriteLockedGet(() =>
        {
            // Another thread may have created it in the meantime
            var existing = this.map.GetValueOrDefault(key);
            if (existing != null)
                return existing;
            this.map[key] = @new;
            return @new;
        });
    }

    /// <summary>
    /// A stamp of the registrations this library and its parent chain see: the sum of the change
    /// counters of the libraries in the chain. Every registration, hiding or lookup change in this
    /// library or a parent increases it; the on-demand creation of a function of a variadic
    /// registration does not, since it changes no lookup result. Two equal stamps of the same library
    /// therefore mean that <c>GetFunction</c> gives the same result for every name
    /// and arity. Read the stamp before a lookup whose result is cached with it, so that a change in
    /// between makes the cached entry stale instead of hiding the change.
    /// </summary>
    internal long ModificationStamp
    {
        get
        {
            long ret = 0;
            for (var lib = this; lib != null; lib = lib.parent)
                ret += Interlocked.Read(ref lib.modCount);
            return ret;
        }
    }

    /// <summary>
    /// Find a function: one registered in this library; otherwise, unless name and arity are hidden
    /// here, one of a variadic registration of this library or else the one of the parent library.
    /// </summary>
    public FunctionDef? GetFunction(XdmQName name, int arity)
    {
        var key = Key(name.NamespaceUri, name.LocalName, arity);
        var own = this.rWLock.ReadLockedGet(() => this.map.GetValueOrDefault(key));
        if (own != null)
            return own;
        if (this.rWLock.ReadLockedBoolean(() => this.hidden.Contains(key)))
            return null;
        var variadic = GetOwnVariadic(name, arity, key);
        if (variadic != null)
            return variadic;
        // The parent is called without holding this library's lock
        return this.parent != null ? parent.GetFunction(name, arity) : null;
    }

    /// <summary>
    /// The function that <c>fn:function-lookup</c> finds. It is the one of
    /// <see cref="GetFunction"/>, unless this library or a parent changed it with
    /// <see cref="RegisterForLookup"/> or
    /// <see cref="HideFromLookup"/>.
    /// </summary>
    public FunctionDef? GetFunctionForLookup(XdmQName name, int arity)
    {
        var key = Key(name.NamespaceUri, name.LocalName, arity);
        var own = this.rWLock.ReadLockedGet(() =>
        {
            if (this.lookup.ContainsKey(key))
                return new object?[] { this.lookup.GetValueOrDefault(key) };
            if (this.map.ContainsKey(key))
                return new object?[] { this.map.GetValueOrDefault(key) };
            return this.hidden.Contains(key) ? new object?[] { null } : null;
        });
        if (own != null)
            return (FunctionDef?)own[0];
        var variadic = GetOwnVariadic(name, arity, key);
        if (variadic != null)
            return variadic;
        // The parent is called without holding this library's lock
        return this.parent != null ? parent.GetFunctionForLookup(name, arity) : null;
    }

    /// <summary>Check if a function with a name exists with any arity.</summary>
    public bool ContainsName(XdmQName name)
    {
        var prefix = "{" + name.NamespaceUri + "}" + name.LocalName + "#";
        var variadicKey = "{" + name.NamespaceUri + "}" + name.LocalName;
        if (this.rWLock.ReadLockedBoolean(() =>
        {
            if (this.variadic.ContainsKey(variadicKey))
                return true;
            foreach (var key in this.map.Keys)
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                    return true;
            return false;
        }))
            return true;
        // The parents are called without holding this library's lock
        for (var lib = this.parent; lib != null; lib = lib.parent)
            if (lib.HasOwnVariadic(variadicKey))
                return true;
        if (this.parent != null)
            foreach (var def in this.parent.AllFunctions)
                if (def.Name.Equals(name))
                {
                    var key = Key(name.NamespaceUri, name.LocalName, def.Arity);
                    if (!this.rWLock.ReadLockedBoolean(() => this.hidden.Contains(key)))
                        return true;
                }
        return false;
    }

    /// <summary>Get all functions visible in this library.</summary>
    public List<FunctionDef> AllFunctions
    {
        get
        {
            var ret = this.rWLock.ReadLockedGet(() => new List<FunctionDef>(this.map.Values));
            if (this.parent != null)
            {
                // The parent is called without holding this library's lock
                var parentDefs = this.parent.AllFunctions;
                this.rWLock.ReadLocked(() =>
                {
                    foreach (var def in parentDefs)
                    {
                        var key = Key(def.Name.NamespaceUri, def.Name.LocalName, def.Arity);
                        if (!this.map.ContainsKey(key) && !this.hidden.Contains(key))
                            ret.Add(def);
                    }
                });
            }
            return ret;
        }
    }

    /// <summary>
    /// Freeze this library: from now on every registration, hiding or lookup change throws an
    /// InvalidOperationException, so that <see cref="GetFunction"/> gives the same
    /// result forever (only the functions of a variadic registration are still created on demand,
    /// which changes no lookup result). A call site can then keep a resolved function without reading
    /// the modification stamp on each call (see FunctionCallSite). The parent must be frozen
    /// first, so that a frozen library always has a frozen parent chain. Freezing a frozen library
    /// does nothing. A frozen library can still get child libraries (<c>CreateChild</c>), which
    /// are writable.
    /// </summary>
    public FunctionLibrary Freeze()
    {
        if (this.parent != null && !this.parent.IsFrozen)
            throw new InvalidOperationException("The parent function library must be frozen first");
        this.rWLock.WriteLocked(() => { this.frozen = true; });
        return this;
    }

    /// <summary>Check if this library is frozen.</summary>
    public bool IsFrozen => this.frozen;

    /// <summary>
    /// Create a library that sees all functions of this one, except those hidden in it with
    /// <see cref="Hide"/>; functions registered in it take precedence. Used for the function
    /// scope of an XSLT package.
    /// </summary>
    public FunctionLibrary CreateChild()
    {
        return new FunctionLibrary(this);
    }

    /// <summary>Make a function of the parent library invisible in this child library.</summary>
    public FunctionLibrary Hide(XdmQName name, int arity)
    {
        ArgumentNullException.ThrowIfNull(name);
        var key = Key(name.NamespaceUri, name.LocalName, arity);
        this.rWLock.WriteLocked(() =>
        {
            CheckWritable();
            this.hidden.Add(key);
            this.map.Remove(key);
            this.modCount++;
        });
        return this;
    }

    /// <summary>
    /// Let <c>fn:function-lookup</c> find another function than a static call does, in this
    /// library and its children. In XSLT, a used package looks up its own function where a static call
    /// reaches the override.
    /// </summary>
    public FunctionLibrary RegisterForLookup(XdmQName name, List<SeqType> paramTypes, SeqType returnType, XPathFunction impl, bool focusDependent)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(paramTypes);
        ArgumentNullException.ThrowIfNull(returnType);
        ArgumentNullException.ThrowIfNull(impl);
        var def = new FunctionDef(name, paramTypes, returnType, impl, focusDependent);
        this.rWLock.WriteLocked(() =>
        {
            CheckWritable();
            this.lookup[Key(name.NamespaceUri, name.LocalName, paramTypes.Count)] = def;
            this.modCount++;
        });
        return this;
    }

    /// <summary>
    /// Make a function invisible to <c>fn:function-lookup</c> in this library and its children;
    /// static calls still reach it.
    /// </summary>
    public FunctionLibrary HideFromLookup(XdmQName name, int arity)
    {
        ArgumentNullException.ThrowIfNull(name);
        this.rWLock.WriteLocked(() =>
        {
            CheckWritable();
            this.lookup[Key(name.NamespaceUri, name.LocalName, arity)] = null!;
            this.modCount++;
        });
        return this;
    }

    /// <summary>
    /// Build a new library with all built-in functions of F&amp;O 3.1. This registers several hundred
    /// functions and parses no signature yet; to see the built-in functions, prefer a child of the
    /// shared.getDefault().
    /// </summary>
    public static FunctionLibrary CreateDefault()
    {
        var ret = new FunctionLibrary();
        FnAccessor.Register(ret);
        FnContext.Register(ret);
        FnBoolean.Register(ret);
        FnString.Register(ret);
        FnRegex.Register(ret);
        FnNumeric.Register(ret);
        FnMath.Register(ret);
        FnSequence.Register(ret);
        FnNode.Register(ret);
        FnQName.Register(ret);
        FnUri.Register(ret);
        FnDateTime.Register(ret);
        FnFormat.Register(ret);
        FnHigherOrder.Register(ret);
        FnMap.Register(ret);
        FnArray.Register(ret);
        FnJson.Register(ret);
        FnResource.Register(ret);
        FnTransform.Register(ret);
        FnError.Register(ret);
        FnConstructor.Register(ret);
        return ret;
    }

    /// <summary>
    /// The library of the built-in functions shared by all static contexts and compiled stylesheets,
    /// built once with <c>CreateDefault</c> on the first call. It is frozen (see
    /// <c>Freeze</c>): every registration, hiding or lookup change throws an
    /// IllegalStateException, so its modification stamp never changes; register into a
    /// <c>CreateChild</c> instead. Only the functions of a variadic registration
    /// (<c>fn:concat</c>) are still created on demand, under its lock.
    /// </summary>
    public static FunctionLibrary Default
    {
        get
        {
            var ret = @default;
            if (ret != null)
                return ret;
            return DefaultLock.WriteLockedGet(() =>
            {
                var lib = @default;
                if (lib == null)
                {
                    lib = CreateDefault().Freeze();
                    @default = lib;
                }
                return lib;
            });
        }
    }
    /// <summary>
    /// Build a new library with the built-in functions of F&amp;O 3.1 (a child of <c>Default</c>) and the
    /// signatures of the functions XSLT 3.0 adds to the <c>fn</c> namespace (<c>fn:current</c>,
    /// <c>fn:key</c>, <c>fn:document</c>, <c>fn:system-property</c>, <c>fn:copy-of</c>,
    /// <c>fn:accumulator-before</c>, ...), for hosts that only compile and analyse expressions of an XSLT-based
    /// language (e.g. Schematron with <c>queryBinding="xslt2"</c> or <c>"xslt3"</c> and the streamability
    /// analysis). The XSLT functions have no implementation: a call raises XPST0017, as they are only available during a
    /// transformation (<c>phoxtrot-xslt</c> registers the real ones).
    /// </summary>
    public static FunctionLibrary CreateDefaultWithXsltSignatures()
    {
        var ret = Default.CreateChild();
        var ns = XdmConstants.NsFn;
        XPathFunction none = (ctx, args) =>
        {
            throw new XPathException("XPST0017", "The XSLT functions are only available during a transformation");
        };
        // The signatures of phoxtrot-xslt (XsltFunctions and the grouping, merge and accumulator extensions)
        ret.Register(ns, "current", "() as item()", none, true);
        ret.Register(ns, "key", "(xs:string, xs:anyAtomicType*) as node()*", none, true);
        ret.Register(ns, "key", "(xs:string, xs:anyAtomicType*, node()) as node()*", none);
        ret.Register(ns, "document", "(item()*) as node()*", none);
        ret.Register(ns, "document", "(item()*, node()) as node()*", none);
        ret.Register(ns, "system-property", "(xs:string) as xs:string", none);
        ret.Register(ns, "function-available", "(xs:string) as xs:boolean", none);
        ret.Register(ns, "function-available", "(xs:string, xs:integer) as xs:boolean", none);
        ret.Register(ns, "element-available", "(xs:string) as xs:boolean", none);
        ret.Register(ns, "type-available", "(xs:string) as xs:boolean", none);
        ret.Register(ns, "available-system-properties", "() as xs:QName*", none);
        ret.Register(ns, "regex-group", "(xs:integer) as xs:string", none);
        ret.Register(ns, "current-output-uri", "() as xs:anyURI?", none, true);
        ret.Register(ns, "unparsed-entity-uri", "(xs:string) as xs:anyURI", none, true);
        ret.Register(ns, "unparsed-entity-uri", "(xs:string, node()) as xs:anyURI", none);
        ret.Register(ns, "unparsed-entity-public-id", "(xs:string) as xs:string", none, true);
        ret.Register(ns, "unparsed-entity-public-id", "(xs:string, node()) as xs:string", none);
        ret.Register(ns, "copy-of", "() as item()*", none, true);
        ret.Register(ns, "copy-of", "(item()*) as item()*", none);
        ret.Register(ns, "snapshot", "() as item()*", none, true);
        ret.Register(ns, "snapshot", "(item()*) as item()*", none);
        ret.Register(ns, "stream-available", "(xs:string?) as xs:boolean", none);
        ret.Register(ns, "current-group", "() as item()*", none);
        ret.Register(ns, "current-grouping-key", "() as xs:anyAtomicType*", none);
        ret.Register(ns, "current-merge-group", "() as item()*", none);
        ret.Register(ns, "current-merge-group", "(xs:string) as item()*", none);
        ret.Register(ns, "current-merge-key", "() as xs:anyAtomicType*", none);
        ret.Register(ns, "accumulator-before", "(xs:string) as item()*", none, true);
        ret.Register(ns, "accumulator-after", "(xs:string) as item()*", none, true);
        return ret;
    }
}
