using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Search;
internal class FuzzyAutomatonBuilder
{
    private readonly string term;
    private readonly int maxEdits;
    private readonly LevenshteinAutomata levBuilder;
    private readonly string prefix;
    private readonly int termLength;
    internal FuzzyAutomatonBuilder(string term, int maxEdits, int prefixLength, bool transpositions)
    {
        if (maxEdits < 0 || maxEdits > LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE)
        {
            throw new ArgumentException("max edits must be 0.." + LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE + ", inclusive; got: " + maxEdits);
        }

        if (prefixLength < 0)
        {
            throw new ArgumentException("prefixLength cannot be less than 0");
        }

        this.term = term;
        this.maxEdits = maxEdits;
        int[] codePoints = StringToUTF32(term);
        this.termLength = codePoints.Length;
        prefixLength = Math.Min(prefixLength, codePoints.Length);
        int[] suffix = new int[codePoints.Length - prefixLength];
        Array.Copy(codePoints, prefixLength, suffix, 0, suffix.Length);
        this.levBuilder = new LevenshteinAutomata(suffix, Character.MAX_CODE_POINT, transpositions);
        this.prefix = UnicodeUtil.NewString(codePoints, 0, prefixLength);
    }

    internal virtual CompiledAutomaton[] BuildAutomatonSet()
    {
        CompiledAutomaton[] compiled = new CompiledAutomaton[maxEdits + 1];
        for (int i = 0; i <= maxEdits; i++)
        {
            try
            {
                compiled[i] = new CompiledAutomaton(levBuilder.ToAutomaton(i, prefix), true, false);
            }
            catch (TooComplexToDeterminizeException e)
            {
                throw new FuzzyTermsEnum.FuzzyTermsException(term, e);
            }
        }

        return compiled;
    }

    internal virtual CompiledAutomaton BuildMaxEditAutomaton()
    {
        try
        {
            return new CompiledAutomaton(levBuilder.ToAutomaton(maxEdits, prefix), true, false);
        }
        catch (TooComplexToDeterminizeException e)
        {
            throw new FuzzyTermsEnum.FuzzyTermsException(term, e);
        }
    }

    internal virtual int GetTermLength()
    {
        return this.termLength;
    }

    private static int[] StringToUTF32(string text)
    {
        int[] termText = new int[text.CodePointCount(0, text.Length())];
        for (int cp, i = 0, j = 0; i < text.Length(); i += Character.CharCount(cp))
        {
            termText[j++] = cp = text.CodePointAt(i);
        }

        return termText;
    }
}