using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Store.PrefetchBackoff;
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

namespace Lucene.Store;
public class TestPrefetchBackoff : LuceneTestCase
{
    private static void Hit(PrefetchBackoff backoff, int times)
    {
        for (int i = 0; i < times; i++)
        {
            backoff.OnHit();
        }
    }

    /// <summary>
    /// Asserts the backoff is sampling: over SKIP * 4 calls from {@code seed}, exactly every SKIPth.
    /// </summary>
    private static void AssertSampling(PrefetchBackoff backoff, int seed)
    {
        int calls = seed;
        for (int i = 0; i < SKIP * 4; i++)
        {
            calls++;
            AssertEquals("call " + calls, (calls & (SKIP - 1)) == 0, backoff.ShouldProbe(calls));
        }
    }

    public virtual void TestConstants()
    {
        AssertEquals(1, Integer.BitCount(N));
        AssertEquals(1, Integer.BitCount(SKIP));
    }

    // A new file starts one hit short of sampling: the first call probes, and a hit switches to
    // sampling.
    public virtual void TestFirstHitStartsSampling()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        int seed = backoff.NextCounterStart();
        // the first call probes whatever its counter value
        AssertTrue(backoff.ShouldProbe(1));
        backoff.OnHit();
        AssertSampling(backoff, seed);
    }

    // A first-call miss resets to zero, so the file has to earn N hits before sampling.
    public virtual void TestFirstMissThenSamplesAfterNHits()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        int seed = backoff.NextCounterStart();
        AssertTrue(backoff.ShouldProbe(1));
        backoff.OnMiss();
        for (int i = 0; i < N; i++)
        {
            AssertTrue("call " + i, backoff.ShouldProbe(++seed));
            backoff.OnHit();
        }

        AssertSampling(backoff, seed);
    }

    public virtual void TestMissProbesUnconditionallyUntilNHits()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        Hit(backoff, N);
        AssertSampling(backoff, 0);
        backoff.OnMiss();
        for (int i = 0; i < N; i++)
        {
            AssertTrue("call " + i, backoff.ShouldProbe(i));
            backoff.OnHit();
        }

        AssertSampling(backoff, 0);
    }

    public virtual void TestHitsPastNAreNoOps()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        Hit(backoff, 100 * N);
        AssertSampling(backoff, 0);
        // still exactly one miss away from re-arming
        backoff.OnMiss();
        for (int i = 0; i < N; i++)
        {
            AssertTrue("call " + i, backoff.ShouldProbe(i));
            backoff.OnHit();
        }

        AssertSampling(backoff, 0);
    }

    public virtual void TestMissResetsAtAnyPoint()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        foreach (int hits in new int[] { 0, 1, N / 2, N - 1, N, 10 * N })
        {
            backoff.OnMiss();
            Hit(backoff, hits);
            backoff.OnMiss();
            // 1 is never a sampling call, so these can only pass because the counter was reset
            AssertTrue("hits=" + hits, backoff.ShouldProbe(1));
            backoff.OnHit();
            AssertTrue("hits=" + hits, backoff.ShouldProbe(1));
        }
    }

    public virtual void TestCounterStartsAreSpreadOut()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        int previous = backoff.NextCounterStart();
        for (int i = 1; i < 3 * SKIP; i++)
        {
            int current = backoff.NextCounterStart();
            AssertTrue(current >= 0 && current < SKIP);
            int distance = Math.Abs(current - previous);
            distance = Math.Min(distance, SKIP - distance);
            AssertTrue("adjacent starts are only " + distance + " apart", distance >= SKIP / 4);
            previous = current;
        }
    }

    // When similarly short-lived clones make four calls each in creation order, probes are spread
    // across the combined call stream rather than arriving in a flurry after roughly SKIP clones.
    public virtual void TestShortLivedInputsSampleRegularly()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        Hit(backoff, N);
        int inputCount = 4 * SKIP;
        int callsPerInput = 4;
        int callsSinceProbe = 0;
        int probes = 0;
        for (int i = 0; i < inputCount; i++)
        {
            int calls = backoff.NextCounterStart();
            for (int j = 0; j < callsPerInput; j++)
            {
                callsSinceProbe++;
                if (backoff.ShouldProbe(++calls))
                {
                    probes++;
                    AssertTrue("gap between probes was " + callsSinceProbe, callsSinceProbe >= SKIP / 2);
                    AssertTrue("gap between probes was " + callsSinceProbe, callsSinceProbe < 2 * SKIP);
                    callsSinceProbe = 0;
                }
            }
        }

        AssertEquals(inputCount * callsPerInput / SKIP, probes);
        AssertTrue("tail after last probe was " + callsSinceProbe, callsSinceProbe < 2 * SKIP);
    }

    public virtual void TestConcurrentHitsAndProbes()
    {
        PrefetchBackoff backoff = new PrefetchBackoff();
        int threads = 8;
        ExecutorService exec = Executors.NewFixedThreadPool(threads, new NamedThreadFactory("TestPrefetchBackoff"));
        try
        {
            IList<Future<DummyVoid>> futures = new List<Future<DummyVoid>>();
            for (int t = 0; t < threads; t++)
            {
                futures.Add(exec.Submit(() => Hit(backoff, N)));
            }

            foreach (Future<DummyVoid> f in futures)
            {
                f.Get();
            }

            futures.Clear();
            for (int t = 0; t < threads; t++)
            {
                futures.Add(exec.Submit(() => AssertSampling(backoff, backoff.NextCounterStart())));
            }

            foreach (Future<DummyVoid> f in futures)
            {
                f.Get();
            }
        }
        finally
        {
            exec.Shutdown();
        }
    }
}
