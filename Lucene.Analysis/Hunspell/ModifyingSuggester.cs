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
internal class ModifyingSuggester
{
    private static readonly int MAX_CHAR_DISTANCE = 4;
    private readonly LinkedHashSet<Suggestion> result;
    private readonly string misspelled;
    private readonly WordCase wordCase;
    private readonly FragmentChecker.FragmentChecker fragmentChecker;
    private readonly bool proceedPastRep;
    private readonly char[] tryChars;
    private readonly Hunspell speller;
    internal ModifyingSuggester(Hunspell speller, LinkedHashSet<Suggestion> result, string misspelled, WordCase wordCase, FragmentChecker.FragmentChecker checker, bool proceedPastRep)
    {
        this.speller = speller;
        tryChars = speller.dictionary.tryChars.ToCharArray();
        this.result = result;
        this.misspelled = misspelled;
        this.wordCase = wordCase;
        fragmentChecker = checker;
        this.proceedPastRep = proceedPastRep;
    }

    /// <summary>
    /// </summary>
    /// <returns>whether any of the added suggestions are considered "good"</returns>
    internal virtual bool Suggest()
    {
        string low = wordCase != WordCase.LOWER ? speller.dictionary.ToLowerCase(misspelled) : misspelled;
        if (wordCase == WordCase.UPPER || wordCase == WordCase.MIXED)
        {
            TrySuggestion(low);
        }

        bool hasGoodSuggestions = TryVariationsOf(misspelled);
        if (wordCase == WordCase.TITLE)
        {
            hasGoodSuggestions |= TryVariationsOf(low);
        }
        else if (wordCase == WordCase.UPPER)
        {
            hasGoodSuggestions |= TryVariationsOf(low);
            hasGoodSuggestions |= TryVariationsOf(speller.dictionary.ToTitleCase(misspelled));
        }
        else if (wordCase == WordCase.MIXED)
        {
            int dot = misspelled.IndexOf('.');
            if (dot > 0 && dot < misspelled.Length - 1)
            {
                string afterDot = misspelled.Substring(dot + 1);
                if (WordCaseUtils.CaseOf(afterDot) == WordCase.TITLE)
                {
                    result.Add(CreateSuggestion(misspelled.Substring(0, dot + 1) + " " + afterDot));
                }
            }

            char first = misspelled.CharAt(0);
            bool capitalized = char.IsUpper(first);
            if (capitalized)
            {
                hasGoodSuggestions |= TryVariationsOf(speller.dictionary.CaseFold(first) + misspelled.Substring(1));
            }

            hasGoodSuggestions |= TryVariationsOf(low);
            if (capitalized)
            {
                hasGoodSuggestions |= TryVariationsOf(speller.dictionary.ToTitleCase(low));
            }

            IList<Suggestion> reordered = new List<Suggestion>();
            foreach (Suggestion candidate in result)
            {
                Suggestion changed = CapitalizeAfterSpace(candidate.raw);
                if (changed == null)
                {
                    reordered.Add(candidate);
                }
                else
                {
                    reordered.Add(0, changed);
                }
            }

            result.Clear();
            result.AddAll(reordered);
        }

        return hasGoodSuggestions;
    }

    private Suggestion CreateSuggestion(string candidate)
    {
        return new Suggestion(candidate, misspelled, wordCase, speller);
    }

    // aNew -> "a New" (instead of "a new")
    private Suggestion CapitalizeAfterSpace(string candidate)
    {
        int space = candidate.IndexOf(' ');
        int tail = candidate.Length - space - 1;
        if (space > 0 && !misspelled.RegionMatches(misspelled.Length - tail, candidate, space + 1, tail, StringComparison.Ordinal))
        {
            return CreateSuggestion(candidate.Substring(0, space + 1) + CharUtils.ToUpper(candidate.CharAt(space + 1)) + candidate.Substring(space + 2));
        }

        return null;
    }

    private bool TryVariationsOf(string word)
    {
        bool hasGoodSuggestions = TrySuggestion(word.ToUpperCase(Locale.ROOT));
        GradedSuggestions repResult = TryRep(word);
        if (repResult == GradedSuggestions.Best && !proceedPastRep)
            return true;
        hasGoodSuggestions |= repResult != GradedSuggestions.None;
        if (!speller.dictionary.mapTable.IsEmpty())
        {
            EnumerateMapReplacements(word, "", 0);
        }

        TrySwappingChars(word);
        TryLongSwap(word);
        TryNeighborKeys(word);
        TryRemovingChar(word);
        TryAddingChar(word);
        TryMovingChar(word);
        TryReplacingChar(word);
        TryTwoDuplicateChars(word);
        IList<Suggestion> goodSplit = CheckDictionaryForSplitSuggestions(word);
        if (!goodSplit.IsEmpty())
        {
            IList<Suggestion> copy = new List<Suggestion>(result);
            result.Clear();
            result.AddAll(goodSplit);
            if (hasGoodSuggestions)
            {
                result.AddAll(copy);
            }

            hasGoodSuggestions = true;
        }

        if (!hasGoodSuggestions && speller.dictionary.enableSplitSuggestions)
        {
            TrySplitting(word);
        }

        return hasGoodSuggestions;
    }

    private enum GradedSuggestions
    {
        None,
        Normal,
        Best
    }

    private GradedSuggestions TryRep(string word)
    {
        bool hasBest = false;
        int before = result.Count();
        foreach (RepEntry entry in speller.dictionary.repTable)
        {
            foreach (string subst in entry.Substitute(word))
            {
                string candidate = subst.Trim();
                if (TrySuggestion(candidate))
                {
                    hasBest = true;
                    continue;
                }

                if (candidate.Contains(" ") && DummyArrays.Stream(candidate.SplitJava(" ")).AllMatch(this.CheckSimpleWord))
                {
                    result.Add(CreateSuggestion(candidate));
                }
            }
        }

        if (hasBest)
            return GradedSuggestions.Best;
        return result.Count() > before ? GradedSuggestions.Normal : GradedSuggestions.None;
    }

    private void EnumerateMapReplacements(string word, string accumulated, int offset)
    {
        if (offset == word.Length)
        {
            TrySuggestion(accumulated);
            return;
        }

        int length = accumulated.Length;
        foreach (IList<string> entries in speller.dictionary.mapTable)
        {
            foreach (string entry in entries)
            {
                if (word.RegionMatches(offset, entry, 0, entry.Length,StringComparison.Ordinal))
                {
                    foreach (string replacement in entries)
                    {
                        if (!entry.Equals(replacement))
                        {
                            string subnext = accumulated + replacement;
                            int end = length + replacement.Length;
                            if (!fragmentChecker(CharBuffer.Wrap(subnext), length, end))
                            {
                                EnumerateMapReplacements(word, subnext, offset + entry.Length);
                            }
                        }
                    }
                }
            }
        }

        string next = accumulated + word.CharAt(offset);
        if (!fragmentChecker(CharBuffer.Wrap(next), length, length + 1))
        {
            EnumerateMapReplacements(word, next, offset + 1);
        }
    }

    private bool CheckSimpleWord(string part)
    {
        return true.Equals(speller.CheckSimpleWord(part.ToCharArray(), part.Length, null));
    }

    private void TrySwappingChars(string word)
    {
        int length = word.Length;
        for (int i = 0; i < length - 1; i++)
        {
            char c1 = word.CharAt(i);
            char c2 = word.CharAt(i + 1);
            TrySuggestion(word.Substring(0, i) + c2 + c1 + word.Substring(i + 2));
        }

        if (length == 4 || length == 5)
        {
            TryDoubleSwapForShortWords(word, length);
        }
    }

    // ahev -> have, owudl -> would
    private void TryDoubleSwapForShortWords(string word, int length)
    {
        char[] candidate = word.ToCharArray();
        candidate[0] = word.CharAt(1);
        candidate[1] = word.CharAt(0);
        candidate[length - 1] = word.CharAt(length - 2);
        candidate[length - 2] = word.CharAt(length - 1);
        TrySuggestion(new string (candidate));
        if (candidate.Length == 5)
        {
            candidate[0] = word.CharAt(0);
            candidate[1] = word.CharAt(2);
            candidate[2] = word.CharAt(1);
            TrySuggestion(new string (candidate));
        }
    }

    private void TryNeighborKeys(string word)
    {
        for (int i = 0; i < word.Length; i++)
        {
            char c = word.CharAt(i);
            char up = CharUtils.ToUpper(c);
            if (up != c)
            {
                TrySuggestion(word.Substring(0, i) + up + word.Substring(i + 1));
            }

            // check neighbor characters in keyboard string
            foreach (string group in speller.dictionary.neighborKeyGroups)
            {
                if (group.IndexOf(c) >= 0)
                {
                    for (int j = 0; j < group.Length; j++)
                    {
                        if (group.CharAt(j) != c)
                        {
                            TryModifiedSuggestions(i, word.Substring(0, i) + group.CharAt(j) + word.Substring(i + 1));
                        }
                    }
                }
            }
        }
    }

    private void TryModifiedSuggestions(int modOffset, string candidate)
    {
        if (!fragmentChecker(CharBuffer.Wrap(candidate), modOffset, modOffset + 1))
        {
            TrySuggestion(candidate);
        }
    }

    private void TryLongSwap(string word)
    {
        for (int i = 0; i < word.Length; i++)
        {
            for (int j = i + 2; j < word.Length && j <= i + MAX_CHAR_DISTANCE; j++)
            {
                char c1 = word.CharAt(i);
                char c2 = word.CharAt(j);
                string prefix = word.Substring(0, i);
                string suffix = word.Substring(j + 1);
                TrySuggestion(prefix + c2 + word.Substring(i + 1, j - (i + 1)) + c1 + suffix);
            }
        }
    }

    private void TryRemovingChar(string word)
    {
        if (word.Length == 1)
            return;
        for (int i = 0; i < word.Length; i++)
        {
            TrySuggestion(word.Substring(0, i) + word.Substring(i + 1));
        }
    }

    private void TryAddingChar(string word)
    {
        for (int i = 0; i <= word.Length; i++)
        {
            string prefix = word.Substring(0, i);
            string suffix = word.Substring(i);
            foreach (char toInsert in tryChars)
            {
                TryModifiedSuggestions(prefix.Length, prefix + toInsert + suffix);
            }
        }
    }

    private void TryMovingChar(string word)
    {
        for (int i = 0; i < word.Length; i++)
        {
            string prefix = word.Substring(0, i);
            for (int j = i + 2; j < word.Length && j <= i + MAX_CHAR_DISTANCE; j++)
            {
                TrySuggestion(prefix + word.Substring(i + 1, j - (i + 1)) + word.CharAt(i) + word.Substring(j));
                TrySuggestion(prefix + word.CharAt(j) + word.Substring(i, j - i) + word.Substring(j + 1));
            }

            if (i < word.Length - 1)
            {
                TrySuggestion(prefix + word.Substring(i + 1) + word.CharAt(i));
            }
        }
    }

    private void TryReplacingChar(string word)
    {
        for (int i = 0; i < word.Length; i++)
        {
            string prefix = word.Substring(0, i);
            string suffix = word.Substring(i + 1);
            foreach (char toInsert in tryChars)
            {
                if (toInsert != word.CharAt(i))
                {
                    TryModifiedSuggestions(prefix.Length, prefix + toInsert + suffix);
                }
            }
        }
    }

    // perhaps we doubled two characters
    // (for example vacation -> vacacation)
    private void TryTwoDuplicateChars(string word)
    {
        int dupLen = 0;
        for (int i = 2; i < word.Length; i++)
        {
            if (word.CharAt(i) == word.CharAt(i - 2))
            {
                dupLen++;
                if (dupLen == 3 || dupLen == 2 && i >= 4)
                {
                    TrySuggestion(word.Substring(0, i - 1) + word.Substring(i + 1));
                    dupLen = 0;
                }
            }
            else
            {
                dupLen = 0;
            }
        }
    }

    private IList<Suggestion> CheckDictionaryForSplitSuggestions(string word)
    {
        IList<Suggestion> result = new List<Suggestion>();
        for (int i = 1; i < word.Length - 1; i++)
        {
            string w1 = word.Substring(0, i);
            string w2 = word.Substring(i);
            string spaced = w1 + " " + w2;
            if (speller.CheckWord(spaced))
            {
                result.Add(CreateSuggestion(spaced));
            }

            if (ShouldSplitByDash())
            {
                string dashed = w1 + "-" + w2;
                if (speller.CheckWord(dashed))
                {
                    result.Add(CreateSuggestion(dashed));
                }
            }
        }

        return result;
    }

    private void TrySplitting(string word)
    {
        for (int i = 1; i < word.Length; i++)
        {
            string w1 = word.Substring(0, i);
            string w2 = word.Substring(i);
            if (CheckSimpleWord(w1) && CheckSimpleWord(w2))
            {
                result.Add(CreateSuggestion(w1 + " " + w2));
                if (w1.Length > 1 && w2.Length > 1 && ShouldSplitByDash())
                {
                    result.Add(CreateSuggestion(w1 + "-" + w2));
                }
            }
        }
    }

    private bool ShouldSplitByDash()
    {
        return speller.dictionary.tryChars.Contains("-") || speller.dictionary.tryChars.Contains("a");
    }

    private readonly HashSet<string> tried = new HashSet<string>();
    private bool TrySuggestion(string candidate)
    {
        return tried.Add(candidate) && speller.CheckWord(candidate) && result.Add(CreateSuggestion(candidate));
    }
}
