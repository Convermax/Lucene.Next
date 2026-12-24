using Lucene.Util;
using static Lucene.Search.DisiPriorityQueueN;
using static Lucene.Search.ScorerUtil;

namespace Lucene.Search;

/// <summary>
/// <para>
/// This implements the WAND (Weak AND) algorithm for dynamic pruning described in "Efficient Query
/// Evaluation using a Two-Level Retrieval Process" by Broder, Carmel, Herscovici, Soffer and Zien.
/// Enhanced with techniques described in "Faster Top-k Document Retrieval Using Block-Max Indexes"
/// by Ding and Suel. For scoreMode == <see cref="ScoreMode.TOP_SCORES"/>, this scorer maintains a feedback
/// loop with the collector in order to know at any time the minimum score that is required in order
/// for a hit to be competitive.
/// </para>
/// <para>
/// The implementation supports both minCompetitiveScore by enforce that <c>∑ max_score &gt;= minCompetitiveScore</c>, and minShouldMatch by enforcing <c>freq &gt;= minShouldMatch</c>. It keeps
/// sub scorers in 3 different places: - tail: a heap that contains scorers that are behind the
/// desired doc ID. These scorers are ordered by cost so that we can advance the least costly ones
/// first. - lead: a linked list of scorer that are positioned on the desired doc ID - head: a heap
/// that contains scorers which are beyond the desired doc ID, ordered by doc ID in order to move
/// quickly to the next candidate.
/// </para>
/// <para>
/// When scoreMode == <see cref="ScoreMode.TOP_SCORES"/>, it leverages the <see cref="Scorer.GetMaxScore(int)">max score</see> from each scorer in order to know when it may call <see cref="DocIdSetIterator.Advance"/> rather than <see cref="DocIdSetIterator.NextDoc"/> to move to the next
/// competitive hit. When scoreMode != <see cref="ScoreMode.TOP_SCORES"/>, block-max scoring related logic
/// is skipped. Finding the next match consists of first setting the desired doc ID to the least
/// entry in 'head', and then advance 'tail' until there is a match, by meeting the configured <c>freq &gt;= minShouldMatch</c> and / or <c>∑ max_score &gt;= minCompetitiveScore</c> requirements.
/// </para>
/// </summary>
internal sealed class WANDScorer : Scorer
{
    internal static readonly int FLOAT_MANTISSA_BITS = 24;
    private static readonly long MAX_SCALED_SCORE = (1L << 24) - 1;
    /// <summary>
    /// Return a scaling factor for the given float so that <c>f x 2^scalingFactor</c> would be in
    /// <c>[2^23, 2^24[</c>. Special cases:
    ///
    /// <code>
    ///    scalingFactor(0) = scalingFactor(MIN_VALUE) + 1
    ///    scalingFactor(+Infty) = scalingFactor(MAX_VALUE) - 1
    /// </code>
    /// </summary>
    internal static int ScalingFactor(float f)
    {
        if (f < 0)
        {
            throw new ArgumentException("Scores must be positive or null");
        }
        else if (f == 0)
        {
            return ScalingFactor(float.Epsilon) + 1;
        }
        else if (float.IsInfinity(f))
        {
            return ScalingFactor(float.MaxValue) - 1;
        }
        else
        {
            double d = f;
            // Since doubles have more amplitude than floats for the
            // exponent, the cast produces a normal value.
            // normal double
            if (Asserts.Enabled && !(d == 0 || Math.Floor(Math.Log2(d)) >= DOUBLE_MIN_EXPONENT))
                throw new InvalidOperationException("d==0||Math.GetExponent(d)>=Double.MIN_EXPONENT");
            return FLOAT_MANTISSA_BITS - 1 - (int)Math.Floor(Math.Log2(d));//Math.GetExponent(d);
        }
    }

    public static int DOUBLE_MIN_EXPONENT = -1022;

    /// <summary>
    /// Scale max scores in an unsigned integer to avoid overflows (only the lower 32 bits of the long
    /// are used) as well as floating-point arithmetic errors. Those are rounded up in order to make
    /// sure we do not miss any matches.
    /// </summary>
    internal static long ScaleMaxScore(float maxScore, int scalingFactor)
    {
        if (Asserts.Enabled && !(float.IsNaN(maxScore) == false))
            throw new InvalidOperationException("Float.IsNaN(maxScore)==false");
        if (Asserts.Enabled && !(maxScore >= 0))
            throw new InvalidOperationException("maxScore>=0");
        // NOTE: because doubles have more amplitude than floats for the
        // exponent, the scalb call produces an accurate value.
        double scaled = Math.ScaleB((double)maxScore, scalingFactor);
        if (scaled > MAX_SCALED_SCORE)
        {
            // This happens if one scorer returns +Infty as a max score, or if the scorer returns greater
            // max scores locally than globally - which shouldn't happen with well-behaved scorers
            return MAX_SCALED_SCORE;
        }

        // round up, cast is accurate since value is < 2^24
        return (long)Math.Ceiling(scaled);
    }

    /// <summary>
    /// Scale min competitive scores the same way as max scores but this time by rounding down in order
    /// to make sure that we do not miss any matches.
    /// </summary>
    private static long ScaleMinScore(float minScore, int scalingFactor)
    {
        if (Asserts.Enabled && !float.IsFinite(minScore))
            throw new InvalidOperationException("Float.IsFinite(minScore)");
        if (Asserts.Enabled && !(minScore >= 0))
            throw new InvalidOperationException("minScore>=0");
        // like for scaleMaxScore, this scalb call is accurate
        double scaled = Math.ScaleB((double)minScore, scalingFactor);
        // round down, cast might lower the value again if scaled > long.MaxValue
        // which is fine
        return (long)Math.Floor(scaled);
    }

    private readonly int scalingFactor;
    // scaled min competitive score
    private long minCompetitiveScore;
    private readonly Scorer[] allScorers;
    // list of scorers which 'lead' the iteration and are currently
    // positioned on 'doc'. This is sometimes called the 'pivot' in
    // some descriptions of WAND (Weak AND).
    internal DisiWrapper lead;
    // current doc ID of the leads
    internal int doc;
    // score of the leads
    internal double leadScore;
    // priority queue of scorers that are too advanced compared to the current
    // doc. Ordered by doc ID.
    internal readonly DisiPriorityQueue head;
    // priority queue of scorers which are behind the current doc.
    // Ordered by maxScore.
    internal readonly DisiWrapper[] tail;
    // sum of the max scores of scorers in 'tail'
    internal long tailMaxScore;
    internal int tailSize;
    internal readonly long cost;
    // upper bound for which max scores are valid
    internal int upTo;
    internal readonly int minShouldMatch;
    internal int freq;
    internal readonly ScoreMode scoreMode;
    internal readonly long leadCost;
    internal WANDScorer(ICollection<Scorer> scorers, int minShouldMatch, ScoreMode scoreMode, long leadCost)
    {
        if (minShouldMatch >= scorers.Count)
        {
            throw new ArgumentException("minShouldMatch should be < the number of scorers");
        }

        allScorers = scorers.ToArray();
        this.minCompetitiveScore = 0;
        if (Asserts.Enabled && !(minShouldMatch >= 0))
            throw new InvalidOperationException("minShouldMatch should not be negative, but got " + minShouldMatch);
        this.minShouldMatch = minShouldMatch;
        this.doc = -1;
        // will be computed on the first call to nextDoc/advance
        this.upTo = -1;
        this.scoreMode = scoreMode;
        head = DisiPriorityQueue.OfMaxSize(scorers.Count);
        // there can be at most num_scorers - 1 scorers beyond the current position
        tail = new DisiWrapper[scorers.Count];
        if (this.scoreMode == ScoreMode.TOP_SCORES)
        {
            // To avoid accuracy issues with floating-point numbers, this scorer operates on scaled longs.
            // How do you choose the scaling factor? The thing is that we want to retain as many
            // significant bits as possible, but not too many, otherwise operations on longs would be more
            // precise than the equivalent operations on their unscaled counterparts and we might skip too
            // many hits. So we compute the maximum possible score produced by this scorer, which is the
            // sum of the maximum scores of each clause, and compute a scaling factor that would preserve
            // 24 bits of accuracy - the number of mantissa bits of single-precision floating-point
            // numbers.
            double maxScoreSumDouble = 0;
            foreach (Scorer scorer in scorers)
            {
                scorer.AdvanceShallow(0);
                float maxScore = scorer.GetMaxScore(DocIdSetIterator.NO_MORE_DOCS);
                maxScoreSumDouble += maxScore;
            }

            float maxScoreSum = (float)MathUtil.SumUpperBound(maxScoreSumDouble, scorers.Count);
            this.scalingFactor = ScalingFactor(maxScoreSum);
        }
        else
        {
            this.scalingFactor = 0;
        }

        foreach (Scorer scorer in scorers)
        {
            // Ideally we would pass true when scoreMode == TOP_SCORES and false otherwise, but this would
            // break the optimization as there could then be 3 different impls of DocIdSetIterator
            // (ImpactsEnum, PostingsEnum and <Else>). So we pass true to favor disjunctions sorted by
            // descending score as opposed to non-scoring disjunctions whose minShouldMatch is greater
            // than 1.
            AddUnpositionedLead(new DisiWrapper(scorer, true));
        }

        this.cost = CostWithMinShouldMatch(scorers.Stream().Map(v => v.GetEnumerator()).MapToLong(v => v.Cost()), scorers.Count, minShouldMatch);
        this.leadCost = leadCost;
    }

    // returns a boolean so that it can be called from assert
    // the return value is useless: it always returns true
    private bool EnsureConsistent()
    {
        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            long maxScoreSum = 0;
            for (int i = 0; i < tailSize; ++i)
            {
                if (Asserts.Enabled && !(tail[i].doc < doc))
                    throw new InvalidOperationException("tail[i].doc<doc");
                maxScoreSum = checked(maxScoreSum + tail[i].scaledMaxScore);
            }

            if (Asserts.Enabled && !(maxScoreSum == tailMaxScore))
                throw new InvalidOperationException(maxScoreSum + " " + tailMaxScore);
            IList<float> leadScores = new List<float>();
            for (DisiWrapper w = lead; w != null; w = w.next)
            {
                if (Asserts.Enabled && !(w.doc == doc))
                    throw new InvalidOperationException("w.doc==doc");
                leadScores.Add(w.scorable.Score());
            }

            // Make sure to recompute the sum in the same order to get the same floating point rounding
            // errors.
            Collections.Reverse(leadScores);
            double recomputedLeadScore = 0;
            foreach (float score in leadScores)
            {
                recomputedLeadScore += score;
            }

            if (Asserts.Enabled && !(recomputedLeadScore == leadScore))
                throw new InvalidOperationException("recomputedLeadScore==leadScore");
            if (Asserts.Enabled && !(minCompetitiveScore == 0 || tailMaxScore < minCompetitiveScore || tailSize < minShouldMatch))
                throw new InvalidOperationException("minCompetitiveScore==0||tailMaxScore<minCompetitiveScore||tailSize<minShouldMatch");
            if (Asserts.Enabled && !(doc <= upTo))
                throw new InvalidOperationException("doc<=upTo");
        }

        foreach (DisiWrapper w in head)
        {
            if (lead == null)
            {
                // After calling advance() but before matches()
                if (Asserts.Enabled && !(w.doc >= doc))
                    throw new InvalidOperationException("w.doc>=doc");
            }
            else
            {
                if (Asserts.Enabled && !(w.doc > doc))
                    throw new InvalidOperationException("w.doc>doc");
            }
        }

        return true;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        // Let this disjunction know about the new min score so that it can skip
        // over clauses that produce low scores.
        if (Asserts.Enabled && !(scoreMode == ScoreMode.TOP_SCORES))
            throw new InvalidOperationException("minCompetitiveScore can only be set for ScoreMode.TOP_SCORES, but got: " + scoreMode);
        if (Asserts.Enabled && !(minScore >= 0))
            throw new InvalidOperationException("minScore>=0");
        long scaledMinScore = ScaleMinScore(minScore, scalingFactor);
        if (Asserts.Enabled && !(scaledMinScore >= minCompetitiveScore))
            throw new InvalidOperationException("scaledMinScore>=minCompetitiveScore");
        minCompetitiveScore = scaledMinScore;
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        IList<ChildScorable> matchingChildren = new List<ChildScorable>();
        AdvanceAllTail();
        for (DisiWrapper s = lead; s != null; s = s.next)
        {
            matchingChildren.Add(new ChildScorable(s.scorer, "SHOULD"));
        }

        return matchingChildren;
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return Search.TwoPhaseIterator.AsDocIdSetIterator(TwoPhaseIterator());
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        DocIdSetIterator approximation = new AnonymousDocIdSetIterator(this);
        return new AnonymousTwoPhaseIterator(approximation, this);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        public override int DocID()
        {
            return this.pclass.doc;
        }

        public override int NextDoc()
        {
            return Advance(this.pclass.doc + 1);
        }

        public override int Advance(int target)
        {
            this.pclass.// Move 'lead' iterators back to the tail
            PushBackLeads(target);
            // Make sure `head` is also on or beyond `target`
            DisiWrapper headTop = this.pclass.AdvanceHead(target);
            if (this.pclass.scoreMode == ScoreMode.TOP_SCORES && (headTop == null || headTop.doc > this.pclass.upTo))
            {
                this.pclass.// Update score bounds if necessary
                MoveToNextBlock(target);
                if (Asserts.Enabled && !(this.pclass.upTo >= target))
                    throw new InvalidOperationException("upTo>=target");
                headTop = this.pclass.head.Top();
            }

            if (headTop == null)
            {
                return this.pclass.doc = DocIdSetIterator.NO_MORE_DOCS;
            }
            else
            {
                return this.pclass.doc = headTop.doc;
            }
        }

        public override long Cost()
        {
            return this.pclass.cost;
        }

        private readonly WANDScorer pclass;
        public AnonymousDocIdSetIterator(WANDScorer pclass)
        {
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            if (Asserts.Enabled && !(this.pclass.lead == null))
                throw new InvalidOperationException("lead==null");
            this.pclass.MoveToNextCandidate();
            long scaledLeadScore = 0;
            if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
            {
                scaledLeadScore = ScaleMaxScore((float)MathUtil.SumUpperBound(this.pclass.leadScore, FLOAT_MANTISSA_BITS), this.pclass.scalingFactor);
            }

            while (scaledLeadScore < this.pclass.minCompetitiveScore || this.pclass.freq < this.pclass.minShouldMatch)
            {
                if (Asserts.Enabled && !this.pclass.EnsureConsistent())
                    throw new InvalidOperationException("EnsureConsistent()");
                if (scaledLeadScore + this.pclass.tailMaxScore < this.pclass.minCompetitiveScore || this.pclass.freq + this.pclass.tailSize < this.pclass.minShouldMatch)
                {
                    return false;
                }
                else
                {
                    // a match on doc is still possible, try to
                    // advance scorers from the tail
                    DisiWrapper prevLead = this.pclass.lead;
                    this.pclass.AdvanceTail();
                    if (this.pclass.scoreMode == ScoreMode.TOP_SCORES && this.pclass.lead != prevLead)
                    {
                        if (Asserts.Enabled && !(prevLead == this.pclass.lead.next))
                            throw new InvalidOperationException("prevLead==lead.next");
                        scaledLeadScore = ScaleMaxScore((float)MathUtil.SumUpperBound(this.pclass.leadScore, FLOAT_MANTISSA_BITS), this.pclass.scalingFactor);
                    }
                }
            }

            if (Asserts.Enabled && !this.pclass.EnsureConsistent())
                throw new InvalidOperationException("EnsureConsistent()");
            return true;
        }

        public override float MatchCost()
        {
            // maximum number of scorer that matches() might advance
            return this.pclass.tail.Length;
        }

        private readonly WANDScorer pclass;
        public AnonymousTwoPhaseIterator(DocIdSetIterator approximation, WANDScorer pclass) : base(approximation)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Add a disi to the linked list of leads.
    /// </summary>
    private void AddLead(DisiWrapper lead)
    {
        lead.next = this.lead;
        this.lead = lead;
        freq += 1;
        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            leadScore += lead.scorable.Score();
        }
    }

    /// <summary>
    /// Add a disi to the linked list of leads.
    /// </summary>
    private void AddUnpositionedLead(DisiWrapper lead)
    {
        if (Asserts.Enabled && !(lead.doc == -1))
            throw new InvalidOperationException("lead.doc==-1");
        lead.next = this.lead;
        this.lead = lead;
        freq += 1;
    }

    /// <summary>
    /// Move disis that are in 'lead' back to the tail.
    /// </summary>
    private void PushBackLeads(int target)
    {
        for (DisiWrapper s = lead; s != null; s = s.next)
        {
            DisiWrapper evicted = InsertTailWithOverFlow(s);
            if (evicted != null)
            {
                evicted.doc = evicted.iterator.Advance(target);
                head.Add(evicted);
            }
        }

        lead = null;
    }

    /// <summary>
    /// Make sure all disis in 'head' are on or after 'target'.
    /// </summary>
    private DisiWrapper AdvanceHead(int target)
    {
        DisiWrapper headTop = head.Top();
        while (headTop != null && headTop.doc < target)
        {
            DisiWrapper evicted = InsertTailWithOverFlow(headTop);
            if (evicted != null)
            {
                evicted.doc = evicted.iterator.Advance(target);
                headTop = head.UpdateTop(evicted);
            }
            else
            {
                head.Pop();
                headTop = head.Top();
            }
        }

        return headTop;
    }

    private void AdvanceTail(DisiWrapper disi)
    {
        disi.doc = disi.iterator.Advance(doc);
        if (disi.doc == doc)
        {
            AddLead(disi);
        }
        else
        {
            head.Add(disi);
        }
    }

    /// <summary>
    /// Pop the entry from the 'tail' that has the greatest score contribution, advance it to the
    /// current doc and then add it to 'lead' or 'head' depending on whether it matches.
    /// </summary>
    private void AdvanceTail()
    {
        DisiWrapper top = PopTail();
        AdvanceTail(top);
    }

    private void UpdateMaxScores(int target)
    {
        int newUpTo = DocIdSetIterator.NO_MORE_DOCS;
        // If we have entries in 'head', we treat them all as leads and take the minimum of their next
        // block boundaries as a next boundary.
        // We don't take entries in 'tail' into account on purpose: 'tail' is supposed to contain the
        // least score contributors, and taking them into account might not move the boundary fast
        // enough, so we'll waste CPU re-computing the next boundary all the time.
        // Likewise, we ignore clauses whose cost is greater than the lead cost to avoid recomputing
        // per-window max scores over and over again. In the event when this makes us compute upTo as
        // NO_MORE_DOCS, this scorer will effectively implement WAND rather than block-max WAND.
        foreach (DisiWrapper w in head)
        {
            if (w.doc <= newUpTo && w.cost <= leadCost)
            {
                newUpTo = Math.Min(w.scorer.AdvanceShallow(w.doc), newUpTo);
            }
        }

        // Only look at the tail if none of the `head` clauses had a block we could reuse and if its
        // cost is less than or equal to the lead cost.
        if (newUpTo == DocIdSetIterator.NO_MORE_DOCS && tailSize > 0 && tail[0].cost <= leadCost)
        {
            newUpTo = tail[0].scorer.AdvanceShallow(target);
            // upTo must be on or after the least `head` doc
            DisiWrapper headTop = head.Top();
            if (headTop != null)
            {
                newUpTo = Math.Max(newUpTo, headTop.doc);
            }
        }

        upTo = newUpTo;
        // Now update the max scores of clauses that are before upTo.
        foreach (DisiWrapper w in head)
        {
            if (w.doc <= upTo)
            {
                w.scaledMaxScore = ScaleMaxScore(w.scorer.GetMaxScore(newUpTo), scalingFactor);
            }
        }

        tailMaxScore = 0;
        for (int i = 0; i < tailSize; ++i)
        {
            DisiWrapper w = tail[i];
            w.scorer.AdvanceShallow(target);
            w.scaledMaxScore = ScaleMaxScore(w.scorer.GetMaxScore(upTo), scalingFactor);
            // the heap might need to be reordered
            UpHeapMaxScore(tail, i);
            tailMaxScore += w.scaledMaxScore;
        }

        // We need to make sure that entries in 'tail' alone cannot match
        // a competitive hit.
        while (tailSize > 0 && tailMaxScore >= minCompetitiveScore)
        {
            DisiWrapper w = PopTail();
            w.doc = w.iterator.Advance(target);
            head.Add(w);
        }
    }

    /// <summary>
    /// Update <c>upTo</c> and maximum scores of sub scorers so that <c>upTo</c> is greater than or
    /// equal to the next candidate after <c>target</c>, i.e. the top of `head`.
    /// </summary>
    private void MoveToNextBlock(int target)
    {
        if (Asserts.Enabled && !(lead == null))
            throw new InvalidOperationException("lead==null");
        while (upTo < DocIdSetIterator.NO_MORE_DOCS)
        {
            if (head.Count() == 0)
            {
                // All clauses could fit in the tail, which means that the sum of the
                // maximum scores of sub clauses is less than the minimum competitive score.
                // Move to the next block until this condition becomes false.
                target = Math.Max(target, upTo + 1);
                UpdateMaxScores(target);
            }
            else if (head.Top().doc > upTo)
            {
                // We have a next candidate but it's not in the current block. We need to
                // move to the next block in order to not miss any potential hits between
                // `target` and `head.top().doc`.
                if (Asserts.Enabled && !(head.Top().doc >= target))
                    throw new InvalidOperationException("head.Top().doc>=target");
                UpdateMaxScores(target);
                break;
            }
            else
            {
                break;
            }
        }

        if (Asserts.Enabled && !(head.Count() == 0 || head.Top().doc <= upTo))
            throw new InvalidOperationException("head.Count==0||head.Top().doc<=upTo");
        if (Asserts.Enabled && !(upTo >= target))
            throw new InvalidOperationException("upTo>=target");
    }

    /// <summary>
    /// Set 'doc' to the next potential match, and move all disis of 'head' that are on this doc into
    /// 'lead'.
    /// </summary>
    private void MoveToNextCandidate()
    {
        // The top of `head` defines the next potential match
        // pop all documents which are on this doc
        lead = head.Pop();
        if (Asserts.Enabled && !(doc == lead.doc))
            throw new InvalidOperationException("doc==lead.doc");
        lead.next = null;
        freq = 1;
        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            leadScore = lead.scorable.Score();
        }

        while (head.Count() > 0 && head.Top().doc == doc)
        {
            AddLead(head.Pop());
        }
    }

    /// <summary>
    /// Advance all entries from the tail to know about all matches on the current doc.
    /// </summary>
    private void AdvanceAllTail()
    {
        // we return the next doc when the sum of the scores of the potential
        // matching clauses is high enough but some of the clauses in 'tail' might
        // match as well
        // since we are advancing all clauses in tail, we just iterate the array
        // without reorganizing the PQ
        for (int i = tailSize - 1; i >= 0; --i)
        {
            AdvanceTail(tail[i]);
        }

        tailSize = 0;
        tailMaxScore = 0;
        if (Asserts.Enabled && !EnsureConsistent())
            throw new InvalidOperationException("EnsureConsistent()");
    }

    public override float Score()
    {
        // we need to know about all matches
        AdvanceAllTail();
        double leadScore = this.leadScore;
        if (scoreMode != ScoreMode.TOP_SCORES)
        {
            // With TOP_SCORES, the score was already computed on the fly.
            for (DisiWrapper s = lead; s != null; s = s.next)
            {
                leadScore += s.scorable.Score();
            }
        }

        return (float)leadScore;
    }

    public override int AdvanceShallow(int target)
    {
        // Propagate to sub-scorers. Scorers past target constrain the boundary to docID - 1.
        int newUpTo = DocIdSetIterator.NO_MORE_DOCS;
        foreach (Scorer scorer in allScorers)
        {
            // Use <= instead of < so we still propagate and use the block boundary when already at
            // target.
            if (scorer.DocID() <= target)
            {
                newUpTo = Math.Min(newUpTo, scorer.AdvanceShallow(target));
            }
            else if (scorer.DocID() != DocIdSetIterator.NO_MORE_DOCS)
            {
                newUpTo = Math.Min(newUpTo, scorer.DocID() - 1);
            }
        }

        return newUpTo;
    }

    public override float GetMaxScore(int upTo)
    {
        double maxScoreSum = 0;
        foreach (Scorer scorer in allScorers)
        {
            if (scorer.DocID() <= upTo)
            {
                maxScoreSum += scorer.GetMaxScore(upTo);
            }
        }

        return (float)MathUtil.SumUpperBound(maxScoreSum, allScorers.Length);
    }

    public override int DocID()
    {
        return doc;
    }

    /// <summary>
    /// Insert an entry in 'tail' and evict the least-costly scorer if full.
    /// </summary>
    private DisiWrapper InsertTailWithOverFlow(DisiWrapper s)
    {
        if (tailMaxScore + s.scaledMaxScore < minCompetitiveScore || tailSize + 1 < minShouldMatch)
        {
            // we have free room for this new entry
            AddTail(s);
            tailMaxScore += s.scaledMaxScore;
            return null;
        }
        else if (tailSize == 0)
        {
            return s;
        }
        else
        {
            DisiWrapper top = tail[0];
            if (GreaterMaxScore(top, s) == false)
            {
                return s;
            }

            // Swap top and s
            tail[0] = s;
            DownHeapMaxScore(tail, tailSize);
            tailMaxScore = tailMaxScore - top.scaledMaxScore + s.scaledMaxScore;
            return top;
        }
    }

    /// <summary>
    /// Add an entry to 'tail'. Fails if over capacity.
    /// </summary>
    private void AddTail(DisiWrapper s)
    {
        tail[tailSize] = s;
        UpHeapMaxScore(tail, tailSize);
        tailSize += 1;
    }

    /// <summary>
    /// Pop the least-costly scorer from 'tail'.
    /// </summary>
    private DisiWrapper PopTail()
    {
        if (Asserts.Enabled && !(tailSize > 0))
            throw new InvalidOperationException("tailSize>0");
        DisiWrapper result = tail[0];
        tail[0] = tail[--tailSize];
        DownHeapMaxScore(tail, tailSize);
        tailMaxScore -= result.scaledMaxScore;
        return result;
    }

    /// <summary>
    /// Heap helpers
    /// </summary>
    private static void UpHeapMaxScore(DisiWrapper[] heap, int i)
    {
        DisiWrapper node = heap[i];
        int j = ParentNode(i);
        while (j >= 0 && GreaterMaxScore(node, heap[j]))
        {
            heap[i] = heap[j];
            i = j;
            j = ParentNode(j);
        }

        heap[i] = node;
    }

    private static void DownHeapMaxScore(DisiWrapper[] heap, int size)
    {
        int i = 0;
        DisiWrapper node = heap[0];
        int j = LeftNode(i);
        if (j < size)
        {
            int k = RightNode(j);
            if (k < size && GreaterMaxScore(heap[k], heap[j]))
            {
                j = k;
            }

            if (GreaterMaxScore(heap[j], node))
            {
                do
                {
                    heap[i] = heap[j];
                    i = j;
                    j = LeftNode(i);
                    k = RightNode(j);
                    if (k < size && GreaterMaxScore(heap[k], heap[j]))
                    {
                        j = k;
                    }
                }
                while (j < size && GreaterMaxScore(heap[j], node));
                heap[i] = node;
            }
        }
    }

    /// <summary>
    /// In the tail, we want to get first entries that produce the maximum scores and in case of ties
    /// (eg. constant-score queries), those that have the least cost so that they are likely to advance
    /// further.
    /// </summary>
    private static bool GreaterMaxScore(DisiWrapper w1, DisiWrapper w2)
    {
        if (w1.scaledMaxScore > w2.scaledMaxScore)
        {
            return true;
        }
        else if (w1.scaledMaxScore < w2.scaledMaxScore)
        {
            return false;
        }
        else
        {
            return w1.cost < w2.cost;
        }
    }
}
