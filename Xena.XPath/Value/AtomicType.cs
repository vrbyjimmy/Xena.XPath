// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Value;

/// <summary>The built-in atomic types of XPath 3.1 (phoxtrot EAtomicType); their names, parents and families are in <see cref="AtomicTypes"/>.</summary>
public enum AtomicType
{
    /// <summary>xs:anyAtomicType.</summary>
    AnyAtomicType,

    /// <summary>xs:untypedAtomic.</summary>
    UntypedAtomic,

    /// <summary>xs:string.</summary>
    String,

    /// <summary>xs:normalizedString.</summary>
    NormalizedString,

    /// <summary>xs:token.</summary>
    Token,

    /// <summary>xs:language.</summary>
    Language,

    /// <summary>xs:NMTOKEN.</summary>
    NmToken,

    /// <summary>xs:Name.</summary>
    Name,

    /// <summary>xs:NCName.</summary>
    NCName,

    /// <summary>xs:ID.</summary>
    Id,

    /// <summary>xs:IDREF.</summary>
    IdRef,

    /// <summary>xs:ENTITY.</summary>
    Entity,

    /// <summary>xs:boolean.</summary>
    Boolean,

    /// <summary>xs:decimal.</summary>
    Decimal,

    /// <summary>xs:integer.</summary>
    Integer,

    /// <summary>xs:nonPositiveInteger.</summary>
    NonPositiveInteger,

    /// <summary>xs:negativeInteger.</summary>
    NegativeInteger,

    /// <summary>xs:long.</summary>
    Long,

    /// <summary>xs:int.</summary>
    Int,

    /// <summary>xs:short.</summary>
    Short,

    /// <summary>xs:byte.</summary>
    Byte,

    /// <summary>xs:nonNegativeInteger.</summary>
    NonNegativeInteger,

    /// <summary>xs:unsignedLong.</summary>
    UnsignedLong,

    /// <summary>xs:unsignedInt.</summary>
    UnsignedInt,

    /// <summary>xs:unsignedShort.</summary>
    UnsignedShort,

    /// <summary>xs:unsignedByte.</summary>
    UnsignedByte,

    /// <summary>xs:positiveInteger.</summary>
    PositiveInteger,

    /// <summary>xs:double.</summary>
    Double,

    /// <summary>xs:float.</summary>
    Float,

    /// <summary>xs:dateTime.</summary>
    DateTime,

    /// <summary>xs:dateTimeStamp.</summary>
    DateTimeStamp,

    /// <summary>xs:date.</summary>
    Date,

    /// <summary>xs:time.</summary>
    Time,

    /// <summary>xs:duration.</summary>
    Duration,

    /// <summary>xs:yearMonthDuration.</summary>
    YearMonthDuration,

    /// <summary>xs:dayTimeDuration.</summary>
    DayTimeDuration,

    /// <summary>xs:gYearMonth.</summary>
    GYearMonth,

    /// <summary>xs:gYear.</summary>
    GYear,

    /// <summary>xs:gMonthDay.</summary>
    GMonthDay,

    /// <summary>xs:gDay.</summary>
    GDay,

    /// <summary>xs:gMonth.</summary>
    GMonth,

    /// <summary>xs:hexBinary.</summary>
    HexBinary,

    /// <summary>xs:base64Binary.</summary>
    Base64Binary,

    /// <summary>xs:anyURI.</summary>
    AnyUri,

    /// <summary>xs:QName.</summary>
    QName,

    /// <summary>xs:NOTATION.</summary>
    Notation,

    /// <summary>xs:numeric.</summary>
    Numeric,

    /// <summary>xs:error.</summary>
    Error,
}
