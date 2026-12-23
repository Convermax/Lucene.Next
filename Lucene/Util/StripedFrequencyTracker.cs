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

namespace Lucene.Util;
/// <summary>
/// Tracks the frequency of recently added integers, typically the hash codes of recently used items,
/// over a bounded history.
///
/// <p>The history is split into independent stripes, each guarded by its own monitor, so that
/// concurrent callers adding different keys do not contend on a single lock. A key always maps to
/// the same stripe, so its frequency within its stripe is its frequency in the history. Stripes hold
/// 32 to 64 entries (a single stripe is used for histories smaller than 64, and the history is split
/// into at most 1024 stripes, so stripes grow larger beyond 65536 entries), and a key only competes
/// for history slots with the keys of its own stripe. For instance a history of 256 entries is split
/// into 8 stripes of 32 entries.
///
/// <p>This class is thread-safe: {@link #add} may be called concurrently with {@link #add} and
/// {@link #frequency}.
/// </summary>
/// <remarks>@lucene.internal</remarks>
public sealed class StripedFrequencyTracker : Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(StripedFrequencyTracker));

    /// <summary>
    /// Maximum number of stripes the history is split into. Stripes are sized so that they hold
    /// between {@link #MIN_HISTORY_PER_STRIPE} and twice as many entries (one more when the history
    /// size does not divide evenly), which keeps the linear scan in {@link Stripe#frequency} short for
    /// any history size up to {@code MAX_STRIPES * 64}.
    /// </summary>
    private static readonly int MAX_STRIPES = 1024;

    /// <summary>
    /// Minimum number of entries per stripe. A key can never appear more often in its stripe than the
    /// stripe has entries, so this must stay comfortably above the frequency thresholds that callers
    /// act upon.
    /// </summary>
    private static readonly int MIN_HISTORY_PER_STRIPE = 32;

    private readonly Stripe[] stripes;

    private readonly int stripeShift;

    /// <summary>
    /// Create a new tracker over a history of {@code historySize} entries. The history initially
    /// contains {@code historySize} times the {@code sentinel} value.
    /// </summary>
    /// <param name = "historySize">the total number of recent entries to track, must be at least 2</param>
    /// <param name = "sentinel">the value the history is initially filled with</param>
    public StripedFrequencyTracker(int historySize, int sentinel)
    {
        if (historySize < 2)
        {
            throw new ArgumentException("historySize must be at least 2, got: " + historySize);
        }

        int numStripes = 1;
        while (numStripes < MAX_STRIPES && historySize / (numStripes << 1) >= MIN_HISTORY_PER_STRIPE)
        {
            numStripes <<= 1;
        }

        this.stripes = new Stripe[numStripes];
        for (int i = 0; i < numStripes; ++i)
        {
            // spread the remainder so that the total history size is preserved
            int size = historySize / numStripes + (i < historySize % numStripes ? 1 : 0);
            stripes[i] = new Stripe(size, sentinel);
        }
        // the stripe is picked from the high bits of a mixed hash, numStripes == 1 maps to shift 32
        this.stripeShift = 32 - Integer.NumberOfTrailingZeros(numStripes);
    }

    /// <summary>
    /// Add {@code key} to the history, evicting the oldest entry of its stripe.
    /// </summary>
    public void Add(int key)
    {
        StripeFor(key).Add(key);
    }

    /// <summary>
    /// Return the number of times {@code key} occurs in the history. This does not take a lock and may
    /// be off by one when racing with a concurrent {@link #add} on the same stripe.
    /// </summary>
    public int Frequency(int key)
    {
        return StripeFor(key).Frequency(key);
    }

    /// <summary>
    /// Return the number of stripes the history is split into.
    /// </summary>
    internal int NumStripes()
    {
        return stripes.Length;
    }

    /// <summary>
    /// Return the number of entries of the stripe at index {@code stripe}.
    /// </summary>
    internal int StripeSize(int stripe)
    {
        return stripes[stripe].buffer.Length;
    }

    /// <summary>
    /// Return the index of the stripe that {@code key} maps to.
    /// </summary>
    internal int StripeIndex(int key)
    {
        if (stripes.Length == 1)
        {
            return 0;
        }
        // Fibonacci hashing: use the high bits so the stripe choice is independent of the low bits
        return unchecked((int)(((uint)key * 0x9E3779B9u) >> stripeShift));
    }

    private Stripe StripeFor(int key)
    {
        return stripes[StripeIndex(key)];
    }

    public long RamBytesUsed()
    {
        long bytes = BASE_RAM_BYTES_USED + RamUsageEstimator.ShallowSizeOf(stripes);
        foreach (Stripe stripe in stripes)
        {
            bytes += stripe.RamBytesUsed();
        }

        return bytes;
    }

    /// <summary>
    /// A ring buffer of recently added keys. Stripes are small (typically 32 entries), so the
    /// frequency of a key is computed by scanning the buffer, which is faster than maintaining a
    /// frequency hash table on every add and keeps {@link #add} constant-time.
    /// </summary>
    private sealed class Stripe : Accountable
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Stripe));

        internal readonly int[] buffer;
        private int position;

        internal Stripe(int size, int sentinel)
        {
            buffer = new int[size];
            DummyArrays.Fill(buffer, sentinel);
        }

        internal void Add(int key)
        {
            lock (this)
            {
                int[] buffer = this.buffer;
                int position = this.position;
                buffer[position] = key;
                if (++position == buffer.Length)
                {
                    position = 0;
                }

                this.position = position;
            }
        }

        /// <summary>
        /// Counts occurrences of {@code key} in this stripe. This intentionally reads the buffer without
        /// holding the lock: int reads cannot tear, and a concurrent {@link #add} can at worst make the
        /// count off by one, which is harmless for a caching heuristic and keeps the read path (called
        /// on every cache miss) free of lock traffic.
        /// </summary>
        internal int Frequency(int key)
        {
            int frequency = 0;
            foreach (int value in buffer)
            {
                // branch-free so that the JIT can unroll and vectorize the loop
                frequency += value == key ? 1 : 0;
            }

            return frequency;
        }

        public long RamBytesUsed()
        {
            return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(buffer);
        }
    }
}
