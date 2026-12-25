using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

internal sealed class SimdVectorizationProvider : VectorizationProvider
{
    private readonly IVectorUtilSupport vectorUtilSupport = new SimdVectorUtilSupport();

    public override IVectorUtilSupport GetVectorUtilSupport()
    {
        return vectorUtilSupport;
    }

    public override IFlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return DefaultFlatVectorScorer.Instance;
    }

    public override IFlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return new Lucene99ScalarQuantizedVectorScorer(DefaultFlatVectorScorer.Instance);
    }

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return new SimdPostingDecodingUtil(input);
    }

    public override IDocValuesRangeSupport GetDocValuesRangeSupport()
    {
        return SimdDocValuesRangeSupport.Instance;
    }

    public override IDocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport()
    {
        return SimdDocValuesBulkDecodeSupport.Instance;
    }
}
