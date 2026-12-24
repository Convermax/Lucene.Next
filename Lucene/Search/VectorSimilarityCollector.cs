using Lucene.Search.Knn;
using static Lucene.Search.AbstractVectorSimilarityQuery;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Perform a similarity-based graph search to find all (approximate) vectors above a similarity
/// threshold.
/// </para>
/// <para>
/// The buffer for graph traversal is adaptive: starts with a high value, and decays towards
/// scores of nodes traversed but not collected, with a provided factor. The decay factor should lie
/// in <c>[0, 1]</c>; with higher values producing better recall using more graph exploration.
/// </para>
/// <para>
/// Note: Some functions of this class deviate from <see cref="KnnCollector"/>, and should be used with
/// queries that are aware of the differences (like <see cref="ByteVectorSimilarityQuery"/> and <see cref="FloatVectorSimilarityQuery"/>).
/// </para>
/// <list type="bullet">
/// <item><description><c>K()</c> does NOT provide a good estimate of the number of collected results.</description></item>
/// <item><description><c>TopDocs()</c> does NOT return docs sorted in descending order of scores.</description></item>
/// <item><description><c>Collect(int, float)</c> does NOT return true / false based on whether the document was
///       collected.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class VectorSimilarityCollector : AbstractKnnCollector
{
    private readonly float resultSimilarity, decay;
    private readonly IList<ScoreDoc> scoreDocList;
    private float minCompetitiveSimilarity;
    /// <summary>
    /// Perform a similarity-based graph search, using the default <see cref="KnnSearchStrategy"/> of
    /// <see cref="AbstractVectorSimilarityQuery.DEFAULT_STRATEGY">similarity-threshold queries</see>.
    /// </summary>
    /// <param name="resultSimilarity">similarity score for result collection.</param>
    /// <param name="decay">decay factor for graph traversal buffer.</param>
    /// <param name="visitLimit">limit on number of nodes to visit.</param>
    public VectorSimilarityCollector(float resultSimilarity, float decay, long visitLimit) : this(resultSimilarity, decay, visitLimit, AbstractVectorSimilarityQuery.DEFAULT_STRATEGY)
    {
    }

    /// <summary>
    /// Perform a similarity-based graph search, using a caller-supplied <see cref="KnnSearchStrategy"/>.
    /// </summary>
    /// <param name="resultSimilarity">similarity score for result collection.</param>
    /// <param name="decay">decay factor for graph traversal buffer.</param>
    /// <param name="visitLimit">limit on number of nodes to visit.</param>
    /// <param name="searchStrategy">the <see cref="KnnSearchStrategy"/> to use during graph search. If <c>null</c>, the <see cref="AbstractVectorSimilarityQuery.DEFAULT_STRATEGY">default strategy</see> is
    ///     used.</param>
    public VectorSimilarityCollector(float resultSimilarity, float decay, long visitLimit, KnnSearchStrategy searchStrategy) : base(1, visitLimit, searchStrategy == null ? AbstractVectorSimilarityQuery.DEFAULT_STRATEGY : searchStrategy)
    {
        if (Asserts.Enabled && !(float.IsNaN(resultSimilarity) == false))
            throw new InvalidOperationException("resultSimilarity must have a valid value; got " + resultSimilarity);
        if (Asserts.Enabled && !(float.IsNaN(decay) == false))
            throw new InvalidOperationException("decay must have a valid value; got " + decay);
        if (Asserts.Enabled && !(decay >= DECAY_MAX_APPROXIMATION && decay <= DECAY_MAX_QUALITY))
            throw new InvalidOperationException("decay must lie in range [DECAY_MAX_APPROXIMATION = 0, DECAY_MAX_QUALITY = 1]; got " + decay);
        this.resultSimilarity = resultSimilarity;
        this.decay = decay;
        this.scoreDocList = new List<ScoreDoc>();
        this.minCompetitiveSimilarity = MathUtils.NextUp(float.NegativeInfinity);
    }

    public override bool Collect(int docId, float similarity)
    {
        // Returns true / false based on whether minCompetitiveSimilarity has been updated
        if (similarity >= resultSimilarity)
        {
            scoreDocList.Add(new ScoreDoc(docId, similarity));
        }
        else if (decay < DECAY_MAX_QUALITY)
        {
            // decay buffer towards score of current node
            minCompetitiveSimilarity = (float)(similarity + ((double)minCompetitiveSimilarity - similarity) * decay);
            return true;
        }

        return false;
    }

    public override float MinCompetitiveSimilarity()
    {
        return minCompetitiveSimilarity;
    }

    public override TopDocs TopDocs()
    {
        // Results are not returned in a sorted order to prevent unnecessary calculations (because we do
        // not need to maintain the topK)
        TotalHits.Relation relation = EarlyTerminated() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO;
        return new TopDocs(new TotalHits(VisitedCount(), relation), scoreDocList.ToArray());
    }

    public override int NumCollected()
    {
        return scoreDocList.Count;
    }
}
