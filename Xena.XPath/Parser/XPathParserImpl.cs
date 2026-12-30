// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Globalization;
using System.Numerics;
using Xena.XPath;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Numerics;
using Xena.XPath.Value;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;
using static Xena.XPath.Ast.IExpr;
using static Xena.XPath.Parser.XPathParser;

namespace Xena.XPath.Parser;

/// <summary>
/// The stateful recursive-descent parser behind XPathParser. One instance parses one string.
/// The binary operator levels are handled by an operator-precedence loop and the
/// unary/arrow/cast/treat/instance-of levels by one method, so that a nesting level costs only a
/// handful of Java stack frames.
/// </summary>
sealed partial class XPathParserImpl
{
    /// <summary>
    /// The maximum nesting depth of expressions (nested ExprSingle plus operator chains that build
    /// nested AST nodes), as in go-xslt's maxParseDepth.
    /// </summary>
    internal const int MaxDepth = 5000;
    /// <summary>The error code of a nesting violation, as go-xslt uses it.</summary>
    internal const string ErrDepth = "XPDY0130";

    private const string NsXmlns = "http://www.w3.org/2000/xmlns/";
    private static readonly XdmQName FnConcat = new XdmQName(XdmConstants.NsFn, "concat");

    /// <summary>Names that may not be used as unprefixed function names (XPath 3.1 A.3).</summary>
    private static readonly HashSet<string> ReservedFunctionNames = ["array", "attribute", "comment", "document-node", "element", "empty-sequence", "function", "if", "item", "map", "namespace-node", "node", "processing-instruction", "schema-attribute", "schema-element", "switch", "text", "typeswitch"];
    private static readonly HashSet<string> KindTestNames = ["node", "text", "comment", "processing-instruction", "element", "attribute", "document-node", "namespace-node", "schema-element", "schema-attribute"];
    /// <summary>The functions a rooted pattern may start with (XSLT 3.0 OuterFunctionName).</summary>
    private static readonly HashSet<string> PatternFunctionNames = ["doc", "id", "element-with-id", "key", "root"];
    /// <summary>Built-in schema types in the xs namespace that are not atomic.</summary>
    private static readonly HashSet<string> NonAtomicXsTypes = ["anyType", "untyped", "anySimpleType", "IDREFS", "NMTOKENS", "ENTITIES"];

    /// <summary>Binary operators with their precedence (higher binds tighter).</summary>
    private enum Op
    {
        Or,
        And,
        GeneralEq,
        GeneralNe,
        GeneralLt,
        GeneralLe,
        GeneralGt,
        GeneralGe,
        ValueEq,
        ValueNe,
        ValueLt,
        ValueLe,
        ValueGt,
        ValueGe,
        NodeIs,
        NodePrecedes,
        NodeFollows,
        Concat,
        To,
        Add,
        Subtract,
        Multiply,
        Divide,
        IntegerDivide,
        Modulo,
        Union,
        Intersect,
        Except,
    }

    private static int Precedence(Op op) => op switch
    {
        Op.Or => 1,
        Op.And => 2,
        Op.GeneralEq or Op.GeneralNe or Op.GeneralLt or Op.GeneralLe or Op.GeneralGt or Op.GeneralGe or Op.ValueEq or Op.ValueNe or Op.ValueLt or Op.ValueLe or Op.ValueGt or Op.ValueGe or Op.NodeIs or Op.NodePrecedes or Op.NodeFollows => 3,
        Op.Concat => 4,
        Op.To => 5,
        Op.Add or Op.Subtract => 6,
        Op.Multiply or Op.Divide or Op.IntegerDivide or Op.Modulo => 7,
        Op.Union => 8,
        Op.Intersect or Op.Except => 9,
        _ => throw new ArgumentOutOfRangeException(nameof(op)),
    };

    /// <summary>Gets whether an operator is non-associative (comparisons and range).</summary>
    private static bool IsNonAssociative(Op op) => Precedence(op) is 3 or 5;

    /// <summary>
    /// Stack size of the helper thread that re-runs a parse that overflowed the caller's stack. Big
    /// enough for <c>MaxDepth</c> levels even in interpreted mode; only address space is reserved
    /// up front.
    /// </summary>
    private const int LargeStackSize = 256 * 1024 * 1024;

    private readonly string src;
    private readonly List<XPathToken> tokens;
    private readonly StaticContext ctx;
    /// <summary>Variables bound inside the expression, innermost last.</summary>
    private readonly List<XdmQName> scope = new();
    private int pos;
    private int depth;
    /// <summary>Source text of the union operands of a pattern; only set while parsing a pattern.</summary>
    private Dictionary<IExpr, string>? patternSources;
    /// <summary>Whether the XPath 2.0 language check is on (warnings or strict).</summary>
    private readonly bool xPath20Check;
    /// <summary>The XPath 3.0/3.1 constructs found by the XPath 2.0 language check, in text order.</summary>
    private readonly List<XPathLanguageWarning> languageWarnings = new();

    /// <summary>
    /// Create a parser for one source text. The whole text is tokenised here, so lexical errors are
    /// raised by the constructor.
    /// </summary>
    internal XPathParserImpl(string src, StaticContext ctx)
    {
        this.src = src;
        this.tokens = XPathLexer.Tokenize(src);
        this.ctx = ctx;
        this.xPath20Check = ctx.IsXPath20Strict || ctx.XPath20WarningListener != null;
        if (this.xPath20Check)
            foreach (var tok in this.tokens)
                if (tok.Kind == TokenKind.BracedName || tok.Kind == TokenKind.BracedWildcard)
                    CheckXPath20("URI-qualified name 'Q{...}'", tok);
    }

    /// <summary>
    /// The XPath 2.0 language check of one construct (see
    /// <c>StaticContext.SetXPath20WarningListener</c>):
    /// nothing if the check is off; the error if it is strict; otherwise the construct is recorded.
    /// </summary>
    private void CheckXPath20(string code, string construct, XPathToken tok)
    {
        if (!this.xPath20Check)
            return;
        var error = Error(code, construct + " is not allowed in XPath 2.0", tok);
        if (this.ctx.IsXPath20Strict)
            throw error;
        this.languageWarnings.Add(new XPathLanguageWarning(code, construct, this.src, tok.Pos, error.ExpressionLine, error.ExpressionColumn));
    }

    /// <summary>XPathToken) of a syntax construct (XPST0003).</summary>
    private void CheckXPath20(string construct, XPathToken tok)
    {
        CheckXPath20("XPST0003", construct, tok);
    }


    internal List<XPathLanguageWarning> LanguageWarnings
    {
        get
        {
            // The URI-qualified names are checked by the constructor, before the rest
            Arith.StableSort(this.languageWarnings, (a, b) => a.Offset.CompareTo(b.Offset));
            return this.languageWarnings;
        }
    }

    private XPathToken Cur()
    {
        return this.tokens[this.pos];
    }


    private XPathToken Peek(int offset)
    {
        var idx = this.pos + offset;
        return idx < this.tokens.Count ? tokens[idx] : this.tokens[^1];
    }

    private TokenKind PeekKind(int offset)
    {
        return Peek(offset).Kind;
    }

    /// <summary>
    /// Consume the current token. At the ETokenKind.EOF token the position stays where it is,
    /// so the parser can never run past the end.
    /// </summary>
    private XPathToken Next()
    {
        var ret = this.tokens[this.pos];
        if (ret.Kind != TokenKind.Eof)
            this.pos++;
        return ret;
    }

    private bool Is(TokenKind kind)
    {
        return Cur().Kind == kind;
    }


    internal static string Abbreviate(string src)
    {
        return src.Length > 200 ? src[0..200] + "..." : src;
    }

    private string Where(XPathToken tok)
    {
        return " at offset " + tok.Pos + " in '" + Abbreviate(this.src) + "'";
    }


    private XPathException Error(string code, string msg, XPathToken tok)
    {
        return XPathException.Of(code, msg + Where(tok)).SetExpressionPosition(this.src, tok.Pos);
    }


    private XPathException SyntaxImpl(string msg, XPathToken tok)
    {
        return XPathException.Syntax(msg + Where(tok)).SetExpressionPosition(this.src, tok.Pos);
    }


    private XPathException Unexpected(string expected)
    {
        var tok = Cur();
        return SyntaxImpl("Unexpected " +
            (tok.Kind == TokenKind.Eof ? "" : "'") +
            tok.DisplayText +
            (tok.Kind == TokenKind.Eof ? "" : "'") +
            ", expected " +
            expected, tok);
    }

    /// <summary>Consume the current token if it has the given kind.</summary>
    private XPathToken Expect(TokenKind kind, string what)
    {
        if (Cur().Kind != kind)
            throw Unexpected(what);
        return Next();
    }

    /// <summary>
    /// Consume the current token if it is the given unprefixed name. Keywords are not reserved in
    /// XPath, so a keyword is an NCName in the right place.
    /// </summary>
    private void ExpectKeyword(string keyword)
    {
        if (!Cur().IsNCName(keyword))
            throw Unexpected("'" + keyword + "'");
        Next();
    }

    /// <summary>
    /// Count one more nesting level. The caller restores the depth when the level is left (in a
    /// <c>finally</c> block).
    /// </summary>
    private void EnterDepth()
    {
        this.depth++;
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        if (this.depth > MaxDepth)
            throw Error(ErrDepth, "Expression nested more than " + MaxDepth + " levels deep", Cur());
    }

    /// <summary>Resolve a NAME or BRACED_NAME token.</summary>
    private XdmQName Resolve(XPathToken tok, string defaultNs)
    {
        if (tok.Kind == TokenKind.BracedName)
            return new XdmQName(tok.Uri!, tok.Text);
        var text = tok.Text;
        var colon = text.IndexOf(':');
        if (colon < 0)
            return new XdmQName(defaultNs, text);
        var prefix = text[0..colon];
        var ns = this.ctx.GetNamespaceUri(prefix);
        if (ns == null || ns.Length == 0)
            throw Error("XPST0081", "The prefix '" + prefix + "' is not bound to a namespace", tok);
        return new XdmQName(ns, text[(colon + 1)..], prefix);
    }


    private string ResolvePrefix(XPathToken tok)
    {
        var ns = this.ctx.GetNamespaceUri(tok.Text);
        if (ns == null || ns.Length == 0)
            throw Error("XPST0081", "The prefix '" + tok.Text + "' is not bound to a namespace", tok);
        return ns;
    }

    /// <summary>
    /// Resolve the name of a function call, named function reference or arrow target; an unprefixed
    /// name is in the default function namespace.
    /// </summary>
    private XdmQName ResolveFunctionName(XPathToken tok)
    {
        if (tok.IsUnprefixedName && ReservedFunctionNames.Contains(tok.Text))
            throw SyntaxImpl("'" + tok.Text + "' is a reserved function name and must be prefixed", tok);
        return Resolve(tok, this.ctx.DefaultFunctionNamespace);
    }

    /// <summary>
    /// Check that the function library of the static context has a function with this name and arity.
    /// <c>fn:concat</c> is variadic and accepted with any arity of at least 2 when the library
    /// knows the name.
    /// </summary>
    private void CheckFunction(XdmQName name, int arity, XPathToken tok)
    {
        var lib = this.ctx.FunctionLibrary;
        if (lib.GetFunction(name, arity) != null)
            return;
        // fn:concat is variadic
        if (name.Equals(FnConcat) && arity >= 2 && lib.ContainsName(name))
            return;
        throw Error("XPST0017", "Unknown function " + name.EQName + "#" + arity, tok);
    }

    /// <summary>
    /// Check a static function call (not a named function reference) like
    /// XPathToken), except that with a fallback error code in
    /// the static context (XSLT 3.0 section 3.9.1) an unknown function outside the standard function
    /// namespace is accepted: the call then raises that error when it is evaluated.
    /// </summary>
    private void CheckFunctionCall(XdmQName name, int arity, XPathToken tok)
    {
        if (this.xPath20Check && !XPath20Functions.IsAllowed(name, arity))
            CheckXPath20("XPST0017", "function " + name.EQName + "#" + arity, tok);
        if (this.ctx.UnknownFunctionErrorCode != null && !XdmConstants.NsFn.Equals(name.NamespaceUri))
            return;
        CheckFunction(name, arity, tok);
    }

    /// <summary>
    /// Consume a variable name (the token after <c>$</c>). An unprefixed name is in no
    /// namespace.
    /// </summary>
    private XdmQName ParseVarName()
    {
        var tok = Cur();
        if (!tok.IsEQName)
            throw Unexpected("a variable name");
        Next();
        return Resolve(tok, "");
    }

    private bool IsVariableInScope(XdmQName name)
    {
        for (var i = this.scope.Count - 1; i >= 0; --i)
            if (this.scope[i].Equals(name))
                return true;
        return this.ctx.IsVariableDeclared(name);
    }

    /// <summary>Remove the given number of innermost variables from the scope.</summary>
    private void PopScope(int count)
    {
        for (var i = 0; i < count; ++i)
            this.scope.RemoveLast();
    }


    private static AtomicType? AtomicTypeOf(XdmQName name)
    {
        if (!XdmConstants.NsXs.Equals(name.NamespaceUri))
            return null;
        return AtomicTypes.GetFromLocalName(name.LocalName);
    }

    private bool IsKnownSchemaType(XdmQName name)
    {
        if (AtomicTypeOf(name) != null ||
            (XdmConstants.NsXs.Equals(name.NamespaceUri) && NonAtomicXsTypes.Contains(name.LocalName)))
            return true;
        var schemaSet = this.ctx.SchemaSet;
        return schemaSet != null && schemaSet.GetTypeDefinition(name) != null;
    }


    private IXdmTypeDefinition? GetUserSimpleType(XdmQName name)
    {
        var schemaSet = this.ctx.SchemaSet;
        if (schemaSet == null || XdmConstants.NsXs.Equals(name.NamespaceUri))
            return null;
        var ret = schemaSet.GetTypeDefinition(name);
        return ret == null || ret.IsComplex ? null : ret;
    }


    private static ItemType SchemaAtomicItemType(IXdmTypeDefinition type)
    {
        var builtin = type.BuiltinAtomicType;
        var builtinType = builtin == null ? null : AtomicTypes.GetFromLocalName(builtin.LocalName);
        if (builtinType == null)
            builtinType = AtomicType.AnyAtomicType;
        return ItemType.SchemaAtomic(builtinType.Value, type);
    }

    /// <summary>
    /// The constructor function of a user-defined simple type as a function item (XPath 3.1 section
    /// 3.14.4): an inline function with one <c>xs:anyAtomicType?</c> parameter that casts it to
    /// the type. Its declared return type is that cast target, except for a list type, which gets
    /// none.
    /// </summary>
    private static IExpr GetUserTypeConstructorFunction(IXdmTypeDefinition userType)
    {
        var param = new XdmQName("http://www.w3.org/2005/xqt-errors/phoxtrot/constructor", "arg");
        var result = new SeqType(false, SchemaAtomicItemType(userType), Occurrence.ZeroOrOne, false);
        return new IExpr.InlineFunctionExpr([new IExpr.Param(param, new SeqType(false, ItemType.Atomic(AtomicType.AnyAtomicType), Occurrence.ZeroOrOne, false))], userType.Variety == XdmSimpleVariety.List ? null : result, new IExpr.CastExpr(new IExpr.VarRefExpr(param), result, false));
    }

    /// <summary>
    /// The constructor function of a user-defined simple type of the in-scope schema definitions
    /// (XPath 3.1 section 3.14.4): a call with one argument is a cast to the type; a call whose
    /// argument is the placeholder <c>?</c> is a partial function application (section 3.1.5.1)
    /// and yields the constructor function itself, as
    /// <c>GetUserTypeConstructorFunction</c> builds it.
    /// </summary>
    private IExpr? GetSchemaConstructor(XdmQName name, List<IExpr> args)
    {
        if (args.Count != 1 || this.ctx.SchemaSet == null)
            return null;
        if (this.ctx.FunctionLibrary.GetFunction(name, 1) != null)
            return null;
        var userType = GetUserSimpleType(name);
        if (userType == null)
            return null;
        if (args[0] is IExpr.PlaceholderExpr)
            return GetUserTypeConstructorFunction(userType);
        return new IExpr.CastExpr(args[0], new SeqType(false, SchemaAtomicItemType(userType), Occurrence.ZeroOrOne, false), false);
    }

    private void CheckNotXmlnsNamespace(string ns, XPathToken tok)
    {
        if (NsXmlns.Equals(ns))
            throw Error("XQST0070", "The xmlns namespace URI cannot be used in a name test", tok);
    }

    /// <summary>
    /// Parse the SingleType of a cast or castable expression: a type name and an optional
    /// <c>?</c>. An unprefixed name is resolved against the default element namespace.
    /// <c>xs:IDREFS</c>, <c>xs:NMTOKENS</c> and <c>xs:ENTITIES</c> become their item
    /// type with the list flag set; a name outside the built-in atomic types must be a user-defined
    /// simple type of the in-scope schema.
    /// </summary>
    private SeqType ParseSingleType()
    {
        var tok = Cur();
        if (!tok.IsEQName)
            throw Unexpected("an atomic type name");
        if (PeekKind(1) == TokenKind.Lparen)
            throw SyntaxImpl("A cast target must be an atomic type name, not '" + tok.DisplayText + "()'", tok);
        Next();
        var name = Resolve(tok, this.ctx.DefaultElementNamespace);
        AtomicType? typeType = null;
        var list = false;
        if (XdmConstants.NsXs.Equals(name.NamespaceUri))
        {
            switch (name.LocalName)
            {
                case "NOTATION":
                case "anyAtomicType":
                case "anySimpleType":
                    throw Error("XPST0080", "xs:" +
                                                                                                                                                                                              name.LocalName +
                                                                                                                                                                                                  " is not a valid cast target", tok);
                case "IDREFS":
                    {
                        typeType = AtomicType.IdRef;
                        list = true;
                    }
                    break;
                case "NMTOKENS":
                    {
                        typeType = AtomicType.NmToken;
                        list = true;
                    }
                    break;
                case "ENTITIES":
                    {
                        typeType = AtomicType.Entity;
                        list = true;
                    }
                    break;
                default:
                    typeType = AtomicTypes.GetFromLocalName(name.LocalName);
                    break;
            }
        }
        ItemType? itemType = null;
        if (typeType == null)
        {
            var userType = GetUserSimpleType(name);
            if (userType == null)
                throw Error("XQST0052", "The cast target " + name.EQName + " is not a known simple type", tok);
            itemType = SchemaAtomicItemType(userType);
        }
        else
            itemType = ItemType.Atomic(typeType.Value);
        var occ = Occurrence.One;
        if (Is(TokenKind.Question))
        {
            Next();
            occ = Occurrence.ZeroOrOne;
        }
        return new SeqType(false, itemType, occ, list);
    }

    /// <summary>element(...) / attribute(...) arguments, current token after '('.</summary>
    private NodeTest ParseElementOrAttributeTestBody(bool element)
    {
        var anyName = true;
        XdmQName? name = null;
        XdmQName? typeName = null;
        var nillable = false;
        if (!Is(TokenKind.Rparen))
        {
            var tok = Cur();
            if (tok.Kind == TokenKind.Star)
                Next();
            else
                if (tok.IsEQName)
                {
                    Next();
                    name = Resolve(tok, element ? ctx.DefaultElementNamespace : "");
                    anyName = false;
                }
                else
                    throw Unexpected("a name or '*'");
            if (Is(TokenKind.Comma))
            {
                Next();
                var typeTok = Cur();
                if (!typeTok.IsEQName)
                    throw Unexpected("a type name");
                Next();
                typeName = Resolve(typeTok, this.ctx.DefaultElementNamespace);
                if (!IsKnownSchemaType(typeName))
                    throw Error("XPST0008", "The type " + typeName.EQName + " is not in the in-scope schema types", typeTok);
                if (element && Is(TokenKind.Question))
                {
                    Next();
                    nillable = true;
                }
            }
        }
        var schemaSet = this.ctx.SchemaSet;
        var typeDef = typeName != null &&
            schemaSet != null &&
            !XdmConstants.NsXs.Equals(typeName.NamespaceUri) ? schemaSet.GetTypeDefinition(typeName)
                                                                                                                                                                                              : null;
        return new NodeTest(element ? NodeTestKind.Element : NodeTestKind.Attribute, anyName, false, false, name, typeName, nillable, null, null, null, typeDef);
    }

    /// <summary>Parse a KindTest; the current token is the kind keyword, the next one '('.</summary>
    private NodeTest ParseKindTest()
    {
        var kindTok = Next();
        Expect(TokenKind.Lparen, "'('");
        NodeTest ret;
        switch (kindTok.Text)
        {
            case "node":
                ret = NodeTest.AnyNode;
                break;
            case "text":
                ret = NodeTest.OfKind(NodeTestKind.Text);
                break;
            case "comment":
                ret = NodeTest.OfKind(NodeTestKind.Comment);
                break;
            case "namespace-node":
                CheckXPath20("kind test namespace-node()", kindTok);
                ret = NodeTest.OfKind(NodeTestKind.NamespaceNode);
                break;
            case "processing-instruction":
                {
                    var tok = Cur();
                    XdmQName? target = null;
                    if (tok.Kind == TokenKind.Name)
                    {
                        if (tok.Text.IndexOf(':') >= 0)
                            throw SyntaxImpl("'" + tok.Text + "' is not a valid processing-instruction target", tok);
                        Next();
                        target = new XdmQName(tok.Text);
                    }
                    else
                        if (tok.Kind == TokenKind.String)
                        {
                            Next();
                            var innerTarget = WhitespaceRun().Replace(tok.Text.Trim(' ', '\t', '\r', '\n'), " ");
                            if (!XmlNames.IsNCName(innerTarget))
                                throw Error("XPTY0004", "'" + innerTarget + "' is not a valid processing-instruction target", tok);
                            target = new XdmQName(innerTarget);
                        }
                        else
                            if (tok.Kind != TokenKind.Rparen)
                                throw Unexpected("a processing-instruction target");
                    ret = new NodeTest(NodeTestKind.ProcessingInstruction, target == null, false, false, target, null, false, null);
                    break;
                }
            case "element":
                ret = ParseElementOrAttributeTestBody(true);
                break;
            case "attribute":
                ret = ParseElementOrAttributeTestBody(false);
                break;
            case "schema-element":
            case "schema-attribute":
                {
                    var element = kindTok.Text.Equals("schema-element");
                    var tok = Cur();
                    if (!tok.IsEQName)
                        throw Unexpected("a declaration name");
                    Next();
                    var name = Resolve(tok, element ? ctx.DefaultElementNamespace : "");
                    var schemaSet = this.ctx.SchemaSet;
                    var elementDecl = schemaSet != null && element ? schemaSet.GetElementDeclaration(name)
                                                                                                                                                                          : null;
                    var attrDecl = schemaSet != null && !element ? schemaSet
                        .GetAttributeDeclaration(name)
                                                                                                                                                                          : null;
                    if (elementDecl == null && attrDecl == null)
                        throw Error("XPST0008", kindTok.Text + "(" + name.EQName + ") names no declaration in the in-scope schema", tok);
                    ret = new NodeTest(element ? NodeTestKind.SchemaElement : NodeTestKind.SchemaAttribute, false, false, false, name, null, false, null, elementDecl, attrDecl, null);
                    break;
                }
            case "document-node":
                {
                    NodeTest? inner = null;
                    if (!Is(TokenKind.Rparen))
                    {
                        var tok = Cur();
                        if (!(tok.IsNCName("element") || tok.IsNCName("schema-element")) || PeekKind(1) != TokenKind.Lparen)
                            throw Unexpected("element() or schema-element()");
                        inner = ParseKindTest();
                    }
                    ret = new NodeTest(NodeTestKind.Document, false, false, false, null, null, false, inner);
                    break;
                }
            default:
                throw SyntaxImpl("Unknown kind test '" + kindTok.Text + "'", kindTok);
        }
        Expect(TokenKind.Rparen, "')'");
        return ret;
    }

    /// <summary>
    /// Parse a FunctionTest; the current token is <c>function</c>, the next one <c>(</c>.
    /// <c>function(*)</c> is the any-function test, otherwise the parameter types,
    /// <c>as</c> and the return type follow (XPath 3.1 section 2.5.5.7).
    /// </summary>
    private ItemType ParseFunctionTest()
    {
        Next();
        Expect(TokenKind.Lparen, "'('");
        if (Is(TokenKind.Star))
        {
            Next();
            Expect(TokenKind.Rparen, "')'");
            return new ItemType(ItemType.ItemKind.Function, null, null, true, null, null, null, null);
        }

        List<SeqType> @params = new();
        if (!Is(TokenKind.Rparen))
            while (true)
            {
                @params.Add(ParseSequenceType());
                if (!Is(TokenKind.Comma))
                    break;
                Next();
            }
        Expect(TokenKind.Rparen, "')' or ','");
        ExpectKeyword("as");
        var @return = ParseSequenceType();
        return new ItemType(ItemType.ItemKind.Function, null, null, false, @params, @return, null, null);
    }

    /// <summary>
    /// Consume the name of a built-in atomic type; an unprefixed name is resolved against the default
    /// element namespace.
    /// </summary>
    private AtomicType ParseAtomicTypeName()
    {
        var tok = Cur();
        if (!tok.IsEQName)
            throw Unexpected("an atomic type name");

        Next();
        var name = Resolve(tok, this.ctx.DefaultElementNamespace);
        var typeType = AtomicTypeOf(name);
        if (typeType == null)
            throw Error("XPST0051", name.EQName + " is not a known atomic type", tok);
        return typeType.Value;
    }

    /// <summary>
    /// Parse a MapTest; the current token is <c>map</c>, the next one <c>(</c>:
    /// <c>map(*)</c> or <c>map(K, V)</c> with a built-in atomic key type K and a sequence
    /// type V.
    /// </summary>
    private ItemType ParseMapTest()
    {
        Next();
        Expect(TokenKind.Lparen, "'('");
        if (Is(TokenKind.Star))
        {
            Next();
            Expect(TokenKind.Rparen, "')'");
            return new ItemType(ItemType.ItemKind.Map, null, null, true, null, null, null, null);
        }

        var key = ParseAtomicTypeName();
        Expect(TokenKind.Comma, "','");
        var value = ParseSequenceType();
        Expect(TokenKind.Rparen, "')'");
        return new ItemType(ItemType.ItemKind.Map, null, null, false, null, null, key, value);
    }

    /// <summary>
    /// Parse an ArrayTest; the current token is <c>array</c>, the next one <c>(</c>:
    /// <c>array(*)</c> or <c>array(T)</c> with a member sequence type T.
    /// </summary>
    private ItemType ParseArrayTest()
    {
        Next();
        Expect(TokenKind.Lparen, "'('");
        if (Is(TokenKind.Star))
        {
            Next();
            Expect(TokenKind.Rparen, "')'");
            return new ItemType(ItemType.ItemKind.Array, null, null, true, null, null, null, null);
        }
        var member = ParseSequenceType();
        Expect(TokenKind.Rparen, "')'");
        return new ItemType(ItemType.ItemKind.Array, null, null, false, null, null, null, member);
    }

    /// <summary>
    /// Parse an ItemType (XPath 3.1 section 2.5.4): a parenthesised item type, <c>item()</c>, a
    /// kind test, a function, map or array test, or an atomic or union type name. A type name is first
    /// looked up as a user-defined non-list simple type of the in-scope schema (only if there is a
    /// schema set and the name is no built-in atomic type), else it must be a built-in atomic type.
    /// </summary>
    private ItemType ParseItemTypeInner()
    {
        var tok = Cur();
        if (tok.Kind == TokenKind.Lparen)
        {
            Next();
            var ret = ParseItemType();
            Expect(TokenKind.Rparen, "')'");
            return ret;
        }

        if (tok.IsUnprefixedName && PeekKind(1) == TokenKind.Lparen)
        {
            var nameText = tok.Text;
            if (nameText.Equals("item"))
            {
                Next();
                Next();
                Expect(TokenKind.Rparen, "')'");
                return ItemType.Item;
            }
            if (KindTestNames.Contains(nameText))
                return ItemType.Node(ParseKindTest());
            if (nameText.Equals("function"))
            {
                CheckXPath20("function test", tok);
                return ParseFunctionTest();
            }
            if (nameText.Equals("map"))
            {
                CheckXPath20("map test", tok);
                return ParseMapTest();
            }
            if (nameText.Equals("array"))
            {
                CheckXPath20("array test", tok);
                return ParseArrayTest();
            }
        }

        if (tok.IsEQName && PeekKind(1) == TokenKind.Lparen)
            throw SyntaxImpl("'" + tok.DisplayText + "()' is not an item type", tok);

        if (tok.IsEQName)
        {
            if (this.ctx.SchemaSet != null)
            {
                var name = Resolve(tok, this.ctx.DefaultElementNamespace);
                if (AtomicTypeOf(name) == null)
                {
                    var userType = GetUserSimpleType(name);
                    if (userType != null && userType.Variety != XdmSimpleVariety.List)
                    {
                        Next();
                        return SchemaAtomicItemType(userType);
                    }
                }
            }
            return ItemType.Atomic(ParseAtomicTypeName());
        }

        throw Unexpected("an item type");
    }

    /// <summary>
    /// <c>ParseItemTypeInner</c> as one nesting level, so that deeply nested types
    /// (<c>array(array(...))</c>) hit the depth limit.
    /// </summary>
    private ItemType ParseItemType()
    {
        EnterDepth();
        try
        {
            return ParseItemTypeInner();
        }
        finally
        {
            this.depth--;
        }
    }

    /// <summary>
    /// Parse a SequenceType: <c>empty-sequence()</c>, or an item type with an optional
    /// occurrence indicator <c>?</c>, <c>*</c> or <c>+</c>. The indicator is always
    /// taken when present (XPath 3.1 A.1.2 constraint occurrence-indicators).
    /// </summary>
    private SeqType ParseSequenceType()
    {
        if (Cur().IsNCName("empty-sequence") && PeekKind(1) == TokenKind.Lparen)
        {
            Next();
            Next();
            Expect(TokenKind.Rparen, "')'");
            return SeqType.EmptySequence;
        }

        var itemType = ParseItemType();
        var occ = Occurrence.One;
        switch (Cur().Kind)
        {
            case TokenKind.Question:
                Next();
                occ = Occurrence.ZeroOrOne;
                break;
            case TokenKind.Star:
                Next();
                occ = Occurrence.ZeroOrMore;
                break;
            case TokenKind.Plus:
                Next();
                occ = Occurrence.OneOrMore;
                break;
            default:
                break;
        }
        return SeqType.Of(itemType, occ);
    }

    /// <summary>
    /// Parse the NodeTest of an axis step: a wildcard (<c>*</c>, <c>*:local</c>,
    /// <c>prefix:*</c>, <c>Q{uri}*</c>), a kind test, or a name test. An unprefixed name
    /// is in the default element namespace, except on the attribute and namespace axes where it is in
    /// no namespace.
    /// </summary>
    private NodeTest ParseNodeTest(Axis axis)
    {
        var tok = Cur();
        switch (tok.Kind)
        {
            case TokenKind.Star:
                Next();
                return new NodeTest(NodeTestKind.Name, true, false, false, null, null, false, null);
            case TokenKind.LocalWildcard:
                Next();
                return new NodeTest(NodeTestKind.Name, false, true, false, new XdmQName(tok.Text), null, false, null);
            case TokenKind.PrefixWildcard:
                {
                    Next();
                    var ns = ResolvePrefix(tok);
                    CheckNotXmlnsNamespace(ns, tok);
                    return new NodeTest(NodeTestKind.Name, false, false, true, new XdmQName(ns, "*", tok.Text), null, false, null);
                }
            case TokenKind.BracedWildcard:
                Next();
                CheckNotXmlnsNamespace(tok.Uri!, tok);
                return new NodeTest(NodeTestKind.Name, false, false, true, new XdmQName(tok.Uri!, "*"), null, false, null);
            case TokenKind.Name:
                if (tok.IsUnprefixedName && KindTestNames.Contains(tok.Text) && PeekKind(1) == TokenKind.Lparen)
                    return ParseKindTest();
                goto case TokenKind.BracedName;
            case TokenKind.BracedName:
                {
                    Next();
                    var defaultNs = axis == Axis.Attribute || axis == Axis.Namespace ? ""
                        : this.ctx.DefaultElementNamespace;
                    var name = Resolve(tok, defaultNs);
                    CheckNotXmlnsNamespace(name.NamespaceUri, tok);
                    return new NodeTest(NodeTestKind.Name, false, false, false, name, null, false, null);
                }
            default:
                throw Unexpected("an expression");
        }
        throw new System.Diagnostics.UnreachableException();
    }


    private List<IExpr> ParsePredicates()
    {
        List<IExpr> ret = new();
        while (Is(TokenKind.Lbracket))
        {
            Next();
            ret.Add(ParseExpr());
            Expect(TokenKind.Rbracket, "']'");
        }
        return ret;
    }

    /// <summary>Arguments in parentheses, with placeholders.</summary>
    private List<IExpr> ParseArgList()
    {
        Expect(TokenKind.Lparen, "'('");
        List<IExpr> ret = new();
        if (!Is(TokenKind.Rparen))
            while (true)
            {
                if (Is(TokenKind.Question) && (PeekKind(1) == TokenKind.Comma || PeekKind(1) == TokenKind.Rparen))
                {
                    CheckXPath20("argument placeholder '?'", Cur());
                    Next();
                    ret.Add(new IExpr.PlaceholderExpr());
                }
                else
                    ret.Add(ParseExprSingle());
                if (!Is(TokenKind.Comma))
                    break;
                Next();
            }
        Expect(TokenKind.Rparen, "')' or ','");
        return ret;
    }

    /// <summary>The key specifier after '?'; <c>null</c> for the wildcard.</summary>
    private IExpr? ParseLookupKey()
    {
        var tok = Cur();
        switch (tok.Kind)
        {
            case TokenKind.Name:
                if (tok.Text.IndexOf(':') >= 0)
                    throw SyntaxImpl("A lookup key must be an NCName, got '" + tok.Text + "'", tok);
                Next();
                return new IExpr.LiteralExpr(XdmAtomic.String(tok.Text));
            case TokenKind.Integer:
                Next();
                return new IExpr.LiteralExpr(XdmAtomic.Integer(BigInteger.Parse(tok.Text, CultureInfo.InvariantCulture)));
            case TokenKind.Lparen:
                Next();
                if (Is(TokenKind.Rparen))
                {
                    Next();
                    return new IExpr.SequenceExpr(new());
                }
                var ret = ParseExpr();
                Expect(TokenKind.Rparen, "')'");
                return ret;
            case TokenKind.Star:
                Next();
                return null;
            default:
                throw Unexpected("a lookup key (NCName, integer, parenthesised expression or '*')");
        }
    }

    /// <summary>
    /// Parse a map constructor <c>map { k : v, ... }</c>; the current token is <c>map</c>.
    /// Keys and values are kept in two parallel lists in source order; duplicate keys are a dynamic
    /// error and not checked here.
    /// </summary>
    private IExpr ParseMapConstructor()
    {
        Next();
        Expect(TokenKind.Lbrace, "'{'");
        List<IExpr> keys = new();
        List<IExpr> values = new();
        if (!Is(TokenKind.Rbrace))
            while (true)
            {
                keys.Add(ParseExprSingle());
                Expect(TokenKind.Colon, "':' in map constructor entry");
                values.Add(ParseExprSingle());
                if (!Is(TokenKind.Comma))
                    break;
                Next();
            }
        Expect(TokenKind.Rbrace, "'}' or ','");
        return new IExpr.MapConstructorExpr(keys, values);
    }

    /// <summary>
    /// Parse a square array constructor <c>[a, b,...]</c>; the current token is <c>[</c>.
    /// Every ExprSingle is one member.
    /// </summary>
    private IExpr ParseSquareArray()
    {
        Next();
        List<IExpr> items = new();
        if (!Is(TokenKind.Rbracket))
            while (true)
            {
                items.Add(ParseExprSingle());
                if (!Is(TokenKind.Comma))
                    break;
                Next();
            }
        Expect(TokenKind.Rbracket, "']' or ','");
        return new IExpr.ArrayConstructorExpr(items, false);
    }

    /// <summary>
    /// Parse a curly array constructor <c>array { expr }</c>; the current token is
    /// <c>array</c>. The result holds the enclosed expression (or nothing for
    /// <c>array {}</c>); each item of its value becomes one member at evaluation.
    /// </summary>
    private IExpr ParseCurlyArray()
    {
        Next();
        Expect(TokenKind.Lbrace, "'{'");
        List<IExpr> items = new();
        if (!Is(TokenKind.Rbrace))
            items.Add(ParseExpr());
        Expect(TokenKind.Rbrace, "'}'");
        return new IExpr.ArrayConstructorExpr(items, true);
    }

    /// <summary>
    /// Parse an inline function expression <c>function ($a as T, ...) as R {
    /// body }</c>; the current token is <c>function</c>. Parameter and return types are
    /// optional (<c>null</c> if absent), an empty body is the empty sequence. The parameters are
    /// in scope while the body is parsed.
    /// </summary>
    private IExpr ParseInlineFunction()
    {
        Next();
        Expect(TokenKind.Lparen, "'('");
        List<IExpr.Param> @params = new();
        if (!Is(TokenKind.Rparen))
            while (true)
            {
                Expect(TokenKind.Dollar, "'$'");
                var nameTok = Cur();
                var name = ParseVarName();
                foreach (var prev in @params)
                    if (prev.Name.Equals(name))
                        throw Error("XQST0039", "Duplicate parameter name $" + name.EQName, nameTok);
                SeqType? type = null;
                if (Cur().IsNCName("as"))
                {
                    Next();
                    type = ParseSequenceType();
                }
                @params.Add(new IExpr.Param(name, type));
                if (!Is(TokenKind.Comma))
                    break;
                Next();
            }
        Expect(TokenKind.Rparen, "')' or ','");
        SeqType? returnType = null;
        if (Cur().IsNCName("as"))
        {
            Next();
            returnType = ParseSequenceType();
        }
        Expect(TokenKind.Lbrace, "'{'");
        foreach (var param in @params)
            this.scope.Add(param.Name);
        try
        {
            IExpr body;
            if (Is(TokenKind.Rbrace))
                body = new IExpr.SequenceExpr(new());
            else
                body = ParseExpr();
            Expect(TokenKind.Rbrace, "'}'");
            return new IExpr.InlineFunctionExpr(@params, returnType, body);
        }
        finally
        {
            PopScope(@params.Count);
        }
    }

    /// <summary>
    /// Parse a named function reference <c>name#arity</c>; the current token is the name, the
    /// next one <c>#</c>. With a schema set, an arity of 1 and no library function of that name,
    /// a user-defined simple type of that name yields its constructor function (XPath 3.1 section
    /// 3.14.4), as <c>GetUserTypeConstructorFunction</c> builds it.
    /// </summary>
    private IExpr ParseNamedFunctionRef()
    {
        var nameTok = Next();
        Next();
        var arityTok = Expect(TokenKind.Integer, "an integer arity");
        var arity = BigInteger.Parse(arityTok.Text, CultureInfo.InvariantCulture);
        if (arity.GetBitLength() > 31)
            throw Error("FOAR0002", "Function arity " + arityTok.Text + " is out of range", arityTok);
        var name = ResolveFunctionName(nameTok);
        if (arity.IntValue() == 1 &&
            this.ctx.SchemaSet != null &&
            this.ctx.FunctionLibrary.GetFunction(name, 1) == null)
        {
            // The constructor function of a user-defined simple type
            var userType = GetUserSimpleType(name);
            if (userType != null)
                return GetUserTypeConstructorFunction(userType);
        }
        CheckFunction(name, arity.IntValue(), nameTok);
        return new IExpr.NamedFunctionRefExpr(name, arity.IntValue());
    }

    /// <summary>Parse a variable reference; the current token is <c>$</c>.</summary>
    private IExpr ParseVarRef()
    {
        Next();
        var tok = Cur();
        var name = ParseVarName();
        if (!IsVariableInScope(name))
            throw Error("XPST0008", "The variable $" + name.EQName + " is not declared", tok);
        return new IExpr.VarRefExpr(name);
    }

    /// <summary>
    /// Parse a PrimaryExpr (XPath 3.1 section 3.1): a literal, variable reference, parenthesised
    /// expression (<c>()</c> is the empty sequence), context item, square array, unary lookup,
    /// map or curly array constructor, inline function, named function reference or static function
    /// call. A call of a user-defined simple type with one argument becomes a cast, or the constructor
    /// function for a placeholder argument (see List)); every
    /// other call must name a known function.
    /// </summary>
    private IExpr ParsePrimary()
    {
        var tok = Cur();
        switch (tok.Kind)
        {
            case TokenKind.String:
                Next();
                return new IExpr.LiteralExpr(XdmAtomic.String(tok.Text));
            case TokenKind.Integer:
                Next();
                return new IExpr.LiteralExpr(XdmAtomic.Integer(BigInteger.Parse(tok.Text, CultureInfo.InvariantCulture)));
            case TokenKind.Decimal:
                Next();
                return new IExpr.LiteralExpr(XdmAtomic.Decimal(BigDecimal.Parse(tok.Text)));
            case TokenKind.Double:
                Next();
                return new IExpr.LiteralExpr(XdmAtomic.Double(double.Parse(tok.Text, NumberStyles.Float, CultureInfo.InvariantCulture)));
            case TokenKind.Dollar:
                return ParseVarRef();
            case TokenKind.Lparen:
                {
                    Next();
                    if (Is(TokenKind.Rparen))
                    {
                        Next();
                        return new IExpr.SequenceExpr(new());
                    }
                    var ret = ParseExpr();
                    Expect(TokenKind.Rparen, "')'");
                    return ret;
                }
            case TokenKind.Dot:
                Next();
                return new IExpr.ContextItemExpr();
            case TokenKind.Lbracket:
                CheckXPath20("square array constructor", tok);
                return ParseSquareArray();
            case TokenKind.Question:
                CheckXPath20("unary lookup operator '?'", tok);
                Next();
                return new IExpr.LookupExpr(null, ParseLookupKey());
            case TokenKind.Name:
            case TokenKind.BracedName:
                {
                    var nextType = PeekKind(1);
                    if (tok.IsNCName("map") && nextType == TokenKind.Lbrace)
                    {
                        CheckXPath20("map constructor", tok);
                        return ParseMapConstructor();
                    }
                    if (tok.IsNCName("array") && nextType == TokenKind.Lbrace)
                    {
                        CheckXPath20("curly array constructor", tok);
                        return ParseCurlyArray();
                    }
                    if (tok.IsNCName("function") && nextType == TokenKind.Lparen)
                    {
                        CheckXPath20("inline function expression", tok);
                        return ParseInlineFunction();
                    }
                    if (nextType == TokenKind.Hash)
                    {
                        CheckXPath20("named function reference", tok);
                        return ParseNamedFunctionRef();
                    }
                    if (nextType == TokenKind.Lparen)
                    {
                        Next();
                        var name = ResolveFunctionName(tok);
                        var args = ParseArgList();
                        var constructor = GetSchemaConstructor(name, args);
                        if (constructor != null)
                            return constructor;
                        CheckFunctionCall(name, args.Count, tok);
                        return new IExpr.FunctionCallExpr(name, args);
                    }
                    throw Unexpected("a primary expression");
                }
            default:
                throw Unexpected("a primary expression");
        }
    }

    /// <summary>PostfixExpr ::= PrimaryExpr (Predicate | ArgumentList | Lookup)*</summary>
    private IExpr ParsePostfix()
    {
        var ret = ParsePrimary();
        var depthBefore = this.depth;
        try
        {
            List<IExpr>? preds = null;
            while (true)
            {
                var kind = Cur().Kind;
                if (kind == TokenKind.Lbracket)
                {
                    if (preds == null)
                        preds = new();
                    Next();
                    preds.Add(ParseExpr());
                    Expect(TokenKind.Rbracket, "']'");
                    continue;
                }
                if (kind != TokenKind.Lparen && kind != TokenKind.Question)
                    break;
                if (preds != null)
                {
                    EnterDepth();
                    ret = new IExpr.FilterExpr(ret, preds);
                    preds = null;
                }
                if (kind == TokenKind.Lparen)
                {
                    CheckXPath20("dynamic function call", Cur());
                    ret = new IExpr.DynamicCallExpr(ret, ParseArgList());
                }
                else
                {
                    CheckXPath20("postfix lookup operator '?'", Cur());
                    Next();
                    ret = new IExpr.LookupExpr(ret, ParseLookupKey());
                }
                // Each postfix operator nests the AST one level deeper
                EnterDepth();
            }
            if (preds != null)
                ret = new IExpr.FilterExpr(ret, preds);
            return ret;
        }
        finally
        {
            this.depth = depthBefore;
        }
    }

    /// <summary>
    /// Decide whether a step starts with a primary expression rather than an axis step. A name
    /// followed by <c>(</c> is a function call unless it is a reserved function name (kind
    /// tests, <c>if</c>, ...); a name otherwise only starts a primary as <c>name#</c>,
    /// <c>map {</c>, <c>array {</c> or <c>function (</c>.
    /// </summary>
    private bool StartsPrimary()
    {
        var tok = Cur();
        switch (tok.Kind)
        {
            case TokenKind.Dollar:
            case TokenKind.String:
            case TokenKind.Integer:
            case TokenKind.Decimal:
            case TokenKind.Double:
            case TokenKind.Lparen:
            case TokenKind.Lbracket:
            case TokenKind.Dot:
            case TokenKind.Question:
                return true;
            case TokenKind.Name:
            case TokenKind.BracedName:
                {
                    var nextType = PeekKind(1);
                    if (nextType == TokenKind.Hash)
                        return true;
                    if ((tok.IsNCName("map") || tok.IsNCName("array")) && nextType == TokenKind.Lbrace)
                        return true;
                    if (tok.IsNCName("function") && nextType == TokenKind.Lparen)
                        return true;
                    if (nextType == TokenKind.Lparen)
                        return !(tok.IsUnprefixedName && ReservedFunctionNames.Contains(tok.Text));
                    return false;
                }
            default:
                return false;
        }
    }

    private bool StartsRelativePath()
    {
        return (Cur().Kind) switch
        {
            TokenKind.Name or TokenKind.BracedName or TokenKind.Star or TokenKind.PrefixWildcard or TokenKind.LocalWildcard or TokenKind.BracedWildcard or TokenKind.At or TokenKind.Dot or TokenKind.Dotdot or TokenKind.Dollar or TokenKind.String or TokenKind.Integer or TokenKind.Decimal or TokenKind.Double or TokenKind.Lparen or TokenKind.Lbracket or TokenKind.Question => true,
            _ => false,
        };
    }


    private static StepExpr DescendantOrSelfStep()
    {
        return new StepExpr(Axis.DescendantOrSelf, true, NodeTest.AnyNode, new(), null);
    }

    /// <summary>
    /// <c>A//B[p]</c> is <c>A/descendant-or-self::node()/child::B[p]</c>, where the
    /// context position and size of <c>p</c> count B among the children of each intermediate
    /// node, but in <c>descendant::B[p]</c> among all descendants of A. The two are equivalent
    /// when every predicate is focus-free and non-numeric (a number is read as a position), which is
    /// what this checks.
    /// </summary>
    private static StepExpr FuseSlashSlash(StepExpr next)
    {
        var descendantOrSelf = DescendantOrSelfStep();
        if (next.Postfix != null || next.Axis != Axis.Child)
            return descendantOrSelf;
        foreach (var predicate in next.Predicates)
            if (!ExprWalker.IsFocusFreeBoolean(predicate))
                return descendantOrSelf;
        var fused = new StepExpr(Axis.Descendant, true, next.Test, next.Predicates, null);
        return new StepExpr(descendantOrSelf.Axis, descendantOrSelf.AxisExplicit, descendantOrSelf.Test, descendantOrSelf.Predicates, null, fused);
    }

    /// <summary>StepExpr ::= PostfixExpr | AxisStep</summary>
    private StepExpr ParseStep()
    {
        var tok = Cur();
        if (tok.Kind == TokenKind.Dotdot)
        {
            Next();
            return new StepExpr(Axis.Parent, true, NodeTest.AnyNode, ParsePredicates(), null);
        }
        if (tok.Kind == TokenKind.At)
        {
            Next();
            var innerTest = ParseNodeTest(Axis.Attribute);
            return new StepExpr(Axis.Attribute, true, innerTest, ParsePredicates(), null);
        }
        if (tok.Kind == TokenKind.Name && PeekKind(1) == TokenKind.Coloncolon)
        {
            var innerAxis = tok.Text.IndexOf(':') < 0 ? Axes.GetFromName(tok.Text) : null;
            if (innerAxis == null)
                throw SyntaxImpl("Unknown axis '" + tok.Text + "'", tok);
            Next();
            Next();
            var innerTest = ParseNodeTest(innerAxis.Value);
            return new StepExpr(innerAxis, true, innerTest, ParsePredicates(), null);
        }
        if (StartsPrimary())
            return new StepExpr(null, false, null, new(), ParsePostfix());

        var test = ParseNodeTest(Axis.Child);
        // Abbreviated syntax: attribute() and schema-attribute() select on the
        // attribute axis, namespace-node() on the namespace axis
        var axis = Axis.Child;
        if (test.Kind == NodeTestKind.Attribute || test.Kind == NodeTestKind.SchemaAttribute)
            axis = Axis.Attribute;
        else
            if (test.Kind == NodeTestKind.NamespaceNode)
                axis = Axis.Namespace;
        return new StepExpr(axis, false, test, ParsePredicates(), null);
    }

    /// <summary>
    /// Parse the continuation <c>("/" | "//") StepExpr</c> as long as it repeats and append the
    /// steps. <c>//</c> adds the <c>descendant-or-self::node()</c> step (possibly carrying
    /// a fused step, see <c>FuseSlashSlash</c>) followed by the next step itself.
    /// </summary>
    private void ParseRelativeSteps(List<StepExpr> steps)
    {
        while (true)
        {
            var kind = Cur().Kind;
            if (kind == TokenKind.Slash)
            {
                Next();
                steps.Add(ParseStep());
            }
            else
                if (kind == TokenKind.Slashslash)
                {
                    Next();
                    var next = ParseStep();
                    steps.Add(FuseSlashSlash(next));
                    steps.Add(next);
                }
                else
                    return;
        }
    }

    /// <summary>
    /// Parse a PathExpr (XPath 3.1 section 3.3). A leading <c>/</c> or <c>//</c> makes an
    /// absolute path without a start expression. A relative path whose first step is a primary
    /// expression has it as start expression and the following steps as steps; if no <c>/</c>
    /// follows, the primary expression is returned on its own, not wrapped in a path.
    /// </summary>
    private IExpr ParsePath()
    {
        var kind = Cur().Kind;
        List<StepExpr> steps = new();
        if (kind == TokenKind.Slash)
        {
            Next();
            // A lone "/" unless the next token can start a relative path
            // (XPath 3.1 A.1.2 leading-lone-slash)
            if (StartsRelativePath())
            {
                steps.Add(ParseStep());
                ParseRelativeSteps(steps);
            }
            return new IExpr.PathExpr(null, true, steps);
        }
        if (kind == TokenKind.Slashslash)
        {
            Next();
            var innerNext = ParseStep();
            steps.Add(FuseSlashSlash(innerNext));
            steps.Add(innerNext);
            ParseRelativeSteps(steps);
            return new IExpr.PathExpr(null, true, steps);
        }
        var first = ParseStep();
        var next = Cur().Kind;
        var more = next == TokenKind.Slash || next == TokenKind.Slashslash;
        if (first.Postfix != null)
        {
            if (!more)
                return first.Postfix;
            ParseRelativeSteps(steps);
            return new IExpr.PathExpr(first.Postfix, false, steps);
        }
        steps.Add(first);
        ParseRelativeSteps(steps);
        return new IExpr.PathExpr(null, false, steps);
    }

    /// <summary>
    /// Parse a SimpleMapExpr <c>a ! b ! c</c> (XPath 3.1 section 3.15); a single path is
    /// returned unwrapped.
    /// </summary>
    private IExpr ParseSimpleMap()
    {
        var first = ParsePath();
        if (!Is(TokenKind.Bang))
            return first;
        List<IExpr> steps = [first];
        while (Is(TokenKind.Bang))
        {
            CheckXPath20("simple map operator '!'", Next());
            steps.Add(ParsePath());
        }
        return new IExpr.SimpleMapExpr(steps);
    }


    private static List<IExpr> Prepend(IExpr first, List<IExpr> rest)
    {
        List<IExpr> ret = new(rest.Count + 1);
        ret.Add(first);
        ret.AddRange(rest);
        return ret;
    }

    /// <summary>
    /// Parse the part after one <c>=&gt;</c> (XPath 3.1 section 3.16): a function name, a
    /// variable reference or a parenthesised expression, followed by an argument list. The base
    /// expression becomes the first argument. With a name it is a static call (or a cast for the
    /// constructor of a user-defined simple type), checked like any other; otherwise it is a dynamic
    /// call.
    /// </summary>
    private IExpr ParseArrowStep(IExpr @base)
    {
        var tok = Cur();
        if (tok.IsEQName)
        {
            Next();
            var name = ResolveFunctionName(tok);
            var args = Prepend(@base, ParseArgList());
            var constructor = GetSchemaConstructor(name, args);
            if (constructor != null)
                return constructor;
            CheckFunctionCall(name, args.Count, tok);
            return new IExpr.FunctionCallExpr(name, args);
        }
        IExpr func;
        if (tok.Kind == TokenKind.Dollar)
            func = ParseVarRef();
        else
            if (tok.Kind == TokenKind.Lparen)
            {
                Next();
                if (Is(TokenKind.Rparen))
                    func = new IExpr.SequenceExpr(new());
                else
                    func = ParseExpr();
                Expect(TokenKind.Rparen, "')'");
            }
            else
                throw Unexpected("a function name, variable reference or parenthesised expression after '=>'");
        return new IExpr.DynamicCallExpr(func, Prepend(@base, ParseArgList()));
    }

    /// <summary>
    /// Consume a two-word keyword such as <c>cast as</c> or <c>instance of</c> if the
    /// current token is its first word.
    /// </summary>
    private bool IsKeywordPair(string firstText, string second)
    {
        if (!Cur().IsNCName(firstText))
            return false;
        if (!Peek(1).IsNCName(second))
            throw SyntaxImpl("Expected '" + second + "' after '" + firstText + "'", Peek(1));
        Next();
        Next();
        return true;
    }

    /// <summary>UnaryExpr, ArrowExpr, CastExpr, CastableExpr, TreatExpr and InstanceofExpr in one method.</summary>
    private IExpr ParseOperand()
    {
        var signed = false;
        var negate = false;
        while (Is(TokenKind.Minus) || Is(TokenKind.Plus))
        {
            if (Is(TokenKind.Minus))
                negate = !negate;
            signed = true;
            Next();
        }
        var ret = ParseSimpleMap();
        if (signed)
            ret = new IExpr.UnaryExpr(negate, ret);
        var depthBefore = this.depth;
        try
        {
            while (Is(TokenKind.Arrow))
            {
                CheckXPath20("arrow operator '=>'", Next());
                ret = ParseArrowStep(ret);
                EnterDepth();
            }
            if (IsKeywordPair("cast", "as"))
                ret = new IExpr.CastExpr(ret, ParseSingleType(), false);
            if (IsKeywordPair("castable", "as"))
                ret = new IExpr.CastExpr(ret, ParseSingleType(), true);
            if (IsKeywordPair("treat", "as"))
                ret = new IExpr.TreatExpr(ret, ParseSequenceType());
            if (IsKeywordPair("instance", "of"))
                ret = new IExpr.InstanceOfExpr(ret, ParseSequenceType());
            return ret;
        }
        finally
        {
            this.depth = depthBefore;
        }
    }


    private Op? PeekBinaryOp()
    {
        var tok = Cur();
        return (tok.Kind) switch
        {
            TokenKind.Eq => Op.GeneralEq,
            TokenKind.Ne => Op.GeneralNe,
            TokenKind.Lt => Op.GeneralLt,
            TokenKind.Le => Op.GeneralLe,
            TokenKind.Gt => Op.GeneralGt,
            TokenKind.Ge => Op.GeneralGe,
            TokenKind.Precedes => Op.NodePrecedes,
            TokenKind.Follows => Op.NodeFollows,
            TokenKind.Concat => Op.Concat,
            TokenKind.Plus => Op.Add,
            TokenKind.Minus => Op.Subtract,
            TokenKind.Star => Op.Multiply,
            TokenKind.Pipe => Op.Union,
            TokenKind.Name => (tok.Text) switch
            {
                "or" => Op.Or,
                "and" => Op.And,
                "eq" => Op.ValueEq,
                "ne" => Op.ValueNe,
                "lt" => Op.ValueLt,
                "le" => Op.ValueLe,
                "gt" => Op.ValueGt,
                "ge" => Op.ValueGe,
                "is" => Op.NodeIs,
                "to" => Op.To,
                "div" => Op.Divide,
                "idiv" => Op.IntegerDivide,
                "mod" => Op.Modulo,
                "union" => Op.Union,
                "intersect" => Op.Intersect,
                "except" => Op.Except,
                _ => null,
            },
            _ => null,
        };
    }

    /// <summary>
    /// Build the AST node of one binary operation. A chain <c>a || b ||
    /// c</c> becomes one IExpr.StringConcatExpr with all parts: a left operand is flattened
    /// only if it was built by this same chain (it is in the own-concats set), never a parenthesised
    /// one.
    /// </summary>
    private static IExpr Build(Op op, IExpr left, IExpr right, HashSet<IExpr> ownConcats)
    {
        switch (op)
        {
            case Op.Or: return new IExpr.BinaryExpr(BinaryOp.Or, left, right);
            case Op.And: return new IExpr.BinaryExpr(BinaryOp.And, left, right);
            case Op.Add: return new IExpr.BinaryExpr(BinaryOp.Add, left, right);
            case Op.Subtract: return new IExpr.BinaryExpr(BinaryOp.Subtract, left, right);
            case Op.Multiply: return new IExpr.BinaryExpr(BinaryOp.Multiply, left, right);
            case Op.Divide: return new IExpr.BinaryExpr(BinaryOp.Divide, left, right);
            case Op.IntegerDivide: return new IExpr.BinaryExpr(BinaryOp.IntegerDivide, left, right);
            case Op.Modulo: return new IExpr.BinaryExpr(BinaryOp.Modulo, left, right);
            case Op.Union: return new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, left, right);
            case Op.Intersect: return new IExpr.SetExpr(IExpr.SetExpr.SetOp.Intersect, left, right);
            case Op.Except: return new IExpr.SetExpr(IExpr.SetExpr.SetOp.Except, left, right);
            case Op.To: return new IExpr.RangeExpr(left, right);
            case Op.Concat:
                {
                    List<IExpr> parts = new();
                    if (left is IExpr.StringConcatExpr concat && ownConcats.Contains(left))
                        parts.AddRange(concat.Parts);
                    else
                        parts.Add(left);
                    parts.Add(right);
                    IExpr ret = new IExpr.StringConcatExpr(parts);
                    ownConcats.Add(ret);
                    return ret;
                }
            default: return new IExpr.ComparisonExpr(Enum.Parse<ComparisonOp>(op.ToString()), left, right);
        }
    }

    /// <summary>Replace the two topmost operands by the node built with the topmost operator, which is removed.</summary>
    private static void Reduce(List<IExpr> operands, List<Op> ops, HashSet<IExpr> ownConcats)
    {
        var op = ops.RemoveLast();
        var right = operands.RemoveLast();
        var left = operands.RemoveLast();
        operands.Add(Build(op, left, right, ownConcats));
    }

    /// <summary>OrExpr down to IntersectExceptExpr with operator precedence.</summary>
    private IExpr? ParseBinary()
    {
        var first = ParseOperand();
        var op = PeekBinaryOp();
        if (op == null)
            return first;
        List<IExpr> operands = [first];
        List<Op> ops = new();
        HashSet<IExpr> ownConcats = new(ReferenceEqualityComparer.Instance);
        var depthBefore = this.depth;
        try
        {
            while (op != null)
            {
                var opTok = Next();
                if (op == Op.Concat)
                    CheckXPath20("string concatenation operator '||'", opTok);
                while (ops.Count != 0 && Precedence(ops[^1]) >= Precedence(op.Value))
                {
                    if (Precedence(ops[^1]) == Precedence(op.Value) && IsNonAssociative(op.Value))
                        throw SyntaxImpl("Operator '" + opTok.Text + "' cannot be chained without parentheses", opTok);
                    Reduce(operands, ops, ownConcats);
                }
                ops.Add(op.Value);
                operands.Add(ParseOperand());
                // Each operator of a chain may nest the AST one level deeper
                EnterDepth();
                op = PeekBinaryOp();
            }
            while (ops.Count != 0)
                Reduce(operands, ops, ownConcats);
            return operands.Count == 0 ? null : operands[0];
        }
        finally
        {
            this.depth = depthBefore;
        }
    }

    /// <summary>
    /// Parse the comma-separated bindings <c>$x in E</c> (or <c>$x := E</c> for let) and
    /// add them to the list. Each variable is pushed onto the scope right after its own expression, so
    /// it is visible in the following bindings and the body but not in its own expression. The caller
    /// pops as many variables as bindings were added, also on an error.
    /// </summary>
    private void ParseBindings(List<IExpr.Binding> bindings, bool let)
    {
        while (true)
        {
            Expect(TokenKind.Dollar, "'$'");
            var name = ParseVarName();
            if (let)
                Expect(TokenKind.Assign, "':='");
            else
                ExpectKeyword("in");
            var expr = ParseExprSingle();
            bindings.Add(new IExpr.Binding(name, null, expr));
            // The variable is in scope for the following bindings and the body
            this.scope.Add(name);
            if (!Is(TokenKind.Comma))
                break;
            Next();
        }
    }

    /// <summary>
    /// Parse a for, let, some or every expression (XPath 3.1 sections 3.9, 3.10 and 3.13); the current
    /// token is the keyword, the next one <c>$</c>. The body follows <c>return</c>, for
    /// the quantifiers <c>satisfies</c>.
    /// </summary>
    private IExpr ParseForLetQuantified(string keyword)
    {
        if (keyword.Equals("let"))
            CheckXPath20("let expression", Cur());
        Next();
        List<IExpr.Binding> bindings = new();
        try
        {
            ParseBindings(bindings, keyword.Equals("let"));
            ExpectKeyword(keyword.Equals("for") || keyword.Equals("let") ? "return" : "satisfies");
            var body = ParseExprSingle();
            return (keyword) switch
            {
                "for" => new IExpr.ForExpr(bindings, body),
                "let" => new IExpr.LetExpr(bindings, body),
                _ => new IExpr.QuantifiedExpr(keyword.Equals("every"), bindings, body),
            };
        }
        finally
        {
            PopScope(bindings.Count);
        }
    }

    /// <summary>
    /// Parse <c>if (E) then A else B</c> (XPath 3.1 section 3.12); the current token is
    /// <c>if</c>. The else branch is mandatory.
    /// </summary>
    private IExpr ParseIf()
    {
        Next();
        Expect(TokenKind.Lparen, "'('");
        var cond = ParseExpr();
        Expect(TokenKind.Rparen, "')'");
        ExpectKeyword("then");
        var then = ParseExprSingle();
        ExpectKeyword("else");
        var @else = ParseExprSingle();
        return new IExpr.IfExpr(cond, then, @else);
    }

    /// <summary>
    /// Parse an ExprSingle as one nesting level: a for, let, some or every expression if the keyword
    /// is followed by <c>$</c>, an if expression if <c>if</c> is followed by
    /// <c>(</c>, otherwise an OrExpr.
    /// </summary>
    private IExpr ParseExprSingle()
    {
        EnterDepth();
        try
        {
            var tok = Cur();
            if (tok.Kind == TokenKind.Name)
            {
                var nextType = PeekKind(1);
                switch (tok.Text)
                {
                    case "for":
                    case "let":
                    case "some":
                    case "every":
                        if (nextType == TokenKind.Dollar)
                            return ParseForLetQuantified(tok.Text);
                        break;
                    case "if":
                        if (nextType == TokenKind.Lparen)
                            return ParseIf();
                        break;
                    default:
                        break;
                }
            }
            return ParseBinary()!;
        }
        finally
        {
            this.depth--;
        }
    }

    /// <summary>
    /// Parse an Expr: comma-separated ExprSingles as a IExpr.SequenceExpr, a single one
    /// unwrapped.
    /// </summary>
    private IExpr ParseExpr()
    {
        var first = ParseExprSingle();
        if (!Is(TokenKind.Comma))
            return first;
        List<IExpr> items = [first];
        while (Is(TokenKind.Comma))
        {
            Next();
            items.Add(ParseExprSingle());
        }
        return new IExpr.SequenceExpr(items);
    }

    /// <summary>Remember the source text of a pattern operand from a start token to the current position.</summary>
    private void RememberPatternSource(IExpr expr, XPathToken startTok)
    {
        if (this.patternSources != null)
        {
            var end = Is(TokenKind.Eof) ? src.Length : Cur().Pos;
            this.patternSources[expr] = this.src[startTok.Pos..Math.Max(startTok.Pos, end)].Trim();
        }
    }

    /// <summary>
    /// A step of a pattern (StepExprP): a parenthesised pattern with predicates, or an axis step on
    /// one of the forward axes XSLT 3.0 allows in patterns.
    /// </summary>
    private StepExpr ParsePatternStep()
    {
        var tok = Cur();
        switch (tok.Kind)
        {
            case TokenKind.Lparen:
                {
                    CheckXPath20("parenthesised pattern", tok);
                    Next();
                    var inner = ParsePatternUnion();
                    Expect(TokenKind.Rparen, "')'");
                    return new StepExpr(null, false, null, ParsePredicates(), inner);
                }
            case TokenKind.At:
                {
                    Next();
                    var innerTest = ParseNodeTest(Axis.Attribute);
                    return new StepExpr(Axis.Attribute, true, innerTest, ParsePredicates(), null);
                }
            case TokenKind.Name:
            case TokenKind.BracedName:
            case TokenKind.Star:
            case TokenKind.PrefixWildcard:
            case TokenKind.LocalWildcard:
            case TokenKind.BracedWildcard:
                break;
            default:
                throw Unexpected("a pattern step");
        }
        if (tok.Kind == TokenKind.Name && PeekKind(1) == TokenKind.Coloncolon)
        {
            var innerAxis = tok.Text.IndexOf(':') < 0 ? Axes.GetFromName(tok.Text) : null;
            if (innerAxis == null)
                throw SyntaxImpl("Unknown axis '" + tok.Text + "'", tok);
            switch (innerAxis)
            {
                case Axis.Child:
                case Axis.Descendant:
                case Axis.Attribute:
                case Axis.Self:
                case Axis.DescendantOrSelf:
                case Axis.Namespace:
                    break;
                default:
                    throw SyntaxImpl("The axis '" + tok.Text + "' is not allowed in a pattern", tok);
            }
            // XSLT 2.0 patterns know only the child and attribute axes
            if (innerAxis != Axis.Child && innerAxis != Axis.Attribute)
                CheckXPath20("pattern axis '" + tok.Text + "::'", tok);
            Next();
            Next();
            var innerTest = ParseNodeTest(innerAxis.Value);
            return new StepExpr(innerAxis, true, innerTest, ParsePredicates(), null);
        }
        if (tok.IsEQName &&
            PeekKind(1) == TokenKind.Lparen &&
            !(tok.IsUnprefixedName && KindTestNames.Contains(tok.Text)))
            throw SyntaxImpl("A function call is only allowed at the start of a pattern", tok);
        var test = ParseNodeTest(Axis.Child);
        var axis = Axis.Child;
        if (test.Kind == NodeTestKind.Attribute || test.Kind == NodeTestKind.SchemaAttribute)
            axis = Axis.Attribute;
        else
            if (test.Kind == NodeTestKind.NamespaceNode)
                axis = Axis.Namespace;
        return new StepExpr(axis, false, test, ParsePredicates(), null);
    }

    /// <summary>RelativePathExprP continuation: ("/" | "//") StepExprP, repeated.</summary>
    private void ParsePatternRelativeSteps(List<StepExpr> steps)
    {
        while (true)
        {
            var kind = Cur().Kind;
            if (kind == TokenKind.Slash)
            {
                Next();
                steps.Add(ParsePatternStep());
            }
            else
                if (kind == TokenKind.Slashslash)
                {
                    Next();
                    steps.Add(DescendantOrSelfStep());
                    steps.Add(ParsePatternStep());
                }
                else
                    return;
        }
    }

    private bool StartsPatternStep()
    {
        return (Cur().Kind) switch
        {
            TokenKind.Name or TokenKind.BracedName or TokenKind.Star or TokenKind.PrefixWildcard or TokenKind.LocalWildcard or TokenKind.BracedWildcard or TokenKind.At or TokenKind.Lparen => true,
            _ => false,
        };
    }

    /// <summary>
    /// The argument of a FunctionCallP: a variable reference or a literal. The context item is
    /// accepted for <c>root(.)</c>, which the XSLT 3.0 Recommendation uses in its own examples.
    /// </summary>
    private IExpr ParsePatternArgument(bool allowContextItem)
    {
        switch (Cur().Kind)
        {
            case TokenKind.Dollar:
                return ParseVarRef();
            case TokenKind.String:
            case TokenKind.Integer:
            case TokenKind.Decimal:
            case TokenKind.Double:
                return ParsePrimary();
            case TokenKind.Dot:
                if (allowContextItem)
                {
                    Next();
                    return new IExpr.ContextItemExpr();
                }
                throw Unexpected("a variable reference or a literal");
            default:
                throw Unexpected("a variable reference or a literal");
        }
    }

    /// <summary>FunctionCallP: one of doc, id, element-with-id, key, root in the fn namespace.</summary>
    private IExpr ParsePatternFunctionCall()
    {
        var tok = Next();
        var name = ResolveFunctionName(tok);
        var local = name.LocalName;
        if (!XdmConstants.NsFn.Equals(name.NamespaceUri) || !PatternFunctionNames.Contains(local))
            throw SyntaxImpl("The function " + name.EQName + " is not allowed at the start of a pattern", tok);
        var root = local.Equals("root");
        Expect(TokenKind.Lparen, "'('");
        List<IExpr> args = new();
        if (!Is(TokenKind.Rparen))
            while (true)
            {
                args.Add(ParsePatternArgument(root));
                if (!Is(TokenKind.Comma))
                    break;
                Next();
            }
        Expect(TokenKind.Rparen, "')' or ','");
        if (root && args.Count != 0 && !(args.Count == 1 && args[0] is IExpr.ContextItemExpr))
            throw SyntaxImpl("Only root() without arguments is allowed at the start of a pattern", tok);
        // XSLT 2.0 patterns may start with id#1 and key#2 only
        if (!(local.Equals("id") && args.Count == 1) && !(local.Equals("key") && args.Count == 2))
            CheckXPath20("function " + name.EQName + "#" + args.Count + " at the start of a pattern", tok);
        CheckFunction(name, args.Count, tok);
        return new IExpr.FunctionCallExpr(name, args);
    }

    /// <summary>PathExprP: a rooted, absolute or relative path pattern.</summary>
    private IExpr ParsePatternPath()
    {
        var tok = Cur();
        List<StepExpr> steps = new();
        if (tok.Kind == TokenKind.Slash)
        {
            Next();
            // A lone "/" unless a step follows (as in XPath, "/ union /*" is a path)
            if (StartsPatternStep())
            {
                steps.Add(ParsePatternStep());
                ParsePatternRelativeSteps(steps);
            }
            return new IExpr.PathExpr(null, true, steps);
        }
        if (tok.Kind == TokenKind.Slashslash)
        {
            Next();
            steps.Add(DescendantOrSelfStep());
            steps.Add(ParsePatternStep());
            ParsePatternRelativeSteps(steps);
            return new IExpr.PathExpr(null, true, steps);
        }
        var varRef = tok.Kind == TokenKind.Dollar;
        var call = tok.IsEQName &&
            PeekKind(1) == TokenKind.Lparen &&
            !(tok.IsUnprefixedName && KindTestNames.Contains(tok.Text));
        if (varRef)
            CheckXPath20("variable reference at the start of a pattern", tok);
        if (varRef || call)
        {
            var start = varRef ? ParseVarRef() : ParsePatternFunctionCall();
            var preds = ParsePredicates();
            if (preds.Count != 0)
                start = new IExpr.FilterExpr(start, preds);
            ParsePatternRelativeSteps(steps);
            return new IExpr.PathExpr(start, false, steps);
        }
        steps.Add(ParsePatternStep());
        ParsePatternRelativeSteps(steps);
        return new IExpr.PathExpr(null, false, steps);
    }

    /// <summary>IntersectExceptExprP</summary>
    private IExpr ParsePatternIntersectExcept()
    {
        var startTok = Cur();
        var ret = ParsePatternPath();
        var depthBefore = this.depth;
        try
        {
            while (Cur().IsNCName("intersect") || Cur().IsNCName("except"))
            {
                CheckXPath20("'" + Cur().Text + "' in a pattern", Cur());
                var op = Next().Text.Equals("intersect") ? IExpr.SetExpr.SetOp.Intersect
                    : IExpr.SetExpr.SetOp.Except;
                EnterDepth();
                ret = new IExpr.SetExpr(op, ret, ParsePatternPath());
            }
        }
        finally
        {
            this.depth = depthBefore;
        }
        RememberPatternSource(ret, startTok);
        return ret;
    }

    /// <summary>UnionExprP</summary>
    private IExpr ParsePatternUnion()
    {
        EnterDepth();
        var depthBefore = this.depth;
        try
        {
            var ret = ParsePatternIntersectExcept();
            while (Is(TokenKind.Pipe) || Cur().IsNCName("union"))
            {
                var opTok = Next();
                if (opTok.Kind != TokenKind.Pipe)
                    CheckXPath20("'union' in a pattern", opTok);
                EnterDepth();
                ret = new IExpr.SetExpr(IExpr.SetExpr.SetOp.Union, ret, ParsePatternIntersectExcept());
            }
            return ret;
        }
        finally
        {
            this.depth = depthBefore - 1;
        }
    }

    private void ExpectEOF()
    {
        if (!Is(TokenKind.Eof))
            throw Unexpected("end of expression");
    }


    internal IExpr ParseExpression()
    {
        var ret = ParseExpr();
        ExpectEOF();
        return ret;
    }


    internal SeqType ParseSequenceTypeOnly()
    {
        var ret = ParseSequenceType();
        ExpectEOF();
        return ret;
    }


    internal FunctionSignature ParseFunctionSignature()
    {
        Expect(TokenKind.Lparen, "'('");
        List<SeqType> @params = new();
        if (!Is(TokenKind.Rparen))
            while (true)
            {
                @params.Add(ParseSequenceType());
                if (!Is(TokenKind.Comma))
                    break;
                Next();
            }
        Expect(TokenKind.Rparen, "')' or ','");
        ExpectKeyword("as");
        var @return = ParseSequenceType();
        ExpectEOF();
        return new FunctionSignature(@params, @return);
    }

    /// <summary>
    /// Parse an XSLT 3.0 pattern (production Pattern30). A predicate pattern is returned as
    /// IExpr.ContextItemExpr or a IExpr.FilterExpr on it; every other pattern consists
    /// of IExpr.SetExpr nodes over IExpr.PathExpr nodes. A parenthesised pattern is a
    /// step with a postfix, the "//" abbreviation a descendant-or-self::node() step.
    /// </summary>
    internal IExpr ParsePattern(Dictionary<IExpr, string> sources)
    {
        this.patternSources = sources;
        IExpr ret;
        if (Is(TokenKind.Dot))
        {
            CheckXPath20("predicate pattern", Cur());
            var startTok = Next();
            var preds = ParsePredicates();
            ret = preds.Count == 0 ? new IExpr.ContextItemExpr()
                                                            : new IExpr.FilterExpr(new IExpr.ContextItemExpr(), preds);
            ExpectEOF();
            RememberPatternSource(ret, startTok);
        }
        else
        {
            ret = ParsePatternUnion();
            ExpectEOF();
        }
        return ret;
    }

    /// <summary>
    /// Run a parse. If it overflows the caller's stack (possible for deeply nested input on a thread
    /// with a small stack), it is repeated once on a helper thread with a large stack, so the outcome
    /// - an AST or XPDY0130 from the depth limit - does not depend on the caller's stack size.
    /// </summary>
    internal static T RunWithStackGuard<T>(Func<T> parse, string src)
    {
        return RunWithStackGuard(parse, () => CreateDepthError(src));
    }

    /// <summary>
    /// Run a recursive step (a parse, a compilation) as <see cref="RunWithStackGuard{T}(Func{T}, string)"/>
    /// does; a nesting that the large stack cannot take either ends in the error of <paramref name="depthError"/>.
    /// The step must have no side effects, since it may run twice.
    /// </summary>
    internal static T RunWithStackGuard<T>(Func<T> parse, Func<Exception> depthError)
    {
        try
        {
            return parse();
        }
        catch (InsufficientExecutionStackException)
        {
            // fall through to the large stack
        }

        var result = default(T);
        Exception? error = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    result = parse();
                }
                catch (InsufficientExecutionStackException)
                {
                    error = depthError();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            },
            LargeStackSize)
        {
            IsBackground = true,
            Name = "xpath-parser",
        };

        thread.Start();
        thread.Join();

        if (error != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        }

        return result!;
    }

    static XPathException CreateDepthError(string src)
    {
        return XPathException.Of(ErrDepth, "Expression nested too deeply to be parsed: '" + Abbreviate(src) + "'");
    }

    [System.Text.RegularExpressions.GeneratedRegex("[ \\t\\r\\n]+")]
    private static partial System.Text.RegularExpressions.Regex WhitespaceRun();
}
