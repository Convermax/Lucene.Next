using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A query that uses either an index structure (points or terms) or doc values in order to run a
/// query, depending which one is more efficient. This is typically useful for range queries, whose
/// <see cref="Weight.Scorer"/> is costly to create since it usually needs to sort large lists of doc ids.
/// For instance, for a field that both indexed <see cref="Lucene.Documents.LongPoint"/>s and <see cref="Lucene.Documents.SortedNumericDocValuesField"/>s with the same values, an efficient range query could be created by
/// doing:
/// </para>
/// <code>
///   String field;
///   long minValue, maxValue;
///   Query pointQuery = LongPoint.newRangeQuery(field, minValue, maxValue);
///   Query dvQuery = SortedNumericDocValuesField.newSlowRangeQuery(field, minValue, maxValue);
///   Query query = new IndexOrDocValuesQuery(pointQuery, dvQuery);
/// </code>
/// <para>
/// The above query will be efficient as it will use points in the case that they perform better, ie.
/// when we need a good lead iterator that will be almost entirely consumed; and doc values
/// otherwise, ie. in the case that another part of the query is already leading iteration but we
/// still need the ability to verify that some documents match.
/// </para>
/// <para>
/// Some field types that work well with <see cref="IndexOrDocValuesQuery"/> are <c>Lucene.Documents.IntField</c>, <c>Lucene.Documents.LongField</c>, <c>Lucene.Documents.FloatField</c>, <c>Lucene.Documents.DoubleField</c>, and
/// <c>Lucene.Documents.KeywordField</c>. These fields provide both an indexed structure
/// and doc values.
/// </para>
/// <para>
/// <b>NOTE</b>This query currently only works well with point range/exact queries and their
/// equivalent doc values queries.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class IndexOrDocValuesQuery : Query
{
    private readonly Query indexQuery, dvQuery;
    /// <summary>
    /// Create an <see cref="IndexOrDocValuesQuery"/>. Both provided queries must match the same documents
    /// and give the same scores.
    /// </summary>
    /// <param name="indexQuery">a query that has a good iterator but whose scorer may be costly to create</param>
    /// <param name="dvQuery">a query whose scorer is cheap to create that can quickly check whether a given
    ///     document matches</param>
    public IndexOrDocValuesQuery(Query indexQuery, Query dvQuery)
    {
        this.indexQuery = indexQuery;
        this.dvQuery = dvQuery;
    }

    /// <summary>
    /// Return the wrapped query that may be costly to initialize but has a good iterator.
    /// </summary>
    public Query GetIndexQuery()
    {
        return indexQuery;
    }

    /// <summary>
    /// Return the wrapped query that may be slow at identifying all matching documents, but which is
    /// cheap to initialize and can efficiently verify that some documents match.
    /// </summary>
    public Query GetRandomAccessQuery()
    {
        return dvQuery;
    }

    public override string ToString(string field)
    {
        return "IndexOrDocValuesQuery(indexQuery=" + indexQuery.ToString(field) + ", dvQuery=" + dvQuery.ToString(field) + ")";
    }

    public override bool Equals(Query obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        IndexOrDocValuesQuery that = (IndexOrDocValuesQuery)obj;
        return indexQuery.Equals(that.indexQuery) && dvQuery.Equals(that.dvQuery);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + indexQuery.GetHashCode();
        h = 31 * h + dvQuery.GetHashCode();
        return h;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query indexRewrite = indexQuery.Rewrite(indexSearcher);
        Query dvRewrite = dvQuery.Rewrite(indexSearcher);
        if (indexRewrite.GetType() == typeof(MatchAllDocsQuery) || dvRewrite.GetType() == typeof(MatchAllDocsQuery))
        {
            return MatchAllDocsQuery.INSTANCE;
        }

        if (indexRewrite.GetType() == typeof(MatchNoDocsQuery) || dvRewrite.GetType() == typeof(MatchNoDocsQuery))
        {
            return MatchNoDocsQuery.INSTANCE;
        }

        if (dvRewrite.GetType() == typeof(FieldExistsQuery))
        {
            return dvRewrite;
        }
        else if (indexRewrite.GetType() == typeof(FieldExistsQuery))
        {
            return indexRewrite;
        }
        // If both sides rewrite to the same query there is no longer a choice to make between an
        // index-based and a doc-values-based execution, so drop the wrapper.
        if (indexRewrite.Equals(dvRewrite))
        {
            return indexRewrite;
        }

        if (indexQuery != indexRewrite || dvQuery != dvRewrite)
        {
            return new IndexOrDocValuesQuery(indexRewrite, dvRewrite);
        }

        return this;
    }

    public override void Visit(QueryVisitor visitor)
    {
        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.MUST, this);
        indexQuery.Visit(v);
        dvQuery.Visit(v);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Weight indexWeight = indexQuery.CreateWeight(searcher, scoreMode, boost);
        Weight dvWeight = dvQuery.CreateWeight(searcher, scoreMode, boost);
        return new AnonymousWeight(this, dvWeight, indexWeight);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            // At equal costs, doc values tend to be worse than points since they
            // still need to perform one comparison per document while points can
            // do much better than that given how values are organized. So we give
            // an arbitrary 8x penalty to doc values.
            long threshold = Cost() >>> 3;
            if (threshold <= leadCost)
            {
                return indexScorerSupplier[leadCost];
            }
            else
            {
                return dvScorerSupplier[leadCost];
            }
        }

        public override BulkScorer BulkScorer()
        {
            // Bulk scorers need to consume the entire set of docs, so using an
            // index structure should perform better
            return indexScorerSupplier.BulkScorer();
        }

        public override long Cost()
        {
            return indexScorerSupplier.Cost();
        }

        private readonly ScorerSupplier indexScorerSupplier;
        private readonly ScorerSupplier dvScorerSupplier;
        public AnonymousScorerSupplier(ScorerSupplier indexScorerSupplier, ScorerSupplier dvScorerSupplier)
        {
            this.indexScorerSupplier = indexScorerSupplier;
            this.dvScorerSupplier = dvScorerSupplier;
        }
    }

    private sealed class AnonymousWeight : Weight
    {
        public override Matches Matches(LeafReaderContext context, int doc)
        {
            // We need to check a single doc, so the dv query should perform better
            return dvWeight.Matches(context, doc);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            // We need to check a single doc, so the dv query should perform better
            return dvWeight.Explain(context, doc);
        }

        public override int Count(LeafReaderContext context)
        {
            int count = indexWeight.Count(context);
            if (count != -1)
            {
                return count;
            }

            return dvWeight.Count(context);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            ScorerSupplier indexScorerSupplier = indexWeight.ScorerSupplier(context);
            ScorerSupplier dvScorerSupplier = dvWeight.ScorerSupplier(context);
            if (indexScorerSupplier == null || dvScorerSupplier == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier(indexScorerSupplier, dvScorerSupplier);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            // Both index and dv query should return the same values, so we can use
            // the index query's cachehelper here
            return indexWeight.IsCacheable(ctx);
        }

        private readonly Weight dvWeight;
        private readonly Weight indexWeight;
        public AnonymousWeight(Query query, Weight dvWeight, Weight indexWeight) : base(query)
        {
            this.dvWeight = dvWeight;
            this.indexWeight = indexWeight;
        }
    }
}
