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

namespace Lucene.Search;
internal sealed class DisjunctionMaxBulkScorer : BulkScorer
{
    // Same window size as BooleanScorer
    private static readonly int WINDOW_SIZE = 4096;
    private class BulkScorerAndNext
    {
        public readonly BulkScorer scorer;
        public int next = 0;
        internal BulkScorerAndNext(BulkScorer scorer)
        {
            this.scorer = Objects.RequireNonNull(scorer);
        }
    }

    // WINDOW_SIZE + 1 to ease iteration on the bit set
    private readonly FixedBitSet windowMatches = new FixedBitSet(WINDOW_SIZE + 1);
    private readonly float[] windowScores = new float[WINDOW_SIZE];
    private readonly PriorityQueue<BulkScorerAndNext> scorers;
    private readonly SimpleScorable topLevelScorable = new SimpleScorable();
    private int windowMin;
    /// <summary>
    /// Reusable inner {@link LeafCollector} that collects matches into the window bitset and scores
    /// array. This avoids allocating a new anonymous collector object per sub-scorer per window.
    /// </summary>
    private readonly LeafCollector innerCollector;
    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            if (this.pclass.topLevelScorable.minCompetitiveScore != 0F)
            {
                scorer.SetMinCompetitiveScore(this.pclass.topLevelScorable.minCompetitiveScore);
            }
        }

        public void Collect(int doc)
        {
            int delta = doc - this.pclass.windowMin;
            this.pclass.windowMatches.Set(delta);
            this.pclass.windowScores[delta] = Math.Max(this.pclass.windowScores[delta], scorer.Score());
        }

        private readonly DisjunctionMaxBulkScorer pclass;
        public AnonymousLeafCollector(DisjunctionMaxBulkScorer pclass)
        {
            this.pclass = pclass;
        }
    }

    internal DisjunctionMaxBulkScorer(IList<BulkScorer> scorers)
    {
        if (scorers.Count < 2)
        {
            throw new ArgumentException();
        }
        innerCollector = new AnonymousLeafCollector(this);
        this.scorers = PriorityQueue<BulkScorerAndNext>.UsingComparator(scorers.Count, Comparator.ComparingInt<BulkScorerAndNext>(((b) => b.next)));
        this.scorers.AddAll(scorers.Stream().Map(v => new BulkScorerAndNext(v)));
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        BulkScorerAndNext top = scorers.Top();
        while (top.next < max)
        {
            windowMin = Math.Max(top.next, min);
            int windowMax = MathUtil.UnsignedMin(max, windowMin + WINDOW_SIZE);
            // First compute matches / scores in the window
            do
            {
                top.next = top.scorer.Score(innerCollector, acceptDocs, windowMin, windowMax);
                top = scorers.UpdateTop();
            }
            while (top.next < windowMax);
            // Then replay, resetting windowScores entries inline to avoid a full DummyArrays.fill
            collector.SetScorer(topLevelScorable);
            for (int windowDoc = windowMatches.NextSetBit(0); windowDoc != DocIdSetIterator.NO_MORE_DOCS; windowDoc = windowMatches.NextSetBit(windowDoc + 1))
            {
                topLevelScorable.score = windowScores[windowDoc];
                windowScores[windowDoc] = 0F;
                collector.Collect(windowMin + windowDoc);
            }

            // Only the bitset needs clearing; windowScores entries were reset during replay above.
            windowMatches.Clear();
        }

        return top.next;
    }

    public override long Cost()
    {
        long cost = 0;
        foreach (BulkScorerAndNext scorer in scorers)
        {
            cost += scorer.scorer.Cost();
        }

        return cost;
    }
}