using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Search;
public class TotalHitCountCollector : Collector
{
    private Weight weight;
    private int totalHits;
    /// <summary>
    /// Returns how many hits matched the search.
    /// </summary>
    public virtual int GetTotalHits()
    {
        return totalHits;
    }

    public virtual ScoreMode ScoreMode()
    {
        return ScoreMode.COMPLETE_NO_SCORES;
    }

    public virtual void SetWeight(Weight weight)
    {
        this.weight = weight;
    }

    public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        int leafCount = weight == null ? -1 : weight.Count(context);
        if (leafCount != -1)
        {
            totalHits += leafCount;
            throw new CollectionTerminatedException();
        }

        return CreateLeafCollector();
    }

    protected LeafCollector CreateLeafCollector()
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

        public void Collect(DocIdStream stream)
        {
            this.pclass.totalHits += stream.Count();
        }

        private readonly TotalHitCountCollector pclass;
        public AnonymousLeafCollector(TotalHitCountCollector pclass)
        {
            this.pclass = pclass;
        }
    }
}