using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

using LongValues = Lucene.Util.LongValues;

internal sealed class GlobalOrdinalsQuery : Query, IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(GlobalOrdinalsQuery));

    // All the ords of matching docs found with OrdinalsCollector.
    private readonly LongBitSet foundOrds;
    private readonly string joinField;
    private readonly OrdinalMap globalOrds;
    // Is also an approximation of the docs that will match. Can be all docs that have toField or
    // something more specific.
    private readonly Query toQuery;

    // just for hashcode and equals:
    private readonly Query fromQuery;
    // id of the context rather than the context itself in order not to hold references to index
    // readers
    private readonly object indexReaderContextId;

    private readonly long ramBytesUsed; // cache

    internal GlobalOrdinalsQuery(LongBitSet foundOrds, string joinField, OrdinalMap globalOrds, Query toQuery, Query fromQuery, object indexReaderContextId)
    {
        this.foundOrds = foundOrds;
        this.joinField = joinField;
        this.globalOrds = globalOrds;
        this.toQuery = toQuery;
        this.fromQuery = fromQuery;
        this.indexReaderContextId = indexReaderContextId;

        this.ramBytesUsed = BaseRamBytes + RamUsageEstimator.SizeOfObject(this.foundOrds) + RamUsageEstimator.SizeOfObject(this.globalOrds) + RamUsageEstimator.SizeOfObject(this.joinField) + RamUsageEstimator.SizeOfObject(this.fromQuery, RamUsageEstimator.QueryDefaultRamBytesUsed) + RamUsageEstimator.SizeOfObject(this.toQuery, RamUsageEstimator.QueryDefaultRamBytesUsed);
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

        return new W(this, toQuery.CreateWeight(searcher, Lucene.Search.ScoreMode.CompleteNoScores, 1F), boost);
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((GlobalOrdinalsQuery)other);
    }

    private bool EqualsTo(GlobalOrdinalsQuery other)
    {
        return fromQuery.Equals(other.fromQuery) && joinField.Equals(other.joinField) && toQuery.Equals(other.toQuery) && indexReaderContextId.Equals(other.indexReaderContextId);
    }

    public override int GetHashCode()
    {
        int result = ClassHash;
        result = 31 * result + joinField.GetHashCode();
        result = 31 * result + toQuery.GetHashCode();
        result = 31 * result + fromQuery.GetHashCode();
        result = 31 * result + indexReaderContextId.GetHashCode();
        return result;
    }

    public override string ToString(string field)
    {
        return "GlobalOrdinalsQuery{" + "joinField=" + joinField + '}';
    }

    public long RamBytesUsed => ramBytesUsed;

    internal sealed class W : ConstantScoreWeight
    {
        private readonly GlobalOrdinalsQuery pclass;
        private readonly Weight approximationWeight;

        internal W(GlobalOrdinalsQuery query, Weight approximationWeight, float boost) : base(query, boost)
        {
            this.pclass = query;
            this.approximationWeight = approximationWeight;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            SortedDocValues values = DocValues.GetSorted(context.Reader, pclass.joinField);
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

            if (pclass.foundOrds.Get(ord) == false)
            {
                return Explanation.NoMatch("Not a match, join value " + Term.ToString(joinValue));
            }

            return Explanation.Match(Score(), "A match, join value " + Term.ToString(joinValue));
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            Scorer scorer;
            SortedDocValues values = DocValues.GetSorted(context.Reader, pclass.joinField);
            if (values == null)
            {
                return null;
            }

            Scorer approximationScorer = approximationWeight.GetScorer(context);
            if (approximationScorer == null)
            {
                return null;
            }

            if (pclass.globalOrds != null)
            {
                scorer = new OrdinalMapScorer(Score(), pclass.foundOrds, values, approximationScorer.GetIterator(), pclass.globalOrds.GetGlobalOrds(context.Ord));
            }
            else
            {
                scorer = new SegmentOrdinalScorer(Score(), pclass.foundOrds, values, approximationScorer.GetIterator());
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
    }

    internal sealed class OrdinalMapScorer : BaseGlobalOrdinalScorer
    {
        internal readonly LongBitSet foundOrds;
        internal readonly LongValues segmentOrdToGlobalOrdLookup;

        public OrdinalMapScorer(float score, LongBitSet foundOrds, SortedDocValues values, DocIdSetIterator approximationScorer, LongValues segmentOrdToGlobalOrdLookup) : base(values, approximationScorer, 1)
        {
            this.score = score;
            this.foundOrds = foundOrds;
            this.segmentOrdToGlobalOrdLookup = segmentOrdToGlobalOrdLookup;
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
                    long globalOrd = pclass.segmentOrdToGlobalOrdLookup.Get(segmentOrd);
                    if (pclass.foundOrds.Get(globalOrd))
                    {
                        return true;
                    }
                }

                return false;
            }

            public override float MatchCost
            {
                get
                {
                    return 100; // TODO: use cost of values.getOrd() and foundOrds.get()
                }
            }
        }
    }

    internal sealed class SegmentOrdinalScorer : BaseGlobalOrdinalScorer
    {
        internal readonly LongBitSet foundOrds;

        public SegmentOrdinalScorer(float score, LongBitSet foundOrds, SortedDocValues values, DocIdSetIterator approximationScorer) : base(values, approximationScorer, 1)
        {
            this.score = score;
            this.foundOrds = foundOrds;
        }

        protected override TwoPhaseIterator CreateTwoPhaseIterator(DocIdSetIterator approximation)
        {
            return new AnonymousTwoPhaseIterator1(this, approximation);
        }

        private sealed class AnonymousTwoPhaseIterator1(SegmentOrdinalScorer pclass, DocIdSetIterator approximation) : TwoPhaseIterator(approximation)
        {
            public override bool Matches()
            {
                if (pclass.values.AdvanceExact(approximation.DocID) && pclass.foundOrds.Get(pclass.values.OrdValue))
                {
                    return true;
                }

                return false;
            }

            public override float MatchCost
            {
                get
                {
                    return 100; // TODO: use cost of values.getOrd() and foundOrds.get()
                }
            }
        }
    }
}
