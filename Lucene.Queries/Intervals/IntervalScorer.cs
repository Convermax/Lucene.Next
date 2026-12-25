using Lucene.Search;
using Lucene.Search.Similarities;

namespace Lucene.Queries.Intervals;

internal class IntervalScorer : Scorer
{
    private readonly IntervalIterator intervals;
    private readonly Similarity.SimScorer simScorer;
    private readonly float boost;
    private readonly int minExtent;
    private float freq;
    private int lastScoredDoc = -1;
    internal IntervalScorer(IntervalIterator intervals, int minExtent, float boost, IntervalScoreFunction scoreFunction)
    {
        this.intervals = intervals;
        this.minExtent = minExtent;
        this.boost = boost;
        this.simScorer = scoreFunction.GetScorer(boost);
    }

    public override int DocID => intervals.DocID;

    public override float Score()
    {
        EnsureFreq();
        return simScorer.Score(freq, 1);
    }

    internal virtual float Freq
    {
        get
        {
            EnsureFreq();
            return freq;
        }
    }

    private void EnsureFreq()
    {
        if (lastScoredDoc != DocID)
        {
            lastScoredDoc = DocID;
            freq = 0;
            do
            {
                int length = (intervals.End - intervals.Start + 1);
                freq += 1.0f / Math.Max(length - minExtent + 1, 1);
            }
            while (intervals.NextInterval() != IntervalIterator.NoMoreIntervals);
        }
    }

    public override DocIdSetIterator GetIterator()
    {
        return Lucene.Search.TwoPhaseIterator.AsDocIdSetIterator(GetTwoPhaseIterator());
    }

    public override TwoPhaseIterator GetTwoPhaseIterator()
    {
        return new AnonymousTwoPhaseIterator(intervals, this);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.pclass.intervals.NextInterval() != IntervalIterator.NoMoreIntervals;
        }

        public override float MatchCost => this.pclass.intervals.MatchCost;

        private readonly IntervalScorer pclass;
        public AnonymousTwoPhaseIterator(DocIdSetIterator intervals, IntervalScorer pclass) : base(intervals)
        {
            this.pclass = pclass;
        }
    }

    public override float GetMaxScore(int upTo)
    {
        return boost;
    }
}
