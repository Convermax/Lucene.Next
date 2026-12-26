using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.Ranges;

/// <summary>
/// Represents a range over double values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class DoubleRange : Range
{
    /// <summary>
    /// Minimum (inclusive).
    /// </summary>
    public readonly double Min;

    /// <summary>
    /// Maximum (inclusive.
    /// </summary>
    public readonly double Max;

    /// <summary>
    /// Create a DoubleRange.
    /// </summary>
    public DoubleRange(string label, double minIn, bool minInclusive, double maxIn, bool maxInclusive) : base(label)
    {
        // TODO: if DoubleDocValuesField used
        // NumericUtils.doubleToSortableLong format (instead of
        // Double.doubleToRawLongBits) we could do comparisons
        // in long space
        if (double.IsNaN(minIn))
        {
            throw new ArgumentException("min cannot be NaN");
        }

        if (!minInclusive)
        {
            minIn = MathUtils.NextUp(minIn);
        }

        if (double.IsNaN(maxIn))
        {
            throw new ArgumentException("max cannot be NaN");
        }

        if (!maxInclusive)
        {
            // Why no Math.nextDown?
            maxIn = Math.BitDecrement(maxIn);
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
    public bool Accept(double value)
    {
        return value >= Min && value <= Max;
    }

    internal LongRange ToLongRange()
    {
        return new LongRange(Label, NumericUtils.DoubleToSortableLong(Min), true, NumericUtils.DoubleToSortableLong(Max), true);
    }

    public override string ToString()
    {
        return "DoubleRange(" + Label + ": " + JavaText.Format(Min) + " to " + JavaText.Format(Max) + ")";
    }

    public override bool Equals(object _that)
    {
        if (!(_that is DoubleRange that))
        {
            return false;
        }

        return that.Label.Equals(this.Label) && DoubleUtils.Compare(that.Min, this.Min) == 0 && DoubleUtils.Compare(that.Max, this.Max) == 0;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(Label, Min, Max);
    }

    private class ValueSourceQuery : Query
    {
        private readonly DoubleRange range;
        private readonly Query fastMatchQuery;
        private readonly DoubleValuesSource valueSource;

        internal ValueSourceQuery(DoubleRange range, Query fastMatchQuery, DoubleValuesSource valueSource)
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

                DoubleValues values = pclass.valueSource.GetValues(context, null);
                TwoPhaseIterator twoPhase = new AnonymousTwoPhaseIterator1(values, approximation, pclass);
                var scorer = new ConstantScoreScorer(Score(), scoreMode, twoPhase);
                return new DefaultScorerSupplier(scorer);
            }

            private sealed class AnonymousTwoPhaseIterator1(DoubleValues values, DocIdSetIterator approximation, ValueSourceQuery pclass) : TwoPhaseIterator(approximation)
            {
                public override bool Matches()
                {
                    return values.AdvanceExact(approximation.DocID) && pclass.range.Accept(values.DoubleValue());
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
        private readonly DoubleRange range;
        private readonly Query fastMatchQuery;
        private readonly MultiDoubleValuesSource valueSource;

        internal MultiValueSourceQuery(DoubleRange range, Query fastMatchQuery, MultiDoubleValuesSource valueSource)
        {
            this.range = range;
            this.fastMatchQuery = fastMatchQuery;
            this.valueSource = valueSource;
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && EqualsTo((MultiValueSourceQuery)other);
        }

        private bool EqualsTo(MultiValueSourceQuery other)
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
                    return new MultiValueSourceQuery(range, fastMatchRewritten, valueSource);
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

                MultiDoubleValues values = pclass.valueSource.GetValues(context);
                TwoPhaseIterator twoPhase = new AnonymousTwoPhaseIterator(values, approximation, pclass);
                var scorer = new ConstantScoreScorer(Score(), scoreMode, twoPhase);
                return new DefaultScorerSupplier(scorer);
            }

            private sealed class AnonymousTwoPhaseIterator(MultiDoubleValues values, DocIdSetIterator approximation, MultiValueSourceQuery pclass) : TwoPhaseIterator(approximation)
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
                return pclass.valueSource.IsCacheable(ctx);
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
    public Query GetQuery(Query fastMatchQuery, DoubleValuesSource valueSource)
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
    /// <param name="valueSource">the source of values for the range check</param>
    public Query GetQuery(Query fastMatchQuery, MultiDoubleValuesSource valueSource)
    {
        DoubleValuesSource singleValues = MultiDoubleValuesSource.UnwrapSingleton(valueSource);
        if (singleValues != null)
        {
            return new ValueSourceQuery(this, fastMatchQuery, singleValues);
        }
        else
        {
            return new MultiValueSourceQuery(this, fastMatchQuery, valueSource);
        }
    }
}
