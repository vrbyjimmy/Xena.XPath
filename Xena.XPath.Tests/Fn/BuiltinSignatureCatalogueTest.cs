// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;
using Xena.XPath.Ast;
using Xena.XPath.Context;
using Xena.XPath.Eval;
using Xena.XPath.Parser;
using Xena.XPath.Xdm;
using static Xena.XPath.Fn.FunctionLibrary;
using Xena.XPath.Fn;

namespace Xena.XPath.Tests.Fn;

/// <summary>
/// Checks the declared signature of every built-in function of the fn, math, map and array namespaces against the
/// F&amp;O 3.1 function catalogue (<c>builtin-signatures.txt</c>, one line per arity, generated from the
/// specification's own function-catalog.xml, parameter names left out). The function conversion rules are applied
/// from these signatures, so a wrong or missing one would silently check too much or too little.
/// </summary>
[TestClass]
public sealed class BuiltinSignatureCatalogueTest
{
    private const string Resource = "builtin-signatures.txt";

    private static string Namespace(string prefix)
    {
        return (prefix) switch
        {
            "fn" => XdmConstants.NsFn,
            "math" => FunctionLibrary.NsMath,
            "map" => FunctionLibrary.NsMap,
            "array" => FunctionLibrary.NsArray,
            _ => throw new InvalidOperationException(prefix),
        };
    }

    private static List<string> ReadLines()
    {
        List<string> ret = new();
        foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Resources", Resource)))
            if (!string.IsNullOrWhiteSpace(line))
                ret.Add(line);
        return ret;
    }

    private static string Describe(List<SeqType> @params, SeqType @return)
    {
        var sb = new StringBuilder("(");
        for (var i = 0; i < @params.Count; ++i)
        {
            if (i > 0)
                sb.Append(", ");
            sb.Append(SequenceTypeMatcher.GetAsString(@params[i]));
        }
        return sb.Append(") as ").Append(SequenceTypeMatcher.GetAsString(@return)).ToString();
    }

    [TestMethod]
    public void TestEveryCatalogueLineIsRegistered()
    {
        var lib = FunctionLibrary.Default;
        List<string> problems = new();
        var @checked = 0;
        foreach (var line in ReadLines())
        {
            var colon = line.IndexOf(':');
            var paren = line.IndexOf('(');
            var @namespace = Namespace(line[0..colon]);
            var name = new XdmQName(@namespace, line[(colon + 1)..paren]);
            var sig = line[paren..];
            var variadic = false;
            if (sig.Contains(", ...)"))
            {
                // fn:concat, the only variadic function: two or more xs:anyAtomicType? arguments
                variadic = true;
                sig = sig.Replace(", ...)", ")");
            }
            var noReturn = sig.EndsWith(" as none", StringComparison.Ordinal);
            if (noReturn)
                sig = sig[0..(sig.Length - " none".Length)] + " item()*";
            var want = XPathParser.ParseFunctionSignature(sig, new StaticContext());
            var def = lib.GetFunction(name, want.ParamTypes.Count);
            if (def == null)
            {
                problems.Add(line + ": not registered");
                continue;
            }
            ++@checked;
            var wantText = Describe(want.ParamTypes, want.ReturnType);
            var got = Describe(def.ParamTypes, def.ReturnType);
            if (noReturn || variadic)
            {
                var wantParams = wantText[..(wantText.IndexOf(") as ", StringComparison.Ordinal) + 1)];
                var gotParams = got[..(got.IndexOf(") as ", StringComparison.Ordinal) + 1)];
                if (!wantParams.Equals(gotParams))
                    problems.Add(line + ": registered as " + got);
            }
            else
                if (!wantText.Equals(got))
                    problems.Add(line + ": registered as " + got);
        }
        if (problems.Count != 0)
            Assert.Fail(problems.Count + " signatures differ:\n" + string.Join("\n", problems));
        Assert.AreEqual(273, @checked);
    }

    [TestMethod]
    public void TestNothingRegisteredBeyondTheCatalogue()
    {
        HashSet<string> known = new();
        foreach (var line in ReadLines())
        {
            var colon = line.IndexOf(':');
            var paren = line.IndexOf('(');
            var sigText = line[paren..];
            var sig = XPathParser.ParseFunctionSignature(System.Text.RegularExpressions.Regex.Replace(sigText.Replace(", ...)", ")", StringComparison.Ordinal), " as none$", " as item()*"), new StaticContext());
            known.Add("{" + Namespace(line[0..colon]) + "}" + line[(colon + 1)..paren] +
                "#" +
                sig.ParamTypes.Count);
        }
        List<string> extra = new();
        foreach (var def in FunctionLibrary.Default.AllFunctions)
        {
            var ns = def.Name.NamespaceUri;
            if (!ns.Equals(XdmConstants.NsFn) &&
                !ns.Equals(FunctionLibrary.NsMath) &&
                !ns.Equals(FunctionLibrary.NsMap) &&
                !ns.Equals(FunctionLibrary.NsArray))
                continue;
            var key = "{" + ns + "}" + def.Name.LocalName + "#" + def.Arity;
            if (!known.Contains(key) && !def.Name.LocalName.Equals("concat"))
                extra.Add(key);
        }
        Assert.AreEqual(0, extra.Count, "Registered but not in the catalogue: " + extra);
    }
}
