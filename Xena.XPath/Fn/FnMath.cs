// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Value;

namespace Xena.XPath.Fn;

/// <summary>
/// Function family: the trigonometric and exponential functions in the math
/// namespace (math:pi, exp, exp10, log, log10, pow, sqrt, sin, cos, tan, asin,
/// acos, atan, atan2). StrictMath is used throughout, so the results do
/// not depend on the platform.
/// </summary>
public sealed class FnMath
{
    private static readonly FnMath Instance = new FnMath();

    private FnMath()
    { }

    /// <summary>Apply a function of one double to the optional first argument.</summary>
    private static XdmSequence Unary(List<XdmSequence> args, Func<double, double> op)
    {
        var arg = args[0];
        if (arg.IsEmpty)
            return XdmSequence.Empty;
        return XdmSequence.Of(XdmAtomic.Double(op(((XdmAtomic)arg[0]).GetAsDouble())));
    }

    /// <summary>
    /// math:pow with the special cases of F&amp;O 3.1 section 4.8.6, which follow
    /// IEEE 754-2008 <c>pow</c> and differ from Math.Pow for a
    /// base of +1 or -1.
    /// </summary>
    internal static double Pow(double x, double y)
    {
        if (y == 0)
            return 1;
        if (x == 1)
            return 1;
        if (x == -1 && double.IsInfinity(y))
            return 1;
        return Math.Pow(x, y);
    }

    /// <summary>
    /// Register the functions of F&amp;O 3.1 section 4.8 in the math namespace:
    /// <c>math:pi()</c> (Math.PI), <c>math:exp</c>,
    /// <c>math:exp10</c> (as double) with base 10),
    /// <c>math:log</c>, <c>math:log10</c>, <c>math:sqrt</c>,
    /// <c>math:sin</c>, <c>math:cos</c>, <c>math:tan</c>,
    /// <c>math:asin</c>, <c>math:acos</c>, <c>math:atan</c>
    /// (all <c>(xs:double?) as xs:double?</c>, empty for an empty
    /// argument), <c>math:pow($x as xs:double?, $y as xs:numeric) as
    /// xs:double?</c> (empty if <c>$x</c> is empty) and
    /// <c>math:atan2($y as xs:double, $x as xs:double) as xs:double</c>.
    /// None of them raises an error; NaN and the infinities follow
    /// StrictMath.
    /// </summary>
    public static void Register(FunctionLibrary lib)
    {
        var ns = FunctionLibrary.NsMath;
        lib.Register(ns, "pi", "() as xs:double", (ctx, args) => XdmSequence.Of(XdmAtomic.Double(Math.PI)));
        lib.Register(ns, "exp", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Exp));
        lib.Register(ns, "exp10", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, d => Pow(10, d)));
        lib.Register(ns, "log", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Log));
        lib.Register(ns, "log10", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Log10));
        lib.Register(ns, "sqrt", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Sqrt));
        lib.Register(ns, "sin", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Sin));
        lib.Register(ns, "cos", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Cos));
        lib.Register(ns, "tan", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Tan));
        lib.Register(ns, "asin", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Asin));
        lib.Register(ns, "acos", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Acos));
        lib.Register(ns, "atan", "(xs:double?) as xs:double?", (ctx, args) => Unary(args, Math.Atan));
        lib.Register(ns, "pow", "(xs:double?, xs:numeric) as xs:double?", (ctx, args) =>
        {
            var xArg = args[0];
            if (xArg.IsEmpty)
                return XdmSequence.Empty;
            var x = ((XdmAtomic)xArg[0]).GetAsDouble();
            var y = ((XdmAtomic)args[1][0]).GetAsDouble();
            return XdmSequence.Of(XdmAtomic.Double(Pow(x, y)));
        });
        lib.Register(ns, "atan2", "(xs:double, xs:double) as xs:double", (ctx, args) =>
        {
            var y = ((XdmAtomic)args[0][0]).GetAsDouble();
            var x = ((XdmAtomic)args[1][0]).GetAsDouble();
            return XdmSequence.Of(XdmAtomic.Double(Math.Atan2(y, x)));
        });
    }
}
