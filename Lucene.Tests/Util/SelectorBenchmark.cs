using static Lucene.Util.BaseSortTestCase;

namespace Lucene.Util;

public class SelectorBenchmark
{
    private static readonly int ArrayLength = 20000;
    private static readonly int Runs = 10;
    private static readonly int Loops = 800;
    internal enum SelectorFactory
    {
        // IntroSelector("IntroSelector", (arr, _) -> {
        //     return new IntroSelector() {
        //
        //         Entry pivot;
        //
        //         @Override
        //         protected void swap(int i, int j) {
        //             ArrayUtil.swap(arr, i, j);
        //         }
        //
        //         @Override
        //         protected void setPivot(int i) {
        //             pivot = arr[i];
        //         }
        //
        //         @Override
        //         protected int comparePivot(int j) {
        //             return pivot.compareTo(arr[j]);
        //         }
        //     };
        // })
        IntroSelector
        // --------------------
        // TODO enum body members
        // final String name;
        // final Builder builder;
        // SelectorFactory(String name, Builder builder) {
        //     this.name = name;
        //     this.builder = builder;
        // }
        // interface Builder {
        //
        //     Selector build(Entry[] arr, Strategy strategy);
        // }
        // --------------------
    }

    public static void Entry(string[] args)
    {
        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("Disable assertions to run the benchmark");
        Random random = new Random(unchecked((int)JavaSystem.NanoTime()));
        int seed = random.NextInt();
        JavaSystem.Out.Println("SEED: " + seed);
        JavaSystem.Out.Println("WARMUP");
        BenchmarkSelectors(Strategy.Random, random, seed);
        JavaSystem.Out.Println();
        foreach (BaseSortTestCase.Strategy strategy in Enum.GetValues<Strategy>())
        {
            JavaSystem.Out.Println(strategy.Name());
            BenchmarkSelectors(strategy, random, seed);
        }
    }

    private static void BenchmarkSelectors(BaseSortTestCase.Strategy strategy, Random random, int seed)
    {
        foreach (SelectorFactory selectorFactory in Enum.GetValues<SelectorFactory>())
        {
            JavaSystem.Out.Printf(Locale.Root, "  %-15s...", selectorFactory.Name());
            random = new Random(seed);
            BenchmarkSelector(strategy, selectorFactory, random);
            JavaSystem.Out.Println();
        }
    }

    private static void BenchmarkSelector(BaseSortTestCase.Strategy strategy, SelectorFactory selectorFactory, Random random)
    {
        for (int i = 0; i < Runs; i++)
        {
            Entry[] original = CreateArray(strategy, random);
            Entry[] clone = (Entry[])original.Clone();
            Selector selector = selectorFactory.Build(clone, strategy);
            long startTimeNs = JavaSystem.NanoTime();
            int k = random.NextInt(clone.Length);
            int kIncrement = random.NextInt(clone.Length / 14) * 2 + 1;
            for (int j = 0; j < Loops; j++)
            {
                Array.Copy(original, 0, clone, 0, original.Length);
                selector.Select(0, clone.Length, k);
                k += kIncrement;
                if (k >= clone.Length)
                {
                    k -= clone.Length;
                }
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

internal static class SelectorBenchmarkSelectorFactoryUtils
{
    static Dictionary<SelectorBenchmark.SelectorFactory, (string, Func<Entry[], Strategy, Selector>)> Map =
        new Dictionary<SelectorBenchmark.SelectorFactory, (string, Func<Entry[], Strategy, Selector>)>
        {
            {
                SelectorBenchmark.SelectorFactory.IntroSelector, ("IntroSelector", new  Func<Entry[], Strategy, Selector>((Entry[] arr,Strategy s) => {
                    return (Selector) new AnonymousIntroSelector(arr);
                }))
            }
        };

    private class AnonymousIntroSelector : IntroSelector
    {
        Entry pivot;
        private Entry[] arr;

        public AnonymousIntroSelector(Entry[] arr)
        {
            this.arr = arr;
        }

        public override void Swap(int i, int j)
        {
            ArrayUtil.Swap(arr, i, j);
        }

        public override void SetPivot(int i)
        {
            pivot = arr[i];
        }

        public override int ComparePivot(int j)
        {
            return pivot.CompareTo(arr[j]);
        }
    }

    public static Selector Build(this SelectorBenchmark.SelectorFactory factory, Entry[] arr, Strategy strategy)
    {
        return Map[factory].Item2(arr, strategy);
    }

    public static string Name(this SelectorBenchmark.SelectorFactory factory)
    {
        return Map[factory].Item1;
    }
}
