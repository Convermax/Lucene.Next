using System.Text;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;
using static Lucene.Search.Knn.KnnSearchStrategy.Hnsw;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Uses <see cref="Lucene.Codecs.KnnVectorsReader.Search(string, float[], IKnnCollector, AcceptDocs)"/> to perform
/// nearest neighbour search.
/// </para>
/// <para>
/// This query also allows for performing a kNN search subject to a filter. In this case, it first
/// executes the filter for each leaf, then chooses a strategy dynamically:
/// </para>
/// <list type="bullet">
/// <item><description>If the filter cost is less than k, just execute an exact search</description></item>
/// <item><description>Otherwise run a kNN search subject to the filter</description></item>
/// <item><description>If the kNN search visits too many vectors without completing, stop and run an exact search</description></item>
/// </list>
/// </summary>
public class KnnFloatVectorQuery : AbstractKnnVectorQuery
{
    private static readonly TopDocs NO_RESULTS = TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
    protected readonly float[] target;
    /// <summary>
    /// Find the <c>k</c> nearest documents to the target vector according to the vectors in the
    /// given field. <c>target</c> vector.
    /// </summary>
    /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnFloatVectorField"/>.</param>
    /// <param name="target">the target of the search</param>
    /// <param name="k">the number of documents to find</param>
    /// <exception cref="ArgumentException">if <c>k</c> is less than 1</exception>
    public KnnFloatVectorQuery(string field, float[] target, int k) : this(field, target, k, null)
    {
    }

    /// <summary>
    /// Find the <c>k</c> nearest documents to the target vector according to the vectors in the
    /// given field. <c>target</c> vector.
    /// </summary>
    /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnFloatVectorField"/>.</param>
    /// <param name="target">the target of the search</param>
    /// <param name="k">the number of documents to find</param>
    /// <param name="filter">a filter applied before the vector search</param>
    /// <exception cref="ArgumentException">if <c>k</c> is less than 1</exception>
    public KnnFloatVectorQuery(string field, float[] target, int k, Query filter) : this(field, target, k, filter, DEFAULT)
    {
    }

    /// <summary>
    /// Find the <c>k</c> nearest documents to the target vector according to the vectors in the
    /// given field. <c>target</c> vector.
    /// </summary>
    /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnFloatVectorField"/>.</param>
    /// <param name="target">the target of the search</param>
    /// <param name="k">the number of documents to find</param>
    /// <param name="filter">a filter applied before the vector search</param>
    /// <param name="searchStrategy">the search strategy to use. If null, the default strategy will be used.
    ///     The underlying format may not support all strategies and is free to ignore the requested
    ///     strategy.</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public KnnFloatVectorQuery(string field, float[] target, int k, Query filter, KnnSearchStrategy searchStrategy) : base(field, k, filter, searchStrategy)
    {
        this.target = VectorUtil.CheckFinite(Objects.RequireNonNull(target, "target"));
    }

    protected internal override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, IKnnCollectorManager knnCollectorManager)
    {
        IKnnCollector knnCollector = knnCollectorManager.NewCollector(visitedLimit, searchStrategy, context);
        LeafReader reader = context.Reader();
        FloatVectorValues floatVectorValues = reader.GetFloatVectorValues(field);
        if (floatVectorValues == null)
        {
            FloatVectorValues.CheckField(reader, field);
            return NO_RESULTS;
        }

        if (Math.Min(knnCollector.K(), floatVectorValues.Size()) == 0)
        {
            return NO_RESULTS;
        }

        reader.SearchNearestVectors(field, target, knnCollector, acceptDocs);
        TopDocs results = knnCollector.TopDocs();
        return results != null ? results : NO_RESULTS;
    }

    internal override IVectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi)
    {
        LeafReader reader = context.Reader();
        FloatVectorValues vectorValues = reader.GetFloatVectorValues(field);
        if (vectorValues == null)
        {
            FloatVectorValues.CheckField(reader, field);
            return null;
        }

        return vectorValues.Scorer(target);
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append(GetType().GetSimpleName() + ":");
        buffer.Append(this.field + "[" + JavaText.Format(target[0]) + ",...]");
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
        if (base.Equals(o) == false)
            return false;
        KnnFloatVectorQuery that = (KnnFloatVectorQuery)o;
        return Arrays.Equals(target, that.target);
    }

    public override int GetHashCode()
    {
        int result = base.GetHashCode();
        result = 31 * result + Arrays.GetHashCode(target);
        return result;
    }

    /// <summary>
    /// </summary>
    /// <returns>the target query vector of the search. Each vector element is a float.</returns>
    public virtual float[] GetTargetCopy()
    {
        return ArrayUtil.CopyArray(target);
    }
}
