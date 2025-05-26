using static Org.Apache.Lucene.Search.Weight;
using Org.Apache.Lucene.Util;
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
internal sealed class BlockMaxConjunctionBulkScorer : BulkScorer
{
    private readonly Scorer[] scorers;
    private readonly DocIdSetIterator[] iterators;
    private readonly DocIdSetIterator lead1, lead2;
    private readonly Scorer scorer1, scorer2;
    private readonly DocAndScore scorable = new DocAndScore();
    private readonly double[] sumOfOtherClauses;
    private readonly int maxDoc;
    internal BlockMaxConjunctionBulkScorer(int maxDoc, IList<Scorer> scorers)
    {
        if (scorers.Count <= 1)
        {
            throw new ArgumentException("Expected 2 or more scorers, got " + scorers.Count);
        }

        this.scorers = scorers.ToArray<Scorer[]>();
        DummyArrays.Sort(this.scorers, Comparator.ComparingLong(((scorer) => scorer.GetEnumerator().Cost())));
        this.iterators = DummyArrays.Stream(this.scorers).Map(Scorer.GetEnumerator()).ToArray<DocIdSetIterator[]>();
        lead1 = iterators[0];
        lead2 = iterators[1];
        scorer1 = this.scorers[0];
        scorer2 = this.scorers[1];
        this.sumOfOtherClauses = new double[this.scorers.Length];
        for (int i = 0; i < sumOfOtherClauses.Length; i++)
        {
            sumOfOtherClauses[i] = Double.POSITIVE_INFINITY;
        }

        this.maxDoc = maxDoc;
    }

    private float ComputeMaxScore(int windowMin, int windowMax)
    {
        for (int i = 0; i < scorers.Length; ++i)
        {
            scorers[i].AdvanceShallow(windowMin);
        }

        double maxWindowScore = 0;
        for (int i = 0; i < scorers.Length; ++i)
        {
            float maxClauseScore = scorers[i].GetMaxScore(windowMax);
            sumOfOtherClauses[i] = maxClauseScore;
            maxWindowScore += maxClauseScore;
        }

        for (int i = sumOfOtherClauses.Length - 2; i >= 0; --i)
        {
            sumOfOtherClauses[i] += sumOfOtherClauses[i + 1];
        }

        return (float)(maxWindowScore);
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorable);
        int windowMin = Math.Max(lead1.DocID(), min);
        while (windowMin < max)
        {
            // Use impacts of the least costly scorer to compute windows
            // NOTE: windowMax is inclusive
            int windowMax = Math.Min(scorers[0].AdvanceShallow(windowMin), max - 1);
            float maxWindowScore = Float.POSITIVE_INFINITY;
            if (0 < scorable.minCompetitiveScore)
            {
                maxWindowScore = ComputeMaxScore(windowMin, windowMax);
            }

            ScoreWindow(collector, acceptDocs, windowMin, windowMax + 1, maxWindowScore);
            windowMin = Math.Max(lead1.DocID(), windowMax + 1);
        }

        return windowMin >= maxDoc ? DocIdSetIterator.NO_MORE_DOCS : windowMin;
    }

    private void ScoreWindow(LeafCollector collector, Bits acceptDocs, int min, int max, float maxWindowScore)
    {
        if (maxWindowScore < scorable.minCompetitiveScore)
        {
            // no hits are competitive
            return;
        }

        if (lead1.DocID() < min)
        {
            lead1.Advance(min);
        }

        double sumOfOtherMaxScoresAt1 = sumOfOtherClauses[1];
        advanceHead:
            for (int doc = lead1.DocID(); doc < max;)
            {
                if (acceptDocs != null && acceptDocs[doc] == false)
                {
                    doc = lead1.NextDoc();
                    continue;
                }

                // Compute the score as we find more matching clauses, in order to skip advancing other
                // clauses if the total score has no chance of being competitive. This works well because
                // computing a score is usually cheaper than decoding a full block of postings and
                // frequencies.
                bool hasMinCompetitiveScore = scorable.minCompetitiveScore > 0;
                double currentScore;
                if (hasMinCompetitiveScore)
                {
                    currentScore = scorer1.Score();
                }
                else
                {
                    currentScore = 0;
                }

                // This is the same logic as in the below for loop, specialized for the 2nd least costly
                // clause. This seems to help the JVM.
                // First check if we have a chance of having a match based on max scores
                if (hasMinCompetitiveScore && (float)(MathUtil.SumUpperBound(currentScore + sumOfOtherMaxScoresAt1, scorers.Length)) < scorable.minCompetitiveScore)
                {
                    doc = lead1.NextDoc();
                    continue;
                }

                // NOTE: lead2 may be on `doc` already if we `continue`d on the previous loop iteration.
                if (lead2.DocID() < doc)
                {
                    int next = lead2.Advance(doc);
                    if (next != doc)
                    {
                        doc = lead1.Advance(next);
                        continue;
                    }
                }

                if (!(lead2.DocID() == doc))
                    Debug.Fail("lead2.DocID()==doc");
                if (hasMinCompetitiveScore)
                {
                    currentScore += scorer2.Score();
                }

                for (int i = 2; i < iterators.Length; ++i)
                {
                    // First check if we have a chance of having a match based on max scores
                    if (hasMinCompetitiveScore && (float)(MathUtil.SumUpperBound(currentScore + sumOfOtherClauses[i], scorers.Length)) < scorable.minCompetitiveScore)
                    {
                        doc = lead1.NextDoc();
                        continue;
                    }

                    // NOTE: these iterators may be on `doc` already if we called `continue advanceHead` on the
                    // previous loop iteration.
                    if (iterators[i].DocID() < doc)
                    {
                        int next = iterators[i].Advance(doc);
                        if (next != doc)
                        {
                            doc = lead1.Advance(next);
                            continue;
                        }
                    }

                    if (!(iterators[i].DocID() == doc))
                        Debug.Fail("iterators[i].DocID()==doc");
                    if (hasMinCompetitiveScore)
                    {
                        currentScore += scorers[i].Score();
                    }
                }

                if (hasMinCompetitiveScore == false)
                {
                    foreach (Scorer scorer in scorers)
                    {
                        currentScore += scorer.Score();
                    }
                }

                scorable.score = (float)(currentScore);
                collector.Collect(doc);
                // The collect() call may have updated the minimum competitive score.
                if (maxWindowScore < scorable.minCompetitiveScore)
                {
                    // no more hits are competitive
                    return;
                }

                doc = lead1.NextDoc();
            }
    }

    public override long Cost()
    {
        return lead1.Cost();
    }

    private class DocAndScore : Scorable
    {
        internal float score;
        internal float minCompetitiveScore;
        public override float Score()
        {
            return score;
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            this.minCompetitiveScore = minScore;
        }
    }
}