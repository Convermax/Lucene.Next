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
    public MemoryAccountingBitsetCollector(CollectorMemoryTracker tracker)
    {
        this.tracker = tracker;
        tracker.UpdateBytes(bitSet.RamBytesUsed());
    }

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        length += context.Reader().MaxDoc();
        FixedBitSet newBitSet = FixedBitSet.EnsureCapacity(bitSet, length);
        if (newBitSet != bitSet)
        {
            tracker.UpdateBytes(newBitSet.RamBytesUsed() - bitSet.RamBytesUsed());
            bitSet = newBitSet;
        }
    }

    public override void Collect(int doc)
    {
        bitSet.Set(docBase + doc);
    }

    public override ScoreMode ScoreMode()
    {
        return ScoreMode.COMPLETE_NO_SCORES;
    }
}