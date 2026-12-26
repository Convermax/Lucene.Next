using System.Globalization;
using System.Text;
using Lucene.Analysis;
using Lucene.Search.Suggest.Analyzing;
using Lucene.Search.Suggest.Fst;
using Lucene.Search.Suggest.Tst;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// Benchmarks tests for implementations of <see cref="Lookup"/> interface.
/// </summary>
public class TestLookupBenchmark : LuceneTestCase
{
    private readonly IList<Type> benchmarkClasses = Arrays.AsList(typeof(FuzzySuggester), typeof(AnalyzingSuggester), typeof(AnalyzingInfixSuggester), typeof(TSTLookup), typeof(FSTCompletionLookup), typeof(WFSTCompletionLookup), typeof(BlendedInfixSuggester), typeof(FreeTextSuggester));

    private static readonly int rounds = 15;
    private static readonly int warmup = 5;

    private readonly int num = 7;
    private readonly bool onlyMorePopular = false;

    private static readonly Random random = new Random(unchecked((int)0xdeadbeef));

    /// <summary>
    /// Input term/weight pairs.
    /// </summary>
    private static Input[] dictionaryInput;

    /// <summary>
    /// Benchmark term/weight pairs (randomized order).
    /// </summary>
    private static IList<Input> benchmarkInput;

    /// <summary>
    /// Loads terms and frequencies from Wikipedia (cached).
    /// </summary>
    public static void Setup()
    {
        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("disable assertions before running benchmarks!");
        IList<Input> input = ReadTop50KWiki();
        Collections.Shuffle(input, random);
        TestLookupBenchmark.dictionaryInput = input.ToArray();
        Collections.Shuffle(input, random);
        TestLookupBenchmark.benchmarkInput = input;
    }

    internal static readonly Encoding Utf8 = Encoding.UTF8;

    /// <summary>
    /// Collect the multilingual input for benchmarks/ tests.
    /// </summary>
    public static IList<Input> ReadTop50KWiki()
    {
        IList<Input> input = new List<Input>();
        var name = "Top50KWiki.utf8";
        using Stream resource = IOUtils.RequireResourceNonNull(typeof(TestLookupBenchmark).GetResourceAsStream(name), name);

        string line;
        using StreamReader br = new StreamReader(resource, Encoding.UTF8);
        while ((line = br.ReadLine()) != null)
        {
            int tab = line.IndexOf('|');
            AssertTrue("No | separator?: " + line, tab >= 0);
            int weight = int.Parse(line.Substring(tab + 1), CultureInfo.InvariantCulture);
            string key = line.SubstringFromTo(0, tab);
            input.Add(new Input(key, weight));
        }

        return input;
    }

    /// <summary>
    /// Test construction time.
    /// </summary>
    [Fact(Skip = "COMMENT ME TO RUN BENCHMARKS!")]
    public virtual void TestConstructionTime()
    {
        JavaSystem.Err.Println("-- construction time");
        foreach (Type cls in benchmarkClasses)
        {
            BenchmarkResult result = Measure(() =>
            {
                Lookup lookup = BuildLookup(cls, dictionaryInput);
                return lookup.GetHashCode();
            });

            JavaSystem.Err.Printf(Locale.Root, "%-15s input: %d, time[ms]: %s%n", cls.GetSimpleName(), dictionaryInput.Length, result.Average);
        }
    }

    /// <summary>
    /// Test memory required for the storage.
    /// </summary>
    [Fact(Skip = "COMMENT ME TO RUN BENCHMARKS!")]
    public virtual void TestStorageNeeds()
    {
        JavaSystem.Err.Println("-- RAM consumption");
        foreach (Type cls in benchmarkClasses)
        {
            Lookup lookup = BuildLookup(cls, dictionaryInput);
            long sizeInBytes = lookup.RamBytesUsed;
            JavaSystem.Err.Printf(Locale.Root, "%-15s size[B]:%,13d%n", lookup.GetType().GetSimpleName(), sizeInBytes);
        }
    }

    /// <summary>
    /// Create <see cref="Lookup"/> instance and populate it.
    /// </summary>
    private Lookup BuildLookup(Type cls, Input[] input)
    {
        Lookup lookup;
        if (cls == typeof(TSTLookup) || cls == typeof(FSTCompletionLookup) || cls == typeof(WFSTCompletionLookup))
        {
            System.Reflection.ConstructorInfo ctor = cls.GetConstructor(typeof(Directory), typeof(string));
            lookup = ctor.NewInstance<Lookup>(FSDirectory.Open(CreateTempDir("LookupBenchmarkTest")), "test");
        }
        else
        {
            try
            {
                lookup = cls.GetConstructor().NewInstance<Lookup>();
            }
            catch (NoSuchMethodException)
            {
                Analyzer a = new MockAnalyzer(random, MockTokenizer.Keyword, false);
                if (cls == typeof(AnalyzingInfixSuggester) || cls == typeof(BlendedInfixSuggester))
                {
                    System.Reflection.ConstructorInfo ctor = cls.GetConstructor(typeof(Directory), typeof(Analyzer));
                    lookup = ctor.NewInstance<Lookup>(FSDirectory.Open(CreateTempDir("LookupBenchmarkTest")), a);
                }
                else if (cls == typeof(AnalyzingSuggester))
                {
                    lookup = new AnalyzingSuggester(FSDirectory.Open(CreateTempDir("LookupBenchmarkTest")), "test", a);
                }
                else if (cls == typeof(FuzzySuggester))
                {
                    lookup = new FuzzySuggester(FSDirectory.Open(CreateTempDir("LookupBenchmarkTest")), "test", a);
                }
                else
                {
                    System.Reflection.ConstructorInfo ctor = cls.GetConstructor(typeof(Analyzer));
                    lookup = ctor.NewInstance<Lookup>(a);
                }
            }
        }

        lookup.Build(new InputArrayIterator(input));
        return lookup;
    }

    /// <summary>
    /// Test performance of lookup on full hits.
    /// </summary>
    [Fact(Skip = "COMMENT ME TO RUN BENCHMARKS!")]
    public virtual void TestPerformanceOnFullHits()
    {
        int minPrefixLen = 100;
        int maxPrefixLen = 200;
        RunPerformanceTest(minPrefixLen, maxPrefixLen, num, onlyMorePopular);
    }

    /// <summary>
    /// Test performance of lookup on longer term prefixes (6-9 letters or shorter).
    /// </summary>
    [Fact(Skip = "COMMENT ME TO RUN BENCHMARKS!")]
    public virtual void TestPerformanceOnPrefixes6_9()
    {
        int minPrefixLen = 6;
        int maxPrefixLen = 9;
        RunPerformanceTest(minPrefixLen, maxPrefixLen, num, onlyMorePopular);
    }

    /// <summary>
    /// Test performance of lookup on short term prefixes (2-4 letters or shorter).
    /// </summary>
    [Fact(Skip = "COMMENT ME TO RUN BENCHMARKS!")]
    public virtual void TestPerformanceOnPrefixes2_4()
    {
        int minPrefixLen = 2;
        int maxPrefixLen = 4;
        RunPerformanceTest(minPrefixLen, maxPrefixLen, num, onlyMorePopular);
    }

    /// <summary>
    /// Run the actual benchmark.
    /// </summary>
    public virtual void RunPerformanceTest(int minPrefixLen, int maxPrefixLen, int num, bool onlyMorePopular)
    {
        JavaSystem.Err.Printf(Locale.Root, "-- prefixes: %d-%d, num: %d, onlyMorePopular: %s%n", minPrefixLen, maxPrefixLen, num, onlyMorePopular);

        foreach (Type cls in benchmarkClasses)
        {
            Lookup lookup = BuildLookup(cls, dictionaryInput);
            IList<string> input = new List<string>(benchmarkInput.Count);
            foreach (Input tf in benchmarkInput)
            {
                string s = tf.term.Utf8ToString();
                string sub = s.SubstringFromTo(0, Math.Min(s.Length, minPrefixLen + random.NextInt(maxPrefixLen - minPrefixLen + 1)));
                input.Add(sub);
            }

            BenchmarkResult result = Measure(() =>
            {
                int v = 0;
                foreach (string term in input)
                {
                    v += lookup.DoLookup(term, onlyMorePopular, num).Count;
                }

                return v;
            });

            JavaSystem.Err.Printf(Locale.Root, "%-15s queries: %d, time[ms]: %s, ~kQPS: %.0f%n", lookup.GetType().GetSimpleName(), input.Count, result.Average, input.Count / result.Average.Avg);
        }
    }

    /// <summary>
    /// Do the measurements.
    /// </summary>
    private BenchmarkResult Measure(Func<int> callable)
    {
        double NANOS_PER_MS = 1000000;

        try
        {
            IList<double> times = new List<double>();
            for (int i = 0; i < warmup + rounds; i++)
            {
                long start = JavaSystem.NanoTime();
                guard = callable();
                times.Add((JavaSystem.NanoTime() - start) / NANOS_PER_MS);
            }

            return new BenchmarkResult(times, warmup, rounds);
        }
        catch (Exception e)
        {
            e.PrintStackTrace();
            throw new Exception(e.Message, e);
        }
    }

    /// <summary>
    /// Guard against opts.
    /// </summary>
    private volatile int guard;

    private class BenchmarkResult
    {
        /// <summary>
        /// Average time per round (ms).
        /// </summary>
        public readonly Average Average;

        public BenchmarkResult(IList<double> times, int warmup, int rounds)
        {
            this.Average = Average.From(times.SubList(warmup, times.Count));
        }
    }
}
