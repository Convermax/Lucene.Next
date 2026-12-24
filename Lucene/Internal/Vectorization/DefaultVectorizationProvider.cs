using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Default provider returning scalar implementations.
/// </summary>
internal sealed class DefaultVectorizationProvider : VectorizationProvider
{
    private readonly VectorUtilSupport vectorUtilSupport;
    internal DefaultVectorizationProvider()
    {
        vectorUtilSupport = new DefaultVectorUtilSupport();
    }

    public override VectorUtilSupport GetVectorUtilSupport()
    {
        return vectorUtilSupport;
    }

    public override FlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return DefaultFlatVectorScorer.INSTANCE;
    }

    public override FlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return new Lucene99ScalarQuantizedVectorScorer(DefaultFlatVectorScorer.INSTANCE);
    }

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return new PostingDecodingUtil(input);
    }

    public override DocValuesRangeSupport GetDocValuesRangeSupport()
    {
        return DefaultDocValuesRangeSupport.INSTANCE;
    }

    public override DocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport()
    {
        return DefaultDocValuesBulkDecodeSupport.INSTANCE;
    }
}
