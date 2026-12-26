using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

using LongValues = Lucene.Util.LongValues;

internal sealed class GlobalOrdinalsWithScoreQuery : Query, IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(GlobalOrdinalsWithScoreQuery));

    private readonly GlobalOrdinalsWithScoreCollectorManager collectorManager;
    private readonly string joinField;
    private readonly OrdinalMap globalOrds;
    // Is also an approximation of the docs that will match. Can be all docs that have toField or
    // something more specific.
    private readonly Query toQuery;

    // just for hashcode and equals:
    private readonly ScoreMode scoreMode;
    private readonly Query fromQuery;
    private readonly int min;
    private readonly int max;
    // id of the context rather than the context itself in order not to hold references to index
    // readers
    private readonly object indexReaderContextId;

    private readonly long ramBytesUsed; // cache

    internal GlobalOrdinalsWithScoreQuery(GlobalOrdinalsWithScoreCollectorManager collectorManager, ScoreMode scoreMode, string joinField, OrdinalMap globalOrds, Query toQuery, Query fromQuery, int min, int max, object indexReaderContextId)
    {
        this.collectorManager = collectorManager;
        this.joinField = joinField;
        this.globalOrds = globalOrds;
        this.toQuery = toQuery;
        this.scoreMode = scoreMode;
        this.fromQuery = fromQuery;
        this.min = min;
        this.max = max;
        this.indexReaderContextId = indexReaderContextId;

        this.ramBytesUsed = BaseRamBytes + RamUsageEstimator.SizeOfObject(this.fromQuery, RamUsageEstimator.QueryDefaultRamBytesUsed) + RamUsageEstimator.SizeOfObject(this.globalOrds) + RamUsageEstimator.SizeOfObject(this.joinField) + RamUsageEstimator.SizeOfObject(this.toQuery, RamUsageEstimator.QueryDefaultRamBytesUsed);
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode scoreMode, float boost)
    {
        if (searcher.TopReaderContext.Id != indexReaderContextId)
        {
            throw new InvalidOperationException("Creating the weight against a different index reader than this query has been built for.");
        }

        bool doNoMinMax = min <= 1 && max == int.MaxValue;
        if (scoreMode.NeedsScores == false && doNoMinMax)
        {
            // We don't need scores then quickly change the query to not uses the scores:
            GlobalOrdinalsQuery globalOrdinalsQuery = new GlobalOrdinalsQuery(collectorManager.collectedOrds, joinField, globalOrds, toQuery, fromQuery, indexReaderContextId);
            return globalOrdinalsQuery.CreateWeight(searcher, Lucene.Search.ScoreMode.CompleteNoScores, boost);
        }

        return new W(this, toQuery.CreateWeight(searcher, Lucene.Search.ScoreMode.CompleteNoScores, 1F), boost);
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((GlobalOrdinalsWithScoreQuery)other);
    }

    private bool EqualsTo(GlobalOrdinalsWithScoreQuery other)
    {
        return min == other.min && max == other.max && scoreMode.Equals(other.scoreMode) && joinField.Equals(other.joinField) && fromQuery.Equals(other.fromQuery) && toQuery.Equals(other.toQuery) && indexReaderContextId.Equals(other.indexReaderContextId);
    }

    public override int GetHashCode()
    {
        int result = ClassHash;
        result = 31 * result + scoreMode.GetHashCode();
        result = 31 * result + joinField.GetHashCode();
        result = 31 * result + toQuery.GetHashCode();
        result = 31 * result + fromQuery.GetHashCode();
        result = 31 * result + min;
        result = 31 * result + max;
        result = 31 * result + indexReaderContextId.GetHashCode();
        return result;
    }

    public override string ToString(string field)
    {
        return "GlobalOrdinalsQuery{" + "joinField=" + joinField + ",min=" + min + ",max=" + max + ",fromQuery=" + fromQuery + '}';
    }

    public long RamBytesUsed => ramBytesUsed;

    internal sealed class W : FilterWeight
    {
        private readonly GlobalOrdinalsWithScoreQuery pclass;
        internal readonly float boost;

        internal W(GlobalOrdinalsWithScoreQuery query, Weight approximationWeight, float boost) : base(query, approximationWeight)
        {
            this.pclass = query;
            this.boost = boost;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            SortedDocValues values = context.Reader.GetSortedDocValues(pclass.joinField);
            if (values == null)
            {
                return Explanation.NoMatch("Not a match");
            }

            if (values.Advance(doc) != doc)
            {
                return Explanation.NoMatch("Not a match");
            }

            int segmentOrd = values.OrdValue;
            BytesRef joinValue = values.LookupOrd(segmentOrd);

            int ord;
            if (pclass.globalOrds != null)
            {
                ord = (int)pclass.globalOrds.GetGlobalOrds(context.Ord).Get(segmentOrd);
            }
            else
            {
                ord = segmentOrd;
            }

            if (pclass.collectorManager.Match(ord) == false)
            {
                return Explanation.NoMatch("Not a match, join value " + Term.ToString(joinValue));
            }

            float score = pclass.collectorManager.Score(ord);
            if (boost == 1.0F)
            {
                return Explanation.Match(score, "A match, join value " + Term.ToString(joinValue));
            }

            return Explanation.Match(score * boost, "A match, join value " + Term.ToString(joinValue) + "^" + JavaText.Format(boost));
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            Scorer scorer;
            SortedDocValues values = context.Reader.GetSortedDocValues(pclass.joinField);
            if (values == null)
            {
                return null;
            }

            Scorer approximationScorer = @in.GetScorer(context);
            if (approximationScorer == null)
            {
                return null;
            }
            else if (pclass.globalOrds != null)
            {
                scorer = new OrdinalMapScorer(pclass.collectorManager, boost, values, approximationScorer.GetIterator(), pclass.globalOrds.GetGlobalOrds(context.Ord));
            }
            else
            {
                scorer = new SegmentOrdinalScorer(pclass.collectorManager, values, boost, approximationScorer.GetIterator());
            }

            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            // disable caching because this query relies on a top reader context
            // and holds a bitset of matching ordinals that cannot be accounted in
            // the memory used by the cache
            return false;
        }

        public override int Count(LeafReaderContext context)
        {
            return -1;
        }
    }

    internal sealed class OrdinalMapScorer : BaseGlobalOrdinalScorer
    {
        internal readonly LongValues segmentOrdToGlobalOrdLookup;
        internal readonly GlobalOrdinalsWithScoreCollectorManager collectorManager;

        public OrdinalMapScorer(GlobalOrdinalsWithScoreCollectorManager collectorManager, float boost, SortedDocValues values, DocIdSetIterator approximation, LongValues segmentOrdToGlobalOrdLookup) : base(values, approximation, boost)
        {
            this.segmentOrdToGlobalOrdLookup = segmentOrdToGlobalOrdLookup;
            this.collectorManager = collectorManager;
        }

        protected override TwoPhaseIterator CreateTwoPhaseIterator(DocIdSetIterator approximation)
        {
            return new AnonymousTwoPhaseIterator(this, approximation);
        }

        private sealed class AnonymousTwoPhaseIterator(OrdinalMapScorer pclass, DocIdSetIterator approximation) : TwoPhaseIterator(approximation)
        {
            public override bool Matches()
            {
                if (pclass.values.AdvanceExact(approximation.DocID))
                {
                    long segmentOrd = pclass.values.OrdValue;
                    int globalOrd = (int)pclass.segmentOrdToGlobalOrdLookup.Get(segmentOrd);
                    if (pclass.collectorManager.Match(globalOrd))
                    {
                        pclass.score = pclass.collectorManager.Score(globalOrd);
                        return true;
                    }
                }

                return false;
            }

            public override float MatchCost
            {
                get
                {
                    return 100; // TODO: use cost of values.getOrd() and collectorManager.score()
                }
            }
        }
    }

    internal sealed class SegmentOrdinalScorer : BaseGlobalOrdinalScorer
    {
        internal readonly GlobalOrdinalsWithScoreCollectorManager collectorManager;

        public SegmentOrdinalScorer(GlobalOrdinalsWithScoreCollectorManager collectorManager, SortedDocValues values, float boost, DocIdSetIterator approximation) : base(values, approximation, boost)
        {
            this.collectorManager = collectorManager;
        }

        protected override TwoPhaseIterator CreateTwoPhaseIterator(DocIdSetIterator approximation)
        {
            return new AnonymousTwoPhaseIterator1(this, approximation);
        }

        private sealed class AnonymousTwoPhaseIterator1(SegmentOrdinalScorer pclass, DocIdSetIterator approximation) : TwoPhaseIterator(approximation)
        {
            public override bool Matches()
            {
                if (pclass.values.AdvanceExact(approximation.DocID))
                {
                    int segmentOrd = pclass.values.OrdValue;
                    if (pclass.collectorManager.Match(segmentOrd))
                    {
                        pclass.score = pclass.collectorManager.Score(segmentOrd);
                        return true;
                    }
                }

                return false;
            }

            public override float MatchCost
            {
                get
                {
                    return 100; // TODO: use cost.getOrd() of values and collectorManager.score()
                }
            }
        }
    }
}
