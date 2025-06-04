using Lucene.Index;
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

namespace Lucene.Tests.Search;
public class FixedBitSetCollector : SimpleCollector
{
    private readonly FixedBitSet bitSet;
    private int docBase;
    internal FixedBitSetCollector(int maxDoc)
    {
        this.bitSet = new FixedBitSet(maxDoc);
    }

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        docBase = context.docBase;
    }

    public override void Collect(int doc)
    {
        bitSet.Set(docBase + doc);
    }

    public override ScoreMode ScoreMode()
    {
        return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
    }

    /// <summary>
    /// Creates a {@link CollectorManager} that can concurrently collect matching docs in a {@link
    /// FixedBitSet}
    /// </summary>
    public static CollectorManager<FixedBitSetCollector, FixedBitSet> CreateManager(int maxDoc)
    {
        return new AnonymousCollectorManager(maxDoc);
    }

    private sealed class AnonymousCollectorManager : CollectorManager<FixedBitSetCollector, FixedBitSet>
    {
        public FixedBitSetCollector NewCollector()
        {
            return new FixedBitSetCollector(maxDoc);
        }

        public FixedBitSet Reduce(ICollection<FixedBitSetCollector> collectors)
        {
            FixedBitSet reduced = new FixedBitSet(maxDoc);
            foreach (FixedBitSetCollector collector in collectors)
            {
                reduced.Or(collector.bitSet);
            }

            return reduced;
        }

        private readonly int maxDoc;
        public AnonymousCollectorManager(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }
    }
}