using System.Text;
using Lucene.Util;
using static Lucene.Analysis.Hunspell.Dictionary;
using static Lucene.Analysis.Hunspell.TimeoutPolicy;
using static Lucene.Analysis.Hunspell.WordContext;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// A generator for misspelled word corrections based on Hunspell flags. The suggestions are searched
/// for in two main ways:
///
/// <list type="number">
/// <item><description>Modification: trying to insert/remove/delete/swap parts of the word to get something
///       acceptable. The performance of this part depends heavily on the contents of TRY, MAP, REP,
///       KEY directives in the .aff file. To speed up this part, consider using <c>WithFragmentChecker</c>.</description></item>
/// <item><description>Enumeration: if the modification hasn't produced "good enough" suggestions, the whole
///       dictionary is scanned and simple affixes are added onto the entries to check if that
///       produces anything similar to the given misspelled word. This depends on the dictionary size
///       and the affix count, and it can take noticeable amount of time. To speed this up, <c>WithSuggestibleEntryCache()</c> can be used.</description></item>
/// </list>
/// </summary>
public class Suggester
{
    private readonly Dictionary dictionary;
    private volatile SuggestibleEntryCache suggestibleCache;
    private readonly bool useSuggestibleEntryCache;
    private readonly IFragmentChecker.FragmentChecker fragmentChecker;
    private readonly bool proceedPastRep;
    private readonly DictionarySuggester suggester;
    public Suggester(Dictionary dictionary) : this(dictionary, null, false, IFragmentChecker.EVERYTHING_POSSIBLE, false, (speller, entryCache, word, originalCase, prevSuggestions) => new GeneratingSuggester(speller, entryCache).Suggest(word, originalCase, prevSuggestions))
    {
    }

    private Suggester(Dictionary dictionary, SuggestibleEntryCache suggestibleCache, bool useSuggestibleEntryCache, IFragmentChecker.FragmentChecker checker, bool proceedPastRep, DictionarySuggester suggester)
    {
        this.dictionary = dictionary;
        this.suggestibleCache = suggestibleCache;
        this.useSuggestibleEntryCache = useSuggestibleEntryCache;
        this.fragmentChecker = checker;
        this.proceedPastRep = proceedPastRep;
        this.suggester = suggester;
    }

    /// <summary>
    /// Returns a copy of this suggester instance with better "Enumeration" phase performance (see
    /// <see cref="Lucene.Analysis.Hunspell.Suggester"/> documentation), but using more memory. With this option, the dictionary
    /// entries are stored as fast-to-iterate plain words instead of highly compressed prefix trees.
    /// </summary>
    public virtual Suggester WithSuggestibleEntryCache()
    {
        return new Suggester(dictionary, null, true, fragmentChecker, proceedPastRep, suggester);
    }

    /// <summary>
    /// Returns a copy of this suggester instance with <see cref="IFragmentChecker"/> hint that can improve
    /// the performance of the "Modification" phase performance.
    /// </summary>
    public virtual Suggester WithFragmentChecker(IFragmentChecker.FragmentChecker checker)
    {
        return new Suggester(dictionary, suggestibleCache, useSuggestibleEntryCache, checker, proceedPastRep, suggester);
    }

    /// <summary>
    /// Returns a copy of this suggester instance that doesn't stop after encountering acceptable words
    /// after applying REP rules. By default, Hunspell stops when it finds any, but this behavior may
    /// not always be desirable, e.g., if we have "REP i ea", "tims" be replaced only by "teams" and
    /// not "times", which could also be meant.
    /// </summary>
    public virtual Suggester ProceedPastRep()
    {
        return new Suggester(dictionary, suggestibleCache, useSuggestibleEntryCache, fragmentChecker, true, suggester);
    }

    /// <summary>
    /// Returns a copy of this suggester instance that uses custom <see cref="DictionarySuggester"/> instead
    /// of default <see cref="GeneratingSuggester"/>
    /// </summary>
    public virtual Suggester WithDictionarySuggester(DictionarySuggester dictionarySuggester)
    {
        return new Suggester(dictionary, suggestibleCache, useSuggestibleEntryCache, fragmentChecker, proceedPastRep, dictionarySuggester);
    }

    /// <summary>
    /// Compute suggestions for the given misspelled word
    /// </summary>
    /// <param name = "word">the misspelled word to calculate suggestions for</param>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt or suggestion
    ///     generation by throwing an exception</param>
    public virtual IList<string> SuggestNoTimeout(string word, Runnable checkCanceled)
    {
        LinkedHashSet<Suggestion> suggestions = new LinkedHashSet<Suggestion>();
        return Suggest(word, suggestions, HandleCustomTimeoutException(checkCanceled, suggestions));
    }

    private Runnable HandleCustomTimeoutException(Runnable checkCanceled, LinkedHashSet<Suggestion> suggestions)
    {
        return () =>
        {
            try
            {
                checkCanceled();
            }
            catch (SuggestionTimeoutException e)
            {
                if (e.GetPartialResult() != null)
                {
                    throw;
                }

                throw new SuggestionTimeoutException(e.GetMessage(), Postprocess(suggestions));
            }
        };
    }

    /// <param name="word">the misspelled word to calculate suggestions for</param>
    /// <param name="timeLimitMs">the duration limit in milliseconds after which the computation is
    ///     interrupted by an exception</param>
    /// <param name="checkCanceled">an object that's periodically called, allowing to interrupt or suggestion
    ///     generation by throwing an exception</param>
    /// <exception cref="SuggestionTimeoutException">if the computation takes too long. Use <see cref="SuggestionTimeoutException.GetPartialResult()"/> to get the suggestions computed up to that
    ///     point</exception>
    public virtual IList<string> SuggestWithTimeout(string word, long timeLimitMs, Runnable checkCanceled)
    {
        LinkedHashSet<Suggestion> suggestions = new LinkedHashSet<Suggestion>();
        Runnable checkTime = CheckTimeLimit(word, suggestions, timeLimitMs, checkCanceled);
        return Suggest(word, suggestions, HandleCustomTimeoutException(checkTime, suggestions));
    }

    private IList<string> Suggest(string word, LinkedHashSet<Suggestion> suggestions, Runnable checkCanceled)
    {
        checkCanceled();
        if (word.Length >= 100)
            return Collections.EmptyList<string>();
        if (dictionary.NeedsInputCleaning(CharBuffer.Wrap(word)))
        {
            word = dictionary.CleanInput(CharBuffer.Wrap(word), new StringBuilder()).ToString();
        }

        Hunspell suggestionSpeller = new AnonymousHunspell(dictionary, NO_TIMEOUT, checkCanceled);
        WordCase wordCase = WordCaseUtils.CaseOf(word);
        if (dictionary.forceUCase != FLAG_UNSET && wordCase == WordCase.LOWER)
        {
            string title = dictionary.ToTitleCase(word);
            if (suggestionSpeller.Spell(title))
            {
                return Collections.SingletonList(title);
            }
        }

        bool hasGoodSuggestions = new ModifyingSuggester(suggestionSpeller, suggestions, word, wordCase, fragmentChecker, proceedPastRep).Suggest();
        if (!hasGoodSuggestions && dictionary.maxNGramSuggestions > 0)
        {
            SuggestibleEntryCache suggestibleCache = GetSuggestibleEntryCache(checkCanceled);
            IList<string> generated = this.suggester(suggestionSpeller, suggestibleCache, dictionary.ToLowerCase(word), wordCase, suggestions);
            foreach (string raw in generated)
            {
                suggestions.Add(new Suggestion(raw, word, wordCase, suggestionSpeller));
            }
        }

        if (word.Contains("-") && suggestions.Stream().NoneMatch((s) => s.raw.Contains("-")))
        {
            foreach (string raw in ModifyChunksBetweenDashes(word, suggestionSpeller, checkCanceled))
            {
                suggestions.Add(new Suggestion(raw, word, wordCase, suggestionSpeller));
            }
        }

        return Postprocess(suggestions);
    }

    private SuggestibleEntryCache GetSuggestibleEntryCache(Runnable checkCanceled)
    {
        if (useSuggestibleEntryCache && suggestibleCache == null)
        {
            lock (this)
            {
                if (suggestibleCache == null)
                {
                    suggestibleCache = SuggestibleEntryCache.BuildCache(dictionary.words, checkCanceled);
                }
            }
        }

        return suggestibleCache;
    }

    private sealed class AnonymousHunspell : Hunspell
    {
        // Cache for expensive "findStem" requests issued when trying to split a compound word.
        // The suggestion algorithm issues many of them, often with the same text.
        // The cache can be large, but will be GC-ed after the "suggest" call.
        internal readonly Dictionary<string, Optional<Root<CharsRef>>> compoundCache = new Dictionary<string, Optional<Root<CharsRef>>>();

        public AnonymousHunspell(Dictionary dictionary, TimeoutPolicy policy, Runnable checkCanceled) : base(dictionary, policy, checkCanceled)
        {
        }

        internal override bool AcceptsStem(int formID)
        {
            return !dictionary.HasFlag(formID, dictionary.noSuggest) && !dictionary.HasFlag(formID, dictionary.subStandard);
        }

        internal override Root<CharsRef> FindStem(char[] chars, int offset, int length, WordCase? originalCase, WordContext context)
        {
            if (context == COMPOUND_BEGIN && originalCase == null)
            {
                return compoundCache.ComputeIfAbsent(new string(chars, offset, length), (_) => Optional<Root<CharsRef>>.OfNullable(base.FindStem(chars, offset, length, null, context))).OrElse(null);
            }

            return base.FindStem(chars, offset, length, originalCase, context);
        }
    }

    private Runnable CheckTimeLimit(string word, HashSet<Suggestion> suggestions, long timeLimitMs, Runnable checkCanceled)
    {
        return new AnonymousRunnable(this, timeLimitMs, checkCanceled, word, suggestions).Run;
    }

    private sealed class AnonymousRunnable/* : Runnable*/
    {
        internal readonly long deadline;
        internal int invocationCounter = 100;
        public void Run()
        {
            checkCanceled();
            if (--invocationCounter <= 0)
            {
                if (JavaSystem.NanoTime() - deadline > 0)
                {
                    Stop();
                }

                invocationCounter = 100;
            }
        }

        private void Stop()
        {
            string message = "Time limit of " + timeLimitMs + "ms exceeded for " + word;
            throw new SuggestionTimeoutException(message, this.pclass.Postprocess(suggestions));
        }

        private readonly Suggester pclass;
        private readonly long timeLimitMs;
        private readonly Runnable checkCanceled;
        private readonly string word;
        private readonly HashSet<Suggestion> suggestions;
        public AnonymousRunnable(Suggester pclass, long timeLimitMs, Runnable checkCanceled, string word, HashSet<Suggestion> suggestions)
        {
            deadline = JavaSystem.NanoTime() + TimeUnit.MILLISECONDS.ToNanos(timeLimitMs);
            this.pclass = pclass;
            this.timeLimitMs = timeLimitMs;
            this.checkCanceled = checkCanceled;
            this.word = word;
            this.suggestions = suggestions;
        }
    }

    private IList<string> Postprocess(ICollection<Suggestion> suggestions)
    {
        return suggestions.Stream().FlatMap((s) => Arrays.Stream(s.result)).Distinct().ToList();
    }

    private IList<string> ModifyChunksBetweenDashes(string word, Hunspell speller, Runnable checkCanceled)
    {
        IList<string> result = new List<string>();
        int chunkStart = 0;
        while (chunkStart < word.Length)
        {
            int chunkEnd = word.IndexOf('-', chunkStart);
            if (chunkEnd < 0)
            {
                chunkEnd = word.Length;
            }

            if (chunkEnd > chunkStart)
            {
                string chunk = word.Substring(chunkStart, chunkEnd - chunkStart);
                if (!speller.Spell(chunk))
                {
                    foreach (string chunkSug in SuggestNoTimeout(chunk, checkCanceled))
                    {
                        string replaced = word.Substring(0, chunkStart) + chunkSug + word.Substring(chunkEnd);
                        if (speller.Spell(replaced))
                        {
                            result.Add(replaced);
                        }
                    }
                }
            }

            chunkStart = chunkEnd + 1;
        }

        return result;
    }
}
