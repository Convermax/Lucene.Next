using Lucene.Internal.Vectorization;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Utilities for <see cref="FlatVectorsScorer"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FlatVectorScorerUtil
{
    private static readonly VectorizationProvider IMPL = VectorizationProvider.GetInstance();
    private FlatVectorScorerUtil()
    {
    }

    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format. Scorers retrieved through this
    /// method may be optimized on certain platforms. Otherwise, a DefaultFlatVectorScorer is returned.
    /// </summary>
    public static FlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return IMPL.GetLucene99FlatVectorsScorer();
    }

    public static FlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return IMPL.GetLucene99ScalarQuantizedVectorsScorer();
    }
}
