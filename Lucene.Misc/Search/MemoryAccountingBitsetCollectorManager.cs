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
        int globalMaxDocEnd = 0;
        foreach (MemoryAccountingBitsetCollector collector in collectors)
        {
            globalMaxDocEnd = Math.Max(globalMaxDocEnd, collector.GetMaxDocEnd());
        }

        // TODO: with intra-segment concurrency enabled, globalMaxDocEnd equals the full index maxDoc
        // even when only a portion of the index was searched, causing over-allocation of the result
        // bitset.
        FixedBitSet result = new FixedBitSet(globalMaxDocEnd);
        tracker.UpdateBytes(result.RamBytesUsed());
        foreach (MemoryAccountingBitsetCollector collector in collectors)
        {
            if (collector.bitSet != null && collector.bitSet.Length() > 0)
            {
                int length = collector.GetMaxDocEnd() - collector.GetMinDocBase();
                FixedBitSet.OrRange(collector.bitSet, 0, result, collector.GetMinDocBase(), length);
            }
        }

        return new Result(result, tracker.GetBytes());
    }
}