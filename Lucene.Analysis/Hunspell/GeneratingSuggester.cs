using static Lucene.Analysis.Hunspell.Dictionary;
using Lucene.Util;
using Lucene.Util.Fst;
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
internal class GeneratingSuggester
{
    private static readonly int MAX_ROOTS = 100;
    private static readonly int MAX_WORDS = 100;
    private static readonly int MAX_GUESSES = 200;
    private static readonly int MAX_ROOT_LENGTH_DIFF = 4;
    private readonly Dictionary dictionary;
    private readonly Hunspell speller;
    private readonly SuggestibleEntryCache entryCache;
    internal GeneratingSuggester(Hunspell speller, SuggestibleEntryCache entryCache)
    {
        this.dictionary = speller.dictionary;
        this.speller = speller;
        this.entryCache = entryCache;
    }

    internal virtual IList<string> Suggest(string word, WordCase originalCase, HashSet<Suggestion> prevSuggestions)
    {
        IList<Weighted<Root<string>>> roots = FindSimilarDictionaryEntries(word, originalCase);
        IList<Weighted<string>> expanded = ExpandRoots(word, roots);
        TreeSet<Weighted<string>> bySimilarity = RankBySimilarity(word, expanded);
        return GetMostRelevantSuggestions(bySimilarity, prevSuggestions);
    }

    private IList<Weighted<Root<string>>> FindSimilarDictionaryEntries(string word, WordCase originalCase)
    {
        PriorityQueue<Weighted<Root<string>>> roots = new PriorityQueue(Comparator.ReverseOrder());
        char[] excludeFlags = dictionary.AllNonSuggestibleFlags();
        FlagEnumerator.Lookup flagLookup = dictionary.flagLookup;
        Func<int, bool> isSuggestible = ((formId) => !flagLookup.HasAnyFlag(formId, excludeFlags));
        bool ignoreTitleCaseRoots = originalCase == WordCase.LOWER && !dictionary.HasLanguage("de");
        TrigramAutomaton automaton = new TrigramAutomaton(word);
        ProcessSuggestibleWords(Math.Max(1, word.Length() - MAX_ROOT_LENGTH_DIFF), word.Length() + MAX_ROOT_LENGTH_DIFF, ((entry) =>
        {
            if (ignoreTitleCaseRoots && entry.HasTitleCase())
            {
                return;
            }

            int sc = automaton.NgramScore(entry.LowerCaseRoot());
            if (sc == 0)
            {
                // no common characters at all, don't suggest this root
                return;
            }

            CharsRef rootChars = entry.Root();
            sc += CommonPrefix(word, rootChars) - LongerWorsePenalty(word.Length(), rootChars.length);
            if (roots.Count() == MAX_ROOTS && IsWorseThan(sc, rootChars, roots.Peek()))
            {
                return;
            }

            speller.checkCanceled.Run();
            string root = rootChars.ToString();
            IntsRef forms = entry.Forms();
            for (int i = 0; i < forms.length; i++)
            {
                if (isSuggestible.Test(forms.ints[forms.offset + i]))
                {
                    roots.Add(new Weighted(new Root(root, forms.ints[forms.offset + i]), sc));
                    if (roots.Count() == MAX_ROOTS)
                    {
                        roots.Poll();
                    }
                }
            }
        }));
        return roots.Stream().Sorted().ToList();
    }

    private static bool IsWorseThan(int score, CharsRef candidate, Weighted<Root<string>> root)
    {
        return score < root.score || score == root.score && CharSequence.Compare(candidate, root.word.Word()) > 0;
    }

    private void ProcessSuggestibleWords(int minLength, int maxLength, Action<FlyweightEntry> processor)
    {
        if (entryCache != null)
        {
            entryCache.ProcessSuggestibleWords(minLength, maxLength, processor);
        }
        else
        {
            dictionary.words.ProcessSuggestibleWords(minLength, maxLength, processor);
        }
    }

    private IList<Weighted<string>> ExpandRoots(string misspelled, IList<Weighted<Root<string>>> roots)
    {
        int thresh = CalcThreshold(misspelled);
        TreeSet<Weighted<string>> expanded = new TreeSet();
        foreach (Weighted<Root<string>> weighted in roots)
        {
            foreach (string guess in ExpandRoot(weighted.word, misspelled))
            {
                string lower = dictionary.ToLowerCase(guess);
                int sc = AnyMismatchNgram(misspelled.Length(), misspelled, lower, false) + CommonPrefix(misspelled, guess);
                if (sc > thresh)
                {
                    expanded.Add(new Weighted(guess, sc));
                }
            }
        }

        return expanded.Stream().Limit(MAX_GUESSES).ToList();
    }

    // find minimum threshold for a passable suggestion
    // mangle original word three different ways
    // and score them to generate a minimum acceptable score
    private static int CalcThreshold(string word)
    {
        int thresh = 0;
        for (int sp = 1; sp < 4; sp++)
        {
            char[] mw = word.ToCharArray();
            for (int k = sp; k < word.Length(); k += 4)
            {
                mw[k] = '*';
            }

            thresh += AnyMismatchNgram(word.Length(), word, new string (mw), false);
        }

        return thresh / 3 - 1;
    }

    private IList<string> ExpandRoot(Root<string> root, string misspelled)
    {
        IList<char[]> crossProducts = new List();
        HashSet<string> result = new LinkedHashSet();
        if (!dictionary.HasFlag(root.EntryId(), dictionary.needaffix))
        {
            result.Add(root.Word());
        }

        char[] wordChars = root.Word().ToCharArray();
        // suffixes
        ProcessAffixes(false, misspelled, ((suffixLength, suffixId) =>
        {
            int stripLength = AffixStripLength(suffixId);
            if (!HasCompatibleFlags(root, suffixId) || !CheckAffixCondition(suffixId, wordChars, 0, wordChars.length - stripLength))
            {
                return;
            }

            string suffix = misspelled.Substring(misspelled.Length() - suffixLength);
            string withSuffix = root.Word().Substring(0, root.Word().Length() - stripLength) + suffix;
            result.Add(withSuffix);
            if (dictionary.IsCrossProduct(suffixId))
            {
                crossProducts.Add(withSuffix.ToCharArray());
            }
        }));
        // cross-product prefixes
        ProcessAffixes(true, misspelled, ((prefixLength, prefixId) =>
        {
            if (!dictionary.HasFlag(root.EntryId(), dictionary.AffixData(prefixId, AFFIX_FLAG)) || !dictionary.IsCrossProduct(prefixId))
            {
                return;
            }

            int stripLength = AffixStripLength(prefixId);
            string prefix = misspelled.Substring(0, prefixLength);
            foreach (char[] suffixed in crossProducts)
            {
                int stemLength = suffixed.length - stripLength;
                if (CheckAffixCondition(prefixId, suffixed, stripLength, stemLength))
                {
                    result.Add(prefix + new string (suffixed, stripLength, stemLength));
                }
            }
        }));
        // pure prefixes
        ProcessAffixes(true, misspelled, ((prefixLength, prefixId) =>
        {
            int stripLength = AffixStripLength(prefixId);
            int stemLength = wordChars.length - stripLength;
            if (HasCompatibleFlags(root, prefixId) && CheckAffixCondition(prefixId, wordChars, stripLength, stemLength))
            {
                string prefix = misspelled.Substring(0, prefixLength);
                result.Add(prefix + root.Word().Substring(stripLength));
            }
        }));
        return result.Stream().Limit(MAX_WORDS).ToList();
    }

    private void ProcessAffixes(bool prefixes, string word, AffixProcessor processor)
    {
        FST<IntsRef> fst = prefixes ? dictionary.prefixes : dictionary.suffixes;
        if (fst == null)
            return;
        FST.Arc<IntsRef> arc = fst.GetFirstArc(new FST.Arc());
        if (arc.IsFinal())
        {
            ProcessAffixIds(0, arc.NextFinalOutput(), processor);
        }

        FST.BytesReader reader = fst.GetBytesReader();
        IntsRef output = fst.outputs.GetNoOutput();
        int length = word.Length();
        int step = prefixes ? 1 : -1;
        int limit = prefixes ? length : -1;
        for (int i = prefixes ? 0 : length - 1; i != limit; i += step)
        {
            output = Dictionary.NextArc(fst, arc, reader, output, word.CharAt(i));
            if (output == null)
            {
                break;
            }

            if (arc.IsFinal())
            {
                IntsRef affixIds = fst.outputs.Add(output, arc.NextFinalOutput());
                ProcessAffixIds(prefixes ? i + 1 : length - i, affixIds, processor);
            }
        }
    }

    private void ProcessAffixIds(int affixLength, IntsRef affixIds, AffixProcessor processor)
    {
        for (int j = 0; j < affixIds.length; j++)
        {
            processor.ProcessAffix(affixLength, affixIds.ints[affixIds.offset + j]);
        }
    }

    private interface AffixProcessor
    {
        void ProcessAffix(int affixLength, int affixId);
    }

    private bool HasCompatibleFlags(Root<object> root, int affixId)
    {
        if (!dictionary.HasFlag(root.EntryId(), dictionary.AffixData(affixId, AFFIX_FLAG)))
        {
            return false;
        }

        int append = dictionary.AffixData(affixId, AFFIX_APPEND);
        return !dictionary.HasFlag(append, dictionary.needaffix) && !dictionary.HasFlag(append, dictionary.circumfix) && !dictionary.HasFlag(append, dictionary.onlyincompound);
    }

    private bool CheckAffixCondition(int suffixId, char[] word, int offset, int length)
    {
        if (length < 0)
            return false;
        int condition = dictionary.GetAffixCondition(suffixId);
        return condition == 0 || dictionary.patterns[condition].AcceptsStem(word, offset, length);
    }

    private int AffixStripLength(int affixId)
    {
        char stripOrd = dictionary.AffixData(affixId, AFFIX_STRIP_ORD);
        return dictionary.stripOffsets[stripOrd + 1] - dictionary.stripOffsets[stripOrd];
    }

    private TreeSet<Weighted<string>> RankBySimilarity(string word, IList<Weighted<string>> expanded)
    {
        double fact = (10.0 - dictionary.maxDiff) / 5.0;
        TreeSet<Weighted<string>> bySimilarity = new TreeSet();
        foreach (Weighted<string> weighted in expanded)
        {
            string guess = weighted.word;
            string lower = dictionary.ToLowerCase(guess);
            if (lower.Equals(word))
            {
                bySimilarity.Add(new Weighted(guess, weighted.score + 2000));
                break;
            }

            int re = AnyMismatchNgram(2, word, lower, true) + AnyMismatchNgram(2, lower, word, true);
            int score = 2 * Lcs(word, lower) - Math.Abs(word.Length() - lower.Length()) + CommonCharacterPositionScore(word, lower) + CommonPrefix(word, lower) + AnyMismatchNgram(4, word, lower, false) + re + (re < (word.Length() + lower.Length()) * fact ? -1000 : 0);
            bySimilarity.Add(new Weighted(guess, score));
        }

        return bySimilarity;
    }

    private IList<string> GetMostRelevantSuggestions(TreeSet<Weighted<string>> bySimilarity, HashSet<Suggestion> prevSuggestions)
    {
        IList<string> result = new List();
        bool hasExcellent = false;
        foreach (Weighted<string> weighted in bySimilarity)
        {
            if (weighted.score > 1000)
            {
                hasExcellent = true;
            }
            else if (hasExcellent)
            {
                // leave only excellent suggestions, if any
                break;
            }

            bool bad = weighted.score < -100;
            // keep the best ngram suggestions, unless in ONLYMAXDIFF mode
            if (bad && (!result.IsEmpty() || dictionary.onlyMaxDiff))
            {
                break;
            }

            if (prevSuggestions.Stream().NoneMatch(((s) => weighted.word.Contains(s.raw))) && result.Stream().NoneMatch(weighted.word.Contains()) && speller.CheckWord(weighted.word))
            {
                result.Add(weighted.word);
                if (result.Count >= dictionary.maxNGramSuggestions)
                {
                    break;
                }
            }

            if (bad)
            {
                break;
            }
        }

        return result;
    }

    internal static int CommonPrefix(CharSequence s1, CharSequence s2)
    {
        int i = 0;
        int limit = Math.Min(s1.length(), s2.length());
        while (i < limit && s1.CharAt(i) == s2.CharAt(i))
        {
            i++;
        }

        return i;
    }

    // generate an n-gram score comparing s1 and s2
    internal static int NgramScore(int n, string s1, string s2, bool weighted)
    {
        int l1 = s1.Length();
        int score = 0;
        int[] lastStarts = new int[l1];
        for (int j = 1; j <= n; j++)
        {
            int ns = 0;
            for (int i = 0; i <= (l1 - j); i++)
            {
                if (lastStarts[i] >= 0)
                {
                    int pos = IndexOfSubstring(s2, lastStarts[i], s1, i, j);
                    lastStarts[i] = pos;
                    if (pos >= 0)
                    {
                        ns++;
                        continue;
                    }
                }

                if (weighted)
                {
                    ns--;
                    if (i == 0 || i == l1 - j)
                    {
                        // side weight
                        ns--;
                    }
                }
            }

            score = score + ns;
            if (ns < 2 && !weighted)
            {
                break;
            }
        }

        return score;
    }

    // NGRAM_LONGER_WORSE flag in Hunspell
    private static int LongerWorsePenalty(int length1, int length2)
    {
        return Math.Max((length2 - length1) - 2, 0);
    }

    // NGRAM_ANY_MISMATCH flag in Hunspell
    private static int AnyMismatchNgram(int n, string s1, string s2, bool weighted)
    {
        return NgramScore(n, s1, s2, weighted) - Math.Max(Math.Abs(s2.Length() - s1.Length()) - 2, 0);
    }

    private static int IndexOfSubstring(string haystack, int haystackPos, string needle, int needlePos, int len)
    {
        char c = needle.CharAt(needlePos);
        int limit = haystack.Length() - len;
        for (int i = haystackPos; i <= limit; i++)
        {
            if (haystack.CharAt(i) == c && haystack.RegionMatches(i + 1, needle, needlePos + 1, len - 1))
            {
                return i;
            }
        }

        return -1;
    }

    private static int Lcs(string s1, string s2)
    {
        int[] lengths = new int[s2.Length() + 1];
        for (int i = 1; i <= s1.Length(); i++)
        {
            int prev = 0;
            for (int j = 1; j <= s2.Length(); j++)
            {
                int cur = lengths[j];
                lengths[j] = s1.CharAt(i - 1) == s2.CharAt(j - 1) ? prev + 1 : Math.Max(cur, lengths[j - 1]);
                prev = cur;
            }
        }

        return lengths[s2.Length()];
    }

    private static int CommonCharacterPositionScore(string s1, string s2)
    {
        int num = 0;
        int diffPos1 = -1;
        int diffPos2 = -1;
        int diff = 0;
        int i;
        for (i = 0; i < s1.Length() && i < s2.Length(); ++i)
        {
            if (s1.CharAt(i) == s2.CharAt(i))
            {
                num++;
            }
            else
            {
                if (diff == 0)
                    diffPos1 = i;
                else if (diff == 1)
                    diffPos2 = i;
                diff++;
            }
        }

        int commonScore = num > 0 ? 1 : 0;
        if (diff == 2 && i == s1.Length() && i == s2.Length() && s1.CharAt(diffPos1) == s2.CharAt(diffPos2) && s1.CharAt(diffPos2) == s2.CharAt(diffPos1))
        {
            return commonScore + 10;
        }

        return commonScore;
    }

    private record Weighted<T>(T word, int score) : IComparable<Weighted<T>>
    {
        public override string ToString()
        {
            return word + "(" + score + ")";
        }

        public virtual int CompareTo(Weighted<T> o)
        {
            int cmp = Integer.Compare(score, o.score);
            return cmp != 0 ? -cmp : word.CompareTo(o.word);
        }
    }
}
