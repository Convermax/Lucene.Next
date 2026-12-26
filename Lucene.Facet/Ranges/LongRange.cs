using Lucene.Index;
using Lucene.Search;

namespace Lucene.Facet.Ranges;

/// <summary>
/// Represents a range over long values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class LongRange : Range
{
    /// <summary>
    /// Minimum (inclusive).
    /// </summary>
    public readonly long Min;

    /// <summary>
    /// Maximum (inclusive).
    /// </summary>
    public readonly long Max;

    // TODO: can we require fewer args? (same for
    // Double/FloatRange too)

    /// <summary>
    /// Create a LongRange.
    /// </summary>
    public LongRange(string label, long minIn, bool minInclusive, long maxIn, bool maxInclusive) : base(label)
    {
        if (!minInclusive)
        {
            if (minIn != long.MaxValue)
            {
                minIn++;
            }
            else
            {
                FailNoMatch();
            }
        }

        if (!maxInclusive)
        {
            if (maxIn != long.MinValue)
            {
                maxIn--;
            }
            else
            {
                FailNoMatch();
            }
        }

        if (minIn > maxIn)
        {
            FailNoMatch();
        }

        this.Min = minIn;
        this.Max = maxIn;
    }

    /// <summary>
    /// True if this range accepts the provided value.
    /// </summary>
    public bool Accept(long value)
    {
        return value >= Min && value <= Max;
    }

    public override string ToString()
    {
        return "LongRange(" + Label + ": " + Min + " to " + Max + ")";
    }

    public override bool Equals(object _that)
    {
        if (!(_that is LongRange that))
        {
            return false;
        }

        return that.Label.Equals(this.Label) && that.Min == this.Min && that.Max == this.Max;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(Label, Min, Max);
    }

    private class ValueSourceQuery : Query
    {
        private readonly LongRange range;
        private readonly Query fastMatchQuery;
        private readonly LongValuesSource valueSource;

        internal ValueSourceQuery(LongRange range, Query fastMatchQuery, LongValuesSource valueSource)
        {
            this.range = range;
            this.fastMatchQuery = fastMatchQuery;
            this.valueSource = valueSource;
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && EqualsTo((ValueSourceQuery)other);
        }

        private bool EqualsTo(ValueSourceQuery other)
        {
            return range.Equals(other.range) && Objects.Equals(fastMatchQuery, other.fastMatchQuery) && valueSource.Equals(other.valueSource);
        }

        public override int GetHashCode()
        {
            return ClassHash + 31 * Objects.Hash(range, fastMatchQuery, valueSource);
        }

        public override string ToString(string field)
        {
            return "Filter(" + range.ToString() + ")";
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.VisitLeaf(this);
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            if (fastMatchQuery != null)
            {
                Query fastMatchRewritten = fastMatchQuery.Rewrite(indexSearcher);
                if (fastMatchRewritten != fastMatchQuery)
                {
                    return new ValueSourceQuery(range, fastMatchRewritten, valueSource);
                }
            }

            return base.Rewrite(indexSearcher);
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            Weight fastMatchWeight = fastMatchQuery == null ? null : searcher.CreateWeight(fastMatchQuery, ScoreMode.CompleteNoScores, 1F);

            return new AnonymousConstantScoreWeight(this, fastMatchWeight, scoreMode, boost);
        }

        private sealed class AnonymousConstantScoreWeight(ValueSourceQuery pclass, Weight fastMatchWeight, ScoreMode scoreMode, float boost) : ConstantScoreWeight(pclass, boost)
        {
            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                int maxDoc = context.Reader.MaxDoc;
                DocIdSetIterator approximation;
                if (fastMatchWeight == null)
                {
                    approximation = DocIdSetIterator.All(maxDoc);
                }
                else
                {
                    Scorer s = fastMatchWeight.GetScorer(context);
                    if (s == null)
                    {
                        return null;
                    }

                    approximation = s.GetIterator();
                }

                LongValues values = pclass.valueSource.GetValues(context, null);
                TwoPhaseIterator twoPhase = new AnonymousTwoPhaseIterator1(values, approximation, pclass);
                var scorer = new ConstantScoreScorer(Score(), scoreMode, twoPhase);
                return new DefaultScorerSupplier(scorer);
            }

            private sealed class AnonymousTwoPhaseIterator1(LongValues values, DocIdSetIterator approximation, ValueSourceQuery pclass) : TwoPhaseIterator(approximation)
            {
                public override bool Matches()
                {
                    return values.AdvanceExact(approximation.DocID) && pclass.range.Accept(values.LongValue());
                }

                public override float MatchCost
                {
                    get
                    {
                        return 100; // TODO: use cost of range.accept()
                    }
                }
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return pclass.valueSource.IsCacheable(ctx);
            }
        }
    }

    private class MultiValueSourceQuery : Query
    {
        private readonly LongRange range;
        private readonly Query fastMatchQuery;
        private readonly MultiLongValuesSource valuesSource;

        internal MultiValueSourceQuery(LongRange range, Query fastMatchQuery, MultiLongValuesSource valuesSource)
        {
            this.range = range;
            this.fastMatchQuery = fastMatchQuery;
            this.valuesSource = valuesSource;
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && EqualsTo((MultiValueSourceQuery)other);
        }

        private bool EqualsTo(MultiValueSourceQuery other)
        {
            return range.Equals(other.range) && Objects.Equals(fastMatchQuery, other.fastMatchQuery) && valuesSource.Equals(other.valuesSource);
        }

        public override int GetHashCode()
        {
            return ClassHash + 31 * Objects.Hash(range, fastMatchQuery, valuesSource);
        }

        public override string ToString(string field)
        {
            return "Filter(" + range.ToString() + ")";
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.VisitLeaf(this);
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            if (fastMatchQuery != null)
            {
                Query fastMatchRewritten = fastMatchQuery.Rewrite(indexSearcher);
                if (fastMatchRewritten != fastMatchQuery)
                {
                    return new MultiValueSourceQuery(range, fastMatchRewritten, valuesSource);
                }
            }

            return base.Rewrite(indexSearcher);
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            Weight fastMatchWeight = fastMatchQuery == null ? null : searcher.CreateWeight(fastMatchQuery, ScoreMode.CompleteNoScores, 1F);

            return new AnonymousConstantScoreWeight1(this, fastMatchWeight, scoreMode, boost);
        }

        private sealed class AnonymousConstantScoreWeight1(MultiValueSourceQuery pclass, Weight fastMatchWeight, ScoreMode scoreMode, float boost) : ConstantScoreWeight(pclass, boost)
        {
            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                int maxDoc = context.Reader.MaxDoc;
                DocIdSetIterator approximation;
                if (fastMatchWeight == null)
                {
                    approximation = DocIdSetIterator.All(maxDoc);
                }
                else
                {
                    Scorer s = fastMatchWeight.GetScorer(context);
                    if (s == null)
                    {
                        return null;
                    }

                    approximation = s.GetIterator();
                }

                MultiLongValues values = pclass.valuesSource.GetValues(context);
                TwoPhaseIterator twoPhase = new AnonymousTwoPhaseIterator(values, approximation, pclass);
                var scorer = new ConstantScoreScorer(Score(), scoreMode, twoPhase);
                return new DefaultScorerSupplier(scorer);
            }

            private sealed class AnonymousTwoPhaseIterator(MultiLongValues values, DocIdSetIterator approximation, MultiValueSourceQuery pclass) : TwoPhaseIterator(approximation)
            {
                public override bool Matches()
                {
                    if (values.AdvanceExact(approximation.DocID) == false)
                    {
                        return false;
                    }

                    for (int i = 0; i < values.ValueCount; i++)
                    {
                        if (pclass.range.Accept(values.NextValue()))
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
                        return 100; // TODO: use cost of range.accept()
                    }
                }
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return pclass.valuesSource.IsCacheable(ctx);
            }
        }
    }

    /// <summary>
    /// <para>
    /// Create a Query that matches documents in this range
    /// </para>
    /// <para>
    /// The query will check all documents that match the provided match query, or every document in
    /// the index if the match query is null.
    /// </para>
    /// <para>
    /// If the value source is static, eg an indexed numeric field, it may be faster to use <see cref="Lucene.Search.PointRangeQuery"/>
    /// </para>
    /// </summary>
    /// <param name="fastMatchQuery">a query to use as a filter</param>
    /// <param name="valueSource">the source of values for the range check</param>
    public Query GetQuery(Query fastMatchQuery, LongValuesSource valueSource)
    {
        return new ValueSourceQuery(this, fastMatchQuery, valueSource);
    }

    /// <summary>
    /// <para>
    /// Create a Query that matches documents in this range
    /// </para>
    /// <para>
    /// The query will check all documents that match the provided match query, or every document in
    /// the index if the match query is null.
    /// </para>
    /// <para>
    /// If the value source is static, eg an indexed numeric field, it may be faster to use <see cref="Lucene.Search.PointRangeQuery"/>
    /// </para>
    /// </summary>
    /// <param name="fastMatchQuery">a query to use as a filter</param>
    /// <param name="valuesSource">the source of values for the range check</param>
    public Query GetQuery(Query fastMatchQuery, MultiLongValuesSource valuesSource)
    {
        LongValuesSource singleValues = MultiLongValuesSource.UnwrapSingleton(valuesSource);
        if (singleValues != null)
        {
            return new ValueSourceQuery(this, fastMatchQuery, singleValues);
        }
        else
        {
            return new MultiValueSourceQuery(this, fastMatchQuery, valuesSource);
        }
    }
}
