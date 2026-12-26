using System.Text;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;
using static Lucene.Search.Knn.KnnSearchStrategy.Hnsw;

namespace Lucene.Search.Join;

/// <summary>
/// kNN float vector query that joins matching children vector documents with their parent doc id.
/// The top documents returned are the child document ids and the calculated scores. Here is how to
/// use this in conjunction with <see cref="ToParentBlockJoinQuery"/>.
///
/// <code>
///   Query knnQuery = new DiversifyingChildrenFloatKnnVectorQuery(fieldName, queryVector, ...);
///   // Rewrite executes kNN search and collects nearest children docIds and their scores
///   Query rewrittenKnnQuery = searcher.rewrite(knnQuery);
///   // Join the scored children docs with their parents and score the parents
///   Query childrenToParents = new ToParentBlockJoinQuery(rewrittenKnnQuery, parentsFilter, ScoreMode.MAX);
/// </code>
/// </summary>
public class DiversifyingChildrenFloatKnnVectorQuery : KnnFloatVectorQuery
{
    private static readonly TopDocs NoResults = TopDocsCollector<ScoreDoc>.EmptyTopdocs;

    private readonly IBitSetProducer parentsFilter;
    private readonly Query childFilter;
    private new readonly int k;
    private readonly float[] query;

    /// <summary>
    /// Create a DiversifyingChildrenFloatKnnVectorQuery.
    /// </summary>
    /// <param name="field">the query field</param>
    /// <param name="query">the vector query</param>
    /// <param name="childFilter">the child filter</param>
    /// <param name="k">how many parent documents to return given the matching children</param>
    /// <param name="parentsFilter">Filter identifying the parent documents.</param>
    public DiversifyingChildrenFloatKnnVectorQuery(string field, float[] query, Query childFilter, int k, IBitSetProducer parentsFilter) : this(field, query, childFilter, k, parentsFilter, Default)
    {
    }

    /// <summary>
    /// Create a DiversifyingChildrenFloatKnnVectorQuery.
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
    public DiversifyingChildrenFloatKnnVectorQuery(string field, float[] query, Query childFilter, int k, IBitSetProducer parentsFilter, KnnSearchStrategy searchStrategy) : base(field, query, k, childFilter, searchStrategy)
    {
        this.childFilter = childFilter;
        this.parentsFilter = parentsFilter;
        this.k = k;
        this.query = query;
    }

    protected override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
    {
        FloatVectorValues floatVectorValues = context.Reader.GetFloatVectorValues(field);
        if (floatVectorValues == null)
        {
            FloatVectorValues.CheckField(context.Reader, field);
            return NoResults;
        }

        BitSet parentBitSet = parentsFilter.GetBitSet(context);
        if (parentBitSet == null)
        {
            return NoResults;
        }

        IVectorScorer floatVectorScorer = floatVectorValues.GetScorer(query);
        if (floatVectorScorer == null)
        {
            return NoResults;
        }

        return new DiversifyingChildrenVectorScorer(acceptIterator, parentBitSet, floatVectorScorer).Collect(k, queryTimeout);
    }

    protected override IKnnCollectorManager GetKnnCollectorManager(int k, IndexSearcher searcher)
    {
        return new DiversifyingNearestChildrenKnnCollectorManager(k, parentsFilter, searcher);
    }

    protected override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, IKnnCollectorManager knnCollectorManager)
    {
        FloatVectorValues.CheckField(context.Reader, field);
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
        buffer.Append(this.field + "[" + JavaText.Format(query[0]) + ",...]");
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
        DiversifyingChildrenFloatKnnVectorQuery that = (DiversifyingChildrenFloatKnnVectorQuery)o;
        return k == that.k && Objects.Equals(parentsFilter, that.parentsFilter) && Objects.Equals(childFilter, that.childFilter) && Arrays.Equals(query, that.query);
    }

    public override int GetHashCode()
    {
        int result = Objects.Hash(base.GetHashCode(), parentsFilter, childFilter, k);
        result = 31 * result + Arrays.GetHashCode(query);
        return result;
    }
}
