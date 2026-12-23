using Lucene.Tests.Util;
using Lucene.Util;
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
//[TestCaseOrdering(typeof(TestCaseOrdering.AlphabeticOrder))]
public class TestPerformance : LuceneTestCase
{
    private static System.IO.DirectoryInfo corporaDir;
    public TestPerformance()
    {
        string dir = DummySystem.GetProperty("hunspell.corpora");
        Assume.AssumeFalse("Requires test word corpora at -Dhunspell.corpora=...", dir == null);
        corporaDir = new DirectoryInfo(dir);
    }

    [Fact]
    public virtual void En()
    {
        CheckAnalysisPerformance("en", 1200000);
    }

    [Fact]
    public virtual void En_suggest()
    {
        CheckSuggestionPerformance("en", 3500);
    }

    [Fact]
    public virtual void Ru()
    {
        CheckAnalysisPerformance("ru", 400000);
    }

    [Fact]
    public virtual void Ru_suggest()
    {
        CheckSuggestionPerformance("ru", 1000);
    }

    [Fact]
    public virtual void De()
    {
        CheckAnalysisPerformance("de", 300000);
    }

    [Fact]
    public virtual void De_suggest()
    {
        CheckSuggestionPerformance("de", 250);
    }

    [Fact]
    public virtual void Fr()
    {
        CheckAnalysisPerformance("fr", 100000);
    }

    [Fact]
    public virtual void Fr_suggest()
    {
        CheckSuggestionPerformance("fr", 1000);
    }

    [Fact]
    public virtual void Uk()
    {
        CheckAnalysisPerformance("uk", 200000);
    }

    [Fact]
    public virtual void Uk_suggest()
    {
        CheckSuggestionPerformance("uk", 800);
    }

    private Dictionary LoadDictionary(string code)
    {
        long start = DummySystem.NanoTime();
        System.IO.DirectoryInfo aff = FindAffFile(code);
        Dictionary dictionary = TestAllDictionaries.LoadDictionary(aff);
        DummySystem.@out.Println("Loaded " + aff + " in " + TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - start) + "ms");
        return dictionary;
    }

    private void CheckAnalysisPerformance(string code, int wordCount)
    {
        Dictionary dictionary = LoadDictionary(code);
        IList<string> words = LoadWords(code, wordCount, dictionary);
        IList<string> halfWords = words.SubList(0, words.Count / 2);
        Stemmer stemmer = new Stemmer(dictionary);
        Hunspell speller = new Hunspell(dictionary, TimeoutPolicy.NO_TIMEOUT, (() =>
        {
        }));
        int cpus = Runtime.GetRuntime().AvailableProcessors();
        ExecutorService executor = Executors.NewFixedThreadPool(cpus, new NamedThreadFactory("hunspellStemming-"));
        try
        {
            Measure("Stemming " + code, words.Count, ((blackHole) => StemWords(words, stemmer, blackHole)));
            Measure("Multi-threaded stemming " + code, words.Count, ((blackHole) =>
            {
                IList<Future<DummyVoid>> futures = new List<Future<DummyVoid>>();
                for (int i = 0; i < cpus; i++)
                {
                    Stemmer localStemmer = new Stemmer(dictionary);
                    futures.Add(executor.Submit((() => StemWords(halfWords, localStemmer, blackHole))));
                }

                try
                {
                    foreach (Future<object> future in futures)
                    {
                        future.Get();
                    }
                }
                catch (Exception e)
                {
                    throw new Exception(nameof(Exception), e);
                }
            }));
            Measure("Spellchecking " + code, words.Count, ((blackHole) =>
            {
                foreach (string word in words)
                {
                    blackHole.Accept(speller.Spell(word));
                }
            }));
        }
        finally
        {
            executor.Shutdown();
            AssertTrue(executor.AwaitTermination(1, TimeUnit.MINUTES));
        }

        DummySystem.@out.Println();
    }

    private void StemWords(IList<string> words, Stemmer stemmer, Action<object> blackHole)
    {
        foreach (string word in words)
        {
            blackHole.Accept(stemmer.Stem(word));
        }
    }

    private void CheckSuggestionPerformance(string code, int wordCount)
    {
        Dictionary dictionary = LoadDictionary(code);
        Runnable checkCanceled = (() =>
        {
        });
        Suggester @base = new Suggester(dictionary);
        Suggester optimized = @base.WithSuggestibleEntryCache().WithFragmentChecker(FragmentChecker(dictionary, code));
        Hunspell speller = new Hunspell(dictionary, TimeoutPolicy.THROW_EXCEPTION, checkCanceled);
        IList<string> words = LoadWords(code, wordCount, dictionary).Stream().Distinct().Filter(((w) => HasQuickSuggestions(speller, @base, optimized, w))).ToList();
        DummySystem.@out.Println("Checking " + words.Count + " misspelled words");
        Measure("Suggestions for " + code, words.Count, ((blackHole) =>
        {
            foreach (string word in words)
            {
                blackHole.Accept(optimized.SuggestNoTimeout(word, checkCanceled));
            }
        }));
        DummySystem.@out.Println();
    }

    private static FragmentChecker.FragmentChecker FragmentChecker(Dictionary dictionary, string langCode)
    {
        long started = DummySystem.NanoTime();
        var trigram = NGramFragmentChecker.FromAllSimpleWords(3, dictionary, (() =>
        {
        }));
        long elapsed = TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - started);
        DummySystem.@out.Println("Populated " + trigram.HashCount() + " trigram hashes in " + elapsed + "ms");
        if ("de".Equals(langCode))
        {
            return ((word, start, end) => word.CharAt(0) != '-' && word.CharAt(word.Length - 1) != '-' && trigram.HasImpossibleFragmentAround(word, start, end));
        }

        return trigram.HasImpossibleFragmentAround;
    }

    private bool HasQuickSuggestions(Hunspell speller, Suggester @base, Suggester optimized, string word)
    {
        if (speller.Spell(word))
        {
            return false;
        }

        IList<string> fromOptimized;
        try
        {
            fromOptimized = optimized.SuggestWithTimeout(word, Hunspell.SUGGEST_TIME_LIMIT, (() =>
            {
            }));
        }
        catch (SuggestionTimeoutException _)
        {
            DummySystem.@out.Println("Timeout happened for " + word + ", skipping");
            return false;
        }

        IList<string> fromBase = @base.SuggestNoTimeout(word, (() =>
        {
        }));
        if (!Objects.Equals(fromBase, fromOptimized))
        {
            Fail("Optimization breaks suggestions: " + ("for '" + word + "', base=" + fromBase + ", optimized=" + fromOptimized));
        }

        return true;
    }

    private System.IO.DirectoryInfo FindAffFile(string code)
    {
        return TestAllDictionaries.FindAllAffixFiles().Filter(((path) =>
        {
            string parentName = path.GetParent().GetFileName().ToString();
            return code.Equals(Dictionary.ExtractLanguageCode(parentName));
        })).FindFirst().OrElseThrow((() => new AssumptionViolatedException("Ignored, cannot find aff/dic for: " + code)));
    }

    private IList<string> LoadWords(string code, int wordCount, Dictionary dictionary)
    {
        System.IO.FileSystemInfo dataPath = corporaDir.Resolve(code + ".txt");
        if (!Files.IsReadable(dataPath))
        {
            throw new AssumptionViolatedException("Missing text corpora at: " + dataPath);
        }

        IList<string> words = new List<string>();
        using (System.IO.Stream stream = Files.NewInputStream(dataPath))
        {
            System.IO.StreamReader reader = new System.IO.StreamReader(stream, Encoding.UTF8);
            while (true)
            {
                string line = reader.ReadLine();
                if (line == null)
                    break;
                foreach (string token in line.SplitRegex("[^\\p{L}" + Regex.Escape(dictionary.wordChars) + "]+"))
                {
                    string word = StripPunctuation(token);
                    if (word != null)
                    {
                        words.Add(word);
                        if (words.Count == wordCount)
                        {
                            return words;
                        }
                    }
                }
            }
        }

        return words;
    }

    private void Measure(string what, int wordCount, Iteration iteration)
    {
        Action<object> consumer = ((o) =>
        {
            if (o == null)
            {
                throw new InvalidOperationException();
            }
        });
        // warmup
        for (int i = 0; i < 2; i++)
        {
            iteration(consumer);
        }

        IList<long> times = new List<long>();
        for (int i = 0; i < 7; i++)
        {
            long start = DummySystem.NanoTime();
            iteration(consumer);
            times.Add(TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - start));
        }

        double average = times.Stream().MapToLong(v=>v).Average().OrElseThrow();
        DummySystem.@out.Println(what + (": average " + average) + (" (" + (average / wordCount) + " per word)") + (", all times = " + times));
    }

        private delegate void Iteration(Action<object> blackHole);

    internal static string StripPunctuation(string token)
    {
        int start = 0;
        int end = token.Length;
        while (start < end && IsPunctuation(token.CharAt(start)))
            start++;
        while (start < end - 1 && IsPunctuation(token.CharAt(end - 1)))
            end--;
        return start < end ? token.Substring(start, end - start) : null;
    }

    private static bool IsPunctuation(char c)
    {
        return ".!?,\"'’‘".IndexOf(c) >= 0;
    }
}