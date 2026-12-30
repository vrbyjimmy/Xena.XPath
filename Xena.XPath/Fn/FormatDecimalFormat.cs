// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Fn;

/// <summary>
/// The properties of a decimal format (XSLT 3.0 <c>xsl:decimal-format</c>,
/// F&amp;O 3.1 section 4.7.1) used by <c>fn:format-number</c>. The
/// character properties are Unicode code points. Instances are immutable; use
/// <c>Builder</c> to create one, e.g. for a named XSLT decimal format, and
/// register it in the static context.
/// </summary>
public sealed class FormatDecimalFormat
{
    /// <summary>The default (unnamed) decimal format.</summary>
    public static readonly FormatDecimalFormat Default = NewBuilder().Build();

    private readonly int decimalSeparator;
    private readonly int groupingSeparator;
    private readonly int exponentSeparator;
    private readonly int percent;
    private readonly int perMille;
    private readonly int zeroDigit;
    private readonly int digit;
    private readonly int patternSeparator;
    private readonly int minusSign;
    private readonly string infinity;
    private readonly string naN;

    /// <summary>Mutable builder, starting with the default values.</summary>
    public sealed class Builder
    {
        internal int decimalSeparator = '.';
        internal int groupingSeparator = ',';
        internal int exponentSeparator = 'e';
        internal int percent = '%';
        internal int perMille = 0x2030;
        internal int zeroDigit = '0';
        internal int digit = '#';
        internal int patternSeparator = ';';
        internal int minusSign = '-';
        internal string infinity = "Infinity";
        internal string naN = "NaN";

        internal Builder()
        { }

        internal Builder(FormatDecimalFormat src)
        {
            this.decimalSeparator = src.decimalSeparator;
            this.groupingSeparator = src.groupingSeparator;
            this.exponentSeparator = src.exponentSeparator;
            this.percent = src.percent;
            this.perMille = src.perMille;
            this.zeroDigit = src.zeroDigit;
            this.digit = src.digit;
            this.patternSeparator = src.patternSeparator;
            this.minusSign = src.minusSign;
            this.infinity = src.infinity;
            this.naN = src.naN;
        }

        /// <summary>Set the decimal separator code point (property <c>decimal-separator</c>, default <c>.</c>).</summary>
        public Builder DecimalSeparator(int n)
        {
            this.decimalSeparator = n;
            return this;
        }

        /// <summary>Set the grouping separator code point (property <c>grouping-separator</c>, default <c>,</c>).</summary>
        public Builder GroupingSeparator(int n)
        {
            this.groupingSeparator = n;
            return this;
        }

        /// <summary>Set the exponent separator code point (property <c>exponent-separator</c>, default <c>e</c>).</summary>
        public Builder ExponentSeparator(int n)
        {
            this.exponentSeparator = n;
            return this;
        }

        /// <summary>Set the percent sign code point (property <c>percent</c>, default <c>%</c>).</summary>
        public Builder Percent(int n)
        {
            this.percent = n;
            return this;
        }

        /// <summary>Set the per-mille sign code point (property <c>per-mille</c>, default U+2030).</summary>
        public Builder PerMille(int n)
        {
            this.perMille = n;
            return this;
        }

        /// <summary>Set the zero digit code point (property <c>zero-digit</c>, default <c>0</c>).</summary>
        public Builder ZeroDigit(int n)
        {
            this.zeroDigit = n;
            return this;
        }

        /// <summary>Set the digit placeholder code point (property <c>digit</c>, default <c>#</c>).</summary>
        public Builder Digit(int n)
        {
            this.digit = n;
            return this;
        }

        /// <summary>Set the pattern separator code point (property <c>pattern-separator</c>, default <c>;</c>).</summary>
        public Builder PatternSeparator(int n)
        {
            this.patternSeparator = n;
            return this;
        }

        /// <summary>Set the minus sign code point (property <c>minus-sign</c>, default <c>-</c>).</summary>
        public Builder MinusSign(int n)
        {
            this.minusSign = n;
            return this;
        }

        /// <summary>Set the string used for infinity (property <c>infinity</c>, default <c>Infinity</c>).</summary>
        public Builder Infinity(string s)
        {
            this.infinity = s ?? throw new ArgumentNullException(nameof(s));
            return this;
        }

        /// <summary>Set the string used for NaN (property <c>NaN</c>, default <c>NaN</c>).</summary>
        public Builder Nan(string s)
        {
            this.naN = s ?? throw new ArgumentNullException(nameof(s));
            return this;
        }

        /// <summary>Create an immutable decimal format from the current values of this builder.</summary>
        public FormatDecimalFormat Build()
        {
            return new FormatDecimalFormat(this);
        }
    }

    private FormatDecimalFormat(Builder builder)
    {
        this.decimalSeparator = builder.decimalSeparator;
        this.groupingSeparator = builder.groupingSeparator;
        this.exponentSeparator = builder.exponentSeparator;
        this.percent = builder.percent;
        this.perMille = builder.perMille;
        this.zeroDigit = builder.zeroDigit;
        this.digit = builder.digit;
        this.patternSeparator = builder.patternSeparator;
        this.minusSign = builder.minusSign;
        this.infinity = builder.infinity;
        this.naN = builder.naN;
    }

    /// <summary>Create a new builder.</summary>
    public static Builder NewBuilder()
    {
        return new Builder();
    }

    /// <summary>Create a builder that starts with the values of this format.</summary>
    public Builder ToBuilder()
    {
        return new Builder(this);
    }

    /// <summary>Get the decimal separator (property <c>decimal-separator</c>).</summary>
    public int DecimalSeparator => this.decimalSeparator;

    /// <summary>Get the grouping separator (property <c>grouping-separator</c>).</summary>
    public int GroupingSeparator => this.groupingSeparator;

    /// <summary>Get the exponent separator (property <c>exponent-separator</c>).</summary>
    public int ExponentSeparator => this.exponentSeparator;

    /// <summary>Get the percent sign (property <c>percent</c>).</summary>
    public int Percent => this.percent;

    /// <summary>Get the per-mille sign (property <c>per-mille</c>).</summary>
    public int PerMille => this.perMille;

    /// <summary>Get the zero digit (property <c>zero-digit</c>).</summary>
    public int ZeroDigit => this.zeroDigit;

    /// <summary>Get the digit placeholder (property <c>digit</c>).</summary>
    public int Digit => this.digit;

    /// <summary>Get the pattern separator (property <c>pattern-separator</c>).</summary>
    public int PatternSeparator => this.patternSeparator;

    /// <summary>Get the minus sign (property <c>minus-sign</c>).</summary>
    public int MinusSign => this.minusSign;

    /// <summary>Get the string used for infinity (property <c>infinity</c>).</summary>
    public string Infinity => this.infinity;

    /// <summary>Get the string used for NaN (property <c>NaN</c>).</summary>
    public string NaN => this.naN;

    /// <summary>Check if a code point is one of the decimal digits of this format.</summary>
    public bool IsDecimalDigit(int c)
    {
        return c >= this.zeroDigit && c <= this.zeroDigit + 9;
    }
}
