using static Lucene.Analysis.Hunspell.Dictionary;
using static Lucene.Analysis.Hunspell.AffixedWord;
using Lucene.Internal.Hppc;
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
public class WordFormGenerator
{
    private readonly Dictionary dictionary;
    private readonly CharObjectHashMap<IList<AffixEntry>> affixes = new CharObjectHashMap<IList<AffixEntry>>();
    private readonly Stemmer stemmer;
    public WordFormGenerator(Dictionary dictionary)
    {
        this.dictionary = dictionary;
        FillAffixMap(dictionary.prefixes, AffixKind.PREFIX);
        FillAffixMap(dictionary.suffixes, AffixKind.SUFFIX);
        stemmer = new Stemmer(dictionary);
    }

    private void FillAffixMap(FST<IntsRef> fst, AffixKind kind)
    {
        if (fst == null)
            return;
        IntsRefFSTEnum<IntsRef> fstEnum = new IntsRefFSTEnum<IntsRef>(fst);
        try
        {
            while (true)
            {
                IntsRefFSTEnum<IntsRef>.InputOutput<IntsRef> io = fstEnum.Next();
                if (io == null)
                    break;
                IntsRef affixIds = io.output;
                for (int j = 0; j < affixIds.length; j++)
                {
                    int id = affixIds.ints[affixIds.offset + j];
                    char flag = dictionary.AffixData(id, AFFIX_FLAG);
                    var entry = new AffixEntry(id, flag, kind, ToString(kind, io.input), Strip(id), Condition(id));
                    IList<AffixEntry> entries;
                    int index = affixes.IndexOf(flag);
                    if (index < 0)
                    {
                        entries = new List<AffixEntry>();
                        affixes.IndexInsert(index, flag, entries);
                    }
                    else
                    {
                        entries = affixes.IndexGet(index);
                    }

                    entries.Add(entry);
                }
            }
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    private string ToString(AffixKind kind, IntsRef input)
    {
        char[] affixChars = new char[input.length];
        for (int i = 0; i < affixChars.Length; i++)
        {
            affixChars[kind == AffixKind.PREFIX ? i : affixChars.Length - i - 1] = (char)(input.ints[input.offset + i]);
        }

        return new string (affixChars);
    }

    private AffixCondition Condition(int affixId)
    {
        int condition = dictionary.GetAffixCondition(affixId);
        return condition == 0 ? AffixCondition.ALWAYS_TRUE : dictionary.patterns[condition];
    }

    private string Strip(int affixId)
    {
        int stripOrd = dictionary.AffixData(affixId, Dictionary.AFFIX_STRIP_ORD);
        int stripStart = dictionary.stripOffsets[stripOrd];
        int stripEnd = dictionary.stripOffsets[stripOrd + 1];
        return new string (dictionary.stripData, stripStart, stripEnd - stripStart);
    }

    /// <summary>
    /// Generate all word forms for all dictionary entries with the given root word. The result order
    /// is stable but not specified. This is equivalent to "unmunch" from the "hunspell-tools" package.
    /// </summary>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt the generation
    ///     by throwing an exception</param>
    public virtual IList<AffixedWord> GetAllWordForms(string root, Runnable checkCanceled)
    {
        IList<AffixedWord> result = new List<AffixedWord>();
        DictEntries entries = dictionary.LookupEntries(root);
        if (entries != null)
        {
            foreach (DictEntry entry in entries)
            {
                result.AddAll(GetAllWordForms(root, entry.GetFlags(), checkCanceled));
            }
        }

        return result;
    }

    /// <summary>
    /// Generate all word forms for the given root pretending it has the given flags (in the same
    /// format as the dictionary uses). The result order is stable but not specified. This is
    /// equivalent to "unmunch" from the "hunspell-tools" package.
    /// </summary>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt the generation
    ///     by throwing an exception</param>
    public virtual IList<AffixedWord> GetAllWordForms(string stem, string flags, Runnable checkCanceled)
    {
        var encodedFlags = dictionary.flagParsingStrategy.ParseUtfFlags(flags);
        if (!ShouldConsiderAtAll(encodedFlags))
            return new List<AffixedWord>();
        return GetAllWordForms(DictEntry.Create(stem, flags), encodedFlags, checkCanceled);
    }

    private IList<AffixedWord> GetAllWordForms(DictEntry entry, char[] encodedFlags, Runnable checkCanceled)
    {
        encodedFlags = SortAndDeduplicate(encodedFlags);
        IList<AffixedWord> result = new List<AffixedWord>();
        AffixedWord bare = new AffixedWord(entry.GetStem(), entry, new List<Affix>(), new List<Affix>());
        checkCanceled();
        if (!FlagEnumerator.HasFlagInSortedArray(dictionary.needaffix, encodedFlags, 0, encodedFlags.Length))
        {
            result.Add(bare);
        }

        result.AddAll(Expand(bare, encodedFlags, checkCanceled));
        return result;
    }

    private static char[] SortAndDeduplicate(char[] flags)
    {
        DummyArrays.Sort(flags);
        for (int i = 1; i < flags.Length; i++)
        {
            if (flags[i] == flags[i - 1])
            {
                return Deduplicate(flags);
            }
        }

        return flags;
    }

    private static char[] Deduplicate(char[] flags)
    {
        return ToSortedCharArray(CharHashSet.From(flags));
    }

    /// <summary>
    /// A sanity-check that the word form generated by affixation in {@link #getAllWordForms(String,
    /// String, Runnable)} is indeed accepted by the spell-checker and analyzed to be the form of the
    /// original dictionary entry. This can be overridden for cases where such check is unnecessary or
    /// can be done more efficiently.
    /// </summary>
    protected virtual bool CanStemToOriginal(AffixedWord derived)
    {
        string word = derived.GetWord();
        char[] chars = word.ToCharArray();
        if (IsForbiddenWord(chars, 0, chars.Length))
        {
            return false;
        }

        string stem = derived.GetDictEntry().GetStem();
        var processor = new AnonymousStemCandidateProcessor(WordContext.SIMPLE_WORD, this, stem);
        stemmer.RemoveAffixes(chars, 0, chars.Length, true, -1, -1, -1, processor);
        return processor.foundStem && !processor.foundForbidden;
    }

    private sealed class AnonymousStemCandidateProcessor : Stemmer.StemCandidateProcessor
    {
        internal bool foundStem = false;
        internal bool foundForbidden = false;
        internal override bool ProcessStemCandidate(char[] chars, int offset, int length, int lastAffix, int outerPrefix, int innerPrefix, int outerSuffix, int innerSuffix)
        {
            if (this.pclass.IsForbiddenWord(chars, offset, length))
            {
                foundForbidden = true;
                return false;
            }

            foundStem |= length == stem.Length && stem.Equals(new string (chars, offset, length));
            return !foundStem;
        }

        private readonly Lucene.Analysis.Hunspell.WordContext context;
        private readonly WordFormGenerator pclass;
        private readonly string stem;
        public AnonymousStemCandidateProcessor(Lucene.Analysis.Hunspell.WordContext context, WordFormGenerator pclass, string stem) : base(context)
        {
            this.pclass = pclass;
            this.stem = stem;
        }
    }

    private bool IsForbiddenWord(char[] chars, int offset, int length)
    {
        if (dictionary.forbiddenword != FLAG_UNSET)
        {
            IntsRef forms = dictionary.LookupWord(chars, offset, length);
            if (forms != null)
            {
                for (int i = 0; i < forms.length; i += dictionary.FormStep())
                {
                    if (dictionary.HasFlag(forms.ints[forms.offset + i], dictionary.forbiddenword))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private IList<AffixedWord> Expand(AffixedWord stem, char[] flags, Runnable checkCanceled)
    {
        IList<AffixedWord> result = new List<AffixedWord>();
        foreach (char flag in flags)
        {
            IList<AffixEntry> entries = affixes[flag];
            if (entries == null)
                continue;
            AffixKind kind = entries[0].kind;
            if (!IsCompatibleWithPreviousAffixes(stem, kind, flag))
                continue;
            foreach (AffixEntry affix in entries)
            {
                checkCanceled();
                AffixedWord derived = affix.Apply(stem, dictionary);
                if (derived != null)
                {
                    char[] append = AppendFlags(affix);
                    if (ShouldConsiderAtAll(append))
                    {
                        if (CanStemToOriginal(derived))
                        {
                            result.Add(derived);
                        }

                        if (dictionary.IsCrossProduct(affix.id))
                        {
                            result.AddAll(Expand(derived, UpdateFlags(flags, flag, append), checkCanceled));
                        }
                    }
                }
            }
        }

        return result;
    }

    private bool ShouldConsiderAtAll(char[] flags)
    {
        foreach (char flag in flags)
        {
            if (flag == dictionary.compoundBegin || flag == dictionary.compoundMiddle || flag == dictionary.compoundEnd || flag == dictionary.forbiddenword || flag == dictionary.onlyincompound)
            {
                return false;
            }
        }

        return true;
    }

    private char[] UpdateFlags(char[] flags, char toRemove, char[] toAppend)
    {
        char[] result = new char[flags.Length + toAppend.Length - 1];
        int index = 0;
        foreach (char flag in flags)
        {
            if (flag != toRemove && flag != dictionary.needaffix)
            {
                result[index++] = flag;
            }
        }

        foreach (char flag in toAppend)
        {
            result[index++] = flag;
        }

        return SortAndDeduplicate(result);
    }

    private char[] AppendFlags(AffixEntry affix)
    {
        char appendId = dictionary.AffixData(affix.id, AFFIX_APPEND);
        return appendId == 0 ? new char[0] : dictionary.flagLookup.GetFlags(appendId);
    }

    /// <summary>
    /// Traverse the whole dictionary and derive all word forms via affixation (as in {@link
    /// #getAllWordForms(String, String, Runnable)}) for each of the entries. The iteration order is
    /// undefined. Only "simple" words are returned, no compounding flags are processed. Upper- and
    /// title-case variations are not returned, even if the spellchecker accepts them.
    /// </summary>
    /// <param name = "consumer">the object that receives each derived word form</param>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt the traversal
    ///     and generation by throwing an exception</param>
    public virtual void GenerateAllSimpleWords(Action<AffixedWord> consumer, Runnable checkCanceled)
    {
        dictionary.words.ProcessAllWords(1, int.MaxValue, false, ((e) =>
        {
            string rootStr = e.Root().ToString();
            IntsRef forms = e.Forms();
            for (int i = 0; i < forms.length; i += dictionary.FormStep())
            {
                char[] encodedFlags = dictionary.flagLookup.GetFlags(forms.ints[forms.offset + i]);
                if (ShouldConsiderAtAll(encodedFlags))
                {
                    string presentableFlags = dictionary.flagParsingStrategy.PrintFlags(encodedFlags);
                    DictEntry entry = DictEntry.Create(rootStr, presentableFlags);
                    foreach (AffixedWord aw in GetAllWordForms(entry, encodedFlags, checkCanceled))
                    {
                        consumer.Accept(aw);
                    }
                }
            }
        }));
    }

    /// <summary>
    /// Given a list of words, try to produce a smaller set of dictionary entries (with some flags)
    /// that would generate these words. This is equivalent to "munch" from the "hunspell-tools"
    /// package. The algorithm tries to minimize the number of the dictionary entries to add or change,
    /// the number of flags involved, and the number of non-requested additionally generated words. All
    /// the mentioned words are in the dictionary format and case: no ICONV/OCONV/IGNORE conversions
    /// are applied.
    /// </summary>
    /// <param name = "words">the list of words to generate</param>
    /// <param name = "forbidden">the set of words to avoid generating</param>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt the generation
    ///     by throwing an exception</param>
    /// <returns>the information about suggested dictionary entries and overgenerated words, or {@code
    ///     null} if the algorithm couldn't generate anything</returns>
    public virtual EntrySuggestion Compress(IList<string> words, HashSet<string> forbidden, Runnable checkCanceled)
    {
        if (words.IsEmpty())
            return null;
        if (words.Stream().AnyMatch(forbidden.Contains))
        {
            throw new ArgumentException("'words' and 'forbidden' shouldn't intersect");
        }

        return new WordCompressor(this, words, forbidden, checkCanceled).Compress();
    }

    private record AffixEntry(int id, char flag, AffixKind kind, string affix, string strip, AffixCondition condition)
    {
        internal virtual AffixedWord Apply(AffixedWord stem, Dictionary dictionary)
        {
            string word = stem.GetWord();
            bool isPrefix = kind == AffixKind.PREFIX;
            if (!(isPrefix ? word.StartsWith(strip, StringComparison.Ordinal) : word.EndsWith(strip, StringComparison.Ordinal)))
                return null;
            string stripped = isPrefix ? word.Substring(strip.Length) : word.Substring(0, word.Length - strip.Length);
            if (!condition.AcceptsStem(stripped))
                return null;
            string applied = isPrefix ? affix + stripped : stripped + affix;
            IList<Affix> prefixes = isPrefix ? new List<Affix>(stem.GetPrefixes()) : stem.GetPrefixes();
            IList<Affix> suffixes = isPrefix ? stem.GetSuffixes() : new List<Affix>(stem.GetSuffixes());
            (isPrefix ? prefixes : suffixes).Add(0, new Affix(dictionary, id));
            return new AffixedWord(applied, stem.GetDictEntry(), prefixes, suffixes);
        }
    }

    private bool IsCompatibleWithPreviousAffixes(AffixedWord stem, AffixKind kind, char flag)
    {
        bool isPrefix = kind == AffixKind.PREFIX;
        IList<Affix> sameAffixes = isPrefix ? stem.GetPrefixes() : stem.GetSuffixes();
        int size = sameAffixes.Count;
        if (size == 2)
            return false;
        if (isPrefix && size == 1 && !dictionary.complexPrefixes)
            return false;
        if (!isPrefix && !stem.GetPrefixes().IsEmpty())
            return false;
        if (size == 1 && !dictionary.IsFlagAppendedByAffix(sameAffixes[0].affixId, flag))
        {
            return false;
        }

        return true;
    }

    private class WordCompressor
    {
        private readonly IComparer<State> solutionFitness = Comparator.ComparingInt(((State s) => -s.potentialCoverage)).ThenComparingInt(((s) => s.stemToFlags.Count)).ThenComparingInt(((s) => s.underGenerated)).ThenComparingInt(((s) => s.overGenerated));
        private readonly HashSet<string> forbidden;
        private readonly Runnable checkCanceled;
        private readonly HashSet<string> wordSet;
        private readonly HashSet<string> existingStems;
        private readonly Dictionary<string, HashSet<FlagSet>> stemToPossibleFlags = new Dictionary<string, HashSet<FlagSet>>();
        private readonly Dictionary<string, HashSet<string>> stemsToForms = new LinkedHashMap<string, HashSet<string>>();
        internal WordCompressor(WordFormGenerator pclass, IList<string> words, HashSet<string> forbidden, Runnable checkCanceled)
        {
            this.pclass = pclass;
            this.forbidden = forbidden;
            this.checkCanceled = checkCanceled;
            wordSet = new HashSet<string>(words);
            foreach (string word in words)
            {
                checkCanceled();
                stemToPossibleFlags.ComputeIfAbsent(word, ((_) => new LinkedHashSet<FlagSet>()));
                var processor = new AnonymousStemCandidateProcessor1(WordContext.SIMPLE_WORD, this, word);
                processor.RegisterStem(word);
                this.pclass.stemmer.RemoveAffixes(word.ToCharArray(), 0, word.Length, true, -1, -1, -1, processor);
            }

            existingStems = stemsToForms.KeySet().Stream().Filter(((stem) => this.pclass.dictionary.LookupEntries(stem) != null)).Collect(Collectors.ToSet<string>());
        }

        private sealed class AnonymousStemCandidateProcessor1 : Stemmer.StemCandidateProcessor
        {
            internal override bool ProcessStemCandidate(char[] chars, int offset, int length, int lastAffix, int outerPrefix, int innerPrefix, int outerSuffix, int innerSuffix)
            {
                string candidate = new string (chars, offset, length);
                CharHashSet flags = new CharHashSet();
                if (outerPrefix >= 0)
                    flags.Add(this.pclass.pclass.dictionary.AffixData(outerPrefix, AFFIX_FLAG));
                if (innerPrefix >= 0)
                    flags.Add(this.pclass.pclass.dictionary.AffixData(innerPrefix, AFFIX_FLAG));
                if (outerSuffix >= 0)
                    flags.Add(this.pclass.pclass.dictionary.AffixData(outerSuffix, AFFIX_FLAG));
                if (innerSuffix >= 0)
                    flags.Add(this.pclass.pclass.dictionary.AffixData(innerSuffix, AFFIX_FLAG));
                FlagSet flagSet = new FlagSet(flags, this.pclass.pclass.dictionary);
                StemWithFlags swf = new StemWithFlags(candidate, Set.Of(flagSet));
                if (this.pclass.forbidden.IsEmpty() || this.pclass.AllGenerated(swf).Stream().NoneMatch(this.pclass.forbidden.Contains))
                {
                    RegisterStem(candidate);
                    this.pclass.stemToPossibleFlags.ComputeIfAbsent(candidate, ((_) => new LinkedHashSet<FlagSet>())).Add(flagSet);
                }

                return true;
            }

            internal void RegisterStem(string stem)
            {
                this.pclass.stemsToForms.ComputeIfAbsent(stem, ((_) => new LinkedHashSet<string>())).Add(word);
            }

            private readonly WordCompressor pclass;
            private readonly string word;

            public AnonymousStemCandidateProcessor1(Lucene.Analysis.Hunspell.WordContext context, WordCompressor pclass, string word) : base(context)
            {
                this.pclass = pclass;
                this.word = word;
            }
        }

        internal virtual EntrySuggestion Compress()
        {
            IComparer<string> stemSorter = Comparator.Comparing(((string s) => existingStems.Contains(s))).ThenComparing(WrapperUtils.Create(((string s) => stemsToForms[s].Count))).Reversed();
            IList<string> sortedStems = stemsToForms.KeySet().Stream().Sorted(stemSorter).ToList();
            Special.PriorityQueue<State> queue = new Special.PriorityQueue<State>(solutionFitness);
            HashSet<Dictionary<string, HashSet<FlagSet>>> visited = new HashSet<Dictionary<string, HashSet<FlagSet>>>(StemToFlagsComparer.Instance);
            queue.Offer(new State(Map.Of<string, HashSet<FlagSet>>(), wordSet.Count, 0, 0));
            State result = null;
            while (!queue.IsEmpty())
            {
                State state = queue.Poll();
                if (state.underGenerated == 0)
                {
                    result = state;
                    break;
                }

                foreach (string stem in sortedStems)
                {
                    if (!state.stemToFlags.ContainsKey(stem))
                    {
                        var withStem = AddStem(state, stem);
                        if (visited.Add(withStem))
                        {
                            var next = NewState(withStem);
                            if (next != null && (state.underGenerated > next.underGenerated || next.potentialCoverage > state.potentialCoverage))
                            {
                                queue.Offer(next);
                            }
                        }
                    }
                }

                if (state.potentialCoverage < wordSet.Count)
                {
                    // don't add flags until the suggested entries can potentially cover all requested forms
                    continue;
                }

                foreach (KeyValuePair<string, HashSet<FlagSet>> entry in state.stemToFlags.EntrySet())
                {
                    foreach (FlagSet flags in stemToPossibleFlags[entry.GetKey()])
                    {
                        if (!entry.GetValue().Contains(flags))
                        {
                            var withFlags = AddFlags(state, entry.GetKey(), flags);
                            if (visited.Add(withFlags))
                            {
                                var next = NewState(withFlags);
                                if (next != null && state.underGenerated > next.underGenerated)
                                {
                                    queue.Offer(next);
                                }
                            }
                        }
                    }
                }
            }

            return result == null ? null : ToSuggestion(result);
        }

        internal virtual EntrySuggestion ToSuggestion(State state)
        {
            IList<DictEntry> toEdit = new List<DictEntry>();
            IList<DictEntry> toAdd = new List<DictEntry>();
            foreach (KeyValuePair<string, HashSet<FlagSet>> entry in state.stemToFlags.EntrySet())
            {
                AddEntry(toEdit, toAdd, entry.GetKey(), FlagSet.Flatten(entry.GetValue()));
            }

            IList<string> extraGenerated = new List<string>();
            foreach (string extra in AllGenerated(state.stemToFlags).Distinct().Sorted().ToList())
            {
                if (wordSet.Contains(extra) || existingStems.Contains(extra))
                    continue;
                if (forbidden.Contains(extra) && this.pclass.dictionary.forbiddenword != FLAG_UNSET)
                {
                    AddEntry(toEdit, toAdd, extra, CharHashSet.From(this.pclass.dictionary.forbiddenword));
                }
                else
                {
                    extraGenerated.Add(extra);
                }
            }

            return new EntrySuggestion(toEdit, toAdd, extraGenerated);
        }

        private void AddEntry(IList<DictEntry> toEdit, IList<DictEntry> toAdd, string stem, CharHashSet flags)
        {
            string flagString = ToFlagString(flags);
            (existingStems.Contains(stem) ? toEdit : toAdd).Add(DictEntry.Create(stem, flagString));
        }

        private Dictionary<string, HashSet<FlagSet>> AddStem(State state, string stem)
        {
            Dictionary<string, HashSet<FlagSet>> stemToFlags = new LinkedHashMap<string, HashSet<FlagSet>>(state.stemToFlags);
            stemToFlags.Put(stem, new HashSet<FlagSet>());
            return stemToFlags;
        }

        private Dictionary<string, HashSet<FlagSet>> AddFlags(State state, string stem, FlagSet flags)
        {
            Dictionary<string, HashSet<FlagSet>> stemToFlags = new LinkedHashMap<string, HashSet<FlagSet>>(state.stemToFlags);
            HashSet<FlagSet> flagSets = new LinkedHashSet<FlagSet>(stemToFlags[stem]);
            flagSets.Add(flags);
            stemToFlags.Put(stem, flagSets);
            return stemToFlags;
        }

        private State NewState(Dictionary<string, HashSet<FlagSet>> stemToFlags)
        {
            HashSet<string> allGenerated = AllGenerated(stemToFlags).Collect(Collectors.ToSet<string>());
            int overGenerated = 0;
            foreach (string s in allGenerated)
            {
                if (forbidden.Contains(s))
                    return null;
                if (!wordSet.Contains(s))
                    overGenerated++;
            }

            int potentialCoverage = (int)(stemToFlags.KeySet().Stream().FlatMap(((s) => stemsToForms[s].Stream())).Distinct().Count());
            return new State(stemToFlags, (int)(wordSet.Stream().Filter(((s) => !allGenerated.Contains(s))).Count()), overGenerated, potentialCoverage);
        }

        private sealed class StemToFlagsComparer : IEqualityComparer<Dictionary<string, HashSet<FlagSet>>>
        {
            internal static readonly StemToFlagsComparer Instance = new StemToFlagsComparer();
            internal static readonly IEqualityComparer<HashSet<FlagSet>> FlagSetSetComparer = HashSet<FlagSet>.CreateSetComparer();

            public bool Equals(Dictionary<string, HashSet<FlagSet>>? x, Dictionary<string, HashSet<FlagSet>>? y)
            {
                if (ReferenceEquals(x, y))
                    return true;
                if (x is null || y is null || x.Count != y.Count)
                    return false;
                foreach (var entry in x)
                {
                    if (!y.TryGetValue(entry.Key, out var yv) || !entry.Value.SetEquals(yv))
                        return false;
                }

                return true;
            }

            public int GetHashCode(Dictionary<string, HashSet<FlagSet>> obj)
            {
                int hash = 0;
                foreach (var entry in obj)
                {
                    hash += HashCode.Combine(entry.Key, FlagSetSetComparer.GetHashCode(entry.Value));
                }

                return hash;
            }
        }

        private readonly Dictionary<StemWithFlags, IList<string>> expansionCache = new Dictionary<StemWithFlags, IList<string>>();
        private record StemWithFlags(string stem, HashSet<FlagSet> flags)
        {
            public virtual bool Equals(StemWithFlags? other)
            {
                return other is not null && string.Equals(stem, other.stem, StringComparison.Ordinal) && flags.SetEquals(other.flags);
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(stem, StemToFlagsComparer.FlagSetSetComparer.GetHashCode(flags));
            }
        }

        private IList<string> AllGenerated(StemWithFlags swc)
        {
            Func<StemWithFlags, IList<string>> expandToWords = ((e) => Expand(e.stem, FlagSet.Flatten(e.flags)).Stream().Map(((w) => w.GetWord())).ToList());
            return expansionCache.ComputeIfAbsent(swc, expandToWords);
        }

        private Stream<string> AllGenerated(Dictionary<string, HashSet<FlagSet>> stemToFlags)
        {
            return stemToFlags.EntrySet().Stream().FlatMap(((entry) => AllGenerated(new StemWithFlags(entry.GetKey(), entry.GetValue())).Stream()));
        }

        private IList<AffixedWord> Expand(string stem, CharHashSet flagSet)
        {
            return this.pclass.GetAllWordForms(stem, ToFlagString(flagSet), checkCanceled);
        }

        private string ToFlagString(CharHashSet flagSet)
        {
            return this.pclass.dictionary.flagParsingStrategy.PrintFlags(Dictionary.ToSortedCharArray(flagSet));
        }

        private readonly WordFormGenerator pclass;
    }

    private record FlagSet(CharHashSet flags, Dictionary dictionary)
    {
        internal static CharHashSet Flatten(HashSet<FlagSet> flagSets)
        {
            CharHashSet set = new CharHashSet(flagSets.Count << 1);
            flagSets.ForEach(((flagSet) => set.AddAll(flagSet.flags)));
            return set;
        }

        public override string ToString()
        {
            return dictionary.flagParsingStrategy.PrintFlags(Dictionary.ToSortedCharArray(flags));
        }
    }

    private record State(Dictionary<string, HashSet<FlagSet>> stemToFlags, int underGenerated, int overGenerated, int potentialCoverage)
    {
    }
}