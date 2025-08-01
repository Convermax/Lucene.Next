using Lucene.Search;
using Lucene.Search.Similarities;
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
        this.simScorer = scoreFunction.Scorer(boost);
    }

    public override int DocID()
    {
        return intervals.DocID();
    }

    public override float Score()
    {
        EnsureFreq();
        return simScorer.Score(freq, 1);
    }

    internal virtual float Freq()
    {
        EnsureFreq();
        return freq;
    }

    private void EnsureFreq()
    {
        if (lastScoredDoc != DocID())
        {
            lastScoredDoc = DocID();
            freq = 0;
            do
            {
                int length = (intervals.End() - intervals.Start() + 1);
                freq += 1.0f / Math.Max(length - minExtent + 1, 1);
            }
            while (intervals.NextInterval() != IntervalIterator.NO_MORE_INTERVALS);
        }
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return Lucene.Search.TwoPhaseIterator.AsDocIdSetIterator(TwoPhaseIterator());
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return new AnonymousTwoPhaseIterator(intervals, this);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.pclass.intervals.NextInterval() != IntervalIterator.NO_MORE_INTERVALS;
        }

        public override float MatchCost()
        {
            return this.pclass.intervals.MatchCost();
        }

        private readonly Lucene.Search.DocIdSetIterator intervals;
        private readonly IntervalScorer pclass;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator intervals, IntervalScorer pclass) : base(intervals)
        {
            this.intervals = intervals;
            this.pclass = pclass;
        }
    }

    public override float GetMaxScore(int upTo)
    {
        return boost;
    }
}