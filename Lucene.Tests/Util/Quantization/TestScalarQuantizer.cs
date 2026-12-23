using static Lucene.Util.Quantization.ScalarQuantizer;
using Lucene.Index;
using Lucene.Search;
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
public class TestScalarQuantizer : LuceneTestCase
{
    public virtual void TestTinyVectors()
    {
        foreach (VectorSimilarityFunction val in Enum.GetValues<VectorSimilarityFunction>())
        {
            VectorSimilarityFunction function = val;
            int dims = Random().NextInt(9) + 1;
            int numVecs = Random().NextInt(9) + 10;
            float[][] floats = RandomFloats(numVecs, dims);
            if (function == VectorSimilarityFunction.COSINE)
            {
                foreach (float[] v in floats)
                {
                    VectorUtil.L2normalize(v);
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
                if (function == VectorSimilarityFunction.COSINE)
                {
                    function = VectorSimilarityFunction.DOT_PRODUCT;
                }

                ScalarQuantizer scalarQuantizer = Random().NextBoolean() ? ScalarQuantizer.FromVectors(floatVectorValues, 0.9F, numVecs, bits) : ScalarQuantizer.FromVectorsAutoInterval(floatVectorValues, function, numVecs, bits);
                // We simply assert that we created a scalar quantizer and didn't trip any assertions
                // the quality of the quantization might be poor, but this is expected as sampling size is
                // tiny
                AssertNotNull(scalarQuantizer);
            }
        }
    }

    public virtual void TestNanAndInfValueFailure()
    {
        foreach (VectorSimilarityFunction function in Enum.GetValues<VectorSimilarityFunction>())
        {
            int dims = Random().NextInt(9) + 1;
            int numVecs = Random().NextInt(9) + 10;
            float[][] floats = new float[numVecs][];
            for (int i = 0; i < numVecs; i++)
            {
                floats[i] = new float[dims];
                for (int j = 0; j < dims; j++)
                {
                    floats[i][j] = Random().NextBoolean() ? float.NaN : float.PositiveInfinity;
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
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => ScalarQuantizer.FromVectors(floatVectorValues, 0.9F, numVecs, bits)));
                VectorSimilarityFunction actualFunction = function == VectorSimilarityFunction.COSINE ? VectorSimilarityFunction.DOT_PRODUCT : function;
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => ScalarQuantizer.FromVectorsAutoInterval(floatVectorValues, actualFunction, numVecs, bits)));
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
        sbyte maxDimValue = -128;
        sbyte minDimValue = 127;
        for (int i = 0; i < numVecs; i++)
        {
            scalarQuantizer.Quantize(floats[i], quantized, similarityFunction);
            scalarQuantizer.DeQuantize(quantized, dequantized);
            scalarQuantizer.Quantize(dequantized, requantized, similarityFunction);
            for (int j = 0; j < dims; j++)
            {
                if ((sbyte)quantized[j] > maxDimValue)
                {
                    maxDimValue = (sbyte)quantized[j];
                }

                if ((sbyte)quantized[j] < minDimValue)
                {
                    minDimValue = (sbyte)quantized[j];
                }

                AssertEquals(dequantized[j], floats[i][j], 0.02);
                AssertEquals(quantized[j], requantized[j]);
            }
        }

        // int7 should always quantize to 0-127
        AssertTrue(minDimValue >= 0);
    }

    public virtual void TestQuantizeAndDeQuantize8Bit()
    {
        int dims = 128;
        int numVecs = 100;
        VectorSimilarityFunction similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        float[][] floats = RandomFloats(numVecs, dims);
        FloatVectorValues floatVectorValues = FromFloats(floats);
        ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectors(floatVectorValues, 1, numVecs, (byte)(8));
        float[] dequantized = new float[dims];
        byte[] quantized = new byte[dims];
        byte[] requantized = new byte[dims];
        for (int i = 0; i < numVecs; i++)
        {
            scalarQuantizer.Quantize(floats[i], quantized, similarityFunction);
            scalarQuantizer.DeQuantize(quantized, dequantized);
            scalarQuantizer.Quantize(dequantized, requantized, similarityFunction);
            for (int j = 0; j < dims; j++)
            {
                AssertEquals(dequantized[j], floats[i][j], 0.02);
                AssertEquals(quantized[j], requantized[j]);
            }
        }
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
        AssertEquals(50F, upperAndLower[0], 1E-7);
        AssertEquals(949F, upperAndLower[1], 1E-7);
        ShuffleArray(percs);
        upperAndLower = ScalarQuantizer.GetUpperAndLowerQuantile(percs, 0.95F);
        AssertEquals(25F, upperAndLower[0], 1E-7);
        AssertEquals(974F, upperAndLower[1], 1E-7);
        ShuffleArray(percs);
        upperAndLower = ScalarQuantizer.GetUpperAndLowerQuantile(percs, 0.99F);
        AssertEquals(5F, upperAndLower[0], 1E-7);
        AssertEquals(994F, upperAndLower[1], 1E-7);
    }

    public virtual void TestEdgeCase()
    {
        float[] upperAndLower = ScalarQuantizer.GetUpperAndLowerQuantile(new float[] { 1.0F, 1.0F, 1.0F, 1.0F, 1.0F }, 0.9F);
        AssertEquals(1F, upperAndLower[0], 1E-7F);
        AssertEquals(1F, upperAndLower[1], 1E-7F);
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
            ScalarQuantizer.FromVectors(floatVectorValues, 0.99F, floatVectorValues.numLiveVectors, (byte)(7), Math.Max(Random().NextInt(floatVectorValues.floats.Length - 1) + 1, SCRATCH_SIZE + 1));
        }
    }

    public virtual void TestFromVectorsAutoInterval4Bit()
    {
        int dims = 128;
        int numVecs = 100;
        VectorSimilarityFunction similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        float[][] floats = RandomFloats(numVecs, dims);
        foreach (float[] v in floats)
        {
            VectorUtil.L2normalize(v);
        }

        FloatVectorValues floatVectorValues = FromFloats(floats);
        ScalarQuantizer scalarQuantizer = ScalarQuantizer.FromVectorsAutoInterval(floatVectorValues, similarityFunction, numVecs, (byte)(4));
        AssertNotNull(scalarQuantizer);
        float[] dequantized = new float[dims];
        byte[] quantized = new byte[dims];
        byte[] requantized = new byte[dims];
        sbyte maxDimValue = -128;
        sbyte minDimValue = 127;
        for (int i = 0; i < numVecs; i++)
        {
            scalarQuantizer.Quantize(floats[i], quantized, similarityFunction);
            scalarQuantizer.DeQuantize(quantized, dequantized);
            scalarQuantizer.Quantize(dequantized, requantized, similarityFunction);
            for (int j = 0; j < dims; j++)
            {
                if ((sbyte)quantized[j] > maxDimValue)
                {
                    maxDimValue = (sbyte)quantized[j];
                }

                if ((sbyte)quantized[j] < minDimValue)
                {
                    minDimValue = (sbyte)quantized[j];
                }

                AssertEquals(dequantized[j], floats[i][j], 0.2);
                AssertEquals(quantized[j], requantized[j]);
            }
        }

        // int4 should always quantize to 0-15
        AssertTrue(minDimValue >= 0);
        AssertTrue(maxDimValue <= 15);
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
        HashSet<int> deletedVectors = new HashSet<int>();
        for (int i = 0; i < numDeleted; i++)
        {
            deletedVectors.Add(Random().NextInt(floats.Length));
        }

        return new TestSimpleFloatVectorValues(floats, deletedVectors);
    }

    internal class TestSimpleFloatVectorValues : FloatVectorValues
    {
        internal readonly float[][] floats;
        protected readonly HashSet<int> deletedVectors;
        protected readonly int[] ordToDoc;
        internal readonly int numLiveVectors;
        internal TestSimpleFloatVectorValues(float[][] values, HashSet<int> deletedVectors)
        {
            this.floats = values;
            this.deletedVectors = deletedVectors;
            numLiveVectors = deletedVectors == null ? values.Length : values.Length - deletedVectors.Count;
            ordToDoc = new int[numLiveVectors];
            if (deletedVectors == null)
            {
                for (int i = 0; i < numLiveVectors; i++)
                {
                    ordToDoc[i] = i;
                }
            }
            else
            {
                int ord = 0;
                for (int doc = 0; doc < values.Length; doc++)
                {
                    if (!deletedVectors.Contains(doc))
                    {
                        ordToDoc[ord++] = doc;
                    }
                }
            }
        }

        public override int Dimension()
        {
            return floats[0].Length;
        }

        public override int Size()
        {
            return floats.Length;
        }

        public override float[] VectorValue(int ord)
        {
            return floats[OrdToDoc(ord)];
        }

        public override int OrdToDoc(int ord)
        {
            return ordToDoc[ord];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return new AnonymousDocIndexIterator(this);
        }

        private sealed class AnonymousDocIndexIterator : DocIndexIterator
        {
            internal int ord = -1;
            internal int doc = -1;
            public override int DocID()
            {
                return doc;
            }

            public override int NextDoc()
            {
                while (doc < this.pclass.floats.Length - 1)
                {
                    ++doc;
                    if (this.pclass.deletedVectors == null || !this.pclass.deletedVectors.Contains(doc))
                    {
                        ++ord;
                        return doc;
                    }
                }

                return doc = NO_MORE_DOCS;
            }

            public override int Index()
            {
                return ord;
            }

            public override long Cost()
            {
                return this.pclass.floats.Length - this.pclass.deletedVectors.Count;
            }

            public override int Advance(int target)
            {
                throw new NotSupportedException();
            }

            private readonly TestSimpleFloatVectorValues pclass;
            public AnonymousDocIndexIterator(TestSimpleFloatVectorValues pclass)
            {
                this.pclass = pclass;
            }
        }

        public override VectorScorer Scorer(float[] target)
        {
            throw new NotSupportedException();
        }

        public override TestSimpleFloatVectorValues Copy()
        {
            return this;
        }
    }
}