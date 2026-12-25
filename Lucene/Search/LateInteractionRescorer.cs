using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Rescores top N results from a first pass query using a <see cref="LateInteractionFloatValuesSource"/>
/// </para>
/// <para>
/// Typically, you run a low-cost first pass query to collect results from across the index, then
/// use this rescorer to rerank top N hits using multi-vectors, usually from a late interaction
/// model. Multi-vectors should be indexed in the <c>Lucene.Documents.LateInteractionField</c> provided to rescorer.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LateInteractionRescorer : DoubleValuesSourceRescorer
{
    public LateInteractionRescorer(LateInteractionFloatValuesSource valuesSource) : base(valuesSource)
    {
    }

    /// <summary>
    /// Creates a LateInteractionRescorer for provided query vector.
    /// </summary>
    public static LateInteractionRescorer Create(string fieldName, float[][] queryVector)
    {
        return Create(fieldName, queryVector, VectorSimilarityFunction.Cosine);
    }

    /// <summary>
    /// <para>
    /// Creates a LateInteractionRescorer for provided query vector.
    /// </para>
    /// <para>
    /// Top N results from a first pass query are rescored based on the similarity between <c>queryVector</c> and the multi-vector indexed in <c>fieldName</c>. If document does not have a
    /// value indexed in <c>fieldName</c>, a 0f score is assigned.
    /// </para>
    /// </summary>
    /// <param name="fieldName">the <c>Lucene.document.LateInteractionField</c> used for
    ///     reranking.</param>
    /// <param name="queryVector">query multi-vector to use for similarity comparison</param>
    /// <param name="vectorSimilarityFunction">function used for vector similarity comparisons</param>
    public static LateInteractionRescorer Create(string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        LateInteractionFloatValuesSource valuesSource = new LateInteractionFloatValuesSource(fieldName, queryVector, vectorSimilarityFunction);
        return new LateInteractionRescorer(valuesSource);
    }

    protected override float Combine(float firstPassScore, bool valuePresent, double sourceValue)
    {
        return valuePresent ? (float)sourceValue : 0F;
    }

    /// <summary>
    /// <para>
    /// Creates a LateInteractionRescorer for provided query vector.
    /// </para>
    /// <para>
    /// Top N results from a first pass query are rescored based on the similarity between <c>queryVector</c> and the multi-vector indexed in <c>fieldName</c>. Falls back to score from the
    /// first pass query if a document does not have a value indexed in <c>fieldName</c>.
    /// </para>
    /// </summary>
    /// <param name="fieldName">the <c>Lucene.document.LateInteractionField</c> used for
    ///     reranking.</param>
    /// <param name="queryVector">query multi-vector to use for similarity comparison</param>
    /// <param name="vectorSimilarityFunction">function used for vector similarity comparisons.</param>
    public static LateInteractionRescorer WithFallbackToFirstPassScore(string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        LateInteractionFloatValuesSource valuesSource = new LateInteractionFloatValuesSource(fieldName, queryVector, vectorSimilarityFunction);
        return new AnonymousLateInteractionRescorer(valuesSource);
    }

    private sealed class AnonymousLateInteractionRescorer : LateInteractionRescorer
    {
        public AnonymousLateInteractionRescorer(LateInteractionFloatValuesSource valuesSource) : base(valuesSource)
        {
        }

        protected override float Combine(float firstPassScore, bool valuePresent, double sourceValue)
        {
            return valuePresent ? (float)sourceValue : firstPassScore;
        }
    }
}
