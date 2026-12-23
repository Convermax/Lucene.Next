using static Lucene.Util.BaseSortTestCase;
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
using Lucene.Index;

namespace Lucene.Util;
public class SorterBenchmark
{
    private static readonly int ARRAY_LENGTH = 20000;
    private static readonly int RUNS = 10;
    private static readonly int LOOPS = 100;
    internal enum SorterFactory
    {
        INTRO_SORTER,
        TIM_SORTER,
        MERGE_SORTER
    }

    public static void Entry(string[] args)
    {
        if (Asserts.Enabled && !(false))
            throw new InvalidOperationException("Disable assertions to run the benchmark");
        Random random = new Random(unchecked((int)DummySystem.NanoTime()));
        int seed = random.NextInt();
        DummySystem.@out.Println("SEED: " + seed);
        DummySystem.@out.Println("WARMUP");
        BenchmarkSorters(Strategy.RANDOM, random, seed);
        DummySystem.@out.Println();
        foreach (Lucene.Util.BaseSortTestCase.Strategy strategy in Enum.GetValues<Strategy>())
        {
            DummySystem.@out.Println(strategy);
            BenchmarkSorters(strategy, random, seed);
        }
    }

    private static void BenchmarkSorters(Lucene.Util.BaseSortTestCase.Strategy strategy, Random random, int seed)
    {
        foreach (SorterFactory sorterFactory in Enum.GetValues<SorterFactory>())
        {
            DummySystem.@out.Printf(Locale.ROOT, "  %-12s...", sorterFactory.Name());
            random = new Random(seed);
            BenchmarkSorter(strategy, sorterFactory, random);
            DummySystem.@out.Println();
        }
    }

    private static void BenchmarkSorter(Lucene.Util.BaseSortTestCase.Strategy strategy, SorterFactory sorterFactory, Random random)
    {
        for (int i = 0; i < RUNS; i++)
        {
            Entry[] original = CreateArray(strategy, random);
            Entry[] clone = (Entry[])original.Clone();
            Sorter sorter = sorterFactory.Build(clone, strategy);
            long startTimeNs = DummySystem.NanoTime();
            for (int j = 0; j < LOOPS; j++)
            {
                Array.Copy(original, 0, clone, 0, original.Length);
                sorter.Sort(0, clone.Length);
            }

            DummySystem.@out.Printf(Locale.ROOT, "%5d", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - startTimeNs));
        }
    }

    private static Entry[] CreateArray(Lucene.Util.BaseSortTestCase.Strategy strategy, Random random)
    {
        Entry[] arr = new Entry[ARRAY_LENGTH];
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
                SorterBenchmark.SorterFactory.INTRO_SORTER, ("IntroSorter", (Entry[] arr,Strategy s) => {
                    return (Sorter)new ArrayIntroSorter<Entry>(arr, WrapperUtils.Create<Entry>((l, r) => l.CompareTo(r)));
                })
            },
            {
                SorterBenchmark.SorterFactory.TIM_SORTER, ("TimSorter", (Entry[] arr,Strategy s) => {
                    return (Sorter)new ArrayTimSorter<Entry>(arr, WrapperUtils.Create<Entry>((l, r) => l.CompareTo(r)), arr.Length / 64);
                })
            },
            {

                SorterBenchmark.SorterFactory.MERGE_SORTER, ("MergeSorter", (Entry[] arr, Strategy s) => {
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