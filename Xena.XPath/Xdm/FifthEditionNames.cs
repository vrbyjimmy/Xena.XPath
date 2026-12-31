// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Xml;

namespace Xena.XPath.Xdm;

/// <summary>
/// Reads names of XML 1.0 fifth edition (and XML 1.1) with System.Xml, whose reader takes the name characters of the fourth edition
/// only (phoxtrot's SAX parser takes those of the fifth): each character of the BMP that the fifth edition allows in a name and the
/// fourth does not (as <c>U+0133</c>, <c>ĳ</c>) is written, everywhere in the text, as an ideograph the text does not hold - a
/// character both editions allow in names - and <see cref="RestoringXmlReader"/> turns the ideographs back in all the reader reads.
/// One character stands for one, so lines and columns stay. A name character beyond the BMP stays refused.
/// </summary>
internal sealed class FifthEditionNames
{
    private readonly Dictionary<char, char> back = [];

    private readonly Dictionary<char, char> forward = [];

    private FifthEditionNames()
    {
    }

    /// <summary>Gets the substitutes of a text, if it holds a character the fourth edition refuses in names and the fifth allows.</summary>
    /// <param name="text">The text of a document.</param>
    /// <param name="mapped">The text with the substitutes.</param>
    /// <returns>The substitutes, <c>null</c> when there is nothing to substitute (or no free ideograph).</returns>
    public static FifthEditionNames? Of(string text, out string mapped)
    {
        mapped = text;
        var ret = new FifthEditionNames();
        HashSet<char>? present = null;
        var next = '\u4E00';
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c < 0x80 || char.IsSurrogate(c) || ret.forward.ContainsKey(c) || !XmlNames.IsNCNameChar(c) || XmlConvert.IsNCNameChar(c))
            {
                continue;
            }

            present ??= [.. text];
            while (next <= '\u9FA5' && present.Contains(next))
            {
                next++;
            }

            if (next > '\u9FA5')
            {
                return null;
            }

            ret.forward[c] = next;
            ret.back[next] = c;
            next++;
        }

        if (ret.forward.Count == 0)
        {
            return null;
        }

        mapped = string.Create(text.Length, (text, ret.forward), static (span, state) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                var c = state.text[i];
                span[i] = state.forward.TryGetValue(c, out var to) ? to : c;
            }
        });
        return ret;
    }

    /// <summary>Turns the substitutes of a text read back into the characters they stand for.</summary>
    /// <param name="value">The text read.</param>
    /// <returns>The text.</returns>
    public string Restore(string value) => this.Replace(value, this.back);

    /// <summary>Writes the substitutes into a name to look up.</summary>
    /// <param name="value">The name.</param>
    /// <returns>The name as the reader has it.</returns>
    public string Substitute(string value) => this.Replace(value, this.forward);

    private string Replace(string value, Dictionary<char, char> map)
    {
        var i = 0;
        while (i < value.Length && !map.ContainsKey(value[i]))
        {
            i++;
        }

        if (i == value.Length)
        {
            return value;
        }

        var chars = value.ToCharArray();
        for (; i < chars.Length; i++)
        {
            if (map.TryGetValue(chars[i], out var to))
            {
                chars[i] = to;
            }
        }

        return new string(chars);
    }
}
