using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

internal sealed class SimdVectorizationProvider : VectorizationProvider
{
    private readonly IVectorUtilSupport vectorUtilSupport = new SimdVectorUtilSupport();

    public override IVectorUtilSupport VectorUtilSupport => vectorUtilSupport;

    public override IFlatVectorsScorer Lucene99FlatVectorsScorer => Lucene99MemorySegmentFlatVectorsScorer.Instance;

    public override IFlatVectorsScorer Lucene99ScalarQuantizedVectorsScorer => new Lucene99ScalarQuantizedVectorScorer(Lucene99MemorySegmentFlatVectorsScorer.Instance);

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return new SimdPostingDecodingUtil(input);
    }

    public override IDocValuesRangeSupport DocValuesRangeSupport => SimdDocValuesRangeSupport.Instance;

    public override IDocValuesBulkDecodeSupport DocValuesBulkDecodeSupport => SimdDocValuesBulkDecodeSupport.Instance;
}
