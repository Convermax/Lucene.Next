using static Lucene.Search.BooleanClause;
using static Lucene.Search.Weight;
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
internal sealed class BooleanScorerSupplier : ScorerSupplier
{
    private readonly Dictionary<BooleanClause.Occur, ICollection<ScorerSupplier>> subs;
    private readonly ScoreMode scoreMode;
    private readonly int minShouldMatch;
    private readonly int maxDoc;
    private long cost = -1;
    private bool topLevelScoringClause;
    internal BooleanScorerSupplier(Weight weight, Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs, ScoreMode scoreMode, int minShouldMatch, int maxDoc)
    {
        if (minShouldMatch < 0)
        {
            throw new ArgumentException("minShouldMatch must be positive, but got: " + minShouldMatch);
        }

        if (minShouldMatch != 0 && minShouldMatch >= subs[Occur.SHOULD].Count)
        {
            throw new ArgumentException("minShouldMatch must be strictly less than the number of SHOULD clauses");
        }

        if (scoreMode.NeedsScores() == false && minShouldMatch == 0 && subs[Occur.SHOULD].Count > 0 && subs[Occur.MUST].Count + subs[Occur.FILTER].Count > 0)
        {
            throw new ArgumentException("Cannot pass purely optional clauses if scores are not needed");
        }

        if (subs[Occur.SHOULD].Count + subs[Occur.MUST].Count + subs[Occur.FILTER].Count == 0)
        {
            throw new ArgumentException("There should be at least one positive clause");
        }

        this.subs = subs;
        this.scoreMode = scoreMode;
        this.minShouldMatch = minShouldMatch;
        this.maxDoc = maxDoc;
    }

    private long ComputeShouldCost()
    {
        ICollection<ScorerSupplier> optionalScorers = subs[Occur.SHOULD];
        long[] costs = new long[optionalScorers.Count];
        int i = 0;
        foreach (ScorerSupplier ss in optionalScorers)
        {
            costs[i++] = ss.Cost();
        }

        return ScorerUtil.CostWithMinShouldMatch(DummyArrays.Stream(costs), optionalScorers.Count, minShouldMatch);
    }

    private long ComputeCost()
    {
        OptionalLong minRequiredCost = OptionalLong.Empty();
        foreach (ScorerSupplier ss in subs[Occur.MUST])
        {
            long c = ss.Cost();
            if (minRequiredCost.IsEmpty() || c < minRequiredCost.GetAsLong())
            {
                minRequiredCost = OptionalLong.Of(c);
            }
        }

        foreach (ScorerSupplier ss in subs[Occur.FILTER])
        {
            long c = ss.Cost();
            if (minRequiredCost.IsEmpty() || c < minRequiredCost.GetAsLong())
            {
                minRequiredCost = OptionalLong.Of(c);
            }
        }
        if (minRequiredCost.IsPresent() && minShouldMatch == 0)
        {
            return minRequiredCost.GetAsLong();
        }
        else
        {
            long shouldCost = ComputeShouldCost();
            return Math.Min(minRequiredCost.OrElse(long.MaxValue), shouldCost);
        }
    }

    public override void SetTopLevelScoringClause()
    {
        topLevelScoringClause = true;
        if (subs[Occur.SHOULD].Count + subs[Occur.MUST].Count == 1)
        {
            // If there is a single scoring clause, propagate the call.
            foreach (ScorerSupplier ss in subs[Occur.SHOULD])
            {
                ss.SetTopLevelScoringClause();
            }

            foreach (ScorerSupplier ss in subs[Occur.MUST])
            {
                ss.SetTopLevelScoringClause();
            }
        }
    }

    public override long Cost()
    {
        if (cost == -1)
        {
            cost = ComputeCost();
        }

        return cost;
    }

    public override Scorer Get(long leadCost)
    {
        Scorer scorer = GetInternal(leadCost);
        if (scoreMode == ScoreMode.TOP_SCORES && subs[Occur.SHOULD].IsEmpty() && subs[Occur.MUST].IsEmpty())
        {
            // no scoring clauses but scores are needed so we wrap the scorer in
            // a constant score in order to allow early termination
            return scorer.TwoPhaseIterator() != null ? new ConstantScoreScorer(0F, scoreMode, scorer.TwoPhaseIterator()) : new ConstantScoreScorer(0F, scoreMode, scorer.GetEnumerator());
        }

        return scorer;
    }

    private Scorer GetInternal(long leadCost)
    {
        // three cases: conjunction, disjunction, or mix
        leadCost = Math.Min(leadCost, Cost());
        // pure conjunction
        if (subs[Occur.SHOULD].IsEmpty())
        {
            return Excl(Req(subs[Occur.FILTER], subs[Occur.MUST], leadCost, topLevelScoringClause), subs[Occur.MUST_NOT], leadCost);
        }

        // pure disjunction
        if (subs[Occur.FILTER].IsEmpty() && subs[Occur.MUST].IsEmpty())
        {
            return Excl(Opt(subs[Occur.SHOULD], minShouldMatch, scoreMode, leadCost, topLevelScoringClause), subs[Occur.MUST_NOT], leadCost);
        }

        if (minShouldMatch > 0)
        {
            Scorer req = Excl(Req(subs[Occur.FILTER], subs[Occur.MUST], leadCost, false), subs[Occur.MUST_NOT], leadCost);
            Scorer opt = Opt(subs[Occur.SHOULD], minShouldMatch, scoreMode, leadCost, false);
            return new ConjunctionScorer(DummyArrays.AsList(req, opt), DummyArrays.AsList(req, opt));
        }
        else
        {
            if (Asserts.Enabled && !(scoreMode.NeedsScores()))
                throw new InvalidOperationException("scoreMode.NeedsScores()");
            return new ReqOptSumScorer(Excl(Req(subs[Occur.FILTER], subs[Occur.MUST], leadCost, false), subs[Occur.MUST_NOT], leadCost), Opt(subs[Occur.SHOULD], minShouldMatch, scoreMode, leadCost, false), scoreMode);
        }
    }

    public override BulkScorer BulkScorer()
    {
        BulkScorer bulkScorer = BooleanScorer();
        if (bulkScorer != null)
        {
            // bulk scoring is applicable, use it
            return bulkScorer;
        }
        else
        {
            // use a Scorer-based impl (BS2)
            return base.BulkScorer();
        }
    }

    internal BulkScorer BooleanScorer()
    {
        int numOptionalClauses = subs[Occur.SHOULD].Count;
        int numMustClauses = subs[Occur.MUST].Count;
        int numRequiredClauses = numMustClauses + subs[Occur.FILTER].Count;
        // ReqExclScorer avoids the overhead of bulk-loading prohibited matches when required clauses
        // match at most 0.3% of documents; denser required clauses benefit from ReqExclBulkScorer.
        if (subs.GetValueOrDefault(BooleanClause.Occur.MUST_NOT).IsEmpty() == false && Cost() <= 3L * maxDoc / 1000)
        {
            return null;
        }

        BulkScorer positiveScorer;
        if (numRequiredClauses == 0)
        {
            // TODO: what is the right heuristic here?
            long costThreshold;
            if (minShouldMatch <= 1)
            {
                // when all clauses are optional, use BooleanScorer aggressively
                // TODO: is there actually a threshold under which we should rather
                // use the regular scorer?
                costThreshold = -1;
            }
            else
            {
                // when a minimum number of clauses should match, BooleanScorer is
                // going to score all windows that have at least minNrShouldMatch
                // matches in the window. But there is no way to know if there is
                // an intersection (all clauses might match a different doc ID and
                // there will be no matches in the end) so we should only use
                // BooleanScorer if matches are very dense
                costThreshold = maxDoc / 3;
            }

            if (Cost() < costThreshold)
            {
                return null;
            }

            positiveScorer = OptionalBulkScorer();
        }
        else if (numMustClauses == 0 && numOptionalClauses > 1 && minShouldMatch >= 1)
        {
            positiveScorer = FilteredOptionalBulkScorer();
        }
        else if (numRequiredClauses > 0 && numOptionalClauses == 0 && minShouldMatch == 0)
        {
            positiveScorer = RequiredBulkScorer();
        }
        else
        {
            // TODO: there are some cases where BooleanScorer
            // would handle conjunctions faster than
            // BooleanScorer2...
            return null;
        }

        if (positiveScorer == null)
        {
            return null;
        }

        // Prohibited clauses are bulk-loaded within each window, so use an unbounded lead cost
        // when selecting their implementations. Keep positiveScorerCost for the disjunction
        // since the positive side drives which windows need exclusion.
        IList<Scorer> prohibited = new List<Scorer>();
        foreach (ScorerSupplier ss in subs[Occur.MUST_NOT])
        {
            prohibited.Add(ss[long.MaxValue]);
        }

        if (prohibited.IsEmpty())
        {
            return positiveScorer;
        }
        else
        {
            long positiveScorerCost = positiveScorer.Cost();
            Scorer prohibitedScorer = prohibited.Count == 1 ? prohibited[0] : new DisjunctionSumScorer(prohibited, ScoreMode.COMPLETE_NO_SCORES, positiveScorerCost);
            return new ReqExclBulkScorer(positiveScorer, prohibitedScorer, maxDoc);
        }
    }

    internal static BulkScorer DisableScoring(BulkScorer scorer)
    {
        Objects.RequireNonNull(scorer);
        return new AnonymousBulkScorer(scorer);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        internal SimpleScorable fake = new SimpleScorable();
        public void SetScorer(Scorable scorer)
        {
            collector.SetScorer(fake);
        }

        public void Collect(int doc)
        {
            collector.Collect(doc);
        }

        public void Collect(DocIdStream stream)
        {
            collector.Collect(stream);
        }

        private readonly LeafCollector collector;
        public AnonymousLeafCollector(LeafCollector collector)
        {
            this.collector = collector;
        }
    }

    private sealed class AnonymousBulkScorer : BulkScorer
    {
        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            LeafCollector noScoreCollector = new AnonymousLeafCollector(collector);
            return scorer.Score(noScoreCollector, acceptDocs, min, max);
        }

        public override long Cost()
        {
            return scorer.Cost();
        }

        private readonly BulkScorer scorer;
        public AnonymousBulkScorer(BulkScorer scorer)
        {
            this.scorer = scorer;
        }
    }

    // Return a BulkScorer for the optional clauses only,
    // or null if it is not applicable
    // pkg-private for forcing use of BooleanScorer in tests
    internal BulkScorer OptionalBulkScorer()
    {
        if (subs[Occur.SHOULD].Count == 0)
        {
            return null;
        }
        else if (subs[Occur.SHOULD].Count == 1 && minShouldMatch <= 1)
        {
            return subs[Occur.SHOULD].GetEnumerator().Next().BulkScorer();
        }

        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            if (minShouldMatch > 1)
            {
                // Fall back to BS2/WANDScorer: it supports both block-max impact
                // pruning and minShouldMatch > 1. BooleanScorer (the fall-through
                // below) does not consult score upper bounds and would score every
                // doc in the 2048-doc window, defeating top-K pruning.
                return null;
            }

            IList<Scorer> optionalScorers = new List<Scorer>();
            foreach (ScorerSupplier ss in subs[Occur.SHOULD])
            {
                optionalScorers.Add(ss[long.MaxValue]);
            }

            return new MaxScoreBulkScorer(maxDoc, optionalScorers, null);
        }

        long shouldCost = ComputeShouldCost();
        IList<Scorer> optional = new List<Scorer>();
        foreach (ScorerSupplier ss in subs[Occur.SHOULD])
        {
            optional.Add(ss[shouldCost]);
        }

        return new BooleanScorer(optional, Math.Max(1, minShouldMatch), scoreMode.NeedsScores());
    }

    internal BulkScorer FilteredOptionalBulkScorer()
    {
        if (subs[Occur.MUST].IsEmpty() == false || subs[Occur.FILTER].IsEmpty() || (scoreMode.NeedsScores() && scoreMode != ScoreMode.TOP_SCORES) || subs[Occur.SHOULD].Count <= 1 || minShouldMatch != 1)
        {
            return null;
        }

        long cost = Cost();
        IList<Scorer> optionalScorers = new List<Scorer>();
        foreach (ScorerSupplier ss in subs[Occur.SHOULD])
        {
            optionalScorers.Add(ss[cost]);
        }

        IList<Scorer> filters = new List<Scorer>();
        foreach (ScorerSupplier ss in subs[Occur.FILTER])
        {
            filters.Add(ss[cost]);
        }

        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            Scorer filterScorer;
            if (filters.Count == 1)
            {
                filterScorer = filters.GetEnumerator().Next();
            }
            else
            {
                filterScorer = new ConjunctionScorer(filters, Collections.EmptySet<Scorer>());
            }

            return new MaxScoreBulkScorer(maxDoc, optionalScorers, filterScorer);
        }
        else
        {
            // In the beginning of this method, we exited early if the score mode is not either TOP_SCORES
            // or a score mode that doesn't need scores.
            if (Asserts.Enabled && !(scoreMode.NeedsScores() == false))
                throw new InvalidOperationException("scoreMode.NeedsScores()==false");
            filters.Add(new DisjunctionSumScorer(optionalScorers, scoreMode, cost));
            if (maxDoc >= DenseConjunctionBulkScorer.WINDOW_SIZE && cost >= maxDoc / DenseConjunctionBulkScorer.DENSITY_THRESHOLD_INVERSE)
            {
                return DenseConjunctionBulkScorer.Of(filters, maxDoc, 0F);
            }

            Scorer scorer = new ConjunctionScorer(filters, Collections.EmptyList<Scorer>());
            DocIdSetIterator iterator = scorer.GetEnumerator();
            TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iterator);
            if ((cost >> 1) >= DenseConjunctionBulkScorer.WINDOW_SIZE && (twoPhase != null || cost >= maxDoc / ConstantScoreBulkScorer.SPARSE_THRESHOLD_INVERSE))
            {
                return twoPhase == null ? new ConstantScoreBulkScorer(0F, scoreMode, iterator) : new ConstantScoreBulkScorer(0F, scoreMode, twoPhase);
            }

            return new DefaultBulkScorer(scorer);
        }
    }

    // Return a BulkScorer for the required clauses only
    private BulkScorer RequiredBulkScorer()
    {
        if (subs[Occur.MUST].Count + subs[Occur.FILTER].Count == 0)
        {
            // No required clauses at all.
            return null;
        }
        else if (subs[Occur.MUST].Count + subs[Occur.FILTER].Count == 1)
        {
            BulkScorer scorer;
            if (subs[Occur.MUST].IsEmpty() == false)
            {
                scorer = subs[Occur.MUST].GetEnumerator().Next().BulkScorer();
            }
            else
            {
                scorer = subs[Occur.FILTER].GetEnumerator().Next().BulkScorer();
                if (scoreMode.NeedsScores())
                {
                    scorer = DisableScoring(scorer);
                }
            }

            return scorer;
        }

        long mustLeadCost = long.MaxValue;
        foreach (ScorerSupplier ss in subs[Occur.MUST])
        {
            mustLeadCost = Math.Min(mustLeadCost, ss.Cost());
        }

        long filterLeadCost = long.MaxValue;
        foreach (ScorerSupplier ss in subs[Occur.FILTER])
        {
            filterLeadCost = Math.Min(filterLeadCost, ss.Cost());
        }
        long leadCost = Math.Min(mustLeadCost, filterLeadCost);
        IList<Scorer> requiredNoScoring = new List<Scorer>();
        foreach (ScorerSupplier ss in subs[Occur.FILTER])
        {
            requiredNoScoring.Add(ss[leadCost]);
        }

        IList<Scorer> requiredScoring = new List<Scorer>();
        ICollection<ScorerSupplier> requiredScoringSupplier = subs[Occur.MUST];
        foreach (ScorerSupplier ss in requiredScoringSupplier)
        {
            if (requiredScoringSupplier.Count == 1)
            {
                ss.SetTopLevelScoringClause();
            }

            requiredScoring.Add(ss[leadCost]);
        }

        if (scoreMode == ScoreMode.TOP_SCORES && requiredScoring.Count > 1 && requiredNoScoring.Stream().Map(v=>v.TwoPhaseIterator()).AllMatch(Objects.IsNull) && requiredScoring.Stream().Map(v=>v.TwoPhaseIterator()).AllMatch(Objects.IsNull))
        {
            // Turn all filters into scoring clauses with a score of zero, so that
            // BlockMaxConjunctionBulkScorer is applicable.
            foreach (Scorer filter in requiredNoScoring)
            {
                requiredScoring.Add(new ConstantScoreScorer(0F, ScoreMode.COMPLETE, filter.GetEnumerator()));
            }

            return new BlockMaxConjunctionBulkScorer(maxDoc, requiredScoring);
        }

        if (scoreMode != ScoreMode.TOP_SCORES && requiredScoring.Count + requiredNoScoring.Count >= 2 && requiredScoring.Stream().Map(v=>v.TwoPhaseIterator()).AllMatch(Objects.IsNull))
        {
            if (requiredScoring.IsEmpty() && maxDoc >= DenseConjunctionBulkScorer.WINDOW_SIZE && leadCost >= maxDoc / DenseConjunctionBulkScorer.DENSITY_THRESHOLD_INVERSE)
            {
                return DenseConjunctionBulkScorer.Of(requiredNoScoring, maxDoc, 0F);
            }
            else if (requiredNoScoring.Stream().Map(v=>v.TwoPhaseIterator()).AllMatch(Objects.IsNull))
            {
                return new ConjunctionBulkScorer(requiredScoring, requiredNoScoring);
            }
        }

        if (scoreMode == ScoreMode.TOP_SCORES && requiredScoring.Count > 1)
        {
            requiredScoring = Collections.SingletonList<Scorer>(new BlockMaxConjunctionScorer(requiredScoring));
        }

        Scorer conjunctionScorer;
        if (requiredNoScoring.Count + requiredScoring.Count == 1)
        {
            if (requiredScoring.Count == 1)
            {
                conjunctionScorer = requiredScoring[0];
            }
            else
            {
                conjunctionScorer = requiredNoScoring[0];
                if (scoreMode.NeedsScores())
                {
                    Scorer inner = conjunctionScorer;
                    conjunctionScorer = new AnonymousFilterScorer(inner);
                }
            }
        }
        else
        {
            IList<Scorer> required = new List<Scorer>();
            required.AddAll(requiredScoring);
            required.AddAll(requiredNoScoring);
            conjunctionScorer = new ConjunctionScorer(required, requiredScoring);
            if (this.scoreMode == ScoreMode.TOP_SCORES && requiredScoring.Count == 0)
            {
                conjunctionScorer = conjunctionScorer.TwoPhaseIterator() != null ? new ConstantScoreScorer(0.0F, this.scoreMode, conjunctionScorer.TwoPhaseIterator()) : new ConstantScoreScorer(0.0F, this.scoreMode, conjunctionScorer.GetEnumerator());
            }
        }

        return new DefaultBulkScorer(conjunctionScorer);
    }

    private sealed class AnonymousFilterScorer : FilterScorer
    {
        public AnonymousFilterScorer(Scorer @in) : base(@in)
        {
        }

        public override float Score()
        {
            return 0F;
        }

        public override float GetMaxScore(int upTo)
        {
            return 0F;
        }
    }

    /// <summary>
    /// Create a new scorer for the given required clauses. Note that {@code requiredScoring} is a
    /// subset of {@code required} containing required clauses that should participate in scoring.
    /// </summary>
    private Scorer Req(ICollection<ScorerSupplier> requiredNoScoring, ICollection<ScorerSupplier> requiredScoring, long leadCost, bool topLevelScoringClause)
    {
        if (requiredNoScoring.Count + requiredScoring.Count == 1)
        {
            Scorer req = (requiredNoScoring.IsEmpty() ? requiredScoring : requiredNoScoring).GetEnumerator().Next()[leadCost];
            if (scoreMode.NeedsScores() == false)
            {
                return req;
            }

            if (requiredScoring.IsEmpty())
            {
                // Scores are needed but we only have a filter clause
                // BooleanWeight expects that calling score() is ok so we need to wrap
                // to prevent score() from being propagated
                return new AnonymousFilterScorer1(req);
            }

            return req;
        }
        else
        {
            IList<Scorer> requiredScorers = new List<Scorer>();
            IList<Scorer> scoringScorers = new List<Scorer>();
            foreach (ScorerSupplier s in requiredNoScoring)
            {
                requiredScorers.Add(s[leadCost]);
            }

            foreach (ScorerSupplier s in requiredScoring)
            {
                Scorer scorer = s[leadCost];
                scoringScorers.Add(scorer);
            }

            if (scoreMode == ScoreMode.TOP_SCORES && scoringScorers.Count > 1 && topLevelScoringClause)
            {
                Scorer blockMaxScorer = new BlockMaxConjunctionScorer(scoringScorers);
                if (requiredScorers.IsEmpty())
                {
                    return blockMaxScorer;
                }

                scoringScorers = Collections.SingletonList(blockMaxScorer);
            }

            requiredScorers.AddAll(scoringScorers);
            return new ConjunctionScorer(requiredScorers, scoringScorers);
        }
    }

    private sealed class AnonymousFilterScorer1 : FilterScorer
    {
        public AnonymousFilterScorer1(Scorer @in) : base(@in)
        {
        }

        public override float Score()
        {
            return 0F;
        }

        public override float GetMaxScore(int upTo)
        {
            return 0F;
        }
    }

    /// <summary>
    /// Create a new scorer for the must match scorer and exclude clauses.
    /// </summary>
    private Scorer Excl(Scorer main, ICollection<ScorerSupplier> prohibited, long leadCost)
    {
        if (prohibited.IsEmpty())
        {
            return main;
        }
        else
        {
            return new ReqExclScorer(main, Opt(prohibited, 1, ScoreMode.COMPLETE_NO_SCORES, leadCost, false));
        }
    }

    /// <summary>
    /// Create a new score for the given optional clauses.
    /// </summary>
    private Scorer Opt(ICollection<ScorerSupplier> optional, int minShouldMatch, ScoreMode scoreMode, long leadCost, bool topLevelScoringClause)
    {
        if (optional.Count == 1)
        {
            return optional.GetEnumerator().Next()[leadCost];
        }
        else
        {
            IList<Scorer> optionalScorers = new List<Scorer>();
            foreach (ScorerSupplier scorer in optional)
            {
                optionalScorers.Add(scorer[leadCost]);
            }

            // Technically speaking, WANDScorer should be able to handle the following 3 conditions now
            // 1. Any ScoreMode (with scoring or not)
            // 2. Any minCompetitiveScore ( >= 0 )
            // 3. Any minShouldMatch ( >= 0 )
            //
            // However, as WANDScorer uses more complex algorithm and data structure, we would like to
            // still use DisjunctionSumScorer to handle exhaustive pure disjunctions, which may be faster
            if ((scoreMode == ScoreMode.TOP_SCORES && topLevelScoringClause) || minShouldMatch > 1)
            {
                return new WANDScorer(optionalScorers, minShouldMatch, scoreMode, leadCost);
            }
            else
            {
                return new DisjunctionSumScorer(optionalScorers, scoreMode, leadCost);
            }
        }
    }

    public Lucene.Search.Scorer this[long leadCost]
    {
        get
        {
            return Get(leadCost);
        }
    }
}