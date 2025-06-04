using static Lucene.Util.Quantization.TestScalarQuantizer;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Util.Quantization;
public class TestScalarQuantizedVectorSimilarity : LuceneTestCase
{
    public virtual void TestNonZeroScores()
    {
        byte[][] quantized = new byte[2][].Init(32);
        foreach (VectorSimilarityFunction similarityFunction in Enum.GetValues<VectorSimilarityFunction>())
        {
            float multiplier = Random().NextFloat();
            if (Random().NextBoolean())
            {
                multiplier = -multiplier;
            }

            foreach (byte bits in new byte[]
            {
                4,
                7,
                8
            }

            )
            {
                ScalarQuantizedVectorSimilarity quantizedSimilarity = ScalarQuantizedVectorSimilarity.FromVectorSimilarity(similarityFunction, multiplier, bits);
                float negativeOffsetA = -(Random().NextFloat() * (Random().NextInt(10) + 1));
                float negativeOffsetB = -(Random().NextFloat() * (Random().NextInt(10) + 1));
                float score = quantizedSimilarity.Score(quantized[0], negativeOffsetA, quantized[1], negativeOffsetB);
                AssertTrue(score >= 0);
            }
        }
    }

    public virtual void TestToEuclidean()
    {
        int dims = 128;
        int numVecs = 100;
        float[][] floats = RandomFloats(numVecs, dims);
        foreach (float confidenceInterval in new float[]
        {
            0.9F,
            0.95F,
            0.99F,
            (1 - 1F / (dims + 1)),
            1F
        }

        )
        {
            float error = Math.Max((100 - confidenceInterval) * 0.01F, 0.01F);
            FloatVectorValues floatVectorValues = FromFloats(floats);
            ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectors(floatVectorValues, confidenceInterval, numVecs, (byte)(7));
            byte[][] quantized = new byte[floats.Length][];
            float[] offsets = QuantizeVectors(scalarQuantizer, floats, quantized, VectorSimilarityFunction.EUCLIDEAN);
            float[] query = ArrayUtil.CopyOfSubArray(floats[0], 0, dims);
            ScalarQuantizedVectorSimilarity quantizedSimilarity = ScalarQuantizedVectorSimilarity.FromVectorSimilarity(VectorSimilarityFunction.EUCLIDEAN, scalarQuantizer.GetConstantMultiplier(), scalarQuantizer.GetBits());
            AssertQuantizedScores(floats, quantized, offsets, query, error, VectorSimilarityFunction.EUCLIDEAN, quantizedSimilarity, scalarQuantizer);
        }
    }

    public virtual void TestToCosine()
    {
        int dims = 128;
        int numVecs = 100;
        float[][] floats = RandomFloats(numVecs, dims);
        foreach (float confidenceInterval in new float[]
        {
            0.9F,
            0.95F,
            0.99F,
            (1 - 1F / (dims + 1)),
            1F
        }

        )
        {
            float error = Math.Max((100 - confidenceInterval) * 0.01F, 0.01F);
            FloatVectorValues floatVectorValues = FromFloatsNormalized(floats, null);
            ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectors(floatVectorValues, confidenceInterval, numVecs, (byte)(7));
            byte[][] quantized = new byte[floats.Length][];
            float[] offsets = QuantizeVectorsNormalized(scalarQuantizer, floats, quantized, VectorSimilarityFunction.COSINE);
            float[] query = ArrayUtil.CopyOfSubArray(floats[0], 0, dims);
            VectorUtil.L2normalize(query);
            ScalarQuantizedVectorSimilarity quantizedSimilarity = ScalarQuantizedVectorSimilarity.FromVectorSimilarity(VectorSimilarityFunction.COSINE, scalarQuantizer.GetConstantMultiplier(), scalarQuantizer.GetBits());
            AssertQuantizedScores(floats, quantized, offsets, query, error, VectorSimilarityFunction.COSINE, quantizedSimilarity, scalarQuantizer);
        }
    }

    public virtual void TestToDotProduct()
    {
        int dims = 128;
        int numVecs = 100;
        float[][] floats = RandomFloats(numVecs, dims);
        foreach (float[] fs in floats)
        {
            VectorUtil.L2normalize(fs);
        }

        foreach (float confidenceInterval in new float[]
        {
            0.9F,
            0.95F,
            0.99F,
            (1 - 1F / (dims + 1)),
            1F
        }

        )
        {
            float error = Math.Max((100 - confidenceInterval) * 0.01F, 0.01F);
            FloatVectorValues floatVectorValues = FromFloats(floats);
            ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectors(floatVectorValues, confidenceInterval, numVecs, (byte)(7));
            byte[][] quantized = new byte[floats.Length][];
            float[] offsets = QuantizeVectors(scalarQuantizer, floats, quantized, VectorSimilarityFunction.DOT_PRODUCT);
            float[] query = RandomFloatArray(dims);
            VectorUtil.L2normalize(query);
            ScalarQuantizedVectorSimilarity quantizedSimilarity = ScalarQuantizedVectorSimilarity.FromVectorSimilarity(VectorSimilarityFunction.DOT_PRODUCT, scalarQuantizer.GetConstantMultiplier(), scalarQuantizer.GetBits());
            AssertQuantizedScores(floats, quantized, offsets, query, error, VectorSimilarityFunction.DOT_PRODUCT, quantizedSimilarity, scalarQuantizer);
        }
    }

    public virtual void TestToMaxInnerProduct()
    {
        int dims = 128;
        int numVecs = 100;
        float[][] floats = RandomFloats(numVecs, dims);
        foreach (float confidenceInterval in new float[]
        {
            0.9F,
            0.95F,
            0.99F,
            (1 - 1F / (dims + 1)),
            1F
        }

        )
        {
            float error = Math.Max((100 - confidenceInterval) * 0.5F, 0.5F);
            FloatVectorValues floatVectorValues = FromFloats(floats);
            ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectors(floatVectorValues, confidenceInterval, numVecs, (byte)(7));
            byte[][] quantized = new byte[floats.Length][];
            float[] offsets = QuantizeVectors(scalarQuantizer, floats, quantized, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
            float[] query = RandomFloatArray(dims);
            ScalarQuantizedVectorSimilarity quantizedSimilarity = ScalarQuantizedVectorSimilarity.FromVectorSimilarity(VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT, scalarQuantizer.GetConstantMultiplier(), scalarQuantizer.GetBits());
            AssertQuantizedScores(floats, quantized, offsets, query, error, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT, quantizedSimilarity, scalarQuantizer);
        }
    }

    private void AssertQuantizedScores(float[][] floats, byte[][] quantized, float[] storedOffsets, float[] query, float error, VectorSimilarityFunction similarityFunction, ScalarQuantizedVectorSimilarity quantizedSimilarity, ScalarQuantizer scalarQuantizer)
    {
        for (int i = 0; i < floats.Length; i++)
        {
            float storedOffset = storedOffsets[i];
            byte[] quantizedQuery = new byte[query.Length];
            float queryOffset = scalarQuantizer.Quantize(query, quantizedQuery, similarityFunction);
            float original = similarityFunction.Compare(query, floats[i]);
            float quantizedScore = quantizedSimilarity.Score(quantizedQuery, queryOffset, quantized[i], storedOffset);
            AssertEquals("Not within acceptable error [" + error + "]", original, quantizedScore, error);
        }
    }

    private static float[] QuantizeVectors(ScalarQuantizer scalarQuantizer, float[][] floats, byte[][] quantized, VectorSimilarityFunction similarityFunction)
    {
        int i = 0;
        float[] offsets = new float[floats.Length];
        foreach (float[] v in floats)
        {
            quantized[i] = new byte[v.Length];
            offsets[i] = scalarQuantizer.Quantize(v, quantized[i], similarityFunction);
            ++i;
        }

        return offsets;
    }

    private static float[] QuantizeVectorsNormalized(ScalarQuantizer scalarQuantizer, float[][] floats, byte[][] quantized, VectorSimilarityFunction similarityFunction)
    {
        int i = 0;
        float[] offsets = new float[floats.Length];
        foreach (float[] f in floats)
        {
            float[] v = ArrayUtil.CopyArray(f);
            VectorUtil.L2normalize(v);
            quantized[i] = new byte[v.Length];
            offsets[i] = scalarQuantizer.Quantize(v, quantized[i], similarityFunction);
            ++i;
        }

        return offsets;
    }

    private static FloatVectorValues FromFloatsNormalized(float[][] floats, HashSet<int> deletedVectors)
    {
        return new AnonymousTestSimpleFloatVectorValues(floats, deletedVectors);
    }

    private sealed class AnonymousTestSimpleFloatVectorValues : TestScalarQuantizer.TestSimpleFloatVectorValues
    {
        public AnonymousTestSimpleFloatVectorValues(float[][] values, HashSet<int> deletedVectors) : base(values, deletedVectors)
        {
        }

        public override float[] VectorValue(int ord)
        {
            float[] v = ArrayUtil.CopyArray(floats[ordToDoc[ord]]);
            VectorUtil.L2normalize(v);
            return v;
        }
    }
}