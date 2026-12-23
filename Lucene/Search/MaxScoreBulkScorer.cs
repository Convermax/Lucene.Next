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
    // The minimum value of minCompetitiveScore that would produce a more favorable partitioning.
    internal float nextMinCompetitiveScore;
    private readonly long cost;
    internal readonly SimpleScorable scorable = new SimpleScorable();
    internal readonly double[] maxScoreSums;
    private readonly DisiWrapper filter;
    private readonly FixedBitSet windowMatches = new FixedBitSet(INNER_WINDOW_SIZE);
    private readonly double[] windowScores = new double[INNER_WINDOW_SIZE];
    private OffsetBits filterMatchesBits = null;
    private readonly DocAndFloatFeatureBuffer docAndScoreBuffer = new DocAndFloatFeatureBuffer();
    private readonly DocAndScoreAccBuffer docAndScoreAccBuffer = new DocAndScoreAccBuffer();
    internal MaxScoreBulkScorer(int maxDoc, IList<Scorer> scorers, Scorer filter)
    {
        this.maxDoc = maxDoc;
        this.filter = filter == null ? null : new DisiWrapper(filter, false);
        allScorers = new DisiWrapper[scorers.Count];
        scratch = new DisiWrapper[allScorers.Length];
        int i = 0;
        long cost = 0;
        foreach (Scorer scorer in scorers)
        {
            DisiWrapper w = new DisiWrapper(scorer, true);
            cost += w.cost;
            allScorers[i++] = w;
        }

        this.cost = cost;
        essentialQueue = DisiPriorityQueue.OfMaxSize(allScorers.Length);
        maxScoreSums = new double[allScorers.Length];
        if (this.filter != null && maxDoc >= INNER_WINDOW_SIZE)
        {
            long minScorerCost = allScorers[0].cost;
            for (int j = 1; j < allScorers.Length; j++)
            {
                minScorerCost = Math.Min(minScorerCost, allScorers[j].cost);
            }

            // Use the bitset filter path if either:
            //  - the sparsest disjunction scorer is denser than the filter, OR
            //  - there are many scorers and their combined cost is denser than the filter, so the
            //    candidate stream is dense enough to favor bulk bit-set gating over per-candidate
            //    filter advance()
            if (minScorerCost >= this.filter.cost || (allScorers.Length > 4 && this.cost >= this.filter.cost))
            {
                this.filterMatchesBits = new OffsetBits(new FixedBitSet(INNER_WINDOW_SIZE), maxDoc);
            }
        }
    }

    // Number of outer windows that have been evaluated
    private int numOuterWindows;
    // Number of candidate matches so far
    private int numCandidates;
    // Minimum window size. See #computeOuterWindowMax where we have heuristics that adjust the
    // minimum window size based on the average number of candidate matches per outer window, to keep
    // the per-window overhead under control.
    private int minWindowSize = 1;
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
            while (outerWindowMin < max)
            {
                if (filter != null)
                {
                    // The filter is a required clause, so there cannot be any match before its next doc ID.
                    // Advance it first so that we don't waste time computing score bounds, which requires
                    // decoding impacts, for a range of doc IDs that the filter cannot possibly match. This
                    // matters most when the filter is much sparser than the disjunction's clauses, e.g. when
                    // it correlates with the index sort.
                    if (filter.doc < outerWindowMin)
                    {
                        filter.doc = filter.approximation.Advance(outerWindowMin);
                    }

                    if (filter.doc > outerWindowMin)
                    {
                        outerWindowMin = filter.doc;
                        if (outerWindowMin >= max)
                        {
                            break;
                        }
                    }
                }

                int outerWindowMax = ComputeOuterWindowMax(outerWindowMin);
                outerWindowMax = Math.Min(outerWindowMax, max);
                while (true)
                {
                    UpdateMaxWindowScores(outerWindowMin, outerWindowMax);
                    if (PartitionScorers() == false)
                    {
                        // No matches in this window
                        outerWindowMin = outerWindowMax;
                        goto continueOuter;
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
                    ScoreInnerWindow(collector, acceptDocs, outerWindowMax, filter);
                    top = essentialQueue.Top();
                    if (scorable.minCompetitiveScore >= nextMinCompetitiveScore)
                    {
                        // The minimum competitive score increased substantially, so we can now partition scorers
                        // in a more favorable way.
                        break;
                    }
                }

                outerWindowMin = Math.Min(top.doc, outerWindowMax);
                ++numOuterWindows;
            // Java's `continue outer` re-tests the loop condition, so the label ends the body.
            continueOuter:;
            }

        return NextCandidate(max);
    }

    private void ScoreInnerWindow(LeafCollector collector, Bits acceptDocs, int max, DisiWrapper filter)
    {
        if (filter != null)
        {
            ScoreInnerWindowWithFilter(collector, acceptDocs, max, filter);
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

    private void ScoreInnerWindowWithFilter(LeafCollector collector, Bits acceptDocs, int max, DisiWrapper filter)
    {
        DisiWrapper top = essentialQueue.Top();
        if (Asserts.Enabled && !(top.doc < max))
            throw new InvalidOperationException("top.doc<max");
        while (top.doc < filter.doc)
        {
            // Must use the iterator as `top` might be a two-phase iterator
            top.doc = top.iterator.Advance(filter.doc);
            top = essentialQueue.UpdateTop();
        }

        if (top.doc >= max)
        {
            return;
        }

        // Only score an inner window, after that we'll check if the min competitive score has increased
        // enough for a more favorable partitioning to be used.
        int innerWindowMin = top.doc;
        int innerWindowMax = MathUtil.UnsignedMin(max, innerWindowMin + INNER_WINDOW_SIZE);
        docAndScoreAccBuffer.size = 0;
        if (filterMatchesBits == null)
        {
            FillScoreBufferViaLeapFrog(top, acceptDocs, innerWindowMax);
        }
        else
        {
            FillScoreBufferViaBitSet(top, acceptDocs, innerWindowMax);
        }

        ScoreNonEssentialClauses(collector, docAndScoreAccBuffer, firstEssentialScorer);
    }

    private void FillScoreBufferViaBitSet(DisiWrapper top, Bits acceptDocs, int innerWindowMax)
    {
        filterMatchesBits.bits.Clear();
        int innerWindowMin = top.doc;
        if (filter.doc < innerWindowMax)
        {
            if (filter.doc < innerWindowMin)
            {
                filter.doc = filter.approximation.Advance(innerWindowMin);
            }

            if (filter.doc < innerWindowMax)
            {
                if (filter.twoPhaseView != null)
                {
                    filter.twoPhaseView.IntoBitSet(innerWindowMax, filterMatchesBits.bits, innerWindowMin);
                }
                else
                {
                    filter.approximation.IntoBitSet(innerWindowMax, filterMatchesBits.bits, innerWindowMin);
                }

                filter.doc = filter.approximation.DocID();
            }
        }

        if (acceptDocs != null)
        {
            acceptDocs.ApplyMask(filterMatchesBits.bits, innerWindowMin);
        }

        filterMatchesBits.SetOffset(innerWindowMin);

        int innerWindowSize = innerWindowMax - innerWindowMin;
        // Collect matches of essential clauses into a bitset, checking filter via bitset lookup
        CollectEssentialScoresIntoWindow(top, innerWindowMax, innerWindowMin, filterMatchesBits);
        FlushWindowToDocAndScoreAccBuffer(innerWindowMin, innerWindowSize);
    }

    private void FillScoreBufferViaLeapFrog(DisiWrapper top, Bits acceptDocs, int innerWindowMax)
    {
        while (top.doc < innerWindowMax)
        {
            // invariant
            if (Asserts.Enabled && !(filter.doc <= top.doc))
                throw new InvalidOperationException("filter.doc<=top.doc");
            if (filter.doc < top.doc)
            {
                filter.doc = filter.approximation.Advance(top.doc);
            }

            if (filter.doc != top.doc)
            {
                do
                {
                    top.doc = top.iterator.Advance(filter.doc);
                    top = essentialQueue.UpdateTop();
                }
                while (top.doc < filter.doc);
            }
            else
            {
                int doc = top.doc;
                bool match = (acceptDocs == null || acceptDocs[doc]) && (filter.twoPhaseView == null || filter.twoPhaseView.Matches());
                double score = 0;
                do
                {
                    if (match)
                    {
                        score += top.scorer.Score();
                    }

                    top.doc = top.iterator.NextDoc();
                    top = essentialQueue.UpdateTop();
                }
                while (top.doc == doc);
                if (match)
                {
                    docAndScoreAccBuffer.Grow(docAndScoreAccBuffer.size + 1);
                    docAndScoreAccBuffer.docs[docAndScoreAccBuffer.size] = doc;
                    docAndScoreAccBuffer.scores[docAndScoreAccBuffer.size] = score;
                    docAndScoreAccBuffer.size++;
                }
            }
        }
    }

    /// <summary>
    /// Collect matches of essential clauses into {@link #windowMatches} and {@link #windowScores}. The
    /// caller is responsible for populating {@link #docAndScoreAccBuffer} from the window afterwards.
    /// </summary>
    /// <param name = "acceptDocs">docs to accept, passed to {@link Scorer#nextDocsAndScores}</param>
    private void CollectEssentialScoresIntoWindow(DisiWrapper top, int innerWindowMax, int innerWindowMin, Bits acceptDocs)
    {
        do
        {
            for (top.scorer.NextDocsAndScores(innerWindowMax, acceptDocs, docAndScoreBuffer); docAndScoreBuffer.size > 0; top.scorer.NextDocsAndScores(innerWindowMax, acceptDocs, docAndScoreBuffer))
            {
                for (int index = 0; index < docAndScoreBuffer.size; ++index)
                {
                    int doc = docAndScoreBuffer.docs[index];

                    float score = docAndScoreBuffer.features[index];
                    int i = doc - innerWindowMin;
                    windowMatches.Set(i);
                    windowScores[i] += score;
                }
            }

            top.doc = top.iterator.DocID();
            top = essentialQueue.UpdateTop();
        }
        while (top.doc < innerWindowMax);
    }

    /// <summary>
    /// Flush {@link #windowMatches} and {@link #windowScores} into {@link #docAndScoreAccBuffer}.
    /// </summary>
    private void FlushWindowToDocAndScoreAccBuffer(int innerWindowMin, int innerWindowSize)
    {
        docAndScoreAccBuffer.GrowNoCopy(innerWindowSize);
        docAndScoreAccBuffer.size = 0;
        windowMatches.ForEach(0, innerWindowSize, 0, ((index) =>
        {
            docAndScoreAccBuffer.docs[docAndScoreAccBuffer.size] = innerWindowMin + index;
            docAndScoreAccBuffer.scores[docAndScoreAccBuffer.size] = windowScores[index];
            docAndScoreAccBuffer.size++;
            windowScores[index] = 0D;
        }));
        windowMatches.Clear(0, innerWindowSize);
    }

    private void ScoreInnerWindowSingleEssentialClause(LeafCollector collector, Bits acceptDocs, int upTo)
    {
        DisiWrapper top = essentialQueue.Top();
        // single essential clause in this window, we can iterate it directly and skip the bitset.
        // this is a common case for 2-clauses queries
        for (top.scorer.NextDocsAndScores(upTo, acceptDocs, docAndScoreBuffer); docAndScoreBuffer.size > 0; top.scorer.NextDocsAndScores(upTo, acceptDocs, docAndScoreBuffer))
        {
            docAndScoreAccBuffer.CopyFrom(docAndScoreBuffer);
            ScoreNonEssentialClauses(collector, docAndScoreAccBuffer, firstEssentialScorer);
        }

        top.doc = top.iterator.DocID();
        essentialQueue.UpdateTop();
    }

    private void ScoreInnerWindowMultipleEssentialClauses(LeafCollector collector, Bits acceptDocs, int max)
    {
        DisiWrapper top = essentialQueue.Top();
        int innerWindowMin = top.doc;
        int innerWindowMax = MathUtil.UnsignedMin(max, innerWindowMin + INNER_WINDOW_SIZE);
        int innerWindowSize = innerWindowMax - innerWindowMin;
        // Collect matches of essential clauses into a bitset
        CollectEssentialScoresIntoWindow(top, innerWindowMax, innerWindowMin, acceptDocs);
        FlushWindowToDocAndScoreAccBuffer(innerWindowMin, innerWindowSize);
        ScoreNonEssentialClauses(collector, docAndScoreAccBuffer, firstEssentialScorer);
    }

    /// <summary>
    /// A wrapper around {@link FixedBitSet} that supports setting an offset.
    /// </summary>
    private sealed class OffsetBits : Bits
    {
        internal readonly FixedBitSet bits;
        private readonly int maxDoc;
        private int offset;

        internal OffsetBits(FixedBitSet bits, int maxDoc)
        {
            this.bits = bits;
            this.maxDoc = maxDoc;
        }

        internal void SetOffset(int offset)
        {
            if (Asserts.Enabled && !(offset < maxDoc))
                throw new InvalidOperationException("offset<maxDoc");
            this.offset = offset;
        }

        public bool Get(int index)
        {
            if (Asserts.Enabled && !(index >= 0 && offset <= index && index - offset < bits.Length() && index < maxDoc))
                throw new InvalidOperationException("index>=0&&offset<=index&&index-offset<bits.Length()&&index<maxDoc");
            return bits.Get(index - offset);
        }

        public int Length()
        {
            return maxDoc;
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
            if (filter == null || scorer.cost >= filter.cost)
            {
                int upTo = scorer.scorer.AdvanceShallow(Math.Max(scorer.doc, windowMin));
                // upTo is inclusive
                windowMax = MathUtil.UnsignedMin(windowMax, upTo + 1);
            }
        }

        if (allScorers.Length - firstWindowLead > 1)
        {
            // The more clauses we consider to compute outer windows, the higher chances that one of these
            // clauses has a block boundary in the next few doc IDs. This situation can result in more
            // time spent computing maximum scores per outer window than evaluating hits. To avoid such
            // situations, we target at least 32 candidate matches per clause per outer window on average,
            // to make sure we amortize the cost of computing maximum scores.
            long threshold = numOuterWindows * 32L * allScorers.Length;
            if (numCandidates < threshold)
            {
                minWindowSize = Math.Min(minWindowSize << 1, INNER_WINDOW_SIZE);
            }
            else
            {
                minWindowSize = 1;
            }

            int minWindowMax = MathUtil.UnsignedMin(int.MaxValue, windowMin + minWindowSize);
            windowMax = Math.Max(windowMax, minWindowMax);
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

    private void ScoreNonEssentialClauses(LeafCollector collector, DocAndScoreAccBuffer buffer, int numNonEssentialClauses)
    {
        numCandidates += buffer.size;
        for (int i = numNonEssentialClauses - 1; i >= 0; --i)
        {
            DisiWrapper scorer = allScorers[i];
            if (Asserts.Enabled && !(scorable.minCompetitiveScore > 0))
                throw new InvalidOperationException("All clauses are essential if minCompetitiveScore is equal to zero");
            ScorerUtil.FilterCompetitiveHits(buffer, maxScoreSums[i], scorable.minCompetitiveScore, allScorers.Length);
            if (i >= firstRequiredScorer)
            {
                ScorerUtil.ApplyRequiredClause(buffer, scorer.iterator, scorer.scorable);
            }
            else
            {
                ScorerUtil.ApplyOptionalClause(buffer, scorer.iterator, scorer.scorable);
            }

            scorer.doc = scorer.iterator.DocID();
        }

        for (int i = 0; i < buffer.size; ++i)
        {
            scorable.score = (float)(buffer.scores[i]);
            collector.Collect(buffer.docs[i]);
        }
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
        DummyArrays.Sort(scratch, WrapperUtils.Create<DisiWrapper>((scorer1, scorer2) =>
        {
            return DoubleUtils.Compare((double)(scorer1.maxWindowScore) / Math.Max(1L, scorer1.cost), (double)(scorer2.maxWindowScore) / Math.Max(1L, scorer2.cost));
        }));
        double maxScoreSum = 0;
        firstEssentialScorer = 0;
        nextMinCompetitiveScore = float.PositiveInfinity;
        for (int i = 0; i < allScorers.Length; ++i)
        {
            DisiWrapper w = scratch[i];
            double newMaxScoreSum = maxScoreSum + w.maxWindowScore;
            float maxScoreSumFloat = (float)(MathUtil.SumUpperBound(newMaxScoreSum, firstEssentialScorer + 1));
            if (maxScoreSumFloat < scorable.minCompetitiveScore)
            {
                maxScoreSum = newMaxScoreSum;
                allScorers[firstEssentialScorer] = w;
                maxScoreSums[firstEssentialScorer] = maxScoreSum;
                firstEssentialScorer++;
            }
            else
            {
                allScorers[allScorers.Length - 1 - (i - firstEssentialScorer)] = w;
                nextMinCompetitiveScore = Math.Min(maxScoreSumFloat, nextMinCompetitiveScore);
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

                if ((float)(maxPossibleScoreWithoutPreviousClause) >= scorable.minCompetitiveScore)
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
}