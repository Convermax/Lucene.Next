using System.Text;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;
using static Lucene.Search.Knn.KnnSearchStrategy.Hnsw;

namespace Lucene.Search.Join;

/// <summary>
/// kNN float16 vector query that joins matching children vector documents with their parent doc id.
/// The top documents returned are the child document ids and the calculated scores. Here is how to
/// use this in conjunction with <see cref="ToParentBlockJoinQuery"/>.
///
/// <code>
///   Query knnQuery = new DiversifyingChildrenFloat16KnnVectorQuery(fieldName, queryVector, ...);
///   // Rewrite executes kNN search and collects nearest children docIds and their scores
///   Query rewrittenKnnQuery = searcher.rewrite(knnQuery);
///   // Join the scored children docs with their parents and score the parents
///   Query childrenToParents = new ToParentBlockJoinQuery(rewrittenKnnQuery, parentsFilter, ScoreMode.MAX);
/// </code>
/// </summary>
public class DiversifyingChildrenFloat16KnnVectorQuery : KnnFloat16VectorQuery
{
    private static readonly TopDocs NoResults = TopDocsCollector<ScoreDoc>.EmptyTopdocs;

    private readonly IBitSetProducer parentsFilter;
    private readonly Query childFilter;
    private new readonly int k;
    private readonly short[] query;

    /// <summary>
    /// Create a DiversifyingChildrenFloat16KnnVectorQuery.
    /// </summary>
    /// <param name="field">the query field</param>
    /// <param name="query">the vector query</param>
    /// <param name="childFilter">the child filter</param>
    /// <param name="k">how many parent documents to return given the matching children</param>
    /// <param name="parentsFilter">Filter identifying the parent documents.</param>
    public DiversifyingChildrenFloat16KnnVectorQuery(string field, short[] query, Query childFilter, int k, IBitSetProducer parentsFilter) : this(field, query, childFilter, k, parentsFilter, Default)
    {
    }

    /// <summary>
    /// Create a DiversifyingChildrenFloat16KnnVectorQuery.
    /// </summary>
    /// <param name="field">the query field</param>
    /// <param name="query">the vector query</param>
    /// <param name="childFilter">the child filter</param>
    /// <param name="k">how many parent documents to return given the matching children</param>
    /// <param name="parentsFilter">Filter identifying the parent documents.</param>
    /// <param name="searchStrategy">the search strategy to use. If null, the default strategy will be used.
    ///     The underlying format may not support all strategies and is free to ignore the requested
    ///     strategy.</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public DiversifyingChildrenFloat16KnnVectorQuery(string field, short[] query, Query childFilter, int k, IBitSetProducer parentsFilter, KnnSearchStrategy searchStrategy) : base(field, query, k, childFilter, searchStrategy)
    {
        this.childFilter = childFilter;
        this.parentsFilter = parentsFilter;
        this.k = k;
        this.query = query;
    }

    protected override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
    {
        Float16VectorValues float16VectorValues = context.Reader.GetFloat16VectorValues(field);
        if (float16VectorValues == null)
        {
            Float16VectorValues.CheckField(context.Reader, field);
            return NoResults;
        }

        BitSet parentBitSet = parentsFilter.GetBitSet(context);
        if (parentBitSet == null)
        {
            return NoResults;
        }

        IVectorScorer float16VectorScorer = float16VectorValues.GetScorer(query);
        if (float16VectorScorer == null)
        {
            return NoResults;
        }

        return new DiversifyingChildrenVectorScorer(acceptIterator, parentBitSet, float16VectorScorer).Collect(k, queryTimeout);
    }

    protected override IKnnCollectorManager GetKnnCollectorManager(int k, IndexSearcher searcher)
    {
        return new DiversifyingNearestChildrenKnnCollectorManager(k, parentsFilter, searcher);
    }

    protected override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, IKnnCollectorManager knnCollectorManager)
    {
        Float16VectorValues.CheckField(context.Reader, field);
        IKnnCollector collector = knnCollectorManager.NewCollector(visitedLimit, searchStrategy, context);
        if (collector == null)
        {
            return NoResults;
        }

        context.Reader.SearchNearestVectors(field, query, collector, acceptDocs);
        return collector.GetTopDocs();
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append(GetType().GetSimpleName() + ":");
        buffer.Append(this.field + "[" + query[0] + ",...]");
        buffer.Append("[" + k + "]");
        if (this.filter != null)
        {
            buffer.Append("[" + this.filter + "]");
        }

        return buffer.ToString();
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        if (!base.Equals(o))
            return false;
        DiversifyingChildrenFloat16KnnVectorQuery that = (DiversifyingChildrenFloat16KnnVectorQuery)o;
        return k == that.k && Objects.Equals(parentsFilter, that.parentsFilter) && Objects.Equals(childFilter, that.childFilter) && Arrays.Equals(query, that.query);
    }

    public override int GetHashCode()
    {
        int result = Objects.Hash(base.GetHashCode(), parentsFilter, childFilter, k);
        result = 31 * result + Arrays.GetHashCode(query);
        return result;
    }
}
