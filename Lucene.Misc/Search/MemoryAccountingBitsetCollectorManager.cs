using Lucene.Misc;
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Misc.Search;
public class MemoryAccountingBitsetCollectorManager : CollectorManager<MemoryAccountingBitsetCollector, MemoryAccountingBitsetCollectorManager.Result>
{
    /// <summary>
    /// The result of a search, containing the matched document IDs and total memory used.
    ///
    /// <p>The returned {@link FixedBitSet} has length {@code highestMatchedDoc + 1} when any document
    /// matched, or {@code 1} (an empty single-word bitset) otherwise, so that iteration via {@link
    /// FixedBitSet#nextSetBit(int)} from index {@code 0} is always safe. It is not padded to the
    /// searched index range; callers probing document ids beyond the last match should first check
    /// {@link FixedBitSet#length()} before calling {@link FixedBitSet#get(int)}.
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