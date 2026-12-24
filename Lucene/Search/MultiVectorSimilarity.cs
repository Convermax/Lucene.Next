using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Computes similarity between two multi-vectors using provided <see cref="VectorSimilarityFunction"/>
/// </para>
/// <para>
/// Provided multi-vectors can have varying number of composing token vectors, but their token
/// vectors should have the same dimension.
/// </para>
/// </summary>
/// <param name="outer">a multi-vector</param>
/// <param name="inner">another multi-vector</param>
/// <returns>similarity score between two multi-vectors</returns>
public delegate
    float MultiVectorSimilarity(float[][] outer, float[][] inner, VectorSimilarityFunction vectorSimilarityFunction);
