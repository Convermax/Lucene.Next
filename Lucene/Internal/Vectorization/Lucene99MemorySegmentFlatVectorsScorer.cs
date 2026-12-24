using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Internal.Vectorization;

public class Lucene99MemorySegmentFlatVectorsScorer : FlatVectorsScorer
{
    public static readonly Lucene99MemorySegmentFlatVectorsScorer INSTANCE = new Lucene99MemorySegmentFlatVectorsScorer(DefaultFlatVectorScorer.INSTANCE);
    private readonly FlatVectorsScorer @delegate;
    private Lucene99MemorySegmentFlatVectorsScorer(FlatVectorsScorer @delegate)
    {
        this.@delegate = @delegate;
    }

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues)
    {
        return vectorValues.GetEncoding() switch
        {
            FLOAT32 => GetFloatScoringSupplier((FloatVectorValues)(vectorValues), similarityType),
            BYTE => GetByteScorerSupplier((ByteVectorValues)(vectorValues), similarityType)
        };
    }

    private RandomVectorScorerSupplier GetFloatScoringSupplier(FloatVectorValues vectorValues, VectorSimilarityFunction similarityType)
    {
        if (vectorValues is HasIndexSlice sliceableValues && sliceableValues.GetSlice() != null)
        {
            var scorer = Lucene99MemorySegmentFloatVectorScorerSupplier.Create(similarityType, sliceableValues.GetSlice(), vectorValues);
            if (scorer.IsPresent())
            {
                return scorer.Get();
            }
        }

        return @delegate.GetRandomVectorScorerSupplier(similarityType, vectorValues);
    }

    private RandomVectorScorerSupplier GetByteScorerSupplier(ByteVectorValues vectorValues, VectorSimilarityFunction similarityType)
    {
        // a quantized values here is a wrapping or delegation issue
        if (!(!(vectorValues is BaseQuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisBaseQuantizedByteVectorValues)");
        if (!(!(vectorValues is QuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisQuantizedByteVectorValues)");
        // currently only supports binary vectors
        if (vectorValues is ByteVectorValues bvv && bvv is HasIndexSlice byteVectorValues && byteVectorValues.GetSlice() != null)
        {
            var scorer = Lucene99MemorySegmentByteVectorScorerSupplier.Create(similarityType, byteVectorValues.GetSlice(), vectorValues);
            if (scorer.IsPresent())
            {
                return scorer.Get();
            }
        }

        return @delegate.GetRandomVectorScorerSupplier(similarityType, vectorValues);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, float[] target)
    {
        FlatVectorsScorer.CheckDimensions(target.Length, vectorValues.Dimension());
        if (vectorValues is FloatVectorValues fvv && fvv is HasIndexSlice floatVectorValues && floatVectorValues.GetSlice() != null)
        {
            var scorer = Lucene99MemorySegmentFloatVectorScorer.Create(similarityType, floatVectorValues.GetSlice(), fvv, target);
            if (scorer.IsPresent())
            {
                return scorer.Get();
            }
        }

        return @delegate.GetRandomVectorScorer(similarityType, vectorValues, target);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, byte[] queryVector)
    {
        FlatVectorsScorer.CheckDimensions(queryVector.Length, vectorValues.Dimension());
        // a quantized values here is a wrapping or delegation issue
        if (!(!(vectorValues is QuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisQuantizedByteVectorValues)");
        if (!(!(vectorValues is BaseQuantizedByteVectorValues)))
            throw new InvalidOperationException("!(vectorValuesisBaseQuantizedByteVectorValues)");
        if (vectorValues is ByteVectorValues bvv && bvv is HasIndexSlice byteVectorValues && byteVectorValues.GetSlice() != null)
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
