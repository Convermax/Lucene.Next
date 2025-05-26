using static Org.Apache.Lucene.Search.BooleanClause;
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
internal sealed class BooleanScorerSupplier : ScorerSupplier
{
    private readonly Dictionary<BooleanClause.Occur, Collection<ScorerSupplier>> subs;
    private readonly ScoreMode scoreMode;
    private readonly int minShouldMatch;
    private readonly int maxDoc;
    private long cost = -1;
    private bool topLevelScoringClause;
    internal BooleanScorerSupplier(Weight weight, Dictionary<Org.Apache.Lucene.Search.BooleanClause.Occur, Collection<ScorerSupplier>> subs, ScoreMode scoreMode, int minShouldMatch, int maxDoc)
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

    private long ComputeCost()
    {
        OptionalLong minRequiredCost = Stream.Concat(subs[Occur.MUST].Stream(), subs[Occur.FILTER].Stream()).MapToLong(ScorerSupplier.Cost()).Min();
        if (minRequiredCost.IsPresent() && minShouldMatch == 0)
        {
            return minRequiredCost.GetAsLong();
        }
        else
        {
            Collection<ScorerSupplier> optionalScorers = subs[Occur.SHOULD];
            long shouldCost = ScorerUtil.CostWithMinShouldMatch(optionalScorers.Stream().MapToLong(ScorerSupplier.Cost()), optionalScorers.Count, minShouldMatch);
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
            return new ConjunctionScorer(Arrays.AsList(req, opt), DummyArrays.AsList(req, opt));
        }
        else
        {
            if (!(scoreMode.NeedsScores()))
                Debug.Fail("scoreMode.NeedsScores()");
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
        int numRequiredClauses = subs[Occur.MUST].Count + subs[Occur.FILTER].Count;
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

        long positiveScorerCost = positiveScorer.Cost();
        IList<Scorer> prohibited = new List();
        foreach (ScorerSupplier ss in subs[Occur.MUST_NOT])
        {
            prohibited.Add(ss[positiveScorerCost]);
        }

        if (prohibited.IsEmpty())
        {
            return positiveScorer;
        }
        else
        {
            Scorer prohibitedScorer = prohibited.Count == 1 ? prohibited[0] : new DisjunctionSumScorer(prohibited, ScoreMode.COMPLETE_NO_SCORES);
            return new ReqExclBulkScorer(positiveScorer, prohibitedScorer);
        }
    }

    internal static BulkScorer DisableScoring(BulkScorer scorer)
    {
        Objects.RequireNonNull(scorer);
        return new AnonymousBulkScorer(scorer);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        internal Score fake = new Score();
        public void SetScorer(Scorable scorer)
        {
            collector.SetScorer(fake);
        }

        public void Collect(int doc)
        {
            collector.Collect(doc);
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

        if (scoreMode == ScoreMode.TOP_SCORES && minShouldMatch <= 1)
        {
            IList<Scorer> optionalScorers = new List();
            foreach (ScorerSupplier ss in subs[Occur.SHOULD])
            {
                optionalScorers.Add(ss[long.MaxValue]);
            }

            return new MaxScoreBulkScorer(maxDoc, optionalScorers);
        }

        IList<BulkScorer> optional = new List<BulkScorer>();
        foreach (ScorerSupplier ss in subs[Occur.SHOULD])
        {
            optional.Add(ss.BulkScorer());
        }

        return new BooleanScorer(optional, Math.Max(1, minShouldMatch), scoreMode.NeedsScores());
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

        long leadCost = subs[Occur.MUST].Stream().MapToLong(ScorerSupplier.Cost()).Min().OrElse(long.MaxValue);
        leadCost = subs[Occur.FILTER].Stream().MapToLong(ScorerSupplier.Cost()).Min().OrElse(leadCost);
        IList<Scorer> requiredNoScoring = new List();
        foreach (ScorerSupplier ss in subs[Occur.FILTER])
        {
            requiredNoScoring.Add(ss[leadCost]);
        }

        IList<Scorer> requiredScoring = new List();
        Collection<ScorerSupplier> requiredScoringSupplier = subs[Occur.MUST];
        foreach (ScorerSupplier ss in requiredScoringSupplier)
        {
            if (requiredScoringSupplier.Count == 1)
            {
                ss.SetTopLevelScoringClause();
            }

            requiredScoring.Add(ss[leadCost]);
        }

        if (scoreMode == ScoreMode.TOP_SCORES && requiredNoScoring.IsEmpty() && requiredScoring.Count > 1 && requiredScoring.Stream().Map(Scorer.TwoPhaseIterator()).AllMatch(Objects.IsNull()))
        {
            return new BlockMaxConjunctionBulkScorer(maxDoc, requiredScoring);
        }

        if (scoreMode != ScoreMode.TOP_SCORES && requiredScoring.Count + requiredNoScoring.Count >= 2 && requiredScoring.Stream().Map(Scorer.TwoPhaseIterator()).AllMatch(Objects.IsNull()) && requiredNoScoring.Stream().Map(Scorer.TwoPhaseIterator()).AllMatch(Objects.IsNull()))
        {
            return new ConjunctionBulkScorer(requiredScoring, requiredNoScoring);
        }

        if (scoreMode == ScoreMode.TOP_SCORES && requiredScoring.Count > 1)
        {
            requiredScoring = Collections.SingletonList(new BlockMaxConjunctionScorer(requiredScoring));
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
            IList<Scorer> required = new List();
            required.AddAll(requiredScoring);
            required.AddAll(requiredNoScoring);
            conjunctionScorer = new ConjunctionScorer(required, requiredScoring);
        }

        return new DefaultBulkScorer(conjunctionScorer);
    }

    private sealed class AnonymousFilterScorer : FilterScorer
    {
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
    private Scorer Req(Collection<ScorerSupplier> requiredNoScoring, Collection<ScorerSupplier> requiredScoring, long leadCost, bool topLevelScoringClause)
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
            IList<Scorer> requiredScorers = new List();
            IList<Scorer> scoringScorers = new List();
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
        public override float Score()
        {
            return 0F;
        }

        public override float GetMaxScore(int upTo)
        {
            return 0F;
        }
    }

    private Scorer Excl(Scorer main, Collection<ScorerSupplier> prohibited, long leadCost)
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

    private Scorer Opt(Collection<ScorerSupplier> optional, int minShouldMatch, ScoreMode scoreMode, long leadCost, bool topLevelScoringClause)
    {
        if (optional.Count == 1)
        {
            return optional.GetEnumerator().Next()[leadCost];
        }
        else
        {
            IList<Scorer> optionalScorers = new List();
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
                return new WANDScorer(optionalScorers, minShouldMatch, scoreMode);
            }
            else
            {
                return new DisjunctionSumScorer(optionalScorers, scoreMode);
            }
        }
    }

    public Org.Apache.Lucene.Search.Scorer this[long leadCost]
    {
        get
        {
            return Get(leadCost);
        }
    }
}