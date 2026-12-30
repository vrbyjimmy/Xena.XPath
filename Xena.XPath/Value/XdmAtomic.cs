// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Numerics;
using Xena.XPath.Numerics;
using Xena.XPath.Xdm;
using Xena.XPath.Xdm.Schema;

namespace Xena.XPath.Value;

/// <summary>
/// An atomic value (phoxtrot XdmAtomic): its type and its value - a string, a bool, a <see cref="BigInteger"/> (every integer type), a
/// <see cref="BigDecimal"/>, a double, a float, an <see cref="XdmQName"/>, an <see cref="XdmDateTimeValue"/>, an <see cref="XdmDurationValue"/>
/// or a byte array (binary). Schema types of a schema are not supported (no schema-aware processing): the port drops them.
/// </summary>
public sealed class XdmAtomic : IXdmItem
{
    /// <summary>true.</summary>
    public static readonly XdmAtomic True = new(AtomicType.Boolean, true);

    /// <summary>false.</summary>
    public static readonly XdmAtomic False = new(AtomicType.Boolean, false);

    private const int SmallIntegerMin = -128;
    private const int SmallIntegerMax = 127;

    private static readonly XdmAtomic[] SmallIntegers = BuildSmallIntegers();

    private XdmAtomic(AtomicType type, object value, IXdmTypeDefinition? schemaType = null)
    {
        this.Type = type;
        this.Value = value;
        this.SchemaType = schemaType;
    }

    /// <summary>Gets the user-defined schema type of the value, <c>null</c> for a value of a built-in type only.</summary>
    public IXdmTypeDefinition? SchemaType { get; }

    /// <summary>Gets the type.</summary>
    public AtomicType Type { get; }

    /// <summary>Gets the value.</summary>
    public object Value { get; }

    /// <summary>Gets a value indicating whether the value is numeric.</summary>
    public bool IsNumeric => this.Type.IsNumeric;

    /// <summary>Gets a value indicating whether the value is a string, an xs:anyURI or untyped.</summary>
    public bool IsStringLike => this.Type.IsStringFamily || this.Type == AtomicType.AnyUri || this.Type == AtomicType.UntypedAtomic;

    /// <summary>Gets the string value (of the string types).</summary>
    public string StringValue => (string)this.Value;

    /// <summary>Gets the boolean value.</summary>
    public bool BooleanValue => (bool)this.Value;

    /// <summary>Gets the integer value (of the integer types).</summary>
    public BigInteger BigIntegerValue => (BigInteger)this.Value;

    /// <summary>Gets the decimal value.</summary>
    public BigDecimal BigDecimalValue => (BigDecimal)this.Value;

    /// <summary>Gets the lexical form (the canonical one of the type).</summary>
    public string Lexical => AtomicLexical.ToLexical(this);

    /// <summary>Makes an atomic value of a type; the small integers are shared.</summary>
    /// <param name="type">The type.</param>
    /// <param name="value">The value of the kind of the type.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Of(AtomicType type, object value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (type == AtomicType.Integer && value is BigInteger integer && integer >= SmallIntegerMin && integer <= SmallIntegerMax)
        {
            return SmallIntegers[(int)integer - SmallIntegerMin];
        }

        return new XdmAtomic(type, value);
    }

    /// <summary>Makes an xs:string.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic String(string value) => Of(AtomicType.String, value);

    /// <summary>Makes an xs:untypedAtomic.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Untyped(string value) => Of(AtomicType.UntypedAtomic, value);

    /// <summary>Makes an xs:anyURI.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic AnyUri(string value) => Of(AtomicType.AnyUri, value);

    /// <summary>Makes an xs:boolean.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Bool(bool value) => value ? True : False;

    /// <summary>Makes an xs:integer.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Integer(long value)
    {
        if (value is >= SmallIntegerMin and <= SmallIntegerMax)
        {
            return SmallIntegers[(int)value - SmallIntegerMin];
        }

        return new XdmAtomic(AtomicType.Integer, new BigInteger(value));
    }

    /// <summary>Makes an xs:integer.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Integer(BigInteger value) => Of(AtomicType.Integer, value);

    /// <summary>Makes an xs:decimal.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Decimal(BigDecimal value) => Of(AtomicType.Decimal, value);

    /// <summary>Makes an xs:double.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Double(double value) => Of(AtomicType.Double, value);

    /// <summary>Makes an xs:float.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic Float(float value) => Of(AtomicType.Float, value);

    /// <summary>Makes an xs:QName.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The atomic value.</returns>
    public static XdmAtomic QName(XdmQName value) => Of(AtomicType.QName, value);

    /// <summary>Gets the value of a numeric type as a double.</summary>
    /// <returns>The double.</returns>
    public double GetAsDouble()
    {
        return this.Value switch
        {
            double d => d,
            float f => f,
            BigInteger i => (double)i,
            BigDecimal m => m.ToDouble(),
            _ => throw new InvalidOperationException("Not a numeric value: " + this.Type),
        };
    }

    /// <summary>Gets the value with a user-defined schema type.</summary>
    /// <param name="schemaType">The type, <c>null</c> for none.</param>
    /// <returns>The value.</returns>
    public XdmAtomic WithSchemaType(IXdmTypeDefinition? schemaType) => ReferenceEquals(schemaType, this.SchemaType) ? this : new(this.Type, this.Value, schemaType);

    /// <inheritdoc/>
    public override string ToString()
    {
        return this.Type.QualifiedName + "(" + this.Lexical + ")";
    }

    private static XdmAtomic[] BuildSmallIntegers()
    {
        var result = new XdmAtomic[SmallIntegerMax - SmallIntegerMin + 1];

        for (var i = 0; i < result.Length; i++)
        {
            result[i] = new XdmAtomic(AtomicType.Integer, new BigInteger(SmallIntegerMin + i));
        }

        return result;
    }
}
