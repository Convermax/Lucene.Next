using Lucene.Util;

namespace Lucene.Search;

internal sealed class MaxScoreBulkScorer : BulkScorer
{
    internal static readonly int InnerWindowSize = 1 << 12;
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
    private readonly FixedBitSet windowMatches = new FixedBitSet(InnerWindowSize);
    private readonly double[] windowScores = new double[InnerWindowSize];
    private byte[] marks; // for FixedBitSet.SetInOrder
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
            cost += w.Cost;
            allScorers[i++] = w;
        }

        this.cost = cost;
        essentialQueue = DisiPriorityQueue.OfMaxSize(allScorers.Length);
        maxScoreSums = new double[allScorers.Length];
        if (this.filter != null && maxDoc >= InnerWindowSize)
        {
            long minScorerCost = allScorers[0].Cost;
            for (int j = 1; j < allScorers.Length; j++)
            {
                minScorerCost = Math.Min(minScorerCost, allScorers[j].Cost);
            }

            // Use the bitset filter path if either:
            //  - the sparsest disjunction scorer is denser than the filter, OR
            //  - there are many scorers and their combined cost is denser than the filter, so the
            //    candidate stream is dense enough to favor bulk bit-set gating over per-candidate
            //    filter advance()
            if (minScorerCost >= this.filter.Cost || (allScorers.Length > 4 && this.cost >= this.filter.Cost))
            {
                this.filterMatchesBits = new OffsetBits(new FixedBitSet(InnerWindowSize), maxDoc);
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
    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorable);
        // This scorer computes outer windows based on impacts that are stored in the index. These outer
        // windows should be small enough to provide good upper bounds of scores, and big enough to make
        // sure we spend more time collecting docs than recomputing windows.
        // Then within these outer windows, it creates inner windows of size WindowSize that help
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
                if (filter.Doc < outerWindowMin)
                {
                    filter.Doc = filter.Approximation.Advance(outerWindowMin);
                }

                if (filter.Doc > outerWindowMin)
                {
                    outerWindowMin = filter.Doc;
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

            DisiWrapper top = essentialQueue.Top;
            while (top.Doc < outerWindowMin)
            {
                top.Doc = top.Iterator.Advance(outerWindowMin);
                top = essentialQueue.UpdateTop();
            }

            while (top.Doc < outerWindowMax)
            {
                ScoreInnerWindow(collector, acceptDocs, outerWindowMax, filter);
                top = essentialQueue.Top;
                if (scorable.minCompetitiveScore >= nextMinCompetitiveScore)
                {
                    // The minimum competitive score increased substantially, so we can now partition scorers
                    // in a more favorable way.
                    break;
                }
            }

            outerWindowMin = Math.Min(top.Doc, outerWindowMax);
            ++numOuterWindows;
            // Java's `continue outer` re-tests the loop condition, so the label ends the body.
        continueOuter:;
        }

        return NextCandidate(max);
    }

    private void ScoreInnerWindow(ILeafCollector collector, IBits acceptDocs, int max, DisiWrapper filter)
    {
        if (filter != null)
        {
            ScoreInnerWindowWithFilter(collector, acceptDocs, max, filter);
        }
        else
        {
            DisiWrapper top = essentialQueue.Top;
            DisiWrapper top2 = essentialQueue.Top2;
            if (top2 == null)
            {
                ScoreInnerWindowSingleEssentialClause(collector, acceptDocs, max);
            }
            else if (top2.Doc - InnerWindowSize / 2 >= top.Doc)
            {
                // The first half of the window would match a single clause. Let's collect this single
                // clause until the next doc ID of the next clause.
                ScoreInnerWindowSingleEssentialClause(collector, acceptDocs, Math.Min(max, top2.Doc));
            }
            else
            {
                ScoreInnerWindowMultipleEssentialClauses(collector, acceptDocs, max);
            }
        }
    }

    private void ScoreInnerWindowWithFilter(ILeafCollector collector, IBits acceptDocs, int max, DisiWrapper filter)
    {
        DisiWrapper top = essentialQueue.Top;
        if (Asserts.Enabled && !(top.Doc < max))
            throw new InvalidOperationException("top.doc<max");
        while (top.Doc < filter.Doc)
        {
            // Must use the iterator as `top` might be a two-phase iterator
            top.Doc = top.Iterator.Advance(filter.Doc);
            top = essentialQueue.UpdateTop();
        }

        if (top.Doc >= max)
        {
            return;
        }

        // Only score an inner window, after that we'll check if the min competitive score has increased
        // enough for a more favorable partitioning to be used.
        int innerWindowMin = top.Doc;
        int innerWindowMax = MathUtil.UnsignedMin(max, innerWindowMin + InnerWindowSize);
        docAndScoreAccBuffer.Size = 0;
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

    private void FillScoreBufferViaBitSet(DisiWrapper top, IBits acceptDocs, int innerWindowMax)
    {
        filterMatchesBits.bits.Clear();
        int innerWindowMin = top.Doc;
        if (filter.Doc < innerWindowMax)
        {
            if (filter.Doc < innerWindowMin)
            {
                filter.Doc = filter.Approximation.Advance(innerWindowMin);
            }

            if (filter.Doc < innerWindowMax)
            {
                if (filter.TwoPhaseView != null)
                {
                    filter.TwoPhaseView.IntoBitSet(innerWindowMax, filterMatchesBits.bits, innerWindowMin);
                }
                else
                {
                    filter.Approximation.IntoBitSet(innerWindowMax, filterMatchesBits.bits, innerWindowMin);
                }

                filter.Doc = filter.Approximation.DocID;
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

    private void FillScoreBufferViaLeapFrog(DisiWrapper top, IBits acceptDocs, int innerWindowMax)
    {
        while (top.Doc < innerWindowMax)
        {
            // invariant
            if (Asserts.Enabled && !(filter.Doc <= top.Doc))
                throw new InvalidOperationException("filter.doc<=top.doc");
            if (filter.Doc < top.Doc)
            {
                filter.Doc = filter.Approximation.Advance(top.Doc);
            }

            if (filter.Doc != top.Doc)
            {
                do
                {
                    top.Doc = top.Iterator.Advance(filter.Doc);
                    top = essentialQueue.UpdateTop();
                }
                while (top.Doc < filter.Doc);
            }
            else
            {
                int doc = top.Doc;
                bool match = (acceptDocs == null || acceptDocs[doc]) && (filter.TwoPhaseView == null || filter.TwoPhaseView.Matches());
                double score = 0;
                do
                {
                    if (match)
                    {
                        score += top.Scorer.Score();
                    }

                    top.Doc = top.Iterator.NextDoc();
                    top = essentialQueue.UpdateTop();
                }
                while (top.Doc == doc);
                if (match)
                {
                    docAndScoreAccBuffer.Grow(docAndScoreAccBuffer.Size + 1);
                    docAndScoreAccBuffer.Docs[docAndScoreAccBuffer.Size] = doc;
                    docAndScoreAccBuffer.Scores[docAndScoreAccBuffer.Size] = score;
                    docAndScoreAccBuffer.Size++;
                }
            }
        }
    }

    /// <summary>
    /// Collect matches of essential clauses into <c>WindowMatches</c> and <c>WindowScores</c>. The
    /// caller is responsible for populating <c>DocAndScoreAccBuffer</c> from the window afterwards.
    /// </summary>
    /// <param name="acceptDocs">docs to accept, passed to <see cref="Scorer.NextDocsAndScores"/></param>
    private void CollectEssentialScoresIntoWindow(DisiWrapper top, int innerWindowMax, int innerWindowMin, IBits acceptDocs)
    {
        do
        {
            for (top.Scorer.NextDocsAndScores(innerWindowMax, acceptDocs, docAndScoreBuffer); docAndScoreBuffer.Size > 0; top.Scorer.NextDocsAndScores(innerWindowMax, acceptDocs, docAndScoreBuffer))
            {
                ReadOnlySpan<int> docs = docAndScoreBuffer.Docs.AsSpan(0, docAndScoreBuffer.Size);
                ReadOnlySpan<float> scores = docAndScoreBuffer.Features.AsSpan(0, docs.Length);
                double[] windowScores = this.windowScores;
                for (int index = 0; index < docs.Length; ++index)
                {
                    windowScores[docs[index] - innerWindowMin] += scores[index];
                }

                windowMatches.SetInOrder(docs, innerWindowMin, ref marks);
            }

            top.Doc = top.Iterator.DocID;
            top = essentialQueue.UpdateTop();
        }
        while (top.Doc < innerWindowMax);
    }

    /// <summary>
    /// Flush <c>WindowMatches</c> and <c>WindowScores</c> into <c>DocAndScoreAccBuffer</c>.
    /// </summary>
    private void FlushWindowToDocAndScoreAccBuffer(int innerWindowMin, int innerWindowSize)
    {
        docAndScoreAccBuffer.GrowNoCopy(innerWindowSize);
        docAndScoreAccBuffer.Size = 0;
        int[] docs = docAndScoreAccBuffer.Docs;
        double[] scores = docAndScoreAccBuffer.Scores, windowScores = this.windowScores;
        int size = 0, base_ = innerWindowMin;
        foreach (ref long bits in windowMatches.Bits.AsSpan(0, FixedBitSet.Bits2words(innerWindowSize)))
        {
            for (long word = bits; word != 0; word &= word - 1)
            {
                int index = LongUtils.NumberOfTrailingZeros(word);
                ref double score = ref windowScores[base_ - innerWindowMin + index];
                docs[size] = base_ + index;
                scores[size++] = score;
                score = 0D;
            }

            bits = 0;
            base_ += sizeof(long) * 8;
        }

        docAndScoreAccBuffer.Size = size;
    }

    private void ScoreInnerWindowSingleEssentialClause(ILeafCollector collector, IBits acceptDocs, int upTo)
    {
        DisiWrapper top = essentialQueue.Top;
        // single essential clause in this window, we can iterate it directly and skip the bitset.
        // this is a common case for 2-clauses queries
        for (top.Scorer.NextDocsAndScores(upTo, acceptDocs, docAndScoreBuffer); docAndScoreBuffer.Size > 0; top.Scorer.NextDocsAndScores(upTo, acceptDocs, docAndScoreBuffer))
        {
            docAndScoreAccBuffer.CopyFrom(docAndScoreBuffer);
            ScoreNonEssentialClauses(collector, docAndScoreAccBuffer, firstEssentialScorer);
        }

        top.Doc = top.Iterator.DocID;
        essentialQueue.UpdateTop();
    }

    private void ScoreInnerWindowMultipleEssentialClauses(ILeafCollector collector, IBits acceptDocs, int max)
    {
        DisiWrapper top = essentialQueue.Top;
        int innerWindowMin = top.Doc;
        int innerWindowMax = MathUtil.UnsignedMin(max, innerWindowMin + InnerWindowSize);
        int innerWindowSize = innerWindowMax - innerWindowMin;
        // Collect matches of essential clauses into a bitset
        CollectEssentialScoresIntoWindow(top, innerWindowMax, innerWindowMin, acceptDocs);
        FlushWindowToDocAndScoreAccBuffer(innerWindowMin, innerWindowSize);
        ScoreNonEssentialClauses(collector, docAndScoreAccBuffer, firstEssentialScorer);
    }

    /// <summary>
    /// A wrapper around <see cref="FixedBitSet"/> that supports setting an offset.
    /// </summary>
    private sealed class OffsetBits : IBits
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
            if (Asserts.Enabled && !(index >= 0 && offset <= index && index - offset < bits.Length && index < maxDoc))
                throw new InvalidOperationException("index>=0&&offset<=index&&index-offset<bits.Length()&&index<maxDoc");
            return bits.Get(index - offset);
        }

        public int Length => maxDoc;
    }

    private int ComputeOuterWindowMax(int windowMin)
    {
        // Only use essential scorers to compute the window's max doc ID, in order to avoid constantly
        // recomputing max scores over small windows
        int firstWindowLead = Math.Min(firstEssentialScorer, allScorers.Length - 1);
        int windowMax = DocIdSetIterator.NoMoreDocs;
        for (int i = firstWindowLead; i < allScorers.Length; ++i)
        {
            DisiWrapper scorer = allScorers[i];
            if (filter == null || scorer.Cost >= filter.Cost)
            {
                int upTo = scorer.Scorer.AdvanceShallow(Math.Max(scorer.Doc, windowMin));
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
                minWindowSize = Math.Min(minWindowSize << 1, InnerWindowSize);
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
            if (scorer.Doc < windowMax)
            {
                if (scorer.Doc < windowMin)
                {
                    // Make sure to advance shallow if necessary to get as good score upper bounds as
                    // possible.
                    scorer.Scorer.AdvanceShallow(windowMin);
                }

                scorer.maxWindowScore = scorer.Scorer.GetMaxScore(windowMax - 1);
            }
            else
            {
                // This scorer has no documents in the considered window.
                scorer.maxWindowScore = 0;
            }
        }
    }

    private void ScoreNonEssentialClauses(ILeafCollector collector, DocAndScoreAccBuffer buffer, int numNonEssentialClauses)
    {
        numCandidates += buffer.Size;
        for (int i = numNonEssentialClauses - 1; i >= 0; --i)
        {
            DisiWrapper scorer = allScorers[i];
            if (Asserts.Enabled && !(scorable.minCompetitiveScore > 0))
                throw new InvalidOperationException("All clauses are essential if minCompetitiveScore is equal to zero");
            ScorerUtil.FilterCompetitiveHits(buffer, maxScoreSums[i], scorable.minCompetitiveScore, allScorers.Length);
            if (i >= firstRequiredScorer)
            {
                ScorerUtil.ApplyRequiredClause(buffer, scorer.Iterator, scorer.Scorable);
            }
            else
            {
                ScorerUtil.ApplyOptionalClause(buffer, scorer.Iterator, scorer.Scorable);
            }

            scorer.Doc = scorer.Iterator.DocID;
        }

        for (int i = 0; i < buffer.Size; ++i)
        {
            scorable.score = (float)buffer.Scores[i];
            collector.Collect(buffer.Docs[i]);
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
        Arrays.Sort(scratch, WrapperUtils.Create<DisiWrapper>((scorer1, scorer2) =>
        {
            return DoubleUtils.Compare((double)scorer1.maxWindowScore / Math.Max(1L, scorer1.Cost), (double)scorer2.maxWindowScore / Math.Max(1L, scorer2.Cost));
        }));
        double maxScoreSum = 0;
        firstEssentialScorer = 0;
        nextMinCompetitiveScore = float.PositiveInfinity;
        for (int i = 0; i < allScorers.Length; ++i)
        {
            DisiWrapper w = scratch[i];
            double newMaxScoreSum = maxScoreSum + w.maxWindowScore;
            float maxScoreSumFloat = (float)MathUtil.SumUpperBound(newMaxScoreSum, firstEssentialScorer + 1);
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

                if ((float)maxPossibleScoreWithoutPreviousClause >= scorable.minCompetitiveScore)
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
    /// Return the next candidate on or after <c>rangeEnd</c>.
    /// </summary>
    private int NextCandidate(int rangeEnd)
    {
        if (rangeEnd >= maxDoc)
        {
            return DocIdSetIterator.NoMoreDocs;
        }

        int next = DocIdSetIterator.NoMoreDocs;
        foreach (DisiWrapper scorer in allScorers)
        {
            if (scorer.Doc < rangeEnd)
            {
                return rangeEnd;
            }
            else
            {
                next = Math.Min(next, scorer.Doc);
            }
        }

        return next;
    }

    public override long Cost => cost;
}
