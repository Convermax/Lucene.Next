using Lucene.Index;
using static Lucene.Search.Similarities.Similarity;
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
internal class PhraseScorer : Scorer
{
    internal readonly DocIdSetIterator approximation;
    internal readonly ImpactsDISI impactsApproximation;
    internal readonly MaxScoreCache maxScoreCache;
    internal readonly PhraseMatcher matcher;
    internal readonly ScoreMode scoreMode;
    private readonly Lucene.Search.Similarities.Similarity.SimScorer simScorer;
    private readonly NumericDocValues norms;
    internal readonly float matchCost;
    private float minCompetitiveScore = 0;
    private float freq = 0;
    internal PhraseScorer(PhraseMatcher matcher, ScoreMode scoreMode, Lucene.Search.Similarities.Similarity.SimScorer simScorer, NumericDocValues norms)
    {
        this.matcher = matcher;
        this.scoreMode = scoreMode;
        this.simScorer = simScorer;
        this.norms = norms;
        this.matchCost = matcher.GetMatchCost();
        this.approximation = matcher.Approximation();
        this.impactsApproximation = matcher.ImpactsApproximation();
        this.maxScoreCache = impactsApproximation.GetMaxScoreCache();
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return new AnonymousTwoPhaseIterator(approximation, this);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            if (this.pclass.scoreMode == ScoreMode.TOP_SCORES && this.pclass.minCompetitiveScore > 0)
            {
                float maxFreq = this.pclass.matcher.MaxFreq();
                long norm = 1L;
                if (this.pclass.norms != null && this.pclass.norms.AdvanceExact(this.pclass.DocID()))
                {
                    norm = this.pclass.norms.LongValue();
                }

                if (this.pclass.simScorer.Score(maxFreq, norm) < this.pclass.minCompetitiveScore)
                {
                    // The maximum score we could get is less than the min competitive score
                    return false;
                }
            }

            this.pclass.matcher.ResetPositions();
            this.pclass.freq = 0;
            return this.pclass.matcher.NextMatch();
        }

        public override float MatchCost()
        {
            return this.pclass.matchCost;
        }

        private readonly Lucene.Search.DocIdSetIterator approximation;
        private readonly PhraseScorer pclass;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approximation, PhraseScorer pclass) : base(approximation)
        {
            this.approximation = approximation;
            this.pclass = pclass;
        }
    }

    public override int DocID()
    {
        return approximation.DocID();
    }

    public override float Score()
    {
        if (freq == 0)
        {
            freq = matcher.SloppyWeight();
            while (matcher.NextMatch())
            {
                freq += matcher.SloppyWeight();
            }
        }

        long norm = 1L;
        if (norms != null && norms.AdvanceExact(DocID()))
        {
            norm = norms.LongValue();
        }

        return simScorer.Score(freq, norm);
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return Search.TwoPhaseIterator.AsDocIdSetIterator(TwoPhaseIterator());
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        this.minCompetitiveScore = minScore;
        impactsApproximation.SetMinCompetitiveScore(minScore);
    }

    public override int AdvanceShallow(int target)
    {
        return maxScoreCache.AdvanceShallow(target);
    }

    public override float GetMaxScore(int upTo)
    {
        return maxScoreCache.GetMaxScore(upTo);
    }
}