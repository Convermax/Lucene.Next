using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Util.Hnsw;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Compares float vectors where they are in a mapped file. Those of bytes are still copied out of it first.
/// </summary>
internal sealed class Lucene99MemorySegmentFlatVectorsScorer : IFlatVectorsScorer
{
    public static readonly Lucene99MemorySegmentFlatVectorsScorer Instance = new Lucene99MemorySegmentFlatVectorsScorer(DefaultFlatVectorScorer.Instance);
    private readonly IFlatVectorsScorer @delegate;
    private Lucene99MemorySegmentFlatVectorsScorer(IFlatVectorsScorer @delegate)
    {
        this.@delegate = @delegate;
    }

    public IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues)
    {
        return vectorValues.Encoding switch
        {
            VectorEncoding.Float32 => GetFloatScoringSupplier((FloatVectorValues)vectorValues, similarityType),
            _ => @delegate.GetRandomVectorScorerSupplier(similarityType, vectorValues)
        };
    }

    private IRandomVectorScorerSupplier GetFloatScoringSupplier(FloatVectorValues vectorValues, VectorSimilarityFunction similarityType)
    {
        if (vectorValues is IHasIndexSlice sliceableValues && sliceableValues.Slice != null)
        {
            var scorer = Lucene99MemorySegmentFloatVectorScorerSupplier.Create(similarityType, sliceableValues.Slice, vectorValues);
            if (scorer != null)
            {
                return scorer;
            }
        }

        return @delegate.GetRandomVectorScorerSupplier(similarityType, vectorValues);
    }

    public IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, float[] target)
    {
        IFlatVectorsScorer.CheckDimensions(target.Length, vectorValues.Dimension);
        if (vectorValues is FloatVectorValues fvv && fvv is IHasIndexSlice floatVectorValues && floatVectorValues.Slice != null)
        {
            var scorer = Lucene99MemorySegmentFloatVectorScorer.Create(similarityType, floatVectorValues.Slice, fvv, target);
            if (scorer != null)
            {
                return scorer;
            }
        }

        return @delegate.GetRandomVectorScorer(similarityType, vectorValues, target);
    }

    public IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, short[] target)
    {
        return @delegate.GetRandomVectorScorer(similarityType, vectorValues, target);
    }

    public IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, byte[] queryVector)
    {
        return @delegate.GetRandomVectorScorer(similarityType, vectorValues, queryVector);
    }

    public override string ToString()
    {
        return "Lucene99MemorySegmentFlatVectorsScorer()";
    }
}
