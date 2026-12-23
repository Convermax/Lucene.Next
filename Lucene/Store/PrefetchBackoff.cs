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
/// <summary>
/// Decides whether {@link MemorySegmentIndexInput#prefetch} should check the page cache before
/// calling madvise. One instance is shared by all clones and slices of an input.
///
/// <p>Probe on every call until {@link #N} consecutive hits, then every {@link #SKIP}th call; a miss
/// goes back to probing on every call. Files start one hit short of sampling ({@code N - 1}), so the
/// first prefetch always probes: a hit on a warm file switches to sampling immediately, while a miss
/// resets the count to zero and the file has to earn N hits. While sampling, an eviction on a
/// long-lived input goes unnoticed for at most SKIP - 1 reads.
///
/// <p>Each input counts its own calls. New inputs start at successive points in a low-discrepancy
/// sequence spanning [0, {@code SKIP}), so adjacent clones have well-separated probe phases. This
/// avoids clustered probes when similarly short-lived clones perform calls in creation order.
/// </summary>
internal sealed class PrefetchBackoff
{
    // A probe (mincore) costs about a microsecond. A page cache miss costs tens of microseconds on a
    // fast local NVMe and a few hundred on network storage like EBS, more under contention; see
    // https://github.com/apache/lucene/pull/16145 for measurements. Skipping a probe pays off once
    // the miss rate is below the ratio of the two costs, and we size for the slow end, roughly
    // 1/300, since an extra probe is cheap and a missed prefetch is not. After n hits without a
    // miss, the miss rate is very likely below 3/n (the "rule of three": (1-p)^n drops under 5% once
    // p > 3/n), so it takes on the order of a thousand hits to be confident enough to skip.
    internal static readonly int N = 1024;

    // On a long-lived input, every SKIPth call probes when the file looks warm, so an eviction costs
    // at most SKIP - 1 unprefetched reads before a sample notices it. On fully cached files, this is
    // assumed to be noise. Must be a power of two.
    internal static readonly int SKIP = 256;

    private readonly AtomicInt32 consecutiveHits;
    private readonly AtomicInt32 inputs;

    /// <summary>
    /// Starts at {@code N - 1} so that the first call probes and decides.
    /// </summary>
    internal PrefetchBackoff()
    {
        consecutiveHits = new AtomicInt32(N - 1);
        inputs = new AtomicInt32();
    }

    /// <summary>
    /// Initial value for a new input's call counter, see {@link #shouldProbe}. Once per input.
    /// </summary>
    internal int NextCounterStart()
    {
        // Multiplication by the fractional golden ratio distributes successive inputs across the
        // counter range instead of giving neighboring clones nearly identical probe schedules.
        return (inputs.IncrementAndGet() * unchecked((int)0x9E3779B9)) >>> Integer.NumberOfLeadingZeros(SKIP - 1);
    }

    /// <summary>
    /// {@code calls} is the input's own call count, starting from {@link #nextCounterStart()}.
    /// </summary>
    internal bool ShouldProbe(int calls)
    {
        return consecutiveHits.Get() < N || (calls & (SKIP - 1)) == 0;
    }

    // Both updates are racy on purpose. A lost increment or a repeated reset is harmless, and the
    // guards keep the hot path from dirtying a cache line that every core reads.
    internal void OnHit()
    {
        if (consecutiveHits.Get() < N)
        {
            consecutiveHits.IncrementAndGet();
        }
    }

    internal void OnMiss()
    {
        if (consecutiveHits.Get() != 0)
        {
            consecutiveHits.Set(0);
        }
    }
}
