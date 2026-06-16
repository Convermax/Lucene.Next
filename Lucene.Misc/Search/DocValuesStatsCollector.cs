using Lucene.Index;
using Lucene.Search;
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
public class DocValuesStatsCollector : Collector
{
    private readonly DocValuesStats<object> stats;
    /// <summary>
    /// Creates a collector to compute statistics for a DocValues field using the given {@code stats}.
    /// </summary>
    public DocValuesStatsCollector(DocValuesStats<object> stats)
    {
        this.stats = stats;
    }

    public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        bool shouldProcess = stats.Init(context);
        if (!shouldProcess)
        {
            // Stats cannot be computed for this segment, therefore consider all matching documents as a
            // 'miss'.
            return new AnonymousLeafCollector(this);
        }

        return new AnonymousLeafCollector1(this);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            this.pclass.// All matching documents in this reader are missing a value
            stats.AddMissing();
        }

        private readonly DocValuesStatsCollector pclass;
        public AnonymousLeafCollector(DocValuesStatsCollector pclass)
        {
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            this.pclass.stats.Accumulate(doc);
        }

        private readonly DocValuesStatsCollector pclass;
        public AnonymousLeafCollector1(DocValuesStatsCollector pclass)
        {
            this.pclass = pclass;
        }
    }

    public virtual ScoreMode ScoreMode()
    {
        return ScoreMode.COMPLETE_NO_SCORES;
    }

    /// <summary>
    /// Returns the statistics computed by this collector.
    /// </summary>
    internal virtual DocValuesStats<object> GetStats()
    {
        return stats;
    }
}