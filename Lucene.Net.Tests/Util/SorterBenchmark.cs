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
using Org.Apache.Lucene.Index;

namespace Lucene.Util;
public class SorterBenchmark
{
    private static readonly int ARRAY_LENGTH = 20000;
    private static readonly int RUNS = 10;
    private static readonly int LOOPS = 100;
    private enum SorterFactory
    {
        // INTRO_SORTER("IntroSorter", (arr, _) -> {
        //     return new ArrayIntroSorter<>(arr, Entry::compareTo);
        // })
        INTRO_SORTER,
        // TIM_SORTER("TimSorter", (arr, _) -> {
        //     return new ArrayTimSorter<>(arr, Entry::compareTo, arr.length / 64);
        // })
        TIM_SORTER,
        // MERGE_SORTER("MergeSorter", (arr, _) -> {
        //     return new ArrayInPlaceMergeSorter<>(arr, Entry::compareTo);
        // })
        MERGE_SORTER
    // --------------------
    // TODO enum body members
    // final String name;
    // final Builder builder;
    // SorterFactory(String name, Builder builder) {
    //     this.name = name;
    //     this.builder = builder;
    // }
    // interface Builder {
    // 
    //     Sorter build(Entry[] arr, Strategy strategy);
    // }
    // --------------------
    }

    public static void Entry(string[] args)
    {
        if (!(false))
            Debug.Fail("Disable assertions to run the benchmark");
        Random random = new Random(DummySystem.NanoTime());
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
            DummySystem.@out.Printf(Locale.ROOT, "  %-12s...", sorterFactory.name);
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
            Sorter sorter = sorterFactory.builder.Build(clone, strategy);
            long startTimeNs = DummySystem.NanoTime();
            for (int j = 0; j < LOOPS; j++)
            {
                Array.Copy(original, 0, clone, 0, original.Length);
                sorter.Sort(0, () => clone.Length);
            }

            System.@out.Printf(Locale.ROOT, "%5d", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - startTimeNs));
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