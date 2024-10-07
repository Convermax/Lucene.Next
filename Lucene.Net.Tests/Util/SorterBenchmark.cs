using static Org.Apache.Lucene.Util.BaseSortTestCase;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public class SorterBenchmark
{
    private static readonly int ARRAY_LENGTH = 20000;
    private static readonly int RUNS = 10;
    private static readonly int LOOPS = 100;
    private enum SorterFactory
    {
        // INTRO_SORTER("IntroSorter", (arr, s) -> {
        //     return new ArrayIntroSorter<>(arr, Entry::compareTo);
        // })
        INTRO_SORTER,
        // TIM_SORTER("TimSorter", (arr, s) -> {
        //     return new ArrayTimSorter<>(arr, Entry::compareTo, arr.length / 64);
        // })
        TIM_SORTER,
        // MERGE_SORTER("MergeSorter", (arr, s) -> {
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

    public static void Main(string[] args)
    {
        Random random = new Random(System.NanoTime());
        long seed = random.NextLong();
        System.@out.Println("SEED: " + seed);
        System.@out.Println("WARMUP");
        BenchmarkSorters(Strategy.RANDOM, random, seed);
        System.@out.Println();
        foreach (Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy in Strategy.Values())
        {
            System.@out.Println(strategy);
            BenchmarkSorters(strategy, random, seed);
        }
    }

    private static void BenchmarkSorters(Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy, Random random, long seed)
    {
        foreach (SorterFactory sorterFactory in SorterFactory.Values())
        {
            System.@out.Printf(Locale.ROOT, "  %-12s...", sorterFactory.name);
            random.SetSeed(seed);
            BenchmarkSorter(strategy, sorterFactory, random);
            System.@out.Println();
        }
    }

    private static void BenchmarkSorter(Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy, SorterFactory sorterFactory, Random random)
    {
        for (int i = 0; i < RUNS; i++)
        {
            Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] original = CreateArray(strategy, random);
            Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] clone = original.Clone();
            Org.Apache.Lucene.Index.Sorter sorter = sorterFactory.builder.Build(clone, strategy);
            long startTimeNs = System.NanoTime();
            for (int j = 0; j < LOOPS; j++)
            {
                Array.Copy(original, 0, clone, 0, original.Length);
                sorter.Sort(0, clone.Length);
            }

            System.@out.Printf(Locale.ROOT, "%5d", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - startTimeNs));
        }
    }

    private static Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] CreateArray(Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy, Random random)
    {
        Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] arr = new Org.Apache.Lucene.Util.BaseSortTestCase.Entry[ARRAY_LENGTH];
        for (int i = 0; i < arr.Length; ++i)
        {
            strategy.Set(arr, i, random);
        }

        return arr;
    }
}