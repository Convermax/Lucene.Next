using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Hunspell;
/// <summary>
/// A spelling suggestion with its raw and final output forms.
/// </summary>
public class Suggestion
{
    internal readonly string raw;
    internal readonly string[] result;
    internal Suggestion(string raw, string misspelled, WordCase originalCase, Hunspell speller)
    {
        this.raw = raw;
        IList<string> result = new List<string>();
        string adjusted = AdjustSuggestionCase(raw, misspelled, originalCase);
        result.Add(CleanOutput(speller, adjusted.Contains(" ") || speller.Spell(adjusted) ? adjusted : raw));
        if (originalCase == WordCase.UPPER && speller.dictionary.checkSharpS && raw.Contains("ß"))
        {
            result.Add(CleanOutput(speller, raw));
        }

        this.result = result.ToArray();
    }

    /// <summary>
    /// the raw suggestion before output conversion and case adjustment
    /// </summary>
    public virtual string GetRaw()
    {
        return raw;
    }

    /// <summary>
    /// the final spell-check suggestions produced from this raw suggestion
    /// </summary>
    public virtual IList<string> GetResult()
    {
        return Array.AsReadOnly((string[])result.Clone());
    }

    private string AdjustSuggestionCase(string candidate, string misspelled, WordCase originalCase)
    {
        if (originalCase == WordCase.UPPER)
        {
            return candidate.ToUpperCase(Locale.ROOT);
        }

        if (char.IsUpper(misspelled.CharAt(0)))
        {
            return CharUtils.ToUpper(candidate.CharAt(0)) + candidate.Substring(1);
        }

        return candidate;
    }

    private string CleanOutput(Hunspell speller, string s)
    {
        if (speller.dictionary.oconv == null)
            return s;
        StringBuilder sb = new StringBuilder(s);
        speller.dictionary.oconv.ApplyMappings(sb);
        return sb.ToString();
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is Suggestion that))
            return false;
        return raw.Equals(that.raw) && DummyArrays.Equals(result, that.result);
    }

    public override int GetHashCode()
    {
        return 31 * Objects.Hash(raw) + DummyArrays.GetHashCode(result);
    }

    public override string ToString()
    {
        return raw;
    }
}