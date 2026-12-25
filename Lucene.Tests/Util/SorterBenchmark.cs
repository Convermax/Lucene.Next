using static Lucene.Util.BaseSortTestCase;

namespace Lucene.Util;

public class SorterBenchmark
{
    private static readonly int ArrayLength = 20000;
    private static readonly int Runs = 10;
    private static readonly int Loops = 100;
    internal enum SorterFactory
    {
        IntroSorter,
        TimSorter,
        MergeSorter
    }

    public static void Entry(string[] args)
    {
        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("Disable assertions to run the benchmark");
        Random random = new Random(unchecked((int)JavaSystem.NanoTime()));
        int seed = random.NextInt();
        JavaSystem.Out.Println("SEED: " + seed);
        JavaSystem.Out.Println("WARMUP");
        BenchmarkSorters(Strategy.Random, random, seed);
        JavaSystem.Out.Println();
        foreach (BaseSortTestCase.Strategy strategy in Enum.GetValues<Strategy>())
        {
            JavaSystem.Out.Println(strategy.Name());
            BenchmarkSorters(strategy, random, seed);
        }
    }

    private static void BenchmarkSorters(BaseSortTestCase.Strategy strategy, Random random, int seed)
    {
        foreach (SorterFactory sorterFactory in Enum.GetValues<SorterFactory>())
        {
            JavaSystem.Out.Printf(Locale.Root, "  %-12s...", sorterFactory.Name());
            random = new Random(seed);
            BenchmarkSorter(strategy, sorterFactory, random);
            JavaSystem.Out.Println();
        }
    }

    private static void BenchmarkSorter(BaseSortTestCase.Strategy strategy, SorterFactory sorterFactory, Random random)
    {
        for (int i = 0; i < Runs; i++)
        {
            Entry[] original = CreateArray(strategy, random);
            Entry[] clone = (Entry[])original.Clone();
            Sorter sorter = sorterFactory.Build(clone, strategy);
            long startTimeNs = JavaSystem.NanoTime();
            for (int j = 0; j < Loops; j++)
            {
                Array.Copy(original, 0, clone, 0, original.Length);
                sorter.Sort(0, clone.Length);
            }

            JavaSystem.Out.Printf(Locale.Root, "%5d", TimeUnit.Nanoseconds.ToMillis(JavaSystem.NanoTime() - startTimeNs));
        }
    }

    private static Entry[] CreateArray(BaseSortTestCase.Strategy strategy, Random random)
    {
        Entry[] arr = new Entry[ArrayLength];
        for (int i = 0; i < arr.Length; ++i)
        {
            strategy.Set(arr, i, random);
        }

        return arr;
    }
}

internal static class SorterFactoryUtils
{
    static Dictionary<SorterBenchmark.SorterFactory, (string, Func<Entry[], Strategy, Sorter>)> Map =
        new Dictionary<SorterBenchmark.SorterFactory, (string, Func<Entry[], Strategy, Sorter>)>
        {
            {
                SorterBenchmark.SorterFactory.IntroSorter, ("IntroSorter", (Entry[] arr,Strategy s) => {
                    return (Sorter)new ArrayIntroSorter<Entry>(arr, WrapperUtils.Create<Entry>((l, r) => l.CompareTo(r)));
                })
            },
            {
                SorterBenchmark.SorterFactory.TimSorter, ("TimSorter", (Entry[] arr,Strategy s) => {
                    return (Sorter)new ArrayTimSorter<Entry>(arr, WrapperUtils.Create<Entry>((l, r) => l.CompareTo(r)), arr.Length / 64);
                })
            },
            {
                SorterBenchmark.SorterFactory.MergeSorter, ("MergeSorter", (Entry[] arr, Strategy s) => {
                    return new AnonymousInPlaceMergeSorter(arr);
                })
            }
        };

    private sealed class AnonymousInPlaceMergeSorter(Entry[] arr) : InPlaceMergeSorter
    {
        protected override int Compare(int i, int j)
        {
            return arr[i].CompareTo(arr[j]);
        }

        protected override void Swap(int i, int j)
        {
            ArrayUtil.Swap(arr, i, j);
        }
    }

    public static string Name(this SorterBenchmark.SorterFactory factory)
    {
        return Map[factory].Item1;
    }

    public static Sorter Build(this SorterBenchmark.SorterFactory factory, Entry[] arr, Strategy strategy)
    {
        return Map[factory].Item2(arr, strategy);
    }
}
