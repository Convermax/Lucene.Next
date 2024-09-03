using static Org.Apache.Lucene.Util.Quantization.ScalarQuantizer;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Quantization;
public class TestScalarQuantizer : LuceneTestCase
{
    public virtual void TestTinyVectors()
    {
        foreach (VectorSimilarityFunction function in VectorSimilarityFunction.Values())
        {
            int dims = Random().NextInt(9) + 1;
            int numVecs = Random().NextInt(9) + 10;
            float[][] floats = RandomFloats(numVecs, dims);
            foreach (byte bits in new byte[]
            {
                4,
                7
            }

            )
            {
                FloatVectorValues floatVectorValues = FromFloats(floats);
                ScalarQuantizer scalarQuantizer = Random().NextBoolean() ? ScalarQuantizer.FromVectors(floatVectorValues, 0.9F, numVecs, bits) : ScalarQuantizer.FromVectorsAutoInterval(floatVectorValues, function, numVecs, bits);
                // tiny
                AssertNotNull(scalarQuantizer);
            }
        }
    }

    public virtual void TestNanAndInfValueFailure()
    {
        foreach (VectorSimilarityFunction function in VectorSimilarityFunction.Values())
        {
            int dims = Random().NextInt(9) + 1;
            int numVecs = Random().NextInt(9) + 10;
            float[][] floats = new float[numVecs][dims];
            for (int i = 0; i < numVecs; i++)
            {
                for (int j = 0; j < dims; j++)
                {
                    floats[i][j] = Random().NextBoolean() ? Float.NaN : Float.POSITIVE_INFINITY;
                }
            }

            foreach (byte bits in new byte[]
            {
                4,
                7
            }

            )
            {
                FloatVectorValues floatVectorValues = FromFloats(floats);
                ExpectThrows(typeof(InvalidOperationException), (() => ScalarQuantizer.FromVectors(floatVectorValues, 0.9F, numVecs, bits)));
                ExpectThrows(typeof(InvalidOperationException), (() => ScalarQuantizer.FromVectorsAutoInterval(floatVectorValues, function, numVecs, bits)));
            }
        }
    }

    public virtual void TestQuantizeAndDeQuantize7Bit()
    {
        int dims = 128;
        int numVecs = 100;
        VectorSimilarityFunction similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        float[][] floats = RandomFloats(numVecs, dims);
        FloatVectorValues floatVectorValues = FromFloats(floats);
        ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectors(floatVectorValues, 1, numVecs, (byte)(7));
        float[] dequantized = new float[dims];
        byte[] quantized = new byte[dims];
        byte[] requantized = new byte[dims];
        byte maxDimValue = -128;
        byte minDimValue = 127;
        for (int i = 0; i < numVecs; i++)
        {
            scalarQuantizer.Quantize(floats[i], quantized, similarityFunction);
            scalarQuantizer.DeQuantize(quantized, dequantized);
            scalarQuantizer.Quantize(dequantized, requantized, similarityFunction);
            for (int j = 0; j < dims; j++)
            {
                if (quantized[j] > maxDimValue)
                {
                    maxDimValue = quantized[j];
                }

                if (quantized[j] < minDimValue)
                {
                    minDimValue = quantized[j];
                }

                AssertEquals(dequantized[j], floats[i][j], 0.02);
                AssertEquals(quantized[j], requantized[j]);
            }
        }

        // int7 should always quantize to 0-127
        AssertTrue(minDimValue >= (byte)(0));
        AssertTrue(maxDimValue <= (byte)(127));
    }

    public virtual void TestQuantiles()
    {
        float[] percs = new float[1000];
        for (int i = 0; i < 1000; i++)
        {
            percs[i] = (float)(i);
        }

        ShuffleArray(percs);
        float[] upperAndLower = ScalarQuantizer.GetUpperAndLowerQuantile(percs, 0.9F);
        AssertEquals(50F, upperAndLower[0], 1E-07);
        AssertEquals(949F, upperAndLower[1], 1E-07);
        ShuffleArray(percs);
        upperAndLower = ScalarQuantizer.GetUpperAndLowerQuantile(percs, 0.95F);
        AssertEquals(25F, upperAndLower[0], 1E-07);
        AssertEquals(974F, upperAndLower[1], 1E-07);
        ShuffleArray(percs);
        upperAndLower = ScalarQuantizer.GetUpperAndLowerQuantile(percs, 0.99F);
        AssertEquals(5F, upperAndLower[0], 1E-07);
        AssertEquals(994F, upperAndLower[1], 1E-07);
    }

    public virtual void TestEdgeCase()
    {
        float[] upperAndLower = ScalarQuantizer.GetUpperAndLowerQuantile(new float[] { 1F, 1F, 1F, 1F, 1F }, 0.9F);
        AssertEquals(1F, upperAndLower[0], 1E-07F);
        AssertEquals(1F, upperAndLower[1], 1E-07F);
    }

    public virtual void TestScalarWithSampling()
    {
        int numVecs = Random().NextInt(128) + 5;
        int dims = 64;
        float[][] floats = RandomFloats(numVecs, dims);
        // Should not throw
        {
            TestSimpleFloatVectorValues floatVectorValues = FromFloatsWithRandomDeletions(floats, Random().NextInt(numVecs - 1) + 1);
            ScalarQuantizer.FromVectors(floatVectorValues, 0.99F, floatVectorValues.numLiveVectors, (byte)(7), Math.Max(floatVectorValues.numLiveVectors - 1, SCRATCH_SIZE + 1));
        }

        {
            TestSimpleFloatVectorValues floatVectorValues = FromFloatsWithRandomDeletions(floats, Random().NextInt(numVecs - 1) + 1);
            ScalarQuantizer.FromVectors(floatVectorValues, 0.99F, floatVectorValues.numLiveVectors, (byte)(7), Math.Max(floatVectorValues.numLiveVectors - 1, SCRATCH_SIZE + 1));
        }

        {
            TestSimpleFloatVectorValues floatVectorValues = FromFloatsWithRandomDeletions(floats, Random().NextInt(numVecs - 1) + 1);
            ScalarQuantizer.FromVectors(floatVectorValues, 0.99F, floatVectorValues.numLiveVectors, (byte)(7), Math.Max(floatVectorValues.numLiveVectors - 1, SCRATCH_SIZE + 1));
        }

        {
            TestSimpleFloatVectorValues floatVectorValues = FromFloatsWithRandomDeletions(floats, Random().NextInt(numVecs - 1) + 1);
            ScalarQuantizer.FromVectors(floatVectorValues, 0.99F, floatVectorValues.numLiveVectors, (byte)(7), Math.Max(Random().NextInt(floatVectorValues.floats.length - 1) + 1, SCRATCH_SIZE + 1));
        }
    }

    public virtual void TestFromVectorsAutoInterval4Bit()
    {
        int dims = 128;
        int numVecs = 100;
        VectorSimilarityFunction similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        float[][] floats = RandomFloats(numVecs, dims);
        FloatVectorValues floatVectorValues = FromFloats(floats);
        ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectorsAutoInterval(floatVectorValues, similarityFunction, numVecs, (byte)(4));
        AssertNotNull(scalarQuantizer);
        float[] dequantized = new float[dims];
        byte[] quantized = new byte[dims];
        byte[] requantized = new byte[dims];
        byte maxDimValue = -128;
        byte minDimValue = 127;
        for (int i = 0; i < numVecs; i++)
        {
            scalarQuantizer.Quantize(floats[i], quantized, similarityFunction);
            scalarQuantizer.DeQuantize(quantized, dequantized);
            scalarQuantizer.Quantize(dequantized, requantized, similarityFunction);
            for (int j = 0; j < dims; j++)
            {
                if (quantized[j] > maxDimValue)
                {
                    maxDimValue = quantized[j];
                }

                if (quantized[j] < minDimValue)
                {
                    minDimValue = quantized[j];
                }

                AssertEquals(dequantized[j], floats[i][j], 0.2);
                AssertEquals(quantized[j], requantized[j]);
            }
        }

        // int4 should always quantize to 0-15
        AssertTrue(minDimValue >= (byte)(0));
        AssertTrue(maxDimValue <= (byte)(15));
    }

    internal static void ShuffleArray(float[] ar)
    {
        for (int i = ar.Length - 1; i > 0; i--)
        {
            int index = Random().NextInt(i + 1);
            float a = ar[index];
            ar[index] = ar[i];
            ar[i] = a;
        }
    }

    internal static float[] RandomFloatArray(int dims)
    {
        float[] arr = new float[dims];
        for (int j = 0; j < dims; j++)
        {
            arr[j] = Random().NextFloat(-1, 1);
        }

        return arr;
    }

    internal static float[][] RandomFloats(int num, int dims)
    {
        float[][] floats = new float[num][];
        for (int i = 0; i < num; i++)
        {
            floats[i] = RandomFloatArray(dims);
        }

        return floats;
    }

    internal static FloatVectorValues FromFloats(float[][] floats)
    {
        return new TestSimpleFloatVectorValues(floats, null);
    }

    internal static TestSimpleFloatVectorValues FromFloatsWithRandomDeletions(float[][] floats, int numDeleted)
    {
        HashSet<int> deletedVectors = new HashSet();
        for (int i = 0; i < numDeleted; i++)
        {
            deletedVectors.Add(Random().NextInt(floats.Length));
        }

        return new TestSimpleFloatVectorValues(floats, deletedVectors);
    }

    internal class TestSimpleFloatVectorValues : FloatVectorValues
    {
        protected readonly float[][] floats;
        protected readonly HashSet<int> deletedVectors;
        protected readonly int numLiveVectors;
        protected int curDoc = -1;
        internal TestSimpleFloatVectorValues(float[][] values, HashSet<int> deletedVectors)
        {
            this.floats = values;
            this.deletedVectors = deletedVectors;
            this.numLiveVectors = deletedVectors == null ? values.Length : values.Length - deletedVectors.Count;
        }

        public override int Dimension()
        {
            return floats[0].Length;
        }

        public override int Size()
        {
            return floats.Length;
        }

        public override float[] VectorValue()
        {
            if (curDoc == -1 || curDoc >= floats.Length)
            {
                throw new System.IO.IOException("Current doc not set or too many iterations");
            }

            return floats[curDoc];
        }

        public override int DocID()
        {
            if (curDoc >= floats.Length)
            {
                return NO_MORE_DOCS;
            }

            return curDoc;
        }

        public override int NextDoc()
        {
            while (++curDoc < floats.Length)
            {
                if (deletedVectors == null || !deletedVectors.Contains(curDoc))
                {
                    return curDoc;
                }
            }

            return DocID();
        }

        public override int Advance(int target)
        {
            curDoc = target - 1;
            return NextDoc();
        }

        public override VectorScorer Scorer(float[] target)
        {
            throw new NotSupportedException();
        }
    }
}