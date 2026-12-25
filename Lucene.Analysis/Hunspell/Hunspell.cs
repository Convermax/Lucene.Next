using System.Text;
using Lucene.Util;
using static Lucene.Analysis.Hunspell.Dictionary;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// <para>
/// A spell checker based on Hunspell dictionaries. This class can be used in place of native
/// Hunspell for many languages for spell-checking and suggesting purposes. Note that not all
/// languages are supported yet. For example:
/// </para>
/// <list type="bullet">
/// <item><description>Hungarian (as it doesn't only rely on dictionaries, but has some logic directly in the
///       source code</description></item>
/// <item><description>Languages with Unicode characters outside of the Basic Multilingual Plane</description></item>
/// <item><description>PHONE affix file option for suggestions</description></item>
/// </list>
/// <para>
/// The objects of this class are thread-safe.
/// </para>
/// </summary>
public class Hunspell
{
    internal static readonly long SuggestTimeLimit = 250;
    internal readonly Dictionary dictionary;
    internal readonly Stemmer stemmer;
    private readonly TimeoutPolicy policy;
    internal readonly Runnable checkCanceled;
    public Hunspell(Dictionary dictionary) : this(dictionary, TimeoutPolicy.ReturnPartialResult, () =>
    {
    })
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "policy">a strategy determining what to do when API calls take too much time</param>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt spell-checking
    ///     or suggestion generation by throwing an exception</param>
    public Hunspell(Dictionary dictionary, TimeoutPolicy policy, Runnable checkCanceled)
    {
        this.dictionary = dictionary;
        this.policy = policy;
        this.checkCanceled = checkCanceled;
        this.stemmer = new Stemmer(dictionary);
    }

    /// <summary>
    /// </summary>
    /// <returns>whether the given word's spelling is considered correct according to Hunspell rules</returns>
    public virtual bool Spell(string word)
    {
        checkCanceled();
        if (word.IsEmpty())
            return true;
        if (dictionary.NeedsInputCleaning(CharBuffer.Wrap(word)))
        {
            word = dictionary.CleanInput(CharBuffer.Wrap(word), new StringBuilder()).ToString();
        }

        if (word.EndsWith(".", StringComparison.Ordinal))
        {
            return SpellWithTrailingDots(word);
        }

        return SpellClean(word);
    }

    private bool SpellClean(string word)
    {
        if (IsNumber(word))
        {
            return true;
        }

        char[] wordChars = word.ToCharArray();
        bool? simpleResult = CheckSimpleWord(wordChars, wordChars.Length, null);
        if (simpleResult != null)
        {
            return simpleResult.Value;
        }

        if (CheckCompounds(wordChars, wordChars.Length, null))
        {
            return true;
        }

        WordCase wc = stemmer.CaseOf(wordChars, wordChars.Length);
        if (wc == WordCase.Upper || wc == WordCase.Title)
        {
            Stemmer.CaseVariationProcessor variationProcessor = (variant, varLength, originalCase) => !CheckWord(variant, varLength, originalCase);
            if (!stemmer.VaryCase(wordChars, wordChars.Length, wc, variationProcessor))
            {
                return true;
            }
        }

        if (dictionary.breaks.IsNotEmpty() && !HasTooManyBreakOccurrences(word))
        {
            return TryBreaks(word);
        }

        return false;
    }

    private bool SpellWithTrailingDots(string word)
    {
        int length = word.Length - 1;
        while (length > 0 && word.CharAt(length - 1) == '.')
        {
            length--;
        }

        return SpellClean(word.Substring(0, length)) || SpellClean(word.Substring(0, length + 1));
    }

    internal virtual bool CheckWord(string word)
    {
        return CheckWord(word.ToCharArray(), word.Length, null);
    }

    internal virtual bool? CheckSimpleWord(char[] wordChars, int length, WordCase? originalCase)
    {
        Root<CharsRef> entry = FindStem(wordChars, 0, length, originalCase, WordContext.SimpleWord);
        if (entry != null)
        {
            return !dictionary.HasFlag(entry.entryId, dictionary.forbiddenword);
        }

        return null;
    }

    private bool CheckWord(char[] wordChars, int length, WordCase? originalCase)
    {
        bool? simpleResult = CheckSimpleWord(wordChars, length, originalCase);
        if (simpleResult != null)
        {
            return simpleResult.Value;
        }

        return CheckCompounds(wordChars, length, originalCase);
    }

    private bool CheckCompounds(char[] wordChars, int length, WordCase? originalCase)
    {
        if (dictionary.compoundRules != null && CheckCompoundRules(wordChars, 0, length, new List<IntsRef>()))
        {
            return true;
        }

        if (dictionary.compoundBegin != FlagUnset || dictionary.compoundFlag != FlagUnset)
        {
            return CheckCompounds(new CharsRef(wordChars, 0, length), originalCase, null);
        }

        return false;
    }

    internal virtual Root<CharsRef> FindStem(char[] wordChars, int offset, int length, WordCase? originalCase, WordContext context)
    {
        checkCanceled();
        WordCase? toCheck = context != WordContext.CompoundMiddle && context != WordContext.CompoundEnd ? originalCase : null;
        Root<CharsRef>[] result = new Root<CharsRef>[1];
        stemmer.DoStem(wordChars, offset, length, context, (stem, formID, _, _, _, _, _) =>
        {
            if (!AcceptCase(toCheck, formID, stem))
            {
                return dictionary.HasFlag(formID, Dictionary.HiddenFlag);
            }

            if (AcceptsStem(formID))
            {
                result[0] = new Root<CharsRef>(stem, formID);
            }

            return false;
        });
        return result[0];
    }

    private bool AcceptCase(WordCase? originalCase, int entryId, CharsRef root)
    {
        bool keepCase = dictionary.HasFlag(entryId, dictionary.keepcase);
        if (originalCase != null)
        {
            if (keepCase && dictionary.checkSharpS && originalCase == WordCase.Title && ContainsSharpS(root.chars, root.offset, root.length))
            {
                return true;
            }

            return !keepCase;
        }

        return !dictionary.HasFlag(entryId, Dictionary.HiddenFlag);
    }

    private bool ContainsSharpS(char[] word, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            if (word[i + offset] == 'ß')
            {
                return true;
            }
        }

        return false;
    }

    internal virtual bool AcceptsStem(int formID)
    {
        return true;
    }

    private bool CheckCompounds(CharsRef word, WordCase? originalCase, CompoundPart prev)
    {
        if (prev != null && prev.index > dictionary.compoundMax - 2)
            return false;
        if (prev == null && word.offset != 0)
        {
            // we check the word's beginning for FORCEUCASE and expect to find it at 0
            throw new ArgumentException();
        }

        int limit = word.length - dictionary.compoundMin + 1;
        for (int breakPos = dictionary.compoundMin; breakPos < limit; breakPos++)
        {
            WordContext context = prev == null ? WordContext.CompoundBegin : WordContext.CompoundMiddle;
            int breakOffset = word.offset + breakPos;
            if (MayBreakIntoCompounds(word.chars, word.offset, word.length, breakOffset))
            {
                Root<CharsRef> stem = FindStem(word.chars, word.offset, breakPos, originalCase, context);
                if (stem == null && dictionary.simplifiedTriple && word.chars[breakOffset - 1] == word.chars[breakOffset])
                {
                    stem = FindStem(word.chars, word.offset, breakPos + 1, originalCase, context);
                }

                if (stem != null && !dictionary.HasFlag(stem.entryId, dictionary.forbiddenword) && (prev == null || prev.MayCompound(stem, breakPos, originalCase)))
                {
                    CompoundPart part = new CompoundPart(prev, word, breakPos, stem, null, this);
                    if (CheckCompoundsAfter(originalCase, part))
                    {
                        return true;
                    }
                }
            }

            if (CheckCompoundPatternReplacements(word, breakPos, originalCase, prev))
            {
                return true;
            }
        }

        return false;
    }

    private bool CheckCompoundPatternReplacements(CharsRef word, int pos, WordCase? originalCase, CompoundPart prev)
    {
        foreach (CheckCompoundPattern pattern in dictionary.checkCompoundPatterns)
        {
            CharsRef expanded = pattern.ExpandReplacement(word, pos);
            if (expanded != null)
            {
                WordContext context = prev == null ? WordContext.CompoundBegin : WordContext.CompoundMiddle;
                int breakPos = pos + pattern.EndLength();
                Root<CharsRef> stem = FindStem(expanded.chars, expanded.offset, breakPos, originalCase, context);
                if (stem != null)
                {
                    CompoundPart part = new CompoundPart(prev, expanded, breakPos, stem, pattern, this);
                    if (CheckCompoundsAfter(originalCase, part))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private bool CheckCompoundsAfter(WordCase? originalCase, CompoundPart prev)
    {
        CharsRef word = prev.tail;
        int breakPos = prev.length;
        int remainingLength = word.length - breakPos;
        int breakOffset = word.offset + breakPos;
        Root<CharsRef> lastRoot = FindStem(word.chars, breakOffset, remainingLength, originalCase, WordContext.CompoundEnd);
        if (lastRoot != null && !dictionary.HasFlag(lastRoot.entryId, dictionary.forbiddenword) && !(dictionary.checkCompoundDup && prev.root.Equals(lastRoot)) && !HasForceUCaseProblem(lastRoot, originalCase, word.chars) && prev.MayCompound(lastRoot, remainingLength, originalCase))
        {
            return true;
        }

        CharsRef tail = new CharsRef(word.chars, breakOffset, remainingLength);
        return CheckCompounds(tail, originalCase, prev);
    }

    private bool HasForceUCaseProblem(Root<CharsRef> root, WordCase? originalCase, char[] wordChars)
    {
        if (originalCase == WordCase.Title || originalCase == WordCase.Upper)
            return false;
        if (originalCase == null && Char.IsUpper(wordChars[0]))
            return false;
        return dictionary.HasFlag(root.entryId, dictionary.forceUCase);
    }

    /// <summary>
    /// <para>
    /// Find all roots that could result in the given word after case conversion and adding affixes.
    /// This corresponds to the original <c>hunspell -s</c> (stemming) functionality.
    /// </para>
    /// <para>
    /// Some affix rules are relaxed in this stemming process: e.g. explicitly forbidden words are
    /// still returned. Some of the returned roots may be synthetic and not directly occur in the *.dic
    /// file (but differ from some existing entries in case). No roots are returned for compound words.
    /// </para>
    /// <para>
    /// The returned roots may be used to retrieve morphological data via <c>Dictionary{TKey, TValue}.LookupEntries</c>.
    /// </para>
    /// </summary>
    public virtual IList<string> GetRoots(string word)
    {
        return stemmer.Stem(word).Stream().Map(v => v.ToString()).Distinct().ToList();
    }

    /// <summary>
    /// </summary>
    /// <returns>all possible analyses of the given word with stems, prefixes, suffixed and
    ///     morphological data. Note that the order of the returned objects might not correspond to the
    ///     *.dic file order!</returns>
    public virtual IList<AffixedWord> AnalyzeSimpleWord(string word)
    {
        IList<AffixedWord> result = new List<AffixedWord>();
        stemmer.Analyze(word.ToCharArray(), word.Length, (stem, formID, morphDataId, outerPrefix, innerPrefix, outerSuffix, innerSuffix) =>
        {
            IList<AffixedWord.Affix> prefixes = new List<AffixedWord.Affix>();
            IList<AffixedWord.Affix> suffixes = new List<AffixedWord.Affix>();
            if (outerPrefix >= 0)
                prefixes.Add(new AffixedWord.Affix(dictionary, outerPrefix));
            if (innerPrefix >= 0)
                prefixes.Add(new AffixedWord.Affix(dictionary, innerPrefix));
            if (outerSuffix >= 0)
                suffixes.Add(new AffixedWord.Affix(dictionary, outerSuffix));
            if (innerSuffix >= 0)
                suffixes.Add(new AffixedWord.Affix(dictionary, innerSuffix));
            DictEntry entry = dictionary.DictEntry(stem.ToString(), formID, morphDataId);
            result.Add(new AffixedWord(word, entry, prefixes, suffixes));
            return true;
        });
        return result;
    }

    /// <summary>
    /// Generate all word forms for all dictionary entries with the given root word. The result order
    /// is stable but not specified. This is equivalent to "unmunch" from the "hunspell-tools" package.
    /// </summary>
    /// <seealso cref="WordFormGenerator">for finer-grained APIs</seealso>
    public virtual IList<AffixedWord> GetAllWordForms(string root)
    {
        return new WordFormGenerator(dictionary).GetAllWordForms(root, checkCanceled);
    }

    /// <summary>
    /// Given a list of words, try to produce a smaller set of dictionary entries (with some flags)
    /// that would generate these words. This is equivalent to "munch" from the "hunspell-tools"
    /// package.
    /// </summary>
    /// <seealso cref="WordFormGenerator.Compress">for more details and control</seealso>
    public virtual EntrySuggestion Compress(IList<string> words)
    {
        return new WordFormGenerator(dictionary).Compress(words, new HashSet<string>(), checkCanceled);
    }

    private class CompoundPart
    {
        internal readonly CompoundPart prev;
        internal readonly int index, length;
        internal readonly CharsRef tail;
        internal readonly Root<CharsRef> root;
        internal readonly CheckCompoundPattern enablingPattern;
        internal CompoundPart(CompoundPart prev, CharsRef tail, int length, Root<CharsRef> root, CheckCompoundPattern enabler, Hunspell pclass)
        {
            this.pclass = pclass;
            this.prev = prev;
            this.tail = tail;
            this.length = length;
            this.root = root;
            index = prev == null ? 1 : prev.index + 1;
            enablingPattern = enabler;
        }

        public override string ToString()
        {
            return (prev == null ? "" : prev + "+") + tail.SubSequence(0, length);
        }

        internal virtual bool MayCompound(Root<CharsRef> nextRoot, int nextPartLength, WordCase? originalCase)
        {
            bool patternsOk = enablingPattern != null ? enablingPattern.ProhibitsCompounding(tail, length, root, nextRoot) : this.pclass.dictionary.checkCompoundPatterns.Stream().NoneMatch((p) => p.ProhibitsCompounding(tail, length, root, nextRoot));
            if (!patternsOk)
            {
                return false;
            }

            if (this.pclass.dictionary.checkCompoundRep && IsMisspelledSimpleWord(length + nextPartLength, originalCase))
            {
                return false;
            }

            char[] spaceSeparated = new char[length + nextPartLength + 1];
            Array.Copy(tail.chars, tail.offset, spaceSeparated, 0, length);
            Array.Copy(tail.chars, tail.offset + length, spaceSeparated, length + 1, nextPartLength);
            spaceSeparated[length] = ' ';
            return !true.Equals(this.pclass.CheckSimpleWord(spaceSeparated, spaceSeparated.Length, null));
        }

        private bool IsMisspelledSimpleWord(int length, WordCase? originalCase)
        {
            string word = new string(tail.chars, tail.offset, length);
            foreach (RepEntry entry in this.pclass.dictionary.repTable)
            {
                if (entry.IsMiddle())
                {
                    foreach (string sug in entry.Substitute(word))
                    {
                        if (this.pclass.FindStem(sug.ToCharArray(), 0, sug.Length, originalCase, WordContext.SimpleWord) != null)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private readonly Hunspell pclass;
    }

    private bool MayBreakIntoCompounds(char[] chars, int offset, int length, int breakPos)
    {
        if (dictionary.checkCompoundCase)
        {
            char a = chars[breakPos - 1];
            char b = chars[breakPos];
            if ((char.IsUpper(a) || char.IsUpper(b)) && a != '-' && b != '-')
            {
                return false;
            }
        }

        if (dictionary.checkCompoundTriple && chars[breakPos - 1] == chars[breakPos])
        {
            //noinspection RedundantIfStatement
            if (breakPos > offset + 1 && chars[breakPos - 2] == chars[breakPos - 1] || breakPos < length - 1 && chars[breakPos] == chars[breakPos + 1])
            {
                return false;
            }
        }

        return true;
    }

    private bool CheckCompoundRules(char[] wordChars, int offset, int length, IList<IntsRef> words)
    {
        if (words.Count >= 100)
            return false;
        checkCanceled();
        int limit = length - dictionary.compoundMin + 1;
        for (int breakPos = dictionary.compoundMin; breakPos < limit; breakPos++)
        {
            IntsRef forms = dictionary.LookupWord(wordChars, offset, breakPos);
            if (forms != null)
            {
                words.Add(forms);
                if (MayHaveCompoundRule(words))
                {
                    if (CheckLastCompoundPart(wordChars, offset + breakPos, length - breakPos, words))
                    {
                        return true;
                    }

                    if (CheckCompoundRules(wordChars, offset + breakPos, length - breakPos, words))
                    {
                        return true;
                    }
                }

                words.Remove(words.Count - 1);
            }
        }

        return false;
    }

    private bool MayHaveCompoundRule(IList<IntsRef> words)
    {
        foreach (CompoundRule rule in dictionary.compoundRules)
        {
            if (rule.MayMatch(words))
            {
                return true;
            }
        }

        return false;
    }

    private bool CheckLastCompoundPart(char[] wordChars, int start, int length, IList<IntsRef> words)
    {
        IntsRef @ref = new IntsRef(new int[1], 0, 1);
        words.Add(@ref);
        Stemmer.RootProcessor stopOnMatching = (_, formID, _, _, _, _, _) =>
        {
            @ref.ints[0] = formID;
            foreach (CompoundRule r in dictionary.compoundRules)
            {
                if (r.FullyMatches(words))
                {
                    return false;
                }
            }

            return true;
        };
        bool found = !stemmer.DoStem(wordChars, start, length, WordContext.CompoundRuleEnd, stopOnMatching);
        words.Remove(words.Count - 1);
        return found;
    }

    private static bool IsNumber(string s)
    {
        int i = 0;
        while (i < s.Length)
        {
            char c = s.CharAt(i);
            if (IsDigit(c))
            {
                i++;
            }
            else if (c == '.' || c == ',' || c == '-')
            {
                if (i == 0 || i >= s.Length - 1 || !IsDigit(s.CharAt(i + 1)))
                {
                    return false;
                }

                i += 2;
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDigit(char c)
    {
        return c >= '0' && c <= '9';
    }

    private bool TryBreaks(string word)
    {
        foreach (string br in dictionary.breaks.starting)
        {
            if (word.Length > br.Length && word.StartsWith(br, StringComparison.Ordinal))
            {
                if (Spell(word.Substring(br.Length)))
                {
                    return true;
                }
            }
        }

        foreach (string br in dictionary.breaks.ending)
        {
            if (word.Length > br.Length && word.EndsWith(br, StringComparison.Ordinal))
            {
                if (Spell(word.Substring(0, word.Length - br.Length)))
                {
                    return true;
                }
            }
        }

        foreach (string br in dictionary.breaks.middle)
        {
            int pos = word.IndexOf(br, StringComparison.Ordinal);
            if (CanBeBrokenAt(word, br, pos))
            {
                return true;
            }

            // try to break at the second occurrence
            // to recognize dictionary words with a word break
            if (pos > 0 && CanBeBrokenAt(word, br, word.IndexOf(br, pos + 1, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasTooManyBreakOccurrences(string word)
    {
        int occurrences = 0;
        foreach (string br in dictionary.breaks.middle)
        {
            int pos = 0;
            while ((pos = word.IndexOf(br, pos, StringComparison.Ordinal)) >= 0)
            {
                if (++occurrences >= 10)
                    return true;
                pos += br.Length;
            }
        }

        return false;
    }

    private bool CanBeBrokenAt(string word, string breakStr, int breakPos)
    {
        return breakPos > 0 && breakPos < word.Length - breakStr.Length && Spell(word.Substring(0, breakPos)) && Spell(word.Substring(breakPos + breakStr.Length));
    }

    /// <returns>suggestions for the given misspelled word</returns>
    /// <exception cref="SuggestionTimeoutException">if the computation takes too long and <see cref="TimeoutPolicy.ThrowException"/> was specified in the constructor</exception>
    /// <seealso cref="Suggester">for finer-grained APIs and performance optimizations</seealso>
    public virtual IList<string> Suggest(string word)
    {
        return Suggest(word, SuggestTimeLimit);
    }

    /// <param name="word">the misspelled word to calculate suggestions for</param>
    /// <param name="timeLimitMs">the duration limit in milliseconds, after which the associated <see cref="TimeoutPolicy"/>'s effects (exception or partial result) may kick in</param>
    /// <exception cref="SuggestionTimeoutException">if the computation takes too long and <see cref="TimeoutPolicy.ThrowException"/> was specified in the constructor</exception>
    /// <seealso cref="Suggester">for finer-grained APIs and performance optimizations</seealso>
    public virtual IList<string> Suggest(string word, long timeLimitMs)
    {
        Suggester suggester = new Suggester(dictionary);
        if (policy == TimeoutPolicy.NoTimeout)
            return suggester.SuggestNoTimeout(word, checkCanceled);
        try
        {
            return suggester.SuggestWithTimeout(word, timeLimitMs, checkCanceled);
        }
        catch (SuggestionTimeoutException e)
        {
            if (policy == TimeoutPolicy.ReturnPartialResult)
            {
                return e.GetPartialResult();
            }

            throw;
        }
    }
}
