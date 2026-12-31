// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.XPath;

/// <summary>
/// An error of XPath (phoxtrot XPathException): its code (a local name of the namespace of the errors unless the name says otherwise), its
/// description, the error object of fn:error, and where in the expression it was raised.
/// </summary>
public class XPathException : Exception
{
    /// <summary>The namespace of the standard error codes.</summary>
    public const string ErrorNamespace = "http://www.w3.org/2005/xqt-errors";

    private XdmQName? codeName;

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class.</summary>
    /// <param name="code">The code, e.g. XPTY0004.</param>
    /// <param name="message">The description.</param>
    public XPathException(string code, string message)
        : base(code + ": " + message)
    {
        this.Code = code;
        this.Description = message;
    }

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class.</summary>
    /// <param name="code">The code.</param>
    /// <param name="message">The description.</param>
    /// <param name="cause">The cause.</param>
    public XPathException(string code, string message, Exception? cause)
        : base(code + ": " + message, cause)
    {
        this.Code = code;
        this.Description = message;
    }

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class of fn:error.</summary>
    /// <param name="codeName">The name of the code.</param>
    /// <param name="description">The description.</param>
    /// <param name="errorObject">The error object.</param>
    public XPathException(XdmQName codeName, string? description, XdmSequence? errorObject)
        : base(codeName.LocalName + (string.IsNullOrEmpty(description) ? string.Empty : ": " + description))
    {
        this.Code = codeName.LocalName;
        this.codeName = codeName;
        this.Description = description;
        this.ErrorObject = errorObject;
    }

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class with the code, description and error object of another error.</summary>
    /// <param name="codeName">The name of the code.</param>
    /// <param name="description">The description.</param>
    /// <param name="errorObject">The error object.</param>
    /// <param name="cause">The cause.</param>
    public XPathException(XdmQName codeName, string? description, XdmSequence? errorObject, Exception? cause)
        : base(codeName.LocalName + (string.IsNullOrEmpty(description) ? string.Empty : ": " + description), cause)
    {
        this.Code = codeName.LocalName;
        this.codeName = codeName;
        this.Description = description;
        this.ErrorObject = errorObject;
    }

    /// <summary>Gets the code (the local name).</summary>
    public string Code { get; }

    /// <summary>Gets the name of the code.</summary>
    public XdmQName CodeName => this.codeName ??= new XdmQName(ErrorNamespace, this.Code, "err");

    /// <summary>Gets the description.</summary>
    public string? Description { get; }

    /// <summary>Gets the error object of fn:error.</summary>
    public XdmSequence? ErrorObject { get; }

    /// <summary>Gets the offset in the expression, -1 if not known.</summary>
    public int ExpressionOffset { get; private set; } = -1;

    /// <summary>Gets the line in the expression (1 based), -1 if not known.</summary>
    public int ExpressionLine { get; private set; } = -1;

    /// <summary>Gets the column in the expression (1 based), -1 if not known.</summary>
    public int ExpressionColumn { get; private set; } = -1;

    /// <summary>Gets a value indicating whether the position in the expression is known.</summary>
    public bool HasExpressionPosition => this.ExpressionOffset >= 0;

    /// <summary>A syntax error (XPST0003).</summary>
    /// <param name="message">The description.</param>
    /// <returns>The error.</returns>
    public static XPathException Syntax(string message) => new("XPST0003", message);

    /// <summary>A type error (XPTY0004).</summary>
    /// <param name="message">The description.</param>
    /// <returns>The error.</returns>
    public static XPathException Type(string message) => new("XPTY0004", message);

    /// <summary>An invalid value (FORG0001).</summary>
    /// <param name="message">The description.</param>
    /// <returns>The error.</returns>
    public static XPathException InvalidValue(string message) => new("FORG0001", message);

    /// <summary>No context item (XPDY0002).</summary>
    /// <param name="message">The description.</param>
    /// <returns>The error.</returns>
    public static XPathException NoContext(string message) => new("XPDY0002", message);

    /// <summary>An error of a code.</summary>
    /// <param name="code">The code.</param>
    /// <param name="message">The description.</param>
    /// <returns>The error.</returns>
    public static XPathException Of(string code, string message) => new(code, message);

    /// <summary>Sets where in the expression the error is, unless it is known already.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="offset">The offset.</param>
    /// <returns>This error.</returns>
    public XPathException SetExpressionPosition(string expression, int offset)
    {
        if (this.ExpressionOffset < 0)
        {
            var end = Math.Max(0, Math.Min(offset, expression.Length));
            var line = 1;
            var lineStart = 0;

            for (var i = 0; i < end; i++)
            {
                var c = expression[i];

                if (c == '\n' || (c == '\r' && (i + 1 >= expression.Length || expression[i + 1] != '\n')))
                {
                    line++;
                    lineStart = i + 1;
                }
            }

            this.ExpressionOffset = end;
            this.ExpressionLine = line;
            this.ExpressionColumn = end - lineStart + 1;
        }

        return this;
    }
}
