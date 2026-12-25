namespace Lucene.Util;

/// <summary>
/// <para>
/// Tracks the frequency of recently added integers, typically the hash codes of recently used items,
/// over a bounded history.
/// </para>
/// <para>
/// The history is split into independent stripes, each guarded by its own monitor, so that
/// concurrent callers adding different keys do not contend on a single lock. A key always maps to
/// the same stripe, so its frequency within its stripe is its frequency in the history. Stripes hold
/// 32 to 64 entries (a single stripe is used for histories smaller than 64, and the history is split
/// into at most 1024 stripes, so stripes grow larger beyond 65536 entries), and a key only competes
/// for history slots with the keys of its own stripe. For instance a history of 256 entries is split
/// into 8 stripes of 32 entries.
/// </para>
/// <para>
/// This class is thread-safe: <c>Add</c> may be called concurrently with <c>Add</c> and
/// <c>Frequency</c>.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class StripedFrequencyTracker : IAccountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(StripedFrequencyTracker));

    /// <summary>
    /// Maximum number of stripes the history is split into. Stripes are sized so that they hold
    /// between <see cref="MIN_HISTORY_PER_STRIPE"/> and twice as many entries (one more when the history
    /// size does not divide evenly), which keeps the linear scan in <see cref="Stripe.Frequency"/> short for
    /// any history size up to <c>MAX_STRIPES * 64</c>.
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
    /// Create a new tracker over a history of <c>historySize</c> entries. The history initially
    /// contains <c>historySize</c> times the <c>sentinel</c> value.
    /// </summary>
    /// <param name="historySize">the total number of recent entries to track, must be at least 2</param>
    /// <param name="sentinel">the value the history is initially filled with</param>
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
    /// Add <c>key</c> to the history, evicting the oldest entry of its stripe.
    /// </summary>
    public void Add(int key)
    {
        StripeFor(key).Add(key);
    }

    /// <summary>
    /// Return the number of times <c>key</c> occurs in the history. This does not take a lock and may
    /// be off by one when racing with a concurrent <see cref="Add"/> on the same stripe.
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
    /// Return the number of entries of the stripe at index <c>stripe</c>.
    /// </summary>
    internal int StripeSize(int stripe)
    {
        return stripes[stripe].buffer.Length;
    }

    /// <summary>
    /// Return the index of the stripe that <c>key</c> maps to.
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
    /// frequency hash table on every add and keeps <see cref="Add"/> constant-time.
    /// </summary>
    private sealed class Stripe : IAccountable
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Stripe));

        internal readonly int[] buffer;
        private int position;

        internal Stripe(int size, int sentinel)
        {
            buffer = new int[size];
            Arrays.Fill(buffer, sentinel);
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
        /// Counts occurrences of <c>key</c> in this stripe. This intentionally reads the buffer without
        /// holding the lock: int reads cannot tear, and a concurrent <see cref="Add"/> can at worst make the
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
