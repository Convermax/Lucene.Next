using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;

namespace Lucene.Internal.Vectorization;

public class Lucene99MemorySegmentFlatVectorsScorer : IFlatVectorsScorer
{
    public static readonly Lucene99MemorySegmentFlatVectorsScorer Instance = new Lucene99MemorySegmentFlatVectorsScorer(DefaultFlatVectorScorer.Instance);
    private readonly IFlatVectorsScorer @delegate;
    private Lucene99MemorySegmentFlatVectorsScorer(IFlatVectorsScorer @delegate)
    {
        this.@delegate = @delegate;
    }

    public virtual IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues)
    {
        return vectorValues.GetEncoding() switch
        {
            FLOAT32 => GetFloatScoringSupplier((FloatVectorValues)(vectorValues), similarityType),
            BYTE => GetByteScorerSupplier((ByteVectorValues)(vectorValues), similarityType)
        };
    }

    private IRandomVectorScorerSupplier GetFloatScoringSupplier(FloatVectorValues vectorValues, VectorSimilarityFunction similarityType)
    {
        if (vectorValues is IHasIndexSlice sliceableValues && sliceableValues.GetSlice() != null)
        {
            var scorer = Lucene99MemorySegmentFloatVectorScorerSupplier.Create(similarityType, sliceableValues.GetSlice(), vectorValues);
            if (scorer.IsPresent())
            {
                return scorer.Get();
            }
        }

        return @delegate.GetRandomVectorScorerSupplier(similarityType, vectorValues);
    }

    private IRandomVectorScorerSupplier GetByteScorerSupplier(ByteVectorValues vectorValues, VectorSimilarityFunction similarityType)
    {
        // a quantized values here is a wrapping or delegation issue
        if (!(!(vectorValues is BaseQuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisBaseQuantizedByteVectorValues)");
        if (!(!(vectorValues is QuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisQuantizedByteVectorValues)");
        // currently only supports binary vectors
        if (vectorValues is ByteVectorValues bvv && bvv is IHasIndexSlice byteVectorValues && byteVectorValues.GetSlice() != null)
        {
            var scorer = Lucene99MemorySegmentByteVectorScorerSupplier.Create(similarityType, byteVectorValues.GetSlice(), vectorValues);
            if (scorer.IsPresent())
            {
                return scorer.Get();
            }
        }

        return @delegate.GetRandomVectorScorerSupplier(similarityType, vectorValues);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, float[] target)
    {
        IFlatVectorsScorer.CheckDimensions(target.Length, vectorValues.Dimension());
        if (vectorValues is FloatVectorValues fvv && fvv is IHasIndexSlice floatVectorValues && floatVectorValues.GetSlice() != null)
        {
            var scorer = Lucene99MemorySegmentFloatVectorScorer.Create(similarityType, floatVectorValues.GetSlice(), fvv, target);
            if (scorer.IsPresent())
            {
                return scorer.Get();
            }
        }

        return @delegate.GetRandomVectorScorer(similarityType, vectorValues, target);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, byte[] queryVector)
    {
        IFlatVectorsScorer.CheckDimensions(queryVector.Length, vectorValues.Dimension());
        // a quantized values here is a wrapping or delegation issue
        if (!(!(vectorValues is QuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisQuantizedByteVectorValues)");
        if (!(!(vectorValues is BaseQuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisBaseQuantizedByteVectorValues)");
        if (vectorValues is ByteVectorValues bvv && bvv is IHasIndexSlice byteVectorValues && byteVectorValues.GetSlice() != null)
        {
            var scorer = Lucene99MemorySegmentByteVectorScorer.Create(similarityType, byteVectorValues.GetSlice(), vectorValues, queryVector);
            if (scorer.IsPresent())
            {
                return scorer.Get();
            }
        }

        return @delegate.GetRandomVectorScorer(similarityType, vectorValues, queryVector);
    }

    public override string ToString()
    {
        return "Lucene99MemorySegmentFlatVectorsScorer()";
    }
}
