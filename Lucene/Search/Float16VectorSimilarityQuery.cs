using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Search for all (approximate) float16 vectors above a similarity threshold.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Float16VectorSimilarityQuery : AbstractVectorSimilarityQuery
{
    private readonly short[] target;

    /// <summary>
    /// A <see cref="Lucene.Search.Float16VectorSimilarityQuery"/> with an adaptive threshold for graph traversal.
    /// </summary>
    public class Adaptive : Float16VectorSimilarityQuery
    {
        /// <summary>
        /// Search for all (approximate) float16 vectors above a similarity threshold using <see cref="VectorSimilarityCollector"/>, with a caller-supplied <see cref="KnnSearchStrategy"/>. If a filter is
        /// applied, it traverses as many nodes as the cost of the filter, and then falls back to exact
        /// search if results are incomplete.
        /// </summary>
        /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnFloat16VectorField"/>.</param>
        /// <param name="target">the target of the search, as float16 values.</param>
        /// <param name="resultSimilarity">similarity score for result collection.</param>
        /// <param name="decay">decay factor for graph traversal buffer.</param>
        /// <param name="filter">a filter applied before the vector search.</param>
        /// <param name="searchStrategy">the <see cref="KnnSearchStrategy"/> to use during graph search. If <c>null</c>, this query's own default is used: an <see cref="Lucene.Search.Knn.KnnSearchStrategy.Hnsw"/> with <c>filteredSearchThreshold == 0</c>, which preserves this query's filter handling. Note this
        /// differs from <see cref="Lucene.Search.Knn.KnnSearchStrategy.Hnsw.DEFAULT"/>, which uses a threshold of 60. The underlying format
        /// may not support all strategies and is free to ignore the requested strategy.</param>
        public Adaptive(string field, short[] target, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy) : base(field, target, resultSimilarity, decay, filter, searchStrategy)
        {
        }

        /// <summary>
        /// Search for all (approximate) float16 vectors above a similarity threshold using <see cref="VectorSimilarityCollector"/>, with the default <see cref="KnnSearchStrategy"/>. If a filter is
        /// applied, it traverses as many nodes as the cost of the filter, and then falls back to exact
        /// search if results are incomplete.
        /// </summary>
        /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnFloat16VectorField"/>.</param>
        /// <param name="target">the target of the search, as float16 values.</param>
        /// <param name="resultSimilarity">similarity score for result collection.</param>
        /// <param name="decay">decay factor for graph traversal buffer.</param>
        /// <param name="filter">a filter applied before the vector search.</param>
        public Adaptive(string field, short[] target, float resultSimilarity, float decay, Query filter) : this(field, target, resultSimilarity, decay, filter, DEFAULT_STRATEGY)
        {
        }

        /// <summary>
        /// Search for all (approximate) float16 vectors above a similarity threshold using <see cref="VectorSimilarityCollector"/>. If a filter is applied, it traverses as many nodes as the cost of
        /// the filter, and then falls back to exact search if results are incomplete.
        /// </summary>
        /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnFloat16VectorField"/>.</param>
        /// <param name="target">the target of the search, as float16 values.</param>
        /// <param name="resultSimilarity">similarity score for result collection.</param>
        /// <param name="filter">a filter applied before the vector search.</param>
        public Adaptive(string field, short[] target, float resultSimilarity, Query filter) : this(field, target, resultSimilarity, DEFAULT_DECAY, filter)
        {
        }

        /// <summary>
        /// Search for all (approximate) float16 vectors above a similarity threshold using <see cref="VectorSimilarityCollector"/>.
        /// </summary>
        /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnFloat16VectorField"/>.</param>
        /// <param name="target">the target of the search, as float16 values.</param>
        /// <param name="resultSimilarity">similarity score for result collection.</param>
        public Adaptive(string field, short[] target, float resultSimilarity) : this(field, target, resultSimilarity, null)
        {
        }

        public override string ToString(string field)
        {
            return String.Format(Locale.ROOT, "Float16VectorSimilarityQuery.Adaptive[field={0} target=[{1}...] resultSimilarity={2:F6} decay={3:F6} filter={4}]", field, base.target[0], resultSimilarity, decay, filter);
        }
    }

    private Float16VectorSimilarityQuery(string field, short[] target, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy) : base(field, resultSimilarity, decay, filter, searchStrategy)
    {
        this.target = VectorUtil.CheckFiniteFloat16(Objects.RequireNonNull(target, "target"));
    }

    internal override IVectorScorer CreateVectorScorer(LeafReaderContext context)
    {
        Float16VectorValues vectorValues = context.Reader().GetFloat16VectorValues(field);
        if (vectorValues == null)
        {
            return null;
        }

        return vectorValues.Scorer(target);
    }

    protected override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitLimit, IKnnCollectorManager knnCollectorManager)
    {
        IKnnCollector collector = knnCollectorManager.NewCollector(visitLimit, null, context);
        context.Reader().SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && base.Equals(o) && Arrays.Equals(target, ((Float16VectorSimilarityQuery)o).target);
    }

    public override int GetHashCode()
    {
        int result = base.GetHashCode();
        result = 31 * result + Arrays.GetHashCode(target);
        return result;
    }
}
