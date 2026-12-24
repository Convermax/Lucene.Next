using Lucene.Index;

namespace Lucene.Search;
public delegate
    /// <summary>
    /// Computes similarity between two multi-vectors using provided {@link VectorSimilarityFunction}
    /// 
    /// <p>Provided multi-vectors can have varying number of composing token vectors, but their token
    /// vectors should have the same dimension.
    /// </summary>
    /// <param name = "outer">a multi-vector</param>
    /// <param name = "inner">another multi-vector</param>
    /// <returns>similarity score between two multi-vectors</returns>
    float MultiVectorSimilarity(float[][] outer, float[][] inner, VectorSimilarityFunction vectorSimilarityFunction);
