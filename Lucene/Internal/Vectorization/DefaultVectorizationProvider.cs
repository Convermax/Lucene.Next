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

    public override IVectorUtilSupport GetVectorUtilSupport()
    {
        return vectorUtilSupport;
    }

    public override IFlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return DefaultFlatVectorScorer.INSTANCE;
    }

    public override IFlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return new Lucene99ScalarQuantizedVectorScorer(DefaultFlatVectorScorer.INSTANCE);
    }

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return new PostingDecodingUtil(input);
    }

    public override IDocValuesRangeSupport GetDocValuesRangeSupport()
    {
        return DefaultDocValuesRangeSupport.INSTANCE;
    }

    public override IDocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport()
    {
        return DefaultDocValuesBulkDecodeSupport.INSTANCE;
    }
}
