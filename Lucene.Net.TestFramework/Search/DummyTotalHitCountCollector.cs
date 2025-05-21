using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Tests.Search;
public class DummyTotalHitCountCollector : Collector
{
    private int totalHits;
    /// <summary>
    /// Constructor
    /// </summary>
    public DummyTotalHitCountCollector()
    {
    }

    /// <summary>
    /// Get the number of hits.
    /// </summary>
    public virtual int GetTotalHits()
    {
        return totalHits;
    }

    public virtual ScoreMode ScoreMode()
    {
        return ScoreMode.COMPLETE_NO_SCORES;
    }

    public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        return new AnonymousLeafCollector(this);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            this.pclass.totalHits++;
        }

        private readonly DummyTotalHitCountCollector pclass;
        public AnonymousLeafCollector(DummyTotalHitCountCollector pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Create a collector manager.
    /// </summary>
    public static CollectorManager<DummyTotalHitCountCollector, int> CreateManager()
    {
        return new AnonymousCollectorManager();
    }

    private sealed class AnonymousCollectorManager : CollectorManager<DummyTotalHitCountCollector, int>
    {
        public DummyTotalHitCountCollector NewCollector()
        {
            return new DummyTotalHitCountCollector();
        }

        public int Reduce(Collection<DummyTotalHitCountCollector> collectors)
        {
            int sum = 0;
            foreach (DummyTotalHitCountCollector coll in collectors)
            {
                sum += coll.totalHits;
            }

            return sum;
        }
    }
}