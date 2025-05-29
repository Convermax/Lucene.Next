using static Org.Apache.Lucene.Search.DisiPriorityQueue;
using static Org.Apache.Lucene.Search.ScorerUtil;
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
internal sealed class WANDScorer : Scorer
{
    internal static readonly int FLOAT_MANTISSA_BITS = 24;
    private static readonly long MAX_SCALED_SCORE = (1L << 24) - 1;
    /// <summary>
    /// Return a scaling factor for the given float so that {@code f x 2^scalingFactor} would be in
    /// {@code [2^23, 2^24[}. Special cases:
    /// 
    /// <pre>
    ///    scalingFactor(0) = scalingFactor(MIN_VALUE) + 1
    ///    scalingFactor(+Infty) = scalingFactor(MAX_VALUE) - 1
    /// </pre>
    /// </summary>
    internal static int ScalingFactor(float f)
    {
        if (f < 0)
        {
            throw new ArgumentException("Scores must be positive or null");
        }
        else if (f == 0)
        {
            return ScalingFactor(float.MinValue) + 1;
        }
        else if (Float.IsInfinite(f))
        {
            return ScalingFactor(float.MaxValue) - 1;
        }
        else
        {
            double d = f;
            // Since doubles have more amplitude than floats for the
            // exponent, the cast produces a normal value.
            // normal double
            if (!(d == 0 || Math.GetExponent(d) >= Double.MIN_EXPONENT))
                Debug.Fail("d==0||Math.GetExponent(d)>=Double.MIN_EXPONENT");
            return FLOAT_MANTISSA_BITS - 1 - Math.GetExponent(d);
        }
    }

    /// <summary>
    /// Scale max scores in an unsigned integer to avoid overflows (only the lower 32 bits of the long
    /// are used) as well as floating-point arithmetic errors. Those are rounded up in order to make
    /// sure we do not miss any matches.
    /// </summary>
    internal static long ScaleMaxScore(float maxScore, int scalingFactor)
    {
        if (!(Float.IsNaN(maxScore) == false))
            Debug.Fail("Float.IsNaN(maxScore)==false");
        if (!(maxScore >= 0))
            Debug.Fail("maxScore>=0");
        // NOTE: because doubles have more amplitude than floats for the
        // exponent, the scalb call produces an accurate value.
        double scaled = Math.Scalb((double)(maxScore), scalingFactor);
        if (scaled > MAX_SCALED_SCORE)
        {
            // This happens if one scorer returns +Infty as a max score, or if the scorer returns greater
            // max scores locally than globally - which shouldn't happen with well-behaved scorers
            return MAX_SCALED_SCORE;
        }

        // round up, cast is accurate since value is < 2^24
        return (long)(Math.Ceil(scaled));
    }

    /// <summary>
    /// Scale min competitive scores the same way as max scores but this time by rounding down in order
    /// to make sure that we do not miss any matches.
    /// </summary>
    private static long ScaleMinScore(float minScore, int scalingFactor)
    {
        if (!(Float.IsFinite(minScore)))
            Debug.Fail("Float.IsFinite(minScore)");
        if (!(minScore >= 0))
            Debug.Fail("minScore>=0");
        // like for scaleMaxScore, this scalb call is accurate
        double scaled = Math.Scalb((double)(minScore), scalingFactor);
        // round down, cast might lower the value again if scaled > long.MaxValue,
        // which is fine
        return (long)(Math.Floor(scaled));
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
    // sum of the max scores of scorers in 'lead'
    internal long leadMaxScore;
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
    internal WANDScorer(Collection<Scorer> scorers, int minShouldMatch, ScoreMode scoreMode)
    {
        if (minShouldMatch >= scorers.Count)
        {
            throw new ArgumentException("minShouldMatch should be < the number of scorers");
        }

        allScorers = scorers.ToArray<Scorer[]>();
        this.minCompetitiveScore = 0;
        if (!(minShouldMatch >= 0))
            Debug.Fail("minShouldMatch should not be negative, but got " + minShouldMatch);
        this.minShouldMatch = minShouldMatch;
        this.doc = -1;
        // will be computed on the first call to nextDoc/advance
        this.upTo = -1;
        this.scoreMode = scoreMode;
        head = new DisiPriorityQueue(scorers.Count);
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

            float maxScoreSum = (float)(MathUtil.SumUpperBound(maxScoreSumDouble, scorers.Count));
            this.scalingFactor = ScalingFactor(maxScoreSum);
        }
        else
        {
            this.scalingFactor = 0;
        }

        foreach (Scorer scorer in scorers)
        {
            AddLead(new DisiWrapper(scorer));
        }

        this.cost = CostWithMinShouldMatch(scorers.Stream().Map(Scorer.GetEnumerator()).MapToLong(DocIdSetIterator.Cost()), scorers.Count, minShouldMatch);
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
                if (!(tail[i].doc < doc))
                    Debug.Fail("tail[i].doc<doc");
                maxScoreSum = Math.AddExact(maxScoreSum, tail[i].scaledMaxScore);
            }

            if (!(maxScoreSum == tailMaxScore))
                Debug.Fail(maxScoreSum + " " + tailMaxScore);
            maxScoreSum = 0;
            for (DisiWrapper w = lead; w != null; w = w.next)
            {
                if (!(w.doc == doc))
                    Debug.Fail("w.doc==doc");
                maxScoreSum = Math.AddExact(maxScoreSum, w.scaledMaxScore);
            }

            if (!(maxScoreSum == leadMaxScore))
                Debug.Fail(maxScoreSum + " " + leadMaxScore);
            if (!(minCompetitiveScore == 0 || tailMaxScore < minCompetitiveScore || tailSize < minShouldMatch))
                Debug.Fail("minCompetitiveScore==0||tailMaxScore<minCompetitiveScore||tailSize<minShouldMatch");
            if (!(doc <= upTo))
                Debug.Fail("doc<=upTo");
        }

        foreach (DisiWrapper w in head)
        {
            if (!(w.doc > doc))
                Debug.Fail("w.doc>doc");
        }

        return true;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        // Let this disjunction know about the new min score so that it can skip
        // over clauses that produce low scores.
        if (!(scoreMode == ScoreMode.TOP_SCORES))
            Debug.Fail("minCompetitiveScore can only be set for ScoreMode.TOP_SCORES, but got: " + scoreMode);
        if (!(minScore >= 0))
            Debug.Fail("minScore>=0");
        long scaledMinScore = ScaleMinScore(minScore, scalingFactor);
        if (!(scaledMinScore >= minCompetitiveScore))
            Debug.Fail("scaledMinScore>=minCompetitiveScore");
        minCompetitiveScore = scaledMinScore;
    }

    public override Collection<ChildScorable> GetChildren()
    {
        IList<ChildScorable> matchingChildren = new List();
        AdvanceAllTail();
        for (DisiWrapper s = lead; s != null; s = s.next)
        {
            matchingChildren.Add(new ChildScorable(s.scorer, "SHOULD"));
        }

        return matchingChildren;
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return TwoPhaseIterator.AsDocIdSetIterator(TwoPhaseIterator());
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
            if (!(this.pclass.EnsureConsistent()))
                Debug.Fail("EnsureConsistent()");
            this.pclass.// Move 'lead' iterators back to the tail
            PushBackLeads(target);
            this.pclass.// Advance 'head' as well
            AdvanceHead(target);
            this.pclass.// Pop the new 'lead' from 'head'
            MoveToNextCandidate(target);
            if (this.pclass.doc == DocIdSetIterator.NO_MORE_DOCS)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }

            if (!(this.pclass.EnsureConsistent()))
                Debug.Fail("EnsureConsistent()");
            // Advance to the next possible match
            return this.pclass.DoNextCompetitiveCandidate();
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
            while (this.pclass.leadMaxScore < this.pclass.minCompetitiveScore || this.pclass.freq < this.pclass.minShouldMatch)
            {
                if (this.pclass.leadMaxScore + this.pclass.tailMaxScore < this.pclass.minCompetitiveScore || this.pclass.freq + this.pclass.tailSize < this.pclass.minShouldMatch)
                {
                    return false;
                }
                else
                {
                    this.pclass.// a match on doc is still possible, try to
                    // advance scorers from the tail
                    AdvanceTail();
                }
            }

            return true;
        }

        public override float MatchCost()
        {
            // maximum number of scorer that matches() might advance
            return this.pclass.tail.length;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator approximation;
        private readonly WANDScorer pclass;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator approximation, WANDScorer pclass) : base(approximation)
        {
            this.approximation = approximation;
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
        leadMaxScore += lead.scaledMaxScore;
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
        leadMaxScore = 0;
    }

    /// <summary>
    /// Make sure all disis in 'head' are on or after 'target'.
    /// </summary>
    private void AdvanceHead(int target)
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
        if (head.Count() == 0)
        {
            // If the head is empty we use the greatest score contributor as a lead
            // like for conjunctions.
            upTo = tail[0].scorer.AdvanceShallow(target);
        }
        else
        {
            // If we still have entries in 'head', we treat them all as leads and
            // take the minimum of their next block boundaries as a next boundary.
            // We don't take entries in 'tail' into account on purpose: 'tail' is
            // supposed to contain the least score contributors, and taking them
            // into account might not move the boundary fast enough, so we'll waste
            // CPU re-computing the next boundary all the time.
            int newUpTo = DocIdSetIterator.NO_MORE_DOCS;
            foreach (DisiWrapper w in head)
            {
                if (w.doc <= newUpTo)
                {
                    newUpTo = Math.Min(w.scorer.AdvanceShallow(w.doc), newUpTo);
                    w.scaledMaxScore = ScaleMaxScore(w.scorer.GetMaxScore(newUpTo), scalingFactor);
                }
            }

            upTo = newUpTo;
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
    /// Update {@code upTo} and maximum scores of sub scorers so that {@code upTo} is greater than or
    /// equal to the next candidate after {@code target}, i.e. the top of `head`.
    /// </summary>
    private void UpdateMaxScoresIfNecessary(int target)
    {
        if (!(lead == null))
            Debug.Fail("lead==null");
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
                if (!(head.Top().doc >= target))
                    Debug.Fail("head.Top().doc>=target");
                UpdateMaxScores(target);
                break;
            }
            else
            {
                break;
            }
        }

        if (!((head.Count()() == 0 && upTo == DocIdSetIterator.NO_MORE_DOCS) || (head.Count()() > 0 && head.Top().doc <= upTo)))
            Debug.Fail("(head.Count==0&&upTo==DocIdSetIterator.NO_MORE_DOCS)||(head.Count>0&&head.Top().doc<=upTo)");
        if (!(upTo >= target))
            Debug.Fail("upTo>=target");
    }

    /// <summary>
    /// Set 'doc' to the next potential match, and move all disis of 'head' that are on this doc into
    /// 'lead'.
    /// </summary>
    private void MoveToNextCandidate(int target)
    {
        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            // Update score bounds if necessary so
            UpdateMaxScoresIfNecessary(target);
            if (!(upTo >= target))
                Debug.Fail("upTo>=target");
            // updateMaxScores tries to move forward until a block with matches is found
            // so if the head is empty it means there are no matches at all anymore
            if (head.Count() == 0)
            {
                if (!(upTo == DocIdSetIterator.NO_MORE_DOCS))
                    Debug.Fail("upTo==DocIdSetIterator.NO_MORE_DOCS");
                doc = DocIdSetIterator.NO_MORE_DOCS;
                return;
            }
        }

        // The top of `head` defines the next potential match
        // pop all documents which are on this doc
        lead = head.Pop();
        lead.next = null;
        leadMaxScore = lead.scaledMaxScore;
        freq = 1;
        doc = lead.doc;
        while (head.Count() > 0 && head.Top().doc == doc)
        {
            AddLead(head.Pop());
        }
    }

    /// <summary>
    /// Move iterators to the tail until there is a potential match.
    /// </summary>
    private int DoNextCompetitiveCandidate()
    {
        while (leadMaxScore + tailMaxScore < minCompetitiveScore || freq + tailSize < minShouldMatch)
        {
            // no match on doc is possible, move to the next potential match
            PushBackLeads(doc + 1);
            MoveToNextCandidate(doc + 1);
            if (!(EnsureConsistent()))
                Debug.Fail("EnsureConsistent()");
            if (doc == DocIdSetIterator.NO_MORE_DOCS)
            {
                break;
            }
        }

        return doc;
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
        if (!(EnsureConsistent()))
            Debug.Fail("EnsureConsistent()");
    }

    public override float Score()
    {
        // we need to know about all matches
        AdvanceAllTail();
        double score = 0;
        for (DisiWrapper s = lead; s != null; s = s.next)
        {
            score += s.scorer.Score();
        }

        return (float)(score);
    }

    public override int AdvanceShallow(int target)
    {
        // Propagate to improve score bounds
        foreach (Scorer scorer in allScorers)
        {
            if (scorer.DocID() < target)
            {
                scorer.AdvanceShallow(target);
            }
        }

        if (target <= upTo)
        {
            return upTo;
        }

        // TODO: implement
        return DocIdSetIterator.NO_MORE_DOCS;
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

        return (float)(MathUtil.SumUpperBound(maxScoreSum, allScorers.Length));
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
        if (!(tailSize > 0))
            Debug.Fail("tailSize>0");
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
