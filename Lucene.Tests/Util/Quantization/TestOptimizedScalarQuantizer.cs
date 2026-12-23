using static Lucene.Util.Quantization.OptimizedScalarQuantizer;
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
public class TestOptimizedScalarQuantizer : LuceneTestCase
{
    internal static readonly byte[] ALL_BITS = new byte[]
    {
        1,
        2,
        3,
        4,
        5,
        6,
        7,
        8
    };
    public virtual void TestQuantizationQuality()
    {
        int dims = 16;
        int numVectors = 32;
        float[][] vectors = new float[numVectors][];
        float[] centroid = new float[dims];
        for (int i = 0; i < numVectors; ++i)
        {
            vectors[i] = new float[dims];
            for (int j = 0; j < dims; ++j)
            {
                vectors[i][j] = RandomFloat();
                centroid[j] += vectors[i][j];
            }
        }

        for (int j = 0; j < dims; ++j)
        {
            centroid[j] /= numVectors;
        }

        // similarity doesn't matter for this test
        OptimizedScalarQuantizer osq = new OptimizedScalarQuantizer(VectorSimilarityFunction.DOT_PRODUCT);
        float[] scratch = new float[dims];
        foreach (byte bit in ALL_BITS)
        {
            float eps = (1F / (float)((1 << (bit))));
            byte[] destination = new byte[dims];
            for (int i = 0; i < numVectors; ++i)
            {
                Array.Copy(vectors[i], 0, scratch, 0, dims);
                OptimizedScalarQuantizer.QuantizationResult result = osq.ScalarQuantize(scratch, destination, bit, centroid);
                AssertValidResults(result);
                AssertValidQuantizedRange(destination, bit);
                float[] dequantized = new float[dims];
                DeQuantize(destination, dequantized, bit, result.lowerInterval, result.upperInterval, centroid);
                float mae = 0;
                for (int k = 0; k < dims; ++k)
                {
                    mae += Math.Abs(dequantized[k] - vectors[i][k]);
                }

                mae /= dims;
                AssertTrue("bits: " + bit + " mae: " + mae + " > eps: " + eps, mae <= eps);
            }
        }
    }

    public virtual void TestDeQuantizeFloat16MatchesFloat()
    {
        int dims = 16;
        int numVectors = 32;
        float[][] vectors = new float[numVectors][];
        float[] centroid = new float[dims];
        for (int i = 0; i < numVectors; ++i)
        {
            vectors[i] = new float[dims];
            for (int j = 0; j < dims; ++j)
            {
                vectors[i][j] = RandomFloat();
                centroid[j] += vectors[i][j];
            }
        }

        for (int j = 0; j < dims; ++j)
        {
            centroid[j] /= numVectors;
        }

        OptimizedScalarQuantizer osq = new OptimizedScalarQuantizer(VectorSimilarityFunction.DOT_PRODUCT);
        float[] scratch = new float[dims];
        foreach (byte bit in ALL_BITS)
        {
            byte[] destination = new byte[dims];
            for (int i = 0; i < numVectors; ++i)
            {
                Array.Copy(vectors[i], 0, scratch, 0, dims);
                OptimizedScalarQuantizer.QuantizationResult result = osq.ScalarQuantize(scratch, destination, bit, centroid);
                float[] floatDeq = new float[dims];
                DeQuantize(destination, floatDeq, bit, result.lowerInterval, result.upperInterval, centroid);
                short[] shortDeq = new short[dims];
                DeQuantize(destination, shortDeq, bit, result.lowerInterval, result.upperInterval, centroid);
                // The short (fp16) overload must equal the float overload rounded to fp16, component-wise.
                for (int k = 0; k < dims; ++k)
                {
                    AssertEquals(FloatUtils.FloatToFloat16(floatDeq[k]), shortDeq[k]);
                }
            }
        }
    }

    public virtual void TestAbusiveEdgeCases()
    {
        // large zero array
        foreach (VectorSimilarityFunction vectorSimilarityFunction in Enum.GetValues<VectorSimilarityFunction>())
        {
            if (vectorSimilarityFunction == VectorSimilarityFunction.COSINE)
            {
                continue;
            }

            float[] vector = new float[4096];
            float[] centroid = new float[4096];
            OptimizedScalarQuantizer osq = new OptimizedScalarQuantizer(vectorSimilarityFunction);
            byte[][] destinations = new byte[MINIMUM_MSE_GRID.Length][];
            for (int i = 0; i < destinations.Length; i++)
            {
                destinations[i] = new byte[4096];
            }

            OptimizedScalarQuantizer.QuantizationResult[] results = osq.MultiScalarQuantize(vector, destinations, ALL_BITS, centroid);
            AssertEquals(MINIMUM_MSE_GRID.Length, results.Length);
            AssertValidResults(results);
            foreach (byte[] dest in destinations)
            {
                AssertArrayEquals(new byte[4096], dest);
            }

            byte[] destination = new byte[4096];
            foreach (byte bit in ALL_BITS)
            {
                OptimizedScalarQuantizer.QuantizationResult result = osq.ScalarQuantize(vector, destination, bit, centroid);
                AssertValidResults(result);
                AssertArrayEquals(new byte[4096], destination);
            }
        }

        // single value array
        foreach (VectorSimilarityFunction vectorSimilarityFunction in Enum.GetValues<VectorSimilarityFunction>())
        {
            float[] vector = new float[]
            {
                RandomFloat()
            };
            float[] centroid = new float[]
            {
                RandomFloat()
            };
            if (vectorSimilarityFunction == VectorSimilarityFunction.COSINE)
            {
                VectorUtil.L2normalize(vector);
                VectorUtil.L2normalize(centroid);
            }

            OptimizedScalarQuantizer osq = new OptimizedScalarQuantizer(vectorSimilarityFunction);
            byte[][] destinations = new byte[MINIMUM_MSE_GRID.Length][];
            for (int i = 0; i < destinations.Length; i++)
            {
                destinations[i] = new byte[1];
            }
            OptimizedScalarQuantizer.QuantizationResult[] results = osq.MultiScalarQuantize(vector, destinations, ALL_BITS, centroid);
            AssertEquals(MINIMUM_MSE_GRID.Length, results.Length);
            AssertValidResults(results);
            for (int i = 0; i < ALL_BITS.Length; i++)
            {
                AssertValidQuantizedRange(destinations[i], ALL_BITS[i]);
            }

            foreach (byte bit in ALL_BITS)
            {
                vector = new float[]
                {
                    RandomFloat()
                };
                centroid = new float[]
                {
                    RandomFloat()
                };
                if (vectorSimilarityFunction == VectorSimilarityFunction.COSINE)
                {
                    VectorUtil.L2normalize(vector);
                    VectorUtil.L2normalize(centroid);
                }

                byte[] destination = new byte[1];
                OptimizedScalarQuantizer.QuantizationResult result = osq.ScalarQuantize(vector, destination, bit, centroid);
                AssertValidResults(result);
                AssertValidQuantizedRange(destination, bit);
            }
        }
    }

    public virtual void TestMathematicalConsistency()
    {
        int dims = RandomIntBetween(1, 4096);
        float[] vector = new float[dims];
        for (int i = 0; i < dims; ++i)
        {
            vector[i] = RandomFloat();
        }

        float[] centroid = new float[dims];
        for (int i = 0; i < dims; ++i)
        {
            centroid[i] = RandomFloat();
        }

        float[] copy = new float[dims];
        foreach (VectorSimilarityFunction vectorSimilarityFunction in Enum.GetValues<VectorSimilarityFunction>())
        {
            // copy the vector to avoid modifying it
            Array.Copy(vector, 0, copy, 0, dims);
            if (vectorSimilarityFunction == VectorSimilarityFunction.COSINE)
            {
                VectorUtil.L2normalize(copy);
                VectorUtil.L2normalize(centroid);
            }

            OptimizedScalarQuantizer osq = new OptimizedScalarQuantizer(vectorSimilarityFunction);
            byte[][] destinations = new byte[MINIMUM_MSE_GRID.Length][];
            for (int i = 0; i < destinations.Length; i++)
            {
                destinations[i] = new byte[dims];
            }
            OptimizedScalarQuantizer.QuantizationResult[] results = osq.MultiScalarQuantize(copy, destinations, ALL_BITS, centroid);
            AssertEquals(MINIMUM_MSE_GRID.Length, results.Length);
            AssertValidResults(results);
            for (int i = 0; i < ALL_BITS.Length; i++)
            {
                AssertValidQuantizedRange(destinations[i], ALL_BITS[i]);
            }

            foreach (byte bit in ALL_BITS)
            {
                byte[] destination = new byte[dims];
                Array.Copy(vector, 0, copy, 0, dims);
                if (vectorSimilarityFunction == VectorSimilarityFunction.COSINE)
                {
                    VectorUtil.L2normalize(copy);
                    VectorUtil.L2normalize(centroid);
                }

                OptimizedScalarQuantizer.QuantizationResult result = osq.ScalarQuantize(copy, destination, bit, centroid);
                AssertValidResults(result);
                AssertValidQuantizedRange(destination, bit);
            }
        }
    }

    /// <summary>
    /// Verifies that {@code multiScalarQuantize} matches independent {@code scalarQuantize} calls at
    /// both bit widths. The merge path depends on byte-identical index-side and query-side records.
    /// </summary>
    public virtual void TestMultiScalarQuantizeMatchesScalarQuantize()
    {
        byte[][] bitPairs = new byte[][] { new byte[] { 1, 4 }, new byte[] { 2, 4 }, new byte[] { 4, 8 } };
        for (int trial = 0; trial < 25; trial++)
        {
            int dims = RandomIntBetween(1, 1024);
            float[] vector = new float[dims];
            float[] centroid = new float[dims];
            for (int i = 0; i < dims; ++i)
            {
                vector[i] = RandomFloat();
                centroid[i] = RandomFloat();
            }

            foreach (VectorSimilarityFunction similarityFunction in Enum.GetValues<VectorSimilarityFunction>())
            {
                float[] scratch = new float[dims];
                Array.Copy(vector, 0, scratch, 0, dims);
                float[] centroidCopy = new float[dims];
                Array.Copy(centroid, 0, centroidCopy, 0, dims);
                if (similarityFunction == VectorSimilarityFunction.COSINE)
                {
                    VectorUtil.L2normalize(scratch);
                    VectorUtil.L2normalize(centroidCopy);
                }

                OptimizedScalarQuantizer osq = new OptimizedScalarQuantizer(similarityFunction);
                foreach (byte[] bits in bitPairs)
                {
                    byte[] multiLow = new byte[dims];
                    byte[] multiHigh = new byte[dims];
                    OptimizedScalarQuantizer.QuantizationResult[] multi = osq.MultiScalarQuantize(((float[]) scratch.Clone()), new byte[][] { multiLow, multiHigh }, bits, centroidCopy);
                    byte[] singleLow = new byte[dims];
                    byte[] singleHigh = new byte[dims];
                    // each single-width call gets its own copy: both center the vector in place
                    OptimizedScalarQuantizer.QuantizationResult low = osq.ScalarQuantize(((float[]) scratch.Clone()), singleLow, bits[0], centroidCopy);
                    OptimizedScalarQuantizer.QuantizationResult high = osq.ScalarQuantize(((float[]) scratch.Clone()), singleHigh, bits[1], centroidCopy);
                    string where = similarityFunction + " dims=" + dims + " bits=" + bits[0] + "/" + bits[1];
                    AssertArrayEquals(where, singleLow, multiLow);
                    AssertArrayEquals(where, singleHigh, multiHigh);
                    AssertIdenticalResults(where, low, multi[0]);
                    AssertIdenticalResults(where, high, multi[1]);
                }
            }
        }
    }

    private static void AssertIdenticalResults(string where, OptimizedScalarQuantizer.QuantizationResult expected, OptimizedScalarQuantizer.QuantizationResult actual)
    {
        AssertEquals(where + " lowerInterval", FloatUtils.FloatToRawIntBits(expected.lowerInterval), FloatUtils.FloatToRawIntBits(actual.lowerInterval));
        AssertEquals(where + " upperInterval", FloatUtils.FloatToRawIntBits(expected.upperInterval), FloatUtils.FloatToRawIntBits(actual.upperInterval));
        AssertEquals(where + " additionalCorrection", FloatUtils.FloatToRawIntBits(expected.additionalCorrection), FloatUtils.FloatToRawIntBits(actual.additionalCorrection));
        AssertEquals(where + " quantizedComponentSum", expected.quantizedComponentSum, actual.quantizedComponentSum);
    }

    public virtual void TestUnpackBinary()
    {
        int dim = RandomIntBetween(1, 4096);
        QuantizedByteVectorValues.ScalarEncoding encoding = QuantizedByteVectorValues.ScalarEncoding.SINGLE_BIT_QUERY_NIBBLE;
        byte[] scratch = new byte[encoding.GetDiscreteDimensions(dim)];
        for (int i = 0; i < scratch.Length; i++)
        {
            scratch[i] = RandomBoolean() ? (byte)(1) : (byte)(0);
        }

        byte[] packed = new byte[encoding.GetDocPackedLength(scratch.Length)];
        byte[] unpacked = new byte[scratch.Length];
        PackAsBinary(scratch, packed);
        UnpackBinary(packed, unpacked);
        AssertArrayEquals(scratch, unpacked);
    }

    public virtual void TestPackTransposeDibit()
    {
        int dim = RandomIntBetween(1, 4096);
        QuantizedByteVectorValues.ScalarEncoding encoding = QuantizedByteVectorValues.ScalarEncoding.DIBIT_QUERY_NIBBLE;
        byte[] scratch = new byte[encoding.GetDiscreteDimensions(dim)];
        for (int i = 0; i < scratch.Length; i++)
        {
            scratch[i] = (byte)(RandomIntBetween(0, 3));
        }

        byte[] packed = new byte[encoding.GetDocPackedLength(scratch.Length)];
        byte[] unpacked = new byte[scratch.Length];
        OptimizedScalarQuantizer.TransposeDibit(scratch, packed);
        OptimizedScalarQuantizer.UntransposeDibit(packed, unpacked);
        AssertArrayEquals(scratch, unpacked);
    }

    internal static void AssertValidQuantizedRange(byte[] quantized, byte bits)
    {
        foreach (byte b in quantized)
        {
            if (bits < 8)
            {
                AssertTrue(b >= 0);
            }

            AssertTrue(b < 1 << bits);
        }
    }

    internal static void AssertValidResults(params OptimizedScalarQuantizer.QuantizationResult[] results)
    {
        foreach (OptimizedScalarQuantizer.QuantizationResult result in results)
        {
            AssertTrue(Float.IsFinite(result.lowerInterval));
            AssertTrue(Float.IsFinite(result.upperInterval));
            AssertTrue(result.lowerInterval <= result.upperInterval);
            AssertTrue(Float.IsFinite(result.additionalCorrection));
            AssertTrue(result.quantizedComponentSum >= 0);
        }
    }
}