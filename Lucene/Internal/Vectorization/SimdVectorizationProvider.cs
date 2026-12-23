using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

internal sealed class SimdVectorizationProvider : VectorizationProvider
{
    private readonly VectorUtilSupport vectorUtilSupport = new SimdVectorUtilSupport();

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
        return new SimdPostingDecodingUtil(input);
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
