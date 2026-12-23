using Lucene.Index;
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
public class MemoryAccountingBitsetCollector : SimpleCollector
{
    internal readonly CollectorMemoryTracker tracker;
    internal FixedBitSet bitSet = new FixedBitSet(0);
    internal int length = 0;
    internal int docBase = 0;
    internal int minDocBase = int.MaxValue;
    internal int maxDocEnd = 0;
    // Highest bit index set in bitSet, or -1 if no doc has been collected. Docs are collected in
    // strictly ascending order: within a leaf by the Collector contract, and across leaves for a
    // given collector because IndexSearcher sorts partitions within a slice by docBase and rejects
    // multiple partitions of the same leaf sharing a slice. So this is simply the position written
    // by the most recent Collect() call.
    internal int highestSetBit = -1;
    public MemoryAccountingBitsetCollector(CollectorMemoryTracker tracker)
    {
        this.tracker = tracker;
        tracker.UpdateBytes(bitSet.RamBytesUsed());
    }

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        docBase = context.docBase;
        int docEnd = docBase + context.Reader().MaxDoc();
        minDocBase = Math.Min(minDocBase, docBase);
        maxDocEnd = Math.Max(maxDocEnd, docEnd);
        length = maxDocEnd - minDocBase;
        FixedBitSet newBitSet = FixedBitSet.EnsureCapacity(bitSet, length);
        if (newBitSet != bitSet)
        {
            tracker.UpdateBytes(newBitSet.RamBytesUsed() - bitSet.RamBytesUsed());
            bitSet = newBitSet;
        }
    }

    public override void Collect(int doc)
    {
        int local = docBase - minDocBase + doc;
        if (Asserts.Enabled && !(local > highestSetBit))
            throw new InvalidOperationException("collect() must receive docs in strictly ascending order; got local=" + local + " after highestSetBit=" + highestSetBit);
        bitSet.Set(local);
        highestSetBit = local;
    }

    public override ScoreMode ScoreMode()
    {
        return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
    }

    internal virtual int GetMinDocBase()
    {
        return minDocBase;
    }

    internal virtual int GetHighestSetBit()
    {
        return highestSetBit;
    }
}