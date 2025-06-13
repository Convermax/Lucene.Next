using Lucene.Analysis;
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
internal sealed class Stemmer
{
    private readonly Dictionary dictionary;
    // it's '1' if we have no stem exceptions, otherwise every other form
    // is really an ID pointing to the exception table
    private readonly int formStep;
    /// <summary>
    /// Constructs a new Stemmer which will use the provided Dictionary to create its stems.
    /// </summary>
    /// <param name = "dictionary">Dictionary that will be used to create the stems</param>
    public Stemmer(Dictionary dictionary)
    {
        this.dictionary = dictionary;
        formStep = dictionary.FormStep();
    }

    /// <summary>
    /// Find the stem(s) of the provided word.
    /// </summary>
    /// <param name = "word">Word to find the stems for</param>
    /// <returns>List of stems for the word</returns>
    public IList<CharsRef> Stem(string word)
    {
        return Stem(word.ToCharArray(), word.Length());
    }

    /// <summary>
    /// Find the stem(s) of the provided word
    /// </summary>
    /// <param name = "word">Word to find the stems for</param>
    /// <returns>List of stems for the word</returns>
    public IList<CharsRef> Stem(char[] word, int length)
    {
        IList<CharsRef> list = new List();
        Analyze(word, length, ((stem, formID, morphDataId, outerPrefix, innerPrefix, outerSuffix, innerSuffix) =>
        {
            list.Add(NewStem(stem, morphDataId));
            return true;
        }));
        return list;
    }

    internal void Analyze(char[] word, int length, RootProcessor processor)
    {
        if (dictionary.MayNeedInputCleaning())
        {
            CharsRef scratchSegment = new CharsRef(word, 0, length);
            if (dictionary.NeedsInputCleaning(scratchSegment))
            {
                StringBuilder segment = new StringBuilder();
                dictionary.CleanInput(scratchSegment, segment);
                char[] scratchBuffer = new char[segment.Length()];
                length = segment.Length();
                segment.GetChars(0, length, scratchBuffer, 0);
                word = scratchBuffer;
            }
        }

        if (length == 0)
        {
            return;
        }

        if (!DoStem(word, 0, length, WordContext.SIMPLE_WORD, processor))
        {
            return;
        }

        WordCase wordCase = CaseOf(word, length);
        if (wordCase == WordCase.UPPER || wordCase == WordCase.TITLE)
        {
            CaseVariationProcessor variationProcessor = ((variant, varLength, originalCase) => DoStem(variant, 0, varLength, WordContext.SIMPLE_WORD, processor));
            VaryCase(word, length, wordCase, variationProcessor);
        }
    }

    public interface CaseVariationProcessor
    {
        bool Process(char[] word, int length, WordCase originalCase);
    }

    internal bool VaryCase(char[] word, int length, WordCase wordCase, CaseVariationProcessor processor)
    {
        char[] titleBuffer = wordCase == WordCase.UPPER ? CaseFoldTitle(word, length) : null;
        if (wordCase == WordCase.UPPER)
        {
            char[] aposCase = CapitalizeAfterApostrophe(titleBuffer, length);
            if (aposCase != null && !processor.Process(aposCase, length, wordCase))
            {
                return false;
            }

            if (!processor.Process(titleBuffer, length, wordCase))
            {
                return false;
            }

            if (dictionary.checkSharpS && !VarySharpS(titleBuffer, length, processor))
            {
                return false;
            }
        }

        if (dictionary.IsDotICaseChangeDisallowed(word))
        {
            return true;
        }

        char[] lowerBuffer = CaseFoldLower(titleBuffer != null ? titleBuffer : word, length);
        if (!processor.Process(lowerBuffer, length, wordCase))
        {
            return false;
        }

        if (wordCase == WordCase.UPPER && dictionary.checkSharpS && !VarySharpS(lowerBuffer, length, processor))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// returns EXACT_CASE,TITLE_CASE, or UPPER_CASE type for the word
    /// </summary>
    internal WordCase CaseOf(char[] word, int length)
    {
        if (dictionary.ignoreCase || length == 0 || Character.IsLowerCase(word[0]))
        {
            return WordCase.MIXED;
        }

        return WordCase.CaseOf(word, length);
    }

    /// <summary>
    /// folds titlecase variant of word to titleBuffer
    /// </summary>
    private char[] CaseFoldTitle(char[] word, int length)
    {
        char[] titleBuffer = new char[length];
        Array.Copy(word, 0, titleBuffer, 0, length);
        for (int i = 1; i < length; i++)
        {
            titleBuffer[i] = dictionary.CaseFold(titleBuffer[i]);
        }

        return titleBuffer;
    }

    /// <summary>
    /// folds lowercase variant of word (title cased) to lowerBuffer
    /// </summary>
    private char[] CaseFoldLower(char[] word, int length)
    {
        char[] lowerBuffer = new char[length];
        Array.Copy(word, 0, lowerBuffer, 0, length);
        lowerBuffer[0] = dictionary.CaseFold(lowerBuffer[0]);
        return lowerBuffer;
    }

    // Special prefix handling for Catalan, French, Italian:
    // prefixes separated by apostrophe (SANT'ELIA -> Sant'+Elia).
    private static char[] CapitalizeAfterApostrophe(char[] word, int length)
    {
        for (int i = 1; i < length - 1; i++)
        {
            if (word[i] == '\'')
            {
                char next = word[i + 1];
                char upper = Character.ToUpperCase(next);
                if (upper != next)
                {
                    char[] copy = ArrayUtil.CopyOfSubArray(word, 0, length);
                    copy[i + 1] = Character.ToUpperCase(upper);
                    return copy;
                }
            }
        }

        return null;
    }

    private bool VarySharpS(char[] word, int length, CaseVariationProcessor processor)
    {
        Stream<string> result = new Anonymousobject(length, word).ReplaceSS(0, 0);
        if (result == null)
            return true;
        string src = new string (word, 0, length);
        foreach (string s in result.ToList())
        {
            if (!s.Equals(src) && !processor.Process(s.ToCharArray(), s.Length(), null))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class Anonymousobject : object
    {
        internal int FindSS(int start)
        {
            for (int i = start; i < length - 1; i++)
            {
                if (word[i] == 's' && word[i + 1] == 's')
                {
                    return i;
                }
            }

            return -1;
        }

        internal Stream<string> ReplaceSS(int start, int depth)
        {
            if (depth > 5)
            {
                // cut off too large enumeration
                return Stream.Of(new string (word, start, length - start));
            }

            int ss = FindSS(start);
            if (ss < 0)
            {
                return null;
            }
            else
            {
                string prefix = new string (word, start, ss - start);
                Stream<string> tails = ReplaceSS(ss + 2, depth + 1);
                if (tails == null)
                {
                    tails = Stream.Of(new string (word, ss + 2, length - ss - 2));
                }

                return tails.FlatMap(((s) => Stream.Of(prefix + "ss" + s, prefix + "ß" + s)));
            }
        }

        private readonly int length;
        private readonly char[] word;
        public Anonymousobject(int length, char[] word)
        {
            this.length = length;
            this.word = word;
        }
    }

    internal bool DoStem(char[] word, int offset, int length, WordContext context, RootProcessor processor)
    {
        IntsRef forms = dictionary.LookupWord(word, offset, length);
        if (forms != null)
        {
            for (int i = 0; i < forms.length; i += formStep)
            {
                int entryId = forms.ints[forms.offset + i];
                // we can't add this form, it's a pseudostem requiring an affix
                if (dictionary.HasFlag(entryId, dictionary.needaffix))
                {
                    continue;
                }

                if ((context == WordContext.COMPOUND_BEGIN || context == WordContext.COMPOUND_MIDDLE) && dictionary.HasFlag(entryId, dictionary.compoundForbid))
                {
                    return false;
                }

                if (!IsRootCompatibleWithContext(context, -1, entryId))
                {
                    continue;
                }

                CharsRef charsRef = new CharsRef(word, offset, length);
                if (!processor.ProcessRoot(charsRef, entryId, MorphDataId(forms, i), -1, -1, -1, -1))
                {
                    return false;
                }
            }
        }

        StemCandidateProcessor stemProcessor = new AnonymousStemCandidateProcessor(context, this, processor);
        return RemoveAffixes(word, offset, length, true, -1, -1, -1, stemProcessor);
    }

    private sealed class AnonymousStemCandidateProcessor : StemCandidateProcessor
    {
        internal override bool ProcessStemCandidate(char[] word, int offset, int length, int lastAffix, int outerPrefix, int innerPrefix, int outerSuffix, int innerSuffix)
        {
            IntsRef forms = this.pclass.dictionary.LookupWord(word, offset, length);
            if (forms == null)
                return true;
            char flag = this.pclass.dictionary.AffixData(lastAffix, Dictionary.AFFIX_FLAG);
            int prefixId = innerPrefix >= 0 ? innerPrefix : outerPrefix;
            for (int i = 0; i < forms.length; i += this.pclass.formStep)
            {
                int entryId = forms.ints[forms.offset + i];
                if (this.pclass.dictionary.HasFlag(entryId, flag) || this.pclass.dictionary.IsFlagAppendedByAffix(prefixId, flag))
                {
                    if (innerPrefix < 0 && outerPrefix >= 0)
                    {
                        char prefixFlag = this.pclass.dictionary.AffixData(outerPrefix, Dictionary.AFFIX_FLAG);
                        if (!this.pclass.dictionary.HasFlag(entryId, prefixFlag) && !this.pclass.dictionary.IsFlagAppendedByAffix(lastAffix, prefixFlag))
                        {
                            continue;
                        }
                    }

                    if (!this.pclass.IsRootCompatibleWithContext(context, lastAffix, entryId))
                    {
                        continue;
                    }

                    if (!processor.ProcessRoot(new CharsRef(word, offset, length), entryId, this.pclass.MorphDataId(forms, i), outerPrefix, innerPrefix, outerSuffix, innerSuffix))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private readonly Lucene.Analysis.Hunspell.WordContext context;
        private readonly Stemmer pclass;
        private readonly RootProcessor processor;
        public AnonymousStemCandidateProcessor(Lucene.Analysis.Hunspell.WordContext context, Stemmer pclass, RootProcessor processor) : base(context)
        {
            this.context = context;
            this.pclass = pclass;
            this.processor = processor;
        }
    }

    /// <summary>
    /// Find the unique stem(s) of the provided word
    /// </summary>
    /// <param name = "word">Word to find the stems for</param>
    /// <returns>List of stems for the word</returns>
    public IList<CharsRef> UniqueStems(char[] word, int length)
    {
        IList<CharsRef> stems = Stem(word, length);
        if (stems.Count < 2)
        {
            return stems;
        }

        CharArraySet terms = new CharArraySet(8, dictionary.ignoreCase);
        IList<CharsRef> deduped = new List();
        foreach (CharsRef s in stems)
        {
            if (!terms.Contains(s))
            {
                deduped.Add(s);
                terms.Add(s);
            }
        }

        return deduped;
    }

    public interface RootProcessor
    {
        /// <summary>
        /// </summary>
        /// <param name = "stem">the text of the found dictionary entry</param>
        /// <param name = "formID">internal id of the dictionary entry, e.g. to be used in {@link
        ///     Dictionary#hasFlag(int, char)}</param>
        /// <param name = "morphDataId">the id of the custom morphological data (0 if none), to be used with
        ///     {@link Dictionary#morphData}</param>
        /// <param name = "outerPrefix">the id of the outer prefix applied to the stem, or -1 if none</param>
        /// <param name = "innerPrefix">the id of the inner prefix applied to the stem, or -1 if none</param>
        /// <param name = "outerSuffix">the id of the outer suffix applied to the stem, or -1 if none</param>
        /// <param name = "innerSuffix">the id of the inner suffix applied to the stem, or -1 if none</param>
        /// <returns>whether the processing should be continued</returns>
        bool ProcessRoot(CharsRef stem, int formID, int morphDataId, int outerPrefix, int innerPrefix, int outerSuffix, int innerSuffix);
    }

    private string StemException(int morphDataId)
    {
        if (morphDataId > 0)
        {
            string data = dictionary.morphData[morphDataId];
            int start = data.StartsWith("st:") ? 0 : data.IndexOf(" st:");
            if (start >= 0)
            {
                int nextSpace = data.IndexOf(' ', start + 3);
                return data.Substring(start + 3, nextSpace < 0 ? data.Length() : nextSpace);
            }
        }

        return null;
    }

    private CharsRef NewStem(CharsRef stem, int morphDataId)
    {
        string exception = StemException(morphDataId);
        if (dictionary.oconv != null)
        {
            StringBuilder scratchSegment = new StringBuilder();
            if (exception != null)
            {
                scratchSegment.Append(exception);
            }
            else
            {
                scratchSegment.Append(stem.chars, stem.offset, stem.length);
            }

            dictionary.oconv.ApplyMappings(scratchSegment);
            char[] cleaned = new char[scratchSegment.Length()];
            scratchSegment.GetChars(0, cleaned.Length, cleaned, 0);
            return new CharsRef(cleaned, 0, cleaned.Length);
        }
        else
        {
            if (exception != null)
            {
                return new CharsRef(exception);
            }
            else
            {
                return stem;
            }
        }
    }

    /// <summary>
    /// Generates a list of stems for the provided word. It's called recursively when applying affixes
    /// one by one, setting {@code (inner/outer)(Suffix/Prefix)} parameters to non-negative values as
    /// that happens.
    /// </summary>
    /// <param name = "word">Word to generate the stems for</param>
    /// <param name = "doPrefix">true if we should remove prefixes</param>
    /// <returns>whether the processing should be continued</returns>
    internal bool RemoveAffixes(char[] word, int offset, int length, bool doPrefix, int outerPrefix, int innerPrefix, int outerSuffix, StemCandidateProcessor processor)
    {
        FST.Arc<IntsRef> arc = new FST.Arc();
        if (doPrefix && dictionary.prefixes != null)
        {
            FST<IntsRef> fst = dictionary.prefixes;
            FST.BytesReader reader = fst.GetBytesReader();
            fst.GetFirstArc(arc);
            IntsRef output = fst.outputs.GetNoOutput();
            int limit = dictionary.fullStrip ? length + 1 : length;
            for (int i = 0; i < limit; i++)
            {
                if (i > 0)
                {
                    output = Dictionary.NextArc(fst, arc, reader, output, word[offset + i - 1]);
                    if (output == null)
                    {
                        break;
                    }
                }

                if (!arc.IsFinal())
                {
                    continue;
                }

                IntsRef prefixes = fst.outputs.Add(output, arc.NextFinalOutput());
                for (int j = 0; j < prefixes.length; j++)
                {
                    int prefix = prefixes.ints[prefixes.offset + j];
                    if (prefix == outerPrefix)
                    {
                        continue;
                    }

                    if (IsAffixCompatible(prefix, true, outerPrefix, outerSuffix, processor.context))
                    {
                        char[] strippedWord = StripAffix(word, offset, length, i, prefix, true);
                        if (strippedWord == null)
                        {
                            continue;
                        }

                        bool pureAffix = strippedWord == word;
                        if (!ApplyAffix(strippedWord, pureAffix ? offset + i : 0, pureAffix ? length - i : strippedWord.Length, prefix, true, outerPrefix, innerPrefix, outerSuffix, processor))
                        {
                            return false;
                        }
                    }
                }
            }
        }

        if (dictionary.suffixes != null)
        {
            FST<IntsRef> fst = dictionary.suffixes;
            FST.BytesReader reader = fst.GetBytesReader();
            fst.GetFirstArc(arc);
            IntsRef output = fst.outputs.GetNoOutput();
            int limit = dictionary.fullStrip ? 0 : 1;
            for (int i = length; i >= limit; i--)
            {
                if (i < length)
                {
                    output = Dictionary.NextArc(fst, arc, reader, output, word[offset + i]);
                    if (output == null)
                    {
                        break;
                    }
                }

                if (!arc.IsFinal())
                {
                    continue;
                }

                IntsRef suffixes = fst.outputs.Add(output, arc.NextFinalOutput());
                for (int j = 0; j < suffixes.length; j++)
                {
                    int suffix = suffixes.ints[suffixes.offset + j];
                    if (suffix == outerSuffix)
                    {
                        continue;
                    }

                    if (IsAffixCompatible(suffix, false, outerPrefix, outerSuffix, processor.context))
                    {
                        char[] strippedWord = StripAffix(word, offset, length, length - i, suffix, false);
                        if (strippedWord == null)
                        {
                            continue;
                        }

                        bool pureAffix = strippedWord == word;
                        if (!ApplyAffix(strippedWord, pureAffix ? offset : 0, pureAffix ? i : strippedWord.Length, suffix, false, outerPrefix, innerPrefix, outerSuffix, processor))
                        {
                            return false;
                        }
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// </summary>
    /// <returns>null if affix conditions isn't met; a reference to the same char[] if the affix has no
    ///     strip data and can thus be simply removed, or a new char[] containing the word affix
    ///     removal</returns>
    private char[] StripAffix(char[] word, int offset, int length, int affixLen, int affix, bool isPrefix)
    {
        int deAffixedLen = length - affixLen;
        int stripOrd = dictionary.AffixData(affix, Dictionary.AFFIX_STRIP_ORD);
        int stripStart = dictionary.stripOffsets[stripOrd];
        int stripEnd = dictionary.stripOffsets[stripOrd + 1];
        int stripLen = stripEnd - stripStart;
        if (stripLen + deAffixedLen == 0)
            return null;
        char[] stripData = dictionary.stripData;
        int condition = dictionary.GetAffixCondition(affix);
        if (condition != 0)
        {
            int deAffixedOffset = isPrefix ? offset + affixLen : offset;
            if (!dictionary.patterns[condition].AcceptsStem(word, deAffixedOffset, deAffixedLen))
            {
                return null;
            }
        }

        if (stripLen == 0)
            return word;
        char[] strippedWord = new char[stripLen + deAffixedLen];
        Array.Copy(word, offset + (isPrefix ? affixLen : 0), strippedWord, isPrefix ? stripLen : 0, deAffixedLen);
        Array.Copy(stripData, stripStart, strippedWord, isPrefix ? 0 : deAffixedLen, stripLen);
        return strippedWord;
    }

    private bool IsAffixCompatible(int affix, bool isPrefix, int outerPrefix, int outerSuffix, WordContext context)
    {
        int append = dictionary.AffixData(affix, Dictionary.AFFIX_APPEND);
        bool previousWasPrefix = outerSuffix < 0 && outerPrefix >= 0;
        if (context.IsCompound())
        {
            if (!isPrefix && dictionary.HasFlag(append, dictionary.compoundForbid))
            {
                return false;
            }

            if (!context.IsAffixAllowedWithoutSpecialPermit(isPrefix) && !dictionary.HasFlag(append, dictionary.compoundPermit))
            {
                return false;
            }

            if (context == WordContext.COMPOUND_END && !isPrefix && !previousWasPrefix && dictionary.HasFlag(append, dictionary.onlyincompound))
            {
                return false;
            }
        }
        else if (dictionary.HasFlag(append, dictionary.onlyincompound))
        {
            return false;
        }

        if (outerPrefix == -1 && outerSuffix == -1)
        {
            return true;
        }

        if (dictionary.IsCrossProduct(affix))
        {
            // cross-check incoming continuation class (flag of previous affix) against this affix's flags
            if (previousWasPrefix)
                return true;
            if (outerSuffix >= 0)
            {
                char prevFlag = dictionary.AffixData(outerSuffix, Dictionary.AFFIX_FLAG);
                return dictionary.HasFlag(append, prevFlag);
            }
        }

        return false;
    }

    /// <summary>
    /// Applies the affix rule to the given word, producing a list of stems if any are found.
    /// Non-negative {@code (inner/outer)(Suffix/Prefix)} parameters indicate the already applied
    /// affixes.
    /// </summary>
    /// <param name = "word">Char array containing the word with the affix removed and the strip added</param>
    /// <param name = "offset">where the word actually starts in the array</param>
    /// <param name = "length">the length of the stripped word</param>
    /// <param name = "affix">the id of the affix in {@link Dictionary#affixData}</param>
    /// <param name = "prefix">true if we are removing a prefix (false if it's a suffix)</param>
    /// <returns>whether the processing should be continued</returns>
    private bool ApplyAffix(char[] word, int offset, int length, int affix, bool prefix, int outerPrefix, int innerPrefix, int outerSuffix, StemCandidateProcessor processor)
    {
        int prefixId = innerPrefix >= 0 ? innerPrefix : outerPrefix;
        int previousAffix = outerSuffix >= 0 ? outerSuffix : prefixId;
        int innerSuffix = -1;
        if (prefix)
        {
            if (outerPrefix < 0)
                outerPrefix = affix;
            else
                innerPrefix = affix;
        }
        else
        {
            if (outerSuffix < 0)
                outerSuffix = affix;
            else
                innerSuffix = affix;
        }

        bool skipLookup = NeedsAnotherAffix(affix, previousAffix, !prefix, prefixId);
        if (!skipLookup && !processor.ProcessStemCandidate(word, offset, length, affix, outerPrefix, innerPrefix, outerSuffix, innerSuffix))
        {
            return false;
        }

        if (innerSuffix >= 0)
            return true;
        int recursionDepth = (outerSuffix >= 0 ? 1 : 0) + (innerPrefix >= 0 ? 2 : outerPrefix >= 0 ? 1 : 0) - 1;
        if (dictionary.IsCrossProduct(affix) && recursionDepth <= 1)
        {
            char flag = dictionary.AffixData(affix, Dictionary.AFFIX_FLAG);
            bool doPrefix;
            if (recursionDepth == 0)
            {
                if (prefix)
                {
                    doPrefix = dictionary.complexPrefixes && dictionary.IsSecondStagePrefix(flag); // we took away the first prefix.
                // COMPLEXPREFIXES = true:  combine with a second prefix and another suffix
                // COMPLEXPREFIXES = false: combine with a suffix
                }
                else if (!dictionary.complexPrefixes && dictionary.IsSecondStageSuffix(flag))
                {
                    doPrefix = false; // we took away a suffix.
                // COMPLEXPREFIXES = true: we don't recurse! only one suffix allowed
                // COMPLEXPREFIXES = false: combine with another suffix
                }
                else
                {
                    return true;
                }
            }
            else
            {
                if (prefix && dictionary.complexPrefixes)
                {
                    doPrefix = true; // we took away the second prefix: go look for another suffix
                }
                else if (prefix || dictionary.complexPrefixes || !dictionary.IsSecondStageSuffix(flag))
                {
                    return true;
                }
                else
                {
                    // we took away a prefix, then a suffix: go look for another suffix
                    doPrefix = false;
                }
            }

            return RemoveAffixes(word, offset, length, doPrefix, outerPrefix, innerPrefix, outerSuffix, processor);
        }

        return true;
    }

    internal abstract class StemCandidateProcessor
    {
        private readonly WordContext context;
        internal StemCandidateProcessor(WordContext context)
        {
            this.context = context;
        }

        internal abstract bool ProcessStemCandidate(char[] word, int offset, int length, int lastAffix, int outerPrefix, int innerPrefix, int outerSuffix, int innerSuffix);
    }

    private bool IsRootCompatibleWithContext(WordContext context, int lastAffix, int entryId)
    {
        if (!context.IsCompound() && dictionary.HasFlag(entryId, dictionary.onlyincompound))
        {
            return false;
        }

        if (context.IsCompound() && context != WordContext.COMPOUND_RULE_END)
        {
            char cFlag = context.RequiredFlag(dictionary);
            return dictionary.HasFlag(entryId, cFlag) || dictionary.IsFlagAppendedByAffix(lastAffix, cFlag) || dictionary.HasFlag(entryId, dictionary.compoundFlag) || dictionary.IsFlagAppendedByAffix(lastAffix, dictionary.compoundFlag);
        }

        return true;
    }

    private int MorphDataId(IntsRef forms, int i)
    {
        return dictionary.hasCustomMorphData ? forms.ints[forms.offset + i + 1] : 0;
    }

    private bool NeedsAnotherAffix(int affix, int previousAffix, bool isSuffix, int prefixId)
    {
        char circumfix = dictionary.circumfix;
        // if circumfix was previously set by a prefix, we must check this suffix,
        // to ensure it has it, and vice versa
        if (isSuffix)
        {
            if (dictionary.IsFlagAppendedByAffix(prefixId, circumfix) != dictionary.IsFlagAppendedByAffix(affix, circumfix))
            {
                return true;
            }
        }

        if (dictionary.IsFlagAppendedByAffix(affix, dictionary.needaffix))
        {
            return !isSuffix || previousAffix < 0 || dictionary.IsFlagAppendedByAffix(previousAffix, dictionary.needaffix);
        }

        return false;
    }
}