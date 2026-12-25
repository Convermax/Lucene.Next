using Lucene.Search;
using Lucene.Util;

namespace Lucene.Misc.Search;

/// <summary>
/// <para>
/// CollectorManager for MemoryAccountingBitsetCollector that supports concurrent search.
/// </para>
/// <para>
/// Creates multiple collectors for concurrent execution; each collector only allocates a bitset
/// for the slices it processes, and <c>Reduce</c> merges them into a single <c>Result</c> sized
/// to the highest matched document across all collectors.
/// </para>
/// </summary>
public class MemoryAccountingBitsetCollectorManager : ICollectorManager<MemoryAccountingBitsetCollector, MemoryAccountingBitsetCollectorManager.Result>
{
    /// <summary>
    /// <para>
    /// The result of a search, containing the matched document IDs and total memory used.
    /// </para>
    /// <para>
    /// The returned <see cref="FixedBitSet"/> has length <c>highestMatchedDoc + 1</c> when any document
    /// matched, or <c>1</c> (an empty single-word bitset) otherwise, so that iteration via <c>FixedBitSet.NextSetBit(int)</c> from index <c>0</c> is always safe. It is not padded to the
    /// searched index range; callers probing document ids beyond the last match should first check
    /// <c>FixedBitSet.Length()</c> before calling <c>FixedBitSet.Get(int)</c>.
    /// </para>
    /// </summary>
    public record Result(FixedBitSet bitSet, long totalBytesUsed)
    {
    }

    private readonly CollectorMemoryTracker tracker;
    public MemoryAccountingBitsetCollectorManager(CollectorMemoryTracker tracker)
    {
        this.tracker = tracker;
    }

    public virtual MemoryAccountingBitsetCollector NewCollector()
    {
        return new MemoryAccountingBitsetCollector(tracker);
    }

    public virtual Result Reduce(ICollection<MemoryAccountingBitsetCollector> collectors)
    {
        // Size the result to just cover the highest matched doc across all collectors. Each
        // collector's maxDocEnd is inflated by DoSetNextReader to the full leaf regardless of what
        // actually matches, so keying off it can significantly over-allocate on selective queries or
        // narrow intra-segment slices; use the actual high-water mark tracked at collect time.
        int resultSize = 0;
        foreach (MemoryAccountingBitsetCollector collector in collectors)
        {
            int last = collector.GetHighestSetBit();
            if (last >= 0)
            {
                resultSize = Math.Max(resultSize, collector.GetMinDocBase() + last + 1);
            }
        }

        // Allocate at least one bit even when no doc matched, so that the natural iteration idiom
        // (FixedBitSet#nextSetBit(0)) on the result remains safe rather than reading past an empty
        // long[] backing array.
        FixedBitSet result = new FixedBitSet(Math.Max(1, resultSize));
        tracker.UpdateBytes(result.RamBytesUsed());
        foreach (MemoryAccountingBitsetCollector collector in collectors)
        {
            int last = collector.GetHighestSetBit();
            if (last >= 0)
            {
                FixedBitSet.OrRange(collector.bitSet, 0, result, collector.GetMinDocBase(), last + 1);
            }
        }

        return new Result(result, tracker.GetBytes());
    }
}
