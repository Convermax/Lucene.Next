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
public class SelectorBenchmark
{
    private static readonly int ARRAY_LENGTH = 20000;
    private static readonly int RUNS = 10;
    private static readonly int LOOPS = 800;
    private enum SelectorFactory
    {
        // INTRO_SELECTOR("IntroSelector", (arr, s) -> {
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
        INTRO_SELECTOR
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

    public static void Main(string[] args)
    {
        Random random = new Random(System.NanoTime());
        long seed = random.NextLong();
        System.@out.Println("SEED: " + seed);
        System.@out.Println("WARMUP");
        BenchmarkSelectors(Strategy.RANDOM, random, seed);
        System.@out.Println();
        foreach (Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy in Strategy.Values())
        {
            System.@out.Println(strategy);
            BenchmarkSelectors(strategy, random, seed);
        }
    }

    private static void BenchmarkSelectors(Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy, Random random, long seed)
    {
        foreach (SelectorFactory selectorFactory in SelectorFactory.Values())
        {
            System.@out.Printf(Locale.ROOT, "  %-15s...", selectorFactory.name);
            random.SetSeed(seed);
            BenchmarkSelector(strategy, selectorFactory, random);
            System.@out.Println();
        }
    }

    private static void BenchmarkSelector(Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy, SelectorFactory selectorFactory, Random random)
    {
        for (int i = 0; i < RUNS; i++)
        {
            Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] original = CreateArray(strategy, random);
            Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] clone = original.Clone();
            Selector selector = selectorFactory.builder.Build(clone, strategy);
            long startTimeNs = System.NanoTime();
            int k = random.NextInt(clone.Length);
            int kIncrement = random.NextInt(clone.Length / 14) * 2 + 1;
            for (int j = 0; j < LOOPS; j++)
            {
                Array.Copy(original, 0, clone, 0, original.Length);
                selector.Select(0, clone.Length, k);
                k += kIncrement;
                if (k >= clone.Length)
                {
                    k -= clone.Length;
                }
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