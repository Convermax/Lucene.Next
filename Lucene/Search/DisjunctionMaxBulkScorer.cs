using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Bulk scorer for <see cref="DisjunctionMaxQuery"/> when the tie-break multiplier is zero.
/// </summary>
internal sealed class DisjunctionMaxBulkScorer : BulkScorer
{
    // Same window size as BooleanScorer
    private static readonly int WindowSize = 4096;
    private class BulkScorerAndNext
    {
        public readonly BulkScorer Scorer;
        public int Next = 0;
        internal BulkScorerAndNext(BulkScorer scorer)
        {
            this.Scorer = Objects.RequireNonNull(scorer);
        }
    }

    // WindowSize + 1 to ease iteration on the bit set
    private readonly FixedBitSet windowMatches = new FixedBitSet(WindowSize + 1);
    private readonly float[] windowScores = new float[WindowSize];
    private readonly PriorityQueue<BulkScorerAndNext> scorers;
    private readonly SimpleScorable topLevelScorable = new SimpleScorable();
    private int windowMin;
    /// <summary>
    /// Reusable inner <see cref="ILeafCollector"/> that collects matches into the window bitset and scores
    /// array. This avoids allocating a new anonymous collector object per sub-scorer per window.
    /// </summary>
    private readonly ILeafCollector innerCollector;
    private sealed class AnonymousLeafCollector : ILeafCollector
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
        this.scorers = PriorityQueue<BulkScorerAndNext>.UsingComparator(scorers.Count, Comparator.ComparingInt<BulkScorerAndNext>((b) => b.Next));
        this.scorers.AddAll(scorers.Stream().Map(v => new BulkScorerAndNext(v)));
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        BulkScorerAndNext top = scorers.Top;
        while (top.Next < max)
        {
            windowMin = Math.Max(top.Next, min);
            int windowMax = MathUtil.UnsignedMin(max, windowMin + WindowSize);
            // First compute matches / scores in the window
            do
            {
                top.Next = top.Scorer.Score(innerCollector, acceptDocs, windowMin, windowMax);
                top = scorers.UpdateTop();
            }
            while (top.Next < windowMax);
            // Then replay, resetting windowScores entries inline to avoid a full Arrays.fill
            collector.SetScorer(topLevelScorable);
            for (int windowDoc = windowMatches.NextSetBit(0); windowDoc != DocIdSetIterator.NoMoreDocs; windowDoc = windowMatches.NextSetBit(windowDoc + 1))
            {
                topLevelScorable.score = windowScores[windowDoc];
                windowScores[windowDoc] = 0F;
                collector.Collect(windowMin + windowDoc);
            }

            // Only the bitset needs clearing; windowScores entries were reset during replay above.
            windowMatches.Clear();
        }

        return top.Next;
    }

    public override long Cost
    {
        get
        {
            long cost = 0;
            foreach (BulkScorerAndNext scorer in scorers)
            {
                cost += scorer.Scorer.Cost;
            }

            return cost;
        }
    }
}
