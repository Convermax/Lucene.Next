using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// Builds a set of CompiledAutomaton for fuzzy matching on a given term, with specified maximum edit
/// distance, fixed prefix and whether or not to allow transpositions.
/// </summary>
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
        this.levBuilder = new LevenshteinAutomata(suffix, Character.MaxCodePoint, transpositions);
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
        int[] termText = new int[text.CodePointCount(0, text.Length)];
        for (int cp, i = 0, j = 0; i < text.Length; i += Character.CharCount(cp))
        {
            termText[j++] = cp = text.CodePointAt(i);
        }

        return termText;
    }
}
