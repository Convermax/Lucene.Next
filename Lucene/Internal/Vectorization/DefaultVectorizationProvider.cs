using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Default provider returning scalar implementations.
/// </summary>
internal sealed class DefaultVectorizationProvider : VectorizationProvider
{
    private readonly IVectorUtilSupport vectorUtilSupport;
    internal DefaultVectorizationProvider()
    {
        vectorUtilSupport = new DefaultVectorUtilSupport();
    }

    public override IVectorUtilSupport VectorUtilSupport => vectorUtilSupport;

    public override IFlatVectorsScorer Lucene99FlatVectorsScorer => DefaultFlatVectorScorer.Instance;

    public override IFlatVectorsScorer Lucene99ScalarQuantizedVectorsScorer => new Lucene99ScalarQuantizedVectorScorer(DefaultFlatVectorScorer.Instance);

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return new PostingDecodingUtil(input);
    }

    public override IDocValuesRangeSupport DocValuesRangeSupport => DefaultDocValuesRangeSupport.Instance;

    public override IDocValuesBulkDecodeSupport DocValuesBulkDecodeSupport => DefaultDocValuesBulkDecodeSupport.Instance;
}
