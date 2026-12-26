using System.Text;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;
using static Lucene.Search.Knn.KnnSearchStrategy.Hnsw;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Uses <see cref="Lucene.Codecs.KnnVectorsReader.Search(string, byte[], IKnnCollector, AcceptDocs)"/> to perform nearest
/// neighbour search.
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
public class KnnByteVectorQuery : AbstractKnnVectorQuery
{
    private static readonly TopDocs NoResults = TopDocsCollector<ScoreDoc>.EmptyTopdocs;
    protected readonly byte[] target;
    /// <summary>
    /// Find the <c>k</c> nearest documents to the target vector according to the vectors in the
    /// given field. <c>target</c> vector.
    /// </summary>
    /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnByteVectorField"/>.</param>
    /// <param name="target">the target of the search</param>
    /// <param name="k">the number of documents to find</param>
    /// <exception cref="ArgumentException">if <c>k</c> is less than 1</exception>
    public KnnByteVectorQuery(string field, byte[] target, int k) : this(field, target, k, null)
    {
    }

    /// <summary>
    /// Find the <c>k</c> nearest documents to the target vector according to the vectors in the
    /// given field. <c>target</c> vector.
    /// </summary>
    /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnByteVectorField"/>.</param>
    /// <param name="target">the target of the search</param>
    /// <param name="k">the number of documents to find</param>
    /// <param name="filter">a filter applied before the vector search</param>
    /// <exception cref="ArgumentException">if <c>k</c> is less than 1</exception>
    public KnnByteVectorQuery(string field, byte[] target, int k, Query filter) : this(field, target, k, filter, Default)
    {
    }

    /// <summary>
    /// Find the <c>k</c> nearest documents to the target vector according to the vectors in the
    /// given field. <c>target</c> vector.
    /// </summary>
    /// <param name="field">a field that has been indexed as a <see cref="Lucene.Documents.KnnByteVectorField"/>.</param>
    /// <param name="target">the target of the search</param>
    /// <param name="k">the number of documents to find</param>
    /// <param name="filter">a filter applied before the vector search</param>
    /// <param name="searchStrategy">the search strategy to use. If null, the default strategy will be used.
    ///     The underlying format may not support all strategies and is free to ignore the requested
    ///     strategy.</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public KnnByteVectorQuery(string field, byte[] target, int k, Query filter, KnnSearchStrategy searchStrategy) : base(field, k, filter, searchStrategy)
    {
        this.target = Objects.RequireNonNull(target, "target");
    }

    protected internal override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, IKnnCollectorManager knnCollectorManager)
    {
        IKnnCollector knnCollector = knnCollectorManager.NewCollector(visitedLimit, searchStrategy, context);
        LeafReader reader = context.Reader;
        ByteVectorValues byteVectorValues = reader.GetByteVectorValues(field);
        if (byteVectorValues == null)
        {
            ByteVectorValues.CheckField(reader, field);
            return NoResults;
        }

        if (Math.Min(knnCollector.K, byteVectorValues.Count) == 0)
        {
            return NoResults;
        }

        reader.SearchNearestVectors(field, target, knnCollector, acceptDocs);
        TopDocs results = knnCollector.GetTopDocs();
        return results != null ? results : NoResults;
    }

    internal override IVectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi)
    {
        LeafReader reader = context.Reader;
        ByteVectorValues vectorValues = reader.GetByteVectorValues(field);
        if (vectorValues == null)
        {
            ByteVectorValues.CheckField(reader, field);
            return null;
        }

        return vectorValues.GetScorer(target);
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append(GetType().GetSimpleName() + ":");
        buffer.Append(this.field + "[" + (sbyte)target[0] + ",...]");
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
        KnnByteVectorQuery that = (KnnByteVectorQuery)o;
        return Arrays.Equals(target, that.target);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(base.GetHashCode(), Arrays.GetHashCode(target));
    }

    /// <summary>
    /// </summary>
    /// <returns>the target query vector of the search. Each vector element is a byte.</returns>
    public virtual byte[] GetTargetCopy()
    {
        return ArrayUtil.CopyArray(target);
    }
}
