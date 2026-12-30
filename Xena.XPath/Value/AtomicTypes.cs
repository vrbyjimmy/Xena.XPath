// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Value;

/// <summary>The names, parents and families of the atomic types (the members of phoxtrot EAtomicType).</summary>
public static class AtomicTypes
{
    private static readonly string[] LocalNames =
    [
        "anyAtomicType",
        "untypedAtomic",
        "string",
        "normalizedString",
        "token",
        "language",
        "NMTOKEN",
        "Name",
        "NCName",
        "ID",
        "IDREF",
        "ENTITY",
        "boolean",
        "decimal",
        "integer",
        "nonPositiveInteger",
        "negativeInteger",
        "long",
        "int",
        "short",
        "byte",
        "nonNegativeInteger",
        "unsignedLong",
        "unsignedInt",
        "unsignedShort",
        "unsignedByte",
        "positiveInteger",
        "double",
        "float",
        "dateTime",
        "dateTimeStamp",
        "date",
        "time",
        "duration",
        "yearMonthDuration",
        "dayTimeDuration",
        "gYearMonth",
        "gYear",
        "gMonthDay",
        "gDay",
        "gMonth",
        "hexBinary",
        "base64Binary",
        "anyURI",
        "QName",
        "NOTATION",
        "numeric",
        "error",
    ];

    private static readonly AtomicType?[] Parents =
    [
        null,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.String,
        AtomicType.NormalizedString,
        AtomicType.Token,
        AtomicType.Token,
        AtomicType.Token,
        AtomicType.Name,
        AtomicType.NCName,
        AtomicType.NCName,
        AtomicType.NCName,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.Decimal,
        AtomicType.Integer,
        AtomicType.NonPositiveInteger,
        AtomicType.Integer,
        AtomicType.Long,
        AtomicType.Int,
        AtomicType.Short,
        AtomicType.Integer,
        AtomicType.NonNegativeInteger,
        AtomicType.UnsignedLong,
        AtomicType.UnsignedInt,
        AtomicType.UnsignedShort,
        AtomicType.NonNegativeInteger,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.DateTime,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.Duration,
        AtomicType.Duration,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
        AtomicType.AnyAtomicType,
    ];

    private static readonly Dictionary<string, AtomicType> ByLocalName = BuildByLocalName();
    private static readonly long[] AncestorBits = BuildAncestorBits();
    private static readonly bool[] NumericTypes = BuildNumeric();

    extension(AtomicType type)
    {
        /// <summary>Gets the local name in the namespace of XML Schema.</summary>
        public string LocalName => LocalNames[(int)type];

        /// <summary>Gets the name with the prefix xs.</summary>
        public string QualifiedName => "xs:" + LocalNames[(int)type];

        /// <summary>Gets the type it is derived from, <c>null</c> of xs:anyAtomicType.</summary>
        public AtomicType? Parent => Parents[(int)type];

        /// <summary>Gets whether a numeric type.</summary>
        public bool IsNumeric => NumericTypes[(int)type];

        /// <summary>Gets whether xs:integer or derived.</summary>
        public bool IsIntegerFamily => type.IsDerivedFrom(AtomicType.Integer);

        /// <summary>Gets whether xs:string or derived.</summary>
        public bool IsStringFamily => type.IsDerivedFrom(AtomicType.String);

        /// <summary>Gets whether xs:duration or derived.</summary>
        public bool IsDurationFamily => type.IsDerivedFrom(AtomicType.Duration);

        /// <summary>Gets whether a date/time type (dateTime, date, time and the Gregorian ones).</summary>
        public bool IsDateTimeFamily => type.IsDerivedFrom(AtomicType.DateTime)
                                        || type is AtomicType.Date or AtomicType.Time or AtomicType.GYearMonth or AtomicType.GYear or AtomicType.GMonthDay or AtomicType.GDay or AtomicType.GMonth;

        /// <summary>Gets whether a binary type.</summary>
        public bool IsBinary => type is AtomicType.HexBinary or AtomicType.Base64Binary;

        /// <summary>Gets whether the type is (derived from) another; xs:numeric is the union of double, float and decimal.</summary>
        /// <param name="other">The other type.</param>
        /// <returns>Whether it is.</returns>
        public bool IsDerivedFrom(AtomicType other)
        {
            if (other == AtomicType.Numeric)
            {
                return NumericTypes[(int)type];
            }

            return (AncestorBits[(int)type] & (1L << (int)other)) != 0;
        }
    }

    extension(AtomicType)
    {
        /// <summary>Gets the type of a local name of XML Schema.</summary>
        /// <param name="localName">The name.</param>
        /// <returns>The type, <c>null</c> if none.</returns>
        public static AtomicType? GetFromLocalName(string? localName)
        {
            return localName != null && ByLocalName.TryGetValue(localName, out var type) ? type : null;
        }
    }

    private static Dictionary<string, AtomicType> BuildByLocalName()
    {
        var result = new Dictionary<string, AtomicType>(StringComparer.Ordinal);

        for (var i = 0; i < LocalNames.Length; i++)
        {
            result[LocalNames[i]] = (AtomicType)i;
        }

        return result;
    }

    private static long[] BuildAncestorBits()
    {
        var result = new long[LocalNames.Length];

        for (var i = 0; i < result.Length; i++)
        {
            for (AtomicType? ancestor = (AtomicType)i; ancestor != null; ancestor = Parents[(int)ancestor.Value])
            {
                result[i] |= 1L << (int)ancestor.Value;
            }
        }

        return result;
    }

    private static bool[] BuildNumeric()
    {
        var bits = BuildAncestorBits();
        var decimalBit = 1L << (int)AtomicType.Decimal;
        var result = new bool[bits.Length];

        for (var i = 0; i < result.Length; i++)
        {
            var type = (AtomicType)i;

            result[i] = type is AtomicType.Double or AtomicType.Float || ((bits[i] & decimalBit) != 0 && type != AtomicType.Numeric);
        }

        return result;
    }
}
