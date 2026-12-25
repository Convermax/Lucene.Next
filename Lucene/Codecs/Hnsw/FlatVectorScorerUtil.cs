using Lucene.Internal.Vectorization;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Utilities for <see cref="IFlatVectorsScorer"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FlatVectorScorerUtil
{
    private static readonly VectorizationProvider Impl = VectorizationProvider.GetInstance();
    private FlatVectorScorerUtil()
    {
    }

    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format. Scorers retrieved through this
    /// method may be optimized on certain platforms. Otherwise, a DefaultFlatVectorScorer is returned.
    /// </summary>
    public static IFlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return Impl.GetLucene99FlatVectorsScorer();
    }

    public static IFlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return Impl.GetLucene99ScalarQuantizedVectorsScorer();
    }
}
