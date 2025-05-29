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
internal sealed class MaxScoreBulkScorer : BulkScorer
{
    internal static readonly int INNER_WINDOW_SIZE = 1 << 12;
    private readonly int maxDoc;
    // All scorers, sorted by increasing max score.
    internal readonly DisiWrapper[] allScorers;
    private readonly DisiWrapper[] scratch;
    // These are the last scorers from `allScorers` that are "essential", ie. required for a match to
    // have a competitive score.
    private readonly DisiPriorityQueue essentialQueue;
    // Index of the first essential scorer, ie. essentialQueue contains all scorers from
    // allScorers[firstEssentialScorer:]. All scorers below this index are non-essential.
    internal int firstEssentialScorer;
    // Index of the first scorer that is required, this scorer and all following scorers are required
    // for a document to match.
    internal int firstRequiredScorer;
    private readonly long cost;
    internal float minCompetitiveScore;
    private readonly Score scorable = new Score();
    internal readonly double[] maxScoreSums;
    private readonly long[] windowMatches = new long[FixedBitSet.Bits2words(INNER_WINDOW_SIZE)];
    private readonly double[] windowScores = new double[INNER_WINDOW_SIZE];
    internal MaxScoreBulkScorer(int maxDoc, IList<Scorer> scorers)
    {
        this.maxDoc = maxDoc;
        allScorers = new DisiWrapper[scorers.Count];
        scratch = new DisiWrapper[allScorers.Length];
        int i = 0;
        long cost = 0;
        foreach (Scorer scorer in scorers)
        {
            DisiWrapper w = new DisiWrapper(scorer);
            cost += w.cost;
            allScorers[i++] = w;
        }

        this.cost = cost;
        essentialQueue = new DisiPriorityQueue(allScorers.Length);
        maxScoreSums = new double[allScorers.Length];
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorable);
        // This scorer computes outer windows based on impacts that are stored in the index. These outer
        // windows should be small enough to provide good upper bounds of scores, and big enough to make
        // sure we spend more time collecting docs than recomputing windows.
        // Then within these outer windows, it creates inner windows of size WINDOW_SIZE that help
        // collect matches into a bitset and save the overhead of rebalancing the priority queue on
        // every match.
        int outerWindowMin = min;
        outer:
            while (outerWindowMin < max)
            {
                int outerWindowMax = ComputeOuterWindowMax(outerWindowMin);
                outerWindowMax = Math.Min(outerWindowMax, max);
                while (true)
                {
                    UpdateMaxWindowScores(outerWindowMin, outerWindowMax);
                    if (PartitionScorers() == false)
                    {
                        // No matches in this window
                        outerWindowMin = outerWindowMax;
                        continue;
                    }

                    int newOuterWindowMax = ComputeOuterWindowMax(outerWindowMin);
                    if (newOuterWindowMax >= outerWindowMax)
                    {
                        break;
                    }

                    outerWindowMax = newOuterWindowMax;
                }

                DisiWrapper top = essentialQueue.Top();
                while (top.doc < outerWindowMin)
                {
                    top.doc = top.iterator.Advance(outerWindowMin);
                    top = essentialQueue.UpdateTop();
                }

                while (top.doc < outerWindowMax)
                {
                    ScoreInnerWindow(collector, acceptDocs, outerWindowMax);
                    top = essentialQueue.Top();
                }

                outerWindowMin = outerWindowMax;
            }

        return NextCandidate(max);
    }

    private void ScoreInnerWindow(LeafCollector collector, Bits acceptDocs, int max)
    {
        if (allScorers.Length - firstRequiredScorer >= 2)
        {
            ScoreInnerWindowAsConjunction(collector, acceptDocs, max);
        }
        else
        {
            DisiWrapper top = essentialQueue.Top();
            DisiWrapper top2 = essentialQueue.Top2();
            if (top2 == null)
            {
                ScoreInnerWindowSingleEssentialClause(collector, acceptDocs, max);
            }
            else if (top2.doc - INNER_WINDOW_SIZE / 2 >= top.doc)
            {
                // The first half of the window would match a single clause. Let's collect this single
                // clause until the next doc ID of the next clause.
                ScoreInnerWindowSingleEssentialClause(collector, acceptDocs, Math.Min(max, top2.doc));
            }
            else
            {
                ScoreInnerWindowMultipleEssentialClauses(collector, acceptDocs, max);
            }
        }
    }

    private void ScoreInnerWindowSingleEssentialClause(LeafCollector collector, Bits acceptDocs, int upTo)
    {
        DisiWrapper top = essentialQueue.Top();
        // single essential clause in this window, we can iterate it directly and skip the bitset.
        // this is a common case for 2-clauses queries
        for (int doc = top.doc; doc < upTo; doc = top.iterator.NextDoc())
        {
            if (acceptDocs != null && acceptDocs[doc] == false)
            {
                continue;
            }

            ScoreNonEssentialClauses(collector, doc, top.scorer.Score(), firstEssentialScorer);
        }

        top.doc = top.iterator.DocID();
        essentialQueue.UpdateTop();
    }

    private void ScoreInnerWindowAsConjunction(LeafCollector collector, Bits acceptDocs, int max)
    {
        if (!(firstEssentialScorer == allScorers.Length - 1))
            Debug.Fail("firstEssentialScorer==allScorers.length-1");
        if (!(firstRequiredScorer <= allScorers.Length - 2))
            Debug.Fail("firstRequiredScorer<=allScorers.length-2");
        DisiWrapper lead1 = allScorers[allScorers.Length - 1];
        if (!(essentialQueue.Count() == 1))
            Debug.Fail("essentialQueue.Count==1");
        if (!(lead1 == essentialQueue.Top()))
            Debug.Fail("lead1==essentialQueue.Top()");
        DisiWrapper lead2 = allScorers[allScorers.Length - 2];
        if (lead1.doc < lead2.doc)
        {
            lead1.doc = lead1.iterator.Advance(Math.Min(lead2.doc, max));
        }

        // maximum score contribution of all scorers but the lead
        double maxScoreSumAtLead2 = maxScoreSums[allScorers.Length - 2];
        outer:
            while (lead1.doc < max)
            {
                if (acceptDocs != null && acceptDocs[lead1.doc] == false)
                {
                    lead1.doc = lead1.iterator.NextDoc();
                    continue;
                }

                double score = lead1.scorer.Score();
                // We specialize handling the second best scorer, which seems to help a bit with performance.
                // But this is the exact same logic as in the below for loop.
                if ((float)(MathUtil.SumUpperBound(score + maxScoreSumAtLead2, allScorers.Length)) < minCompetitiveScore)
                {
                    // a competitive match is not possible according to max scores, skip to the next candidate
                    lead1.doc = lead1.iterator.NextDoc();
                    continue;
                }

                if (lead2.doc < lead1.doc)
                {
                    lead2.doc = lead2.iterator.Advance(lead1.doc);
                }

                if (lead2.doc != lead1.doc)
                {
                    lead1.doc = lead1.iterator.Advance(Math.Min(lead2.doc, max));
                    continue;
                }

                score += lead2.scorer.Score();
                for (int i = allScorers.Length - 3; i >= firstRequiredScorer; --i)
                {
                    if ((float)(MathUtil.SumUpperBound(score + maxScoreSums[i], allScorers.Length)) < minCompetitiveScore)
                    {
                        // a competitive match is not possible according to max scores, skip to the next candidate
                        lead1.doc = lead1.iterator.NextDoc();
                        continue;
                    }

                    DisiWrapper w = allScorers[i];
                    if (w.doc < lead1.doc)
                    {
                        w.doc = w.iterator.Advance(lead1.doc);
                    }

                    if (w.doc != lead1.doc)
                    {
                        lead1.doc = lead1.iterator.Advance(Math.Min(w.doc, max));
                        continue;
                    }

                    score += w.scorer.Score();
                }

                ScoreNonEssentialClauses(collector, lead1.doc, score, firstRequiredScorer);
                lead1.doc = lead1.iterator.NextDoc();
            }
    }

    private void ScoreInnerWindowMultipleEssentialClauses(LeafCollector collector, Bits acceptDocs, int max)
    {
        DisiWrapper top = essentialQueue.Top();
        int innerWindowMin = top.doc;
        int innerWindowMax = (int)(Math.Min(max, (long)(innerWindowMin) + INNER_WINDOW_SIZE));
        // Collect matches of essential clauses into a bitset
        do
        {
            for (int doc = top.doc; doc < innerWindowMax; doc = top.iterator.NextDoc())
            {
                if (acceptDocs == null || acceptDocs[doc])
                {
                    int i = doc - innerWindowMin;
                    windowMatches[i >>> 6] |= 1L << i;
                    windowScores[i] += top.scorer.Score();
                }
            }

            top.doc = top.iterator.DocID();
            top = essentialQueue.UpdateTop();
        }
        while (top.doc < innerWindowMax);
        for (int wordIndex = 0; wordIndex < windowMatches.Length; ++wordIndex)
        {
            long bits = windowMatches[wordIndex];
            windowMatches[wordIndex] = 0L;
            while (bits != 0L)
            {
                int ntz = Long.NumberOfTrailingZeros(bits);
                bits ^= 1L << ntz;
                int index = wordIndex << 6 | ntz;
                int doc = innerWindowMin + index;
                double score = windowScores[index];
                windowScores[index] = 0D;
                ScoreNonEssentialClauses(collector, doc, score, firstEssentialScorer);
            }
        }
    }

    private int ComputeOuterWindowMax(int windowMin)
    {
        // Only use essential scorers to compute the window's max doc ID, in order to avoid constantly
        // recomputing max scores over small windows
        int firstWindowLead = Math.Min(firstEssentialScorer, allScorers.Length - 1);
        int windowMax = DocIdSetIterator.NO_MORE_DOCS;
        for (int i = firstWindowLead; i < allScorers.Length; ++i)
        {
            DisiWrapper scorer = allScorers[i];
            int upTo = scorer.scorer.AdvanceShallow(Math.Max(scorer.doc, windowMin));
            // upTo is inclusive
            windowMax = (int)(Math.Min(windowMax, upTo + 1L));
        }

        return windowMax;
    }

    internal void UpdateMaxWindowScores(int windowMin, int windowMax)
    {
        foreach (DisiWrapper scorer in allScorers)
        {
            if (scorer.doc < windowMax)
            {
                if (scorer.doc < windowMin)
                {
                    // Make sure to advance shallow if necessary to get as good score upper bounds as
                    // possible.
                    scorer.scorer.AdvanceShallow(windowMin);
                }

                scorer.maxWindowScore = scorer.scorer.GetMaxScore(windowMax - 1);
            }
            else
            {
                // This scorer has no documents in the considered window.
                scorer.maxWindowScore = 0;
            }
        }
    }

    private void ScoreNonEssentialClauses(LeafCollector collector, int doc, double essentialScore, int numNonEssentialClauses)
    {
        double score = essentialScore;
        for (int i = numNonEssentialClauses - 1; i >= 0; --i)
        {
            float maxPossibleScore = (float)(MathUtil.SumUpperBound(score + maxScoreSums[i], allScorers.Length));
            if (maxPossibleScore < minCompetitiveScore)
            {
                // Hit is not competitive.
                return;
            }

            DisiWrapper scorer = allScorers[i];
            if (scorer.doc < doc)
            {
                scorer.doc = scorer.iterator.Advance(doc);
            }

            if (scorer.doc == doc)
            {
                score += scorer.scorer.Score();
            }
        }

        scorable.score = (float)(score);
        collector.Collect(doc);
    }

    internal bool PartitionScorers()
    {
        // Partitioning scorers is an optimization problem: the optimal set of non-essential scorers is
        // the subset of scorers whose sum of max window scores is less than the minimum competitive
        // score that maximizes the sum of costs.
        // Computing the optimal solution to this problem would take O(2^num_clauses). As a first
        // approximation, we take the first scorers sorted by max_window_score / cost whose sum of max
        // scores is less than the minimum competitive scores. In the common case, maximum scores are
        // inversely correlated with document frequency so this is the same as only sorting by maximum
        // score, as described in the MAXSCORE paper and gives the optimal solution. However, this can
        // make a difference when using custom scores (like FuzzyQuery), high query-time boosts, or
        // scoring based on wacky weights.
        Array.Copy(allScorers, 0, scratch, 0, allScorers.Length);
        // Do not use Comparator#comparingDouble below, it might cause unnecessary allocations
        DummyArrays.Sort(scratch, ((scorer1, scorer2) =>
        {
            return Double.Compare((double)(scorer1.maxWindowScore) / Math.Max(1L, scorer1.cost), (double)(scorer2.maxWindowScore) / Math.Max(1L, scorer2.cost));
        }));
        double maxScoreSum = 0;
        firstEssentialScorer = 0;
        for (int i = 0; i < allScorers.Length; ++i)
        {
            DisiWrapper w = scratch[i];
            double newMaxScoreSum = maxScoreSum + w.maxWindowScore;
            float maxScoreSumFloat = (float)(MathUtil.SumUpperBound(newMaxScoreSum, firstEssentialScorer + 1));
            if (maxScoreSumFloat < minCompetitiveScore)
            {
                maxScoreSum = newMaxScoreSum;
                allScorers[firstEssentialScorer] = w;
                maxScoreSums[firstEssentialScorer] = maxScoreSum;
                firstEssentialScorer++;
            }
            else
            {
                allScorers[allScorers.Length - 1 - (i - firstEssentialScorer)] = w;
            }
        }

        firstRequiredScorer = allScorers.Length;
        if (firstEssentialScorer == allScorers.Length)
        {
            return false;
        }

        essentialQueue.Clear();
        for (int i = firstEssentialScorer; i < allScorers.Length; ++i)
        {
            essentialQueue.Add(allScorers[i]);
        }

        if (firstEssentialScorer == allScorers.Length - 1)
        {
            // single essential clause
            // If there is a single essential clause and matching it plus all non-essential clauses but
            // the best one is not enough to yield a competitive match, the we know that hits must match
            // both the essential clause and the best non-essential clause. Here are some examples when
            // this optimization would kick in:
            //   `quick fox`  when maxscore(quick) = 1, maxscore(fox) = 1, minCompetitiveScore = 1.5
            //   `the quick fox` when maxscore (the) = 0.1, maxscore(quick) = 1, maxscore(fox) = 1,
            //       minCompetitiveScore = 1.5
            firstRequiredScorer = allScorers.Length - 1;
            double maxRequiredScore = allScorers[firstEssentialScorer].maxWindowScore;
            while (firstRequiredScorer > 0)
            {
                double maxPossibleScoreWithoutPreviousClause = maxRequiredScore;
                if (firstRequiredScorer > 1)
                {
                    maxPossibleScoreWithoutPreviousClause += maxScoreSums[firstRequiredScorer - 2];
                }

                if ((float)(maxPossibleScoreWithoutPreviousClause) >= minCompetitiveScore)
                {
                    break;
                }

                // The sum of maximum scores ignoring the previous clause is less than the minimum
                // competitive
                --firstRequiredScorer;
                maxRequiredScore += allScorers[firstRequiredScorer].maxWindowScore;
            }
        }

        return true;
    }

    /// <summary>
    /// Return the next candidate on or after {@code rangeEnd}.
    /// </summary>
    private int NextCandidate(int rangeEnd)
    {
        if (rangeEnd >= maxDoc)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        int next = DocIdSetIterator.NO_MORE_DOCS;
        foreach (DisiWrapper scorer in allScorers)
        {
            if (scorer.doc < rangeEnd)
            {
                return rangeEnd;
            }
            else
            {
                next = Math.Min(next, scorer.doc);
            }
        }

        return next;
    }

    public override long Cost()
    {
        return cost;
    }

    private class Score : Scorable
    {
        internal float score;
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
