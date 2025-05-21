using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util.Hnsw;
using Org.Apache.Lucene.Util.Quantization;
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

namespace Org.Apache.Lucene.Internal.Vectorization;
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
        // a quantized values here is a wrapping or delegation issue
        if (!(!(vectorValues is QuantizedByteVectorValues)))
            Debug.Fail("!(vectorValuesisQuantizedByteVectorValues)");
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
        // currently only supports binary vectors, so always delegate
        return @delegate.GetRandomVectorScorer(similarityType, vectorValues, target);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityType, KnnVectorValues vectorValues, byte[] queryVector)
    {
        CheckDimensions(queryVector.Length, vectorValues.Dimension());
        // a quantized values here is a wrapping or delegation issue
        if (!(!(vectorValues is QuantizedByteVectorValues)))
            Debug.Fail("!(vectorValuesisQuantizedByteVectorValues)");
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

    internal static void CheckDimensions(int queryLen, int fieldLen)
    {
        if (queryLen != fieldLen)
        {
            throw new ArgumentException("vector query dimension: " + queryLen + " differs from field dimension: " + fieldLen);
        }
    }

    public override string ToString()
    {
        return "Lucene99MemorySegmentFlatVectorsScorer()";
    }
}