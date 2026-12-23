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
public class NGramFragmentChecker : FragmentChecker
{
    private readonly int n;
    private readonly System.BitSet hashes;
    private NGramFragmentChecker(int n, System.BitSet hashes)
    {
        if (n < 2 || n > 4)
            throw new ArgumentException("N should be between 2 and 4: " + n);
        this.n = n;
        this.hashes = hashes;
        if (hashes.Cardinality() > hashes.Count() * 2 / 3)
        {
            throw new ArgumentException("Too many collisions, please report this to dev@lucene.apache.org");
        }
    }

    internal virtual int HashCount()
    {
        return hashes.Cardinality();
    }

    public virtual bool HasImpossibleFragmentAround(ICharSequence word, int start, int end)
    {
        if (word.Length < n)
        {
            return false;
        }

        int firstIntersectingStart = Math.Max(0, start - n + 1);
        int lastIntersectingStart = Math.Min(end - 1, word.Length - n);
        for (int i = firstIntersectingStart; i <= lastIntersectingStart; i++)
        {
            if (!hashes[Math.Abs(LowCollisionHash(word, i, i + n) % hashes.Count())])
            {
                return true;
            }
        }

        return false;
    }

    private static int LowCollisionHash(ICharSequence chars, int offset, int end)
    {
        int result = 0;
        for (int i = offset; i < end; i++)
        {
            result = 239 * result + chars.CharAt(i);
        }

        return result;
    }

    /// <summary>
    /// Iterate the whole dictionary, derive all word forms (using {@link WordFormGenerator}), vary the
    /// case to get all words acceptable by the spellchecker, and create a fragment checker based on
    /// their {@code n}-grams. Note that this enumerates only words derivable by suffixes and prefixes.
    /// If the language has compounds, some n-grams possible via those compounds can be missed. In the
    /// latter case, consider using {@link #fromWords}.
    /// </summary>
    /// <param name = "n">the length of n-grams</param>
    /// <param name = "dictionary">the dictionary to traverse</param>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt the traversal
    ///     by throwing an exception</param>
    public static NGramFragmentChecker FromAllSimpleWords(int n, Dictionary dictionary, Runnable checkCanceled)
    {
        // some empirical numbers
        System.BitSet hashes = new System.BitSet(1 << (7 + n * 3));
        ProcessNGrams(n, dictionary, checkCanceled, CollectHashes(hashes));
        return new NGramFragmentChecker(n, hashes);
    }

    private static NGramConsumer CollectHashes(System.BitSet hashes)
    {
        return ((word, start, end) => hashes.Set(Math.Abs(LowCollisionHash(word, start, end) % hashes.Count())));
    }

    /// <summary>
    /// Create a fragment checker for n-grams found in the given words. The words can be n-grams
    /// themselves or full words of the language. The words are case-sensitive, so be sure to include
    /// upper-case and title-case variants if they're accepted by the spellchecker.
    /// </summary>
    /// <param name = "n">the length of the ngrams to consider.</param>
    /// <param name = "words">the strings to extract n-grams from</param>
    public static NGramFragmentChecker FromWords(int n, Collection<ICharSequence> words)
    {
        System.BitSet hashes = new System.BitSet(Integer.HighestOneBit(words.Count) * 4);
        NGramConsumer consumer = CollectHashes(hashes);
        foreach (ICharSequence word in words)
        {
            consumer.ProcessNGrams(n, word);
        }

        return new NGramFragmentChecker(n, hashes);
    }

    /// <summary>
    /// Traverse the whole dictionary, generate all word forms of its entries, and process all n-grams
    /// in these word forms. No duplication removal is done, so the {@code consumer} should be prepared
    /// to duplicate n-grams. The traversal order is undefined.
    /// </summary>
    /// <param name = "n">the length of the n-grams</param>
    /// <param name = "dictionary">the dictionary to traverse</param>
    /// <param name = "checkCanceled">an object that's periodically called, allowing to interrupt the traversal
    ///     by throwing an exception</param>
    /// <param name = "consumer">the n-gram consumer to be called for each n-gram</param>
    public static void ProcessNGrams(int n, Dictionary dictionary, Runnable checkCanceled, NGramConsumer consumer)
    {
        WordFormGenerator gen = new AnonymousWordFormGenerator(dictionary);
        gen.GenerateAllSimpleWords(new AnonymousAction(n, consumer).Accept, checkCanceled);
    }

    private sealed class AnonymousWordFormGenerator : WordFormGenerator
    {
        public AnonymousWordFormGenerator(Dictionary dictionary) : base(dictionary)
        {
        }

        protected override bool CanStemToOriginal(AffixedWord derived)
        {
            // overgenerate a bit, but avoid very expensive checks
            return true;
        }
    }

    private sealed class AnonymousAction /*: Action*/
    {
        internal DictEntry lastEntry = null;
        internal WordCase? lastEntryCase = null;
        private int n;
        private NGramConsumer consumer;

        public AnonymousAction(int n, NGramConsumer consumer)
        {
            this.n = n;
            this.consumer = consumer;
        }

        public void Accept(AffixedWord aw)
        {
            string word = aw.GetWord();
            consumer.ProcessNGrams(this.n, CharBuffer.Wrap(word));
            if (ShouldVaryCase(aw.GetDictEntry()))
            {
                consumer.ProcessNGrams(this.n, CharBuffer.Wrap(word.ToUpperCase(Locale.ROOT)));
                if (word.Length > 1)
                {
                    string capitalized = CharUtils.ToUpper(word.CharAt(0)) + word.Substring(1, Math.Min(this.n, word.Length) - 1);
                    consumer.ProcessNGrams(this.n, CharBuffer.Wrap(capitalized));
                }
            }
        }

        private bool ShouldVaryCase(DictEntry entry)
        {
            if (entry != lastEntry)
            {
                lastEntry = entry;
                lastEntryCase = WordCaseUtils.CaseOf(entry.GetStem());
            }

            return lastEntryCase != WordCase.MIXED && lastEntryCase != WordCase.NEUTRAL;
        }

    }

    /// <summary>
    /// A callback for n-gram ranges in words
    /// </summary>
        public  delegate void NGramConsumer(ICharSequence word, int start, int end);
}
public static class NGramConsumerHelper
{
    /// <summary>
    /// Call {@link #processNGram} for each fragment of the length {@code n} in the given word
    /// </summary>
    public static void ProcessNGrams(this NGramFragmentChecker.NGramConsumer consumer, int n, ICharSequence word)
    {
        if (word.Length >= n)
        {
            for (int i = 0; i <= word.Length - n; i++)
            {
                consumer(word, i, i + n);
            }
        }
    }
}
